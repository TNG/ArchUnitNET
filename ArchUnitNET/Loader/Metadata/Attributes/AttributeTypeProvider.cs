using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;
using EcmaTypeReferenceHandle = System.Reflection.Metadata.TypeReferenceHandle;

namespace ArchUnitNET.Loader.Metadata.Attributes
{
    /// <summary>
    /// Supplies the types needed to decode custom attribute values of one module.
    /// </summary>
    internal sealed class AttributeTypeProvider : ICustomAttributeTypeProvider<int>
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeResolver _types;
        private readonly UnresolvedTypeTable _unresolvedTypes;
        private readonly TypeReferenceTable _typeReferences;
        private readonly ModuleData _module;
        private readonly Dictionary<string, int> _serializedNames = new Dictionary<string, int>();
        private readonly Dictionary<string, AssemblyReferenceData> _assemblyNames =
            new Dictionary<string, AssemblyReferenceData>();
        private int _systemType = -1;

        // Deeply nested generic arguments exceed the default limit of 20 nodes.
        private static readonly TypeNameParseOptions ParseOptions = new TypeNameParseOptions
        {
            MaxNodes = int.MaxValue,
        };

        public AttributeTypeProvider(
            ModuleRegistry modules,
            TypeResolver types,
            UnresolvedTypeTable unresolvedTypes,
            TypeReferenceTable typeReferences,
            ModuleData module
        )
        {
            _modules = modules;
            _types = types;
            _unresolvedTypes = unresolvedTypes;
            _typeReferences = typeReferences;
            _module = module;
        }

        public int GetPrimitiveType(PrimitiveTypeCode typeCode)
        {
            return _types.PrimitiveTypeReference(_module, typeCode);
        }

        public int GetSystemType()
        {
            if (_systemType < 0)
            {
                _systemType = _types.ResolveCoreType(_module, "Type");
            }

            return _systemType;
        }

        public int GetSZArrayType(int elementType)
        {
            return _typeReferences.InternSzArray(elementType);
        }

        public int GetTypeFromDefinition(
            MetadataReader reader,
            TypeDefinitionHandle handle,
            byte rawTypeKind
        )
        {
            return _types.DefinitionReference(_module.TypeId(handle));
        }

        public int GetTypeFromReference(
            MetadataReader reader,
            EcmaTypeReferenceHandle handle,
            byte rawTypeKind
        )
        {
            return _types.ResolveEcmaTypeReference(_module, MetadataTokens.GetRowNumber(handle));
        }

        public bool IsSystemType(int type)
        {
            var kind = _typeReferences.Kind(type);
            return (kind == TypeReferenceKind.Definition || kind == TypeReferenceKind.Unresolved)
                && _typeReferences.LeafName(type) == "System.Type";
        }

        public PrimitiveTypeCode GetUnderlyingEnumType(int type)
        {
            var typeId = _types.ResolveToDefinition(type);
            if (typeId < 0)
            {
                throw new UnknownEnumTypeException();
            }

            var definition = _modules.GetTypeDefinition(typeId, out var module);
            foreach (var handle in definition.GetFields())
            {
                var field = module.Reader.GetFieldDefinition(handle);
                if ((field.Attributes & FieldAttributes.Static) != 0)
                {
                    continue;
                }

                var signature = module.Reader.GetBlobReader(field.Signature);
                signature.ReadSignatureHeader();
                var typeCode = signature.ReadSignatureTypeCode();
                if (typeCode >= SignatureTypeCode.Boolean && typeCode <= SignatureTypeCode.UInt64)
                {
                    return (PrimitiveTypeCode)typeCode;
                }
            }

            throw new UnknownEnumTypeException();
        }

        public int GetTypeFromSerializedName(string name)
        {
            if (name == null)
            {
                // typeof argument that is null
                return -1;
            }

            if (!_serializedNames.TryGetValue(name, out var typeReference))
            {
                typeReference = TypeName.TryParse(name.AsSpan(), out var typeName, ParseOptions)
                    ? Resolve(typeName)
                    : ResolveMalformedName(name);
                _serializedNames.Add(name, typeReference);
            }

            return typeReference;
        }

        private int Resolve(TypeName typeName)
        {
            if (typeName.IsPointer)
            {
                return _typeReferences.InternPointer(Resolve(typeName.GetElementType()));
            }

            if (typeName.IsByRef)
            {
                return _typeReferences.InternByReference(Resolve(typeName.GetElementType()));
            }

            if (typeName.IsSZArray)
            {
                return _typeReferences.InternSzArray(Resolve(typeName.GetElementType()));
            }

            if (typeName.IsVariableBoundArrayType)
            {
                var element = Resolve(typeName.GetElementType());
                return _typeReferences.InternArray(
                    element,
                    typeName.GetArrayRank(),
                    ImmutableArray<int>.Empty,
                    ImmutableArray<int>.Empty
                );
            }

            if (typeName.IsConstructedGenericType)
            {
                var genericArguments = typeName.GetGenericArguments();
                var genericType = Resolve(typeName.GetGenericTypeDefinition());
                var resolvedArguments = ImmutableArray.CreateBuilder<int>(genericArguments.Length);
                foreach (var genericArgument in genericArguments)
                {
                    resolvedArguments.Add(Resolve(genericArgument));
                }

                return _typeReferences.InternGenericInstance(
                    genericType,
                    resolvedArguments.MoveToImmutable()
                );
            }

            if (typeName.IsNested)
            {
                return _types.ResolveNestedTypeByName(
                    Resolve(typeName.DeclaringType),
                    TypeName.Unescape(typeName.Name)
                );
            }

            return ResolveNamedType(
                TypeName.Unescape(typeName.Namespace),
                TypeName.Unescape(typeName.Name),
                typeName.AssemblyName
            );
        }

        private int ResolveMalformedName(string fullName)
        {
            // Not a valid type name; keep it as an unresolved type of that name.
            var lastDot = fullName.LastIndexOf('.');
            return ResolveNamedType(
                lastDot < 0 ? "" : fullName.Substring(0, lastDot),
                lastDot < 0 ? fullName : fullName.Substring(lastDot + 1),
                null
            );
        }

        private int ResolveNamedType(string @namespace, string name, AssemblyNameInfo assemblyName)
        {
            if (assemblyName == null)
            {
                var local = _types.FindTypeInModule(_module, @namespace, name);
                if (local >= 0)
                {
                    return local;
                }

                // Types without an assembly name that are not in the module itself are
                // looked up in the core library.
                foreach (var reference in _module.AssemblyReferences)
                {
                    if (CoreLibrary.IsCoreLibraryName(reference.Name))
                    {
                        return _types.ResolveInAssembly(reference, @namespace, name);
                    }
                }

                return _unresolvedTypes.Intern("mscorlib", "mscorlib", @namespace, name, -1);
            }

            var assemblySimpleName = assemblyName.Name;
            if (assemblySimpleName == _module.AssemblyName)
            {
                var local = _types.FindTypeInModule(_module, @namespace, name);
                if (local >= 0)
                {
                    return local;
                }
            }

            var assemblyFullName = assemblyName.FullName;
            if (!_assemblyNames.TryGetValue(assemblyFullName, out var target))
            {
                foreach (var reference in _module.AssemblyReferences)
                {
                    if (reference.Name == assemblySimpleName)
                    {
                        target = reference;
                        break;
                    }
                }

                if (target == null)
                {
                    target = new AssemblyReferenceData(
                        assemblySimpleName,
                        assemblyFullName,
                        assemblyName.Version ?? new Version(0, 0, 0, 0),
                        Array.Empty<byte>(),
                        false
                    );
                }

                _assemblyNames.Add(assemblyFullName, target);
            }

            return _types.ResolveInAssembly(target, @namespace, name);
        }
    }
}
