using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using ArchUnitNET.Loader.Metadata.Attributes;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// One loaded assembly file. Owns the reader and row-indexed caches, so that every
    /// metadata row is resolved at most once.
    /// </summary>
    internal sealed class ModuleData : IDisposable
    {
        private readonly PEReader _peReader;
        private readonly Dictionary<StringHandle, string> _strings =
            new Dictionary<StringHandle, string>();
        private Dictionary<TypeNameKey, int> _topLevelTypes;
        private Dictionary<TypeNameKey, ExportedTypeHandle> _exportedTypes;
        private AssemblyReferenceData[] _assemblyReferences;
        private string[] _typeFullNames;
        private readonly byte[] _memberReferenceKinds;
        private readonly BlobReader _stringHeap;

        public ModuleData(
            string path,
            int index,
            int typeBase,
            int methodBase,
            int fieldBase,
            int propertyBase,
            int attributeBase
        )
        {
            Path = path;
            Index = index;
            TypeBase = typeBase;
            MethodBase = methodBase;
            FieldBase = fieldBase;
            PropertyBase = propertyBase;
            AttributeBase = attributeBase;

            // Everything that reads the file happens inside the try block, so that the file is
            // closed again whenever the module cannot be created.
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                _peReader = new PEReader(stream);
                if (!_peReader.HasMetadata)
                {
                    throw new BadImageFormatException("The file has no .NET metadata.", path);
                }

                Reader = _peReader.GetMetadataReader();
                if (!Reader.IsAssembly)
                {
                    throw new BadImageFormatException(
                        "The file is not an assembly manifest module.",
                        path
                    );
                }

                var assembly = Reader.GetAssemblyDefinition();
                AssemblyName = Reader.GetString(assembly.Name);
                AssemblyVersion = assembly.Version;
                AssemblyCulture = Reader.GetString(assembly.Culture);
                AssemblyPublicKeyToken = AssemblyNames.ComputePublicKeyToken(
                    Reader.GetBlobBytes(assembly.PublicKey)
                );
                AssemblyFullName = AssemblyNames.FormatFullName(
                    AssemblyName,
                    AssemblyVersion,
                    AssemblyCulture,
                    AssemblyPublicKeyToken,
                    (assembly.Flags & AssemblyFlags.Retargetable) != 0
                );
                var moduleDefinition = Reader.GetModuleDefinition();
                ModuleName = Reader.GetString(moduleDefinition.Name);
                Mvid = Reader.GetGuid(moduleDefinition.Mvid);
                _stringHeap = _peReader
                    .GetMetadata()
                    .GetReader(
                        Reader.GetHeapMetadataOffset(HeapIndex.String),
                        Reader.GetHeapSize(HeapIndex.String)
                    );
                TypeCount = Reader.TypeDefinitions.Count;
                MethodCount = Reader.MethodDefinitions.Count;
                FieldCount = Reader.FieldDefinitions.Count;
                PropertyCount = Reader.PropertyDefinitions.Count;
                AttributeCount = Reader.CustomAttributes.Count;

                EcmaTypeReferenceCache = new int[Reader.TypeReferences.Count + 1];
                TypeSpecificationCache = new int[Reader.GetTableRowCount(TableIndex.TypeSpec) + 1];
                MemberReferenceCache = new int[Reader.MemberReferences.Count + 1];
                _memberReferenceKinds = new byte[Reader.MemberReferences.Count + 1];
                MethodSpecificationCache = new int[
                    Reader.GetTableRowCount(TableIndex.MethodSpec) + 1
                ];
                MethodDefinitionCache = new int[MethodCount + 1];
                FieldDefinitionCache = new int[FieldCount + 1];
                TypeKinds = new byte[TypeCount + 1];
                MethodForms = new byte[MethodCount + 1];
                TypeSemanticsLoaded = new bool[TypeCount + 1];
            }
            catch (InvalidOperationException e)
            {
                _peReader?.Dispose();
                stream.Dispose();
                throw new BadImageFormatException(e.Message, path, e);
            }
            catch
            {
                _peReader?.Dispose();
                stream.Dispose();
                throw;
            }
        }

        public string Path { get; }
        public int Index { get; }
        public MetadataReader Reader { get; }
        public string AssemblyName { get; }
        public string AssemblyFullName { get; }
        public Version AssemblyVersion { get; }

        /// <summary>The culture of the assembly; empty if it is culture neutral.</summary>
        public string AssemblyCulture { get; }

        /// <summary>The public key token of the assembly; empty if it is not signed.</summary>
        public byte[] AssemblyPublicKeyToken { get; }
        public string ModuleName { get; }

        /// <summary>The module version id, which is unique per build of the module.</summary>
        public Guid Mvid { get; }

        public int TypeBase { get; }
        public int TypeCount { get; }
        public int MethodBase { get; }
        public int MethodCount { get; }
        public int FieldBase { get; }
        public int FieldCount { get; }
        public int PropertyBase { get; }
        public int PropertyCount { get; }
        public int AttributeBase { get; }
        public int AttributeCount { get; }

        // Row-indexed caches (index = row number). 0 means "not computed yet"; computed
        // entries store value + 1. TypeSpecificationCache, MemberReferenceCache and MethodSpecificationCache store -1 for rows
        // whose result depends on the generic context (see ContextualRows).
        public readonly int[] EcmaTypeReferenceCache;
        public readonly int[] TypeSpecificationCache;
        public readonly int[] MemberReferenceCache;
        public readonly int[] MethodSpecificationCache;
        public readonly int[] MethodDefinitionCache;
        public readonly int[] FieldDefinitionCache;
        public readonly byte[] TypeKinds;
        public readonly byte[] MethodForms;
        public readonly bool[] TypeSemanticsLoaded;

        /// <summary>
        /// The type id declaring each property, indexed by row. The metadata only maps types
        /// to their properties, so this is filled for the whole module on first use.
        /// </summary>
        public int[] PropertyDeclaringTypes;

        /// <summary>
        /// Results for rows whose meaning depends on the generic context they are used in,
        /// keyed by (table, row, generic context).
        /// </summary>
        public readonly Dictionary<ContextualRowKey, int> ContextualRows =
            new Dictionary<ContextualRowKey, int>();

        /// <summary>Type references of the primitive types, indexed by PrimitiveTypeCode + 1.</summary>
        public readonly int[] PrimitiveTypeReferenceCache = new int[32];

        public SignatureProvider SignatureProvider;
        public AttributeTypeProvider AttributeTypeProvider;

        /// <summary>Global id of a type definition of this module.</summary>
        public int TypeId(TypeDefinitionHandle handle)
        {
            return TypeBase + MetadataTokens.GetRowNumber(handle) - 1;
        }

        /// <summary>Global id of a method definition of this module.</summary>
        public int MethodId(MethodDefinitionHandle handle)
        {
            return MethodBase + MetadataTokens.GetRowNumber(handle) - 1;
        }

        /// <summary>Global id of a field definition of this module.</summary>
        public int FieldId(FieldDefinitionHandle handle)
        {
            return FieldBase + MetadataTokens.GetRowNumber(handle) - 1;
        }

        /// <summary>Row number of a type definition of this module, given its global id.</summary>
        public int TypeRow(int typeId) => typeId - TypeBase + 1;

        /// <summary>Row number of a method definition of this module, given its global id.</summary>
        public int MethodRow(int methodId) => methodId - MethodBase + 1;

        /// <summary>Row number of a field definition of this module, given its global id.</summary>
        public int FieldRow(int fieldId) => fieldId - FieldBase + 1;

        public int PropertyId(PropertyDefinitionHandle handle)
        {
            return PropertyBase + MetadataTokens.GetRowNumber(handle) - 1;
        }

        public int PropertyRow(int propertyId) => propertyId - PropertyBase + 1;

        /// <summary>Handle of a type definition of this module, given its global id.</summary>
        public TypeDefinitionHandle TypeHandle(int typeId) =>
            MetadataTokens.TypeDefinitionHandle(TypeRow(typeId));

        /// <summary>Handle of a method definition of this module, given its global id.</summary>
        public MethodDefinitionHandle MethodHandle(int methodId) =>
            MetadataTokens.MethodDefinitionHandle(MethodRow(methodId));

        /// <summary>Handle of a field definition of this module, given its global id.</summary>
        public FieldDefinitionHandle FieldHandle(int fieldId) =>
            MetadataTokens.FieldDefinitionHandle(FieldRow(fieldId));

        public PropertyDefinitionHandle PropertyHandle(int propertyId) =>
            MetadataTokens.PropertyDefinitionHandle(PropertyRow(propertyId));

        /// <summary>Global id of a custom attribute of this module.</summary>
        public int AttributeId(CustomAttributeHandle handle)
        {
            return AttributeBase + MetadataTokens.GetRowNumber(handle) - 1;
        }

        /// <summary>Handle of a custom attribute of this module, given its global id.</summary>
        public CustomAttributeHandle AttributeHandle(int attributeId) =>
            MetadataTokens.CustomAttributeHandle(attributeId - AttributeBase + 1);

        /// <summary>True if the MemberRef row refers to a field (otherwise to a method).</summary>
        public bool IsFieldReference(int memberReferenceRow)
        {
            var kind = _memberReferenceKinds[memberReferenceRow];
            if (kind == 0)
            {
                var reference = Reader.GetMemberReference(
                    MetadataTokens.MemberReferenceHandle(memberReferenceRow)
                );
                kind = reference.GetKind() == MemberReferenceKind.Field ? (byte)2 : (byte)1;
                _memberReferenceKinds[memberReferenceRow] = kind;
            }

            return kind == 2;
        }

        public MethodBodyBlock GetMethodBody(int relativeVirtualAddress)
        {
            return _peReader.GetMethodBody(relativeVirtualAddress);
        }

        public string GetString(StringHandle handle)
        {
            if (handle.IsNil)
            {
                return string.Empty;
            }

            if (!_strings.TryGetValue(handle, out var value))
            {
                value = Reader.GetString(handle);
                _strings.Add(handle, value);
            }

            return value;
        }

        /// <summary>
        /// True if the string ends with the given ASCII suffix (ordinal comparison). Inspects
        /// the UTF-8 bytes of the string heap directly instead of decoding the string.
        /// </summary>
        public bool StringEndsWith(StringHandle handle, string asciiSuffix)
        {
            var start = MetadataTokens.GetHeapOffset(handle);
            if (start < 0)
            {
                return GetString(handle).EndsWith(asciiSuffix, StringComparison.Ordinal);
            }

            var length = GetStringLength(start, out var bytes);
            return length >= asciiSuffix.Length
                && BytesEqual(ref bytes, start + length - asciiSuffix.Length, asciiSuffix);
        }

        /// <summary>
        /// True if the string contains the given ASCII value (ordinal comparison). Inspects
        /// the UTF-8 bytes of the string heap directly instead of decoding the string.
        /// </summary>
        public bool StringContains(StringHandle handle, string asciiValue)
        {
            var start = MetadataTokens.GetHeapOffset(handle);
            if (start < 0)
            {
                return GetString(handle).Contains(asciiValue);
            }

            var length = GetStringLength(start, out var bytes);
            var last = start + length - asciiValue.Length;
            for (var offset = start; offset <= last; offset++)
            {
                if (BytesEqual(ref bytes, offset, asciiValue))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Returns the length of the null-terminated UTF-8 string at the given string heap
        /// offset; <paramref name="bytes"/> reads the string heap.
        /// </summary>
        private int GetStringLength(int start, out BlobReader bytes)
        {
            bytes = _stringHeap;
            bytes.Offset = start;
            var length = bytes.IndexOf(0);
            return length < 0 ? bytes.RemainingBytes : length;
        }

        // An ASCII character is encoded as the identical single byte in UTF-8, and bytes of
        // multi-byte sequences are never ASCII, so byte-wise comparison is exact.
        private static bool BytesEqual(ref BlobReader bytes, int offset, string ascii)
        {
            bytes.Offset = offset;
            foreach (var c in ascii)
            {
                if (bytes.ReadByte() != c)
                {
                    return false;
                }
            }

            return true;
        }

        public AssemblyReferenceData[] AssemblyReferences
        {
            get
            {
                if (_assemblyReferences != null)
                {
                    return _assemblyReferences;
                }

                var result = new AssemblyReferenceData[Reader.AssemblyReferences.Count];
                var i = 0;
                foreach (var handle in Reader.AssemblyReferences)
                {
                    var reference = Reader.GetAssemblyReference(handle);
                    var name = Reader.GetString(reference.Name);
                    var keyOrToken = Reader.GetBlobBytes(reference.PublicKeyOrToken);
                    var token =
                        (reference.Flags & AssemblyFlags.PublicKey) != 0
                            ? AssemblyNames.ComputePublicKeyToken(keyOrToken)
                            : keyOrToken;
                    var isRetargetable = (reference.Flags & AssemblyFlags.Retargetable) != 0;
                    result[i++] = new AssemblyReferenceData(
                        name,
                        AssemblyNames.FormatFullName(
                            name,
                            reference.Version,
                            Reader.GetString(reference.Culture),
                            token,
                            isRetargetable
                        ),
                        reference.Version,
                        token,
                        isRetargetable
                    );
                }

                return _assemblyReferences = result;
            }
        }

        /// <summary>
        /// Row number of the top-level type with the given namespace and name, or 0.
        /// </summary>
        public int FindTopLevelType(string @namespace, string name)
        {
            if (_topLevelTypes == null)
            {
                var types = new Dictionary<TypeNameKey, int>(TypeCount);
                foreach (var handle in Reader.TypeDefinitions)
                {
                    var definition = Reader.GetTypeDefinition(handle);
                    if (IsNested(definition.Attributes))
                    {
                        continue;
                    }

                    var key = new TypeNameKey(
                        GetString(definition.Namespace),
                        GetString(definition.Name)
                    );
                    if (!types.ContainsKey(key))
                    {
                        types.Add(key, MetadataTokens.GetRowNumber(handle));
                    }
                }

                _topLevelTypes = types;
            }

            return _topLevelTypes.TryGetValue(new TypeNameKey(@namespace, name), out var row)
                ? row
                : 0;
        }

        /// <summary>
        /// Row number of the type nested in <paramref name="declaringTypeRow"/> with the given
        /// name, or 0.
        /// </summary>
        public int FindNestedType(int declaringTypeRow, string @namespace, string name)
        {
            var declaringType = Reader.GetTypeDefinition(
                MetadataTokens.TypeDefinitionHandle(declaringTypeRow)
            );
            var comparer = Reader.StringComparer;
            foreach (var handle in declaringType.GetNestedTypes())
            {
                var nested = Reader.GetTypeDefinition(handle);
                if (
                    comparer.Equals(nested.Name, name)
                    && comparer.Equals(nested.Namespace, @namespace)
                )
                {
                    return MetadataTokens.GetRowNumber(handle);
                }
            }

            return 0;
        }

        public bool TryGetExportedType(
            string @namespace,
            string name,
            out ExportedType exportedType
        )
        {
            if (_exportedTypes == null)
            {
                var exported = new Dictionary<TypeNameKey, ExportedTypeHandle>(
                    Reader.ExportedTypes.Count
                );
                foreach (var handle in Reader.ExportedTypes)
                {
                    var type = Reader.GetExportedType(handle);
                    if (type.Implementation.Kind == HandleKind.ExportedType)
                    {
                        // Nested exported types are found through their declaring type.
                        continue;
                    }

                    var key = new TypeNameKey(GetString(type.Namespace), GetString(type.Name));
                    if (!exported.ContainsKey(key))
                    {
                        exported.Add(key, handle);
                    }
                }

                _exportedTypes = exported;
            }

            if (_exportedTypes.TryGetValue(new TypeNameKey(@namespace, name), out var found))
            {
                exportedType = Reader.GetExportedType(found);
                return true;
            }

            exportedType = default;
            return false;
        }

        /// <summary>
        /// Full name of a type definition in Mono.Cecil's notation: nested types are separated
        /// from their declaring type by '/'.
        /// </summary>
        public string GetTypeFullName(int row)
        {
            if (_typeFullNames == null)
            {
                _typeFullNames = new string[TypeCount + 1];
            }

            var fullName = _typeFullNames[row];
            if (fullName != null)
            {
                return fullName;
            }

            var definition = Reader.GetTypeDefinition(MetadataTokens.TypeDefinitionHandle(row));
            var name = GetString(definition.Name);
            var declaringType = definition.GetDeclaringType();
            if (!declaringType.IsNil)
            {
                fullName = GetTypeFullName(MetadataTokens.GetRowNumber(declaringType)) + "/" + name;
            }
            else
            {
                var @namespace = GetString(definition.Namespace);
                fullName = @namespace.Length == 0 ? name : @namespace + "." + name;
            }

            return _typeFullNames[row] = fullName;
        }

        public static bool IsNested(TypeAttributes attributes)
        {
            return (attributes & TypeAttributes.VisibilityMask) > TypeAttributes.Public;
        }

        public void Dispose()
        {
            _peReader.Dispose();
        }

        public override string ToString() => Path;
    }
}
