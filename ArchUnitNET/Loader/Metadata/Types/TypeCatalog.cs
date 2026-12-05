using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Metadata;
using ArchUnitNET.Loader.Metadata.Attributes;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Modules;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Everything the loader asks about types: the type references of type definitions, their
    /// generic parameters and base types, how a definition is classified, and the types that
    /// are referenced but not available. Types are identified by type definition ids
    /// (<see cref="TypeDefinitionId"/>) or type references (<see cref="TypeReferenceId"/>).
    /// </summary>
    internal sealed class TypeCatalog
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeReferenceTable _typeReferences;
        private readonly TypeResolver _typeResolver;
        private readonly GenericParameterResolver _genericParameters;
        private readonly UnresolvedTypeTable _unresolvedTypes;

        public TypeCatalog(
            ModuleRegistry modules,
            TypeReferenceTable typeReferences,
            TypeResolver typeResolver,
            GenericParameterResolver genericParameters,
            UnresolvedTypeTable unresolvedTypes
        )
        {
            _modules = modules;
            _typeReferences = typeReferences;
            _typeResolver = typeResolver;
            _genericParameters = genericParameters;
            _unresolvedTypes = unresolvedTypes;
        }

        /// <summary>
        /// The ids of the types of the module that are loaded into the architecture (see
        /// <see cref="TypeDiscovery"/>).
        /// </summary>
        public List<TypeDefinitionId> GetLoadableTypeIds(int moduleId, string namespaceFilter) =>
            TypeDiscovery.GetLoadableTypeIds(_modules.Module(moduleId), namespaceFilter);

        /// <summary>The module that defines the type.</summary>
        public int ModuleId(TypeDefinitionId typeId) => _modules.ModuleOfType(typeId.Value).Index;

        /// <summary>Simple name of the type, e.g. <c>List`1</c>.</summary>
        public string Name(TypeDefinitionId typeId) => _modules.TypeName(typeId.Value);

        /// <summary>
        /// Full name of the type definition, with nested types separated from their declaring
        /// type by '/'.
        /// </summary>
        public string FullName(TypeDefinitionId typeId)
        {
            var module = _modules.ModuleOfType(typeId.Value);
            return module.GetTypeFullName(module.TypeRow(typeId.Value));
        }

        /// <summary>
        /// The namespace of the type; for a nested type that of its outermost declaring type.
        /// </summary>
        public string OutermostNamespace(TypeDefinitionId typeId)
        {
            var definition = GetDefinition(typeId.Value, out var module);
            while (ModuleData.IsNested(definition.Attributes))
            {
                definition = module.Reader.GetTypeDefinition(definition.GetDeclaringType());
            }

            return module.GetString(definition.Namespace);
        }

        public TypeAttributes Flags(TypeDefinitionId typeId) =>
            GetDefinition(typeId.Value, out _).Attributes;

        public static bool IsNested(TypeAttributes flags) => ModuleData.IsNested(flags);

        public int GenericParameterCount(TypeDefinitionId typeId) =>
            GetDefinition(typeId.Value, out _).GetGenericParameters().Count;

        /// <summary>
        /// The interfaces the type definition implements itself, in the
        /// context of the type.
        /// </summary>
        public IEnumerable<TypeReferenceId> GetInterfaceReferences(TypeDefinitionId typeId)
        {
            var definition = GetDefinition(typeId.Value, out var module);
            var context = new GenericContext(typeId.Value, -1);
            foreach (var handle in definition.GetInterfaceImplementations())
            {
                yield return new TypeReferenceId(
                    _typeResolver.ResolveType(
                        module,
                        module.Reader.GetInterfaceImplementation(handle).Interface,
                        context
                    )
                );
            }
        }

        /// <summary>
        /// Variance and special constraints of a generic parameter of a type or method
        /// definition (kind <see cref="TypeReferenceKind.TypeParameter"/> or
        /// <see cref="TypeReferenceKind.MethodParameter"/>).
        /// </summary>
        public GenericParameterAttributes GenericParameterFlags(TypeReferenceId typeReference) =>
            GetGenericParameter(typeReference.Value, out _, out _).Attributes;

        /// <summary>
        /// The type constraints of a generic parameter of a type or method
        /// definition, in the context of their owner.
        /// </summary>
        public List<TypeReferenceId> GetConstraintReferences(TypeReferenceId typeReference)
        {
            var definition = GetGenericParameter(
                typeReference.Value,
                out var module,
                out var context
            );
            var constraints = definition.GetConstraints();
            var result = new List<TypeReferenceId>(constraints.Count);
            foreach (var handle in constraints)
            {
                result.Add(
                    new TypeReferenceId(
                        _typeResolver.ResolveType(
                            module,
                            module.Reader.GetGenericParameterConstraint(handle).Type,
                            context
                        )
                    )
                );
            }

            return result;
        }

        private GenericParameter GetGenericParameter(
            int typeReference,
            out ModuleData module,
            out GenericContext context
        )
        {
            var ownerId = _typeReferences.GenericParameterOwner(typeReference);
            var index = _typeReferences.GenericParameterIndex(typeReference);
            GenericParameterHandle handle;
            if (_typeReferences.Kind(typeReference) == TypeReferenceKind.MethodParameter)
            {
                var method = _modules.GetMethodDefinition(ownerId, out module);
                handle = method.GetGenericParameters()[index];
                context = new GenericContext(module.TypeId(method.GetDeclaringType()), ownerId);
            }
            else
            {
                handle = GetDefinition(ownerId, out module).GetGenericParameters()[index];
                context = new GenericContext(ownerId, -1);
            }

            return module.Reader.GetGenericParameter(handle);
        }

        /// <summary>The field definitions of the type, in metadata order.</summary>
        public IEnumerable<FieldDefinitionId> GetFieldIds(TypeDefinitionId typeId)
        {
            var definition = GetDefinition(typeId.Value, out var module);
            foreach (var handle in definition.GetFields())
            {
                yield return new FieldDefinitionId(module.FieldId(handle));
            }
        }

        /// <summary>The property definitions of the type, in metadata order.</summary>
        public IEnumerable<PropertyDefinitionId> GetPropertyIds(TypeDefinitionId typeId)
        {
            var definition = GetDefinition(typeId.Value, out var module);
            foreach (var handle in definition.GetProperties())
            {
                yield return new PropertyDefinitionId(module.PropertyId(handle));
            }
        }

        /// <summary>The method definitions of the type, in metadata order.</summary>
        public IEnumerable<MethodDefinitionId> GetMethodIds(TypeDefinitionId typeId)
        {
            var definition = GetDefinition(typeId.Value, out var module);
            foreach (var handle in definition.GetMethods())
            {
                yield return new MethodDefinitionId(module.MethodId(handle));
            }
        }

        /// <summary>The type reference that denotes the type definition itself.</summary>
        public TypeReferenceId DefinitionReference(TypeDefinitionId typeId) =>
            new TypeReferenceId(_typeResolver.DefinitionReference(typeId.Value));

        /// <summary>The base type of a type definition, or none.</summary>
        public TypeReferenceId BaseTypeReference(TypeDefinitionId typeId) =>
            new TypeReferenceId(_typeResolver.BaseTypeReference(typeId.Value));

        /// <summary>
        /// The type definition a type reference ultimately refers to (its innermost element type),
        /// or none if that is not a definition of a loaded module.
        /// </summary>
        public TypeDefinitionId ResolveToDefinition(TypeReferenceId typeReference) =>
            new TypeDefinitionId(_typeResolver.ResolveToDefinition(typeReference.Value));

        /// <summary>The generic parameter of a type definition at the index.</summary>
        public TypeReferenceId TypeParameterReference(TypeDefinitionId ownerTypeId, int index) =>
            new TypeReferenceId(
                _genericParameters.TypeParameterReference(ownerTypeId.Value, index)
            );

        /// <summary>A type that is referenced but not available (see <see cref="TypeReferenceKind.Unresolved"/>).</summary>
        public UnresolvedType GetUnresolved(int unresolvedTypeId) =>
            _unresolvedTypes[unresolvedTypeId];

        /// <summary>
        /// A type is considered compiler generated if its name or the name of its declaring
        /// type starts with '&lt;' or '!'.
        /// </summary>
        public bool IsCompilerGenerated(TypeReferenceId typeReferenceId)
        {
            var typeReference = _typeReferences.InnermostElement(typeReferenceId.Value);
            switch (_typeReferences.Kind(typeReference))
            {
                case TypeReferenceKind.Definition:
                    return IsCompilerGeneratedDefinition(
                        new TypeDefinitionId(_typeReferences.DefinitionId(typeReference))
                    );
                case TypeReferenceKind.Unresolved:
                {
                    var type = _unresolvedTypes[_typeReferences.UnresolvedTypeId(typeReference)];
                    return CompilerGeneratedNames.IsCompilerGeneratedName(type.Name)
                        || (
                            type.DeclaringTypeName != null
                            && CompilerGeneratedNames.IsCompilerGeneratedName(
                                type.DeclaringTypeName
                            )
                        );
                }
                case TypeReferenceKind.TypeParameter:
                    return CompilerGeneratedNames.IsCompilerGeneratedName(
                            _typeReferences.LeafName(typeReference)
                        )
                        || CompilerGeneratedNames.IsCompilerGeneratedName(
                            _modules.TypeName(_typeReferences.GenericParameterOwner(typeReference))
                        );
                case TypeReferenceKind.MethodParameter:
                {
                    // A generic local function becomes a generated method. Its copies of the
                    // enclosing method's parameters are mapped back to those before this is
                    // asked, but its own parameters have no user-written declarer.
                    var ownerMethodId = _typeReferences.GenericParameterOwner(typeReference);
                    var module = _modules.ModuleOfMethod(ownerMethodId);
                    return CompilerGeneratedNames.IsCompilerGeneratedName(
                            _typeReferences.LeafName(typeReference)
                        )
                        || CompilerGeneratedNames.IsCompilerGeneratedMethod(
                            module,
                            module.MethodHandle(ownerMethodId)
                        );
                }
                case TypeReferenceKind.FunctionPointer:
                    return false;
                default:
                    return CompilerGeneratedNames.IsCompilerGeneratedName(
                        _typeReferences.LeafName(typeReference)
                    );
            }
        }

        /// <summary>Like <see cref="IsCompilerGenerated"/>, for a type definition.</summary>
        public bool IsCompilerGeneratedDefinition(TypeDefinitionId typeId)
        {
            var module = _modules.ModuleOfType(typeId.Value);
            return CompilerGeneratedNames.IsCompilerGeneratedType(
                module,
                module.TypeHandle(typeId.Value)
            );
        }

        public TypeDefinitionKind GetKind(TypeDefinitionId typeId)
        {
            var module = _modules.ModuleOfType(typeId.Value);
            var row = module.TypeRow(typeId.Value);
            var kind = (TypeDefinitionKind)module.TypeKinds[row];
            if (kind != TypeDefinitionKind.Unknown)
            {
                return kind;
            }

            kind = ComputeTypeKind(typeId.Value);
            module.TypeKinds[row] = (byte)kind;
            return kind;
        }

        private TypeDefinitionKind ComputeTypeKind(int typeId)
        {
            var definition = GetDefinition(typeId, out _);
            if ((definition.Attributes & TypeAttributes.Interface) != 0)
            {
                return TypeDefinitionKind.Interface;
            }

            if (IsAttribute(typeId, 0))
            {
                return TypeDefinitionKind.Attribute;
            }

            var baseTypeReference = _typeResolver.BaseTypeReference(typeId);
            if (baseTypeReference >= 0)
            {
                if (IsNamed(baseTypeReference, "System.Enum"))
                {
                    return TypeDefinitionKind.Enum;
                }

                if (
                    IsNamed(baseTypeReference, "System.ValueType")
                    && _typeReferences.LeafName(_typeResolver.DefinitionReference(typeId))
                        != "System.Enum"
                )
                {
                    return TypeDefinitionKind.Struct;
                }
            }

            return TypeDefinitionKind.Class;
        }

        /// <summary>
        /// True if System.Attribute is among the base types of the type. The chain ends at
        /// the first base type that cannot be resolved.
        /// </summary>
        private bool IsAttribute(int typeId, int depth)
        {
            var baseTypeReference = _typeResolver.BaseTypeReference(typeId);
            if (baseTypeReference < 0 || depth > 256)
            {
                return false;
            }

            if (IsNamed(baseTypeReference, "System.Attribute"))
            {
                return true;
            }

            var baseTypeId = _typeResolver.ResolveToDefinition(baseTypeReference);
            return baseTypeId >= 0 && IsAttribute(baseTypeId, depth + 1);
        }

        private bool IsNamed(int typeReference, string fullName)
        {
            var kind = _typeReferences.Kind(typeReference);
            return (kind == TypeReferenceKind.Definition || kind == TypeReferenceKind.Unresolved)
                && _typeReferences.LeafName(typeReference) == fullName;
        }

        /// <summary>A class is a record if it has a method named &lt;Clone&gt;$.</summary>
        public bool IsRecord(TypeDefinitionId typeId)
        {
            var definition = GetDefinition(typeId.Value, out var module);
            var comparer = module.Reader.StringComparer;
            foreach (var handle in definition.GetMethods())
            {
                if (comparer.Equals(module.Reader.GetMethodDefinition(handle).Name, "<Clone>$"))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Fixed-size buffers (<c>fixed int Values[4]</c>) are compiled to a struct marked
        /// with UnsafeValueTypeAttribute that has a single field named FixedElementField.
        /// Returns that field's type, or none if the type is no such buffer.
        /// </summary>
        public TypeReferenceId GetFixedBufferElementReference(TypeDefinitionId typeId)
        {
            var definition = GetDefinition(typeId.Value, out var module);
            if ((definition.Attributes & TypeAttributes.Interface) != 0)
            {
                return TypeReferenceId.None;
            }

            var attributes = definition.GetCustomAttributes();
            if (
                attributes.Count == 0
                || !AttributeMatcher.HasAttribute(
                    module,
                    attributes,
                    AttributeMatcher.CompilerServices,
                    "UnsafeValueTypeAttribute"
                )
            )
            {
                return TypeReferenceId.None;
            }

            var comparer = module.Reader.StringComparer;
            foreach (var handle in definition.GetFields())
            {
                var field = module.Reader.GetFieldDefinition(handle);
                if (comparer.Equals(field.Name, "FixedElementField"))
                {
                    return new TypeReferenceId(
                        field.DecodeSignature(
                            module.SignatureProvider,
                            new GenericContext(typeId.Value, -1)
                        )
                    );
                }
            }

            return TypeReferenceId.None;
        }

        private TypeDefinition GetDefinition(int typeId, out ModuleData module) =>
            _modules.GetTypeDefinition(typeId, out module);
    }
}
