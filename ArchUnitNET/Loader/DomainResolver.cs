using System;
using System.Collections.Generic;
using System.Reflection;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Types;
using JetBrains.Annotations;
using static ArchUnitNET.Domain.Visibility;
using Assembly = ArchUnitNET.Domain.Assembly;
using Attribute = ArchUnitNET.Domain.Attribute;
using Enum = ArchUnitNET.Domain.Enum;
using GenericParameter = ArchUnitNET.Domain.GenericParameter;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// Creates and caches the domain objects (<see cref="IType"/>, <see cref="MethodMember"/>,
    /// <see cref="FieldMember"/>, <see cref="Assembly"/>, <see cref="Namespace"/>) for the
    /// ids of the <see cref="MetadataStore"/>. Every id maps to exactly one domain object,
    /// which is looked up by array index.
    /// </summary>
    internal sealed class DomainResolver
    {
        private static readonly List<int> NoArrayDimensions = new List<int>();
        private static readonly List<GenericArgument> NoGenericArguments =
            new List<GenericArgument>();

        private readonly MetadataStore _metadata;
        private readonly TypeReferenceReader _typeReferences;

        private readonly Dictionary<string, Assembly> _assemblies =
            new Dictionary<string, Assembly>();

        private readonly Dictionary<string, Namespace> _namespaces =
            new Dictionary<string, Namespace>();

        private readonly List<IType> _types = new List<IType>();

        // Indexed by type reference.
        private ITypeInstance<IType>[] _typeInstances = new ITypeInstance<IType>[1 << 12];
        private GenericArgument[] _genericArguments = new GenericArgument[1 << 10];

        // Indexed by method reference id / call target id / field reference id.
        private MethodMemberInstance[] _methods = new MethodMemberInstance[1 << 12];
        private MethodMemberInstance[] _methodInstances = new MethodMemberInstance[1 << 10];
        private FieldMember[] _fields = new FieldMember[1 << 12];

        // Indexed by property definition id.
        private PropertyMember[] _properties = new PropertyMember[1 << 10];

        // Indexed by type definition id: true for the types that are loaded (as opposed to
        // only being referenced).
        private bool[] _loadedTypes = new bool[1 << 12];

        public DomainResolver(MetadataStore metadata)
        {
            _metadata = metadata;
            _typeReferences = metadata.TypeReferences;
        }

        /// <summary>
        /// All assemblies that have been created or cached.
        /// </summary>
        public IEnumerable<Assembly> Assemblies => _assemblies.Values;

        /// <summary>
        /// All namespaces that have been created or cached.
        /// </summary>
        public IEnumerable<Namespace> Namespaces => _namespaces.Values;

        /// <summary>
        /// All types that have been created, in creation order.
        /// </summary>
        public IEnumerable<IType> Types => _types;

        /// <summary>
        /// Marks a type definition as loaded, so that its domain type is not created as a stub.
        /// Must be called before the type is first resolved.
        /// </summary>
        internal void MarkAsLoaded(TypeDefinitionId typeId)
        {
            var index = typeId.Value;
            if (index >= _loadedTypes.Length)
            {
                Array.Resize(ref _loadedTypes, Math.Max(_loadedTypes.Length * 2, index + 1));
            }

            _loadedTypes[index] = true;
        }

        private bool IsLoaded(TypeDefinitionId typeId)
        {
            var index = typeId.Value;
            return index < _loadedTypes.Length && _loadedTypes[index];
        }

        /// <summary>
        /// Returns the existing <see cref="Assembly"/> for the given full name, or creates
        /// and caches a new one.
        /// </summary>
        internal Assembly GetOrCreateAssembly(
            string assemblyName,
            string assemblyFullName,
            bool isOnlyReferenced,
            List<string> assemblyReferences
        )
        {
            if (_assemblies.TryGetValue(assemblyFullName, out var existing))
            {
                return existing;
            }

            var assembly = new Assembly(
                assemblyName,
                assemblyFullName,
                isOnlyReferenced,
                assemblyReferences
            );
            _assemblies.Add(assemblyFullName, assembly);
            return assembly;
        }

        /// <summary>
        /// Returns the existing <see cref="Namespace"/> for the given name, or creates
        /// and caches a new one.
        /// </summary>
        internal Namespace GetOrCreateNamespace(string namespaceName)
        {
            if (_namespaces.TryGetValue(namespaceName, out var existing))
            {
                return existing;
            }

            var ns = new Namespace(namespaceName, new List<IType>());
            _namespaces.Add(namespaceName, ns);
            return ns;
        }

        // ── Types ───────────────────────────────────────────────────────────

        /// <summary>
        /// Returns (or creates and caches) the type instance for a type reference.
        /// </summary>
        [NotNull]
        internal ITypeInstance<IType> GetTypeInstance(TypeReferenceId typeReference)
        {
            if (typeReference.Value < _typeInstances.Length)
            {
                var existing = _typeInstances[typeReference.Value];
                if (existing != null)
                {
                    return existing;
                }
            }

            switch (_typeReferences.Kind(typeReference))
            {
                case TypeReferenceKind.Definition:
                    return CreateTypeFromDefinition(typeReference);
                case TypeReferenceKind.Unresolved:
                    return Register(typeReference, CreateUnavailableType(typeReference));
                case TypeReferenceKind.TypeParameter:
                case TypeReferenceKind.MethodParameter:
                    return CreateGenericParameter(typeReference);
                case TypeReferenceKind.UnboundTypeParameter:
                case TypeReferenceKind.UnboundMethodParameter:
                    return Register(typeReference, CreateUnboundGenericParameter(typeReference));
                case TypeReferenceKind.SzArray:
                case TypeReferenceKind.Array:
                    return Register(typeReference, CreateArrayInstance(typeReference));
                case TypeReferenceKind.GenericInstance:
                    return Register(typeReference, CreateGenericInstance(typeReference));
                case TypeReferenceKind.FunctionPointer:
                    return Register(typeReference, CreateFunctionPointer(typeReference));
                default:
                    // By-reference, pointer, pinned and modified types are represented by
                    // their innermost element type.
                    return Register(
                        typeReference,
                        GetTypeInstance(_typeReferences.InnermostElement(typeReference))
                    );
            }
        }

        /// <summary>
        /// The type reference whose type instance <see cref="GetTypeInstance"/> returns for
        /// <paramref name="typeReference"/>. Two type references share a type instance exactly if they
        /// have the same canonical type reference.
        /// </summary>
        internal TypeReferenceId CanonicalTypeReference(TypeReferenceId typeReference)
        {
            switch (_typeReferences.Kind(typeReference))
            {
                case TypeReferenceKind.ByReference:
                case TypeReferenceKind.Pointer:
                case TypeReferenceKind.Pinned:
                case TypeReferenceKind.RequiredModifier:
                case TypeReferenceKind.OptionalModifier:
                    return _typeReferences.InnermostElement(typeReference);
                default:
                    return typeReference;
            }
        }

        private ITypeInstance<IType> CreateTypeFromDefinition(TypeReferenceId typeReference)
        {
            var typeId = _typeReferences.DefinitionId(typeReference);
            var fixedBufferElementReference = _metadata.Types.GetFixedBufferElementReference(
                typeId
            );
            if (!fixedBufferElementReference.IsNone)
            {
                var elementInstance = GetTypeInstance(fixedBufferElementReference);
                return Register(
                    typeReference,
                    CreateTypeInstance(
                        elementInstance.Type,
                        elementInstance.GenericArguments,
                        new List<int> { 1 }
                    )
                );
            }

            var attributes = _metadata.Types.Flags(typeId);
            var currentNamespace = GetOrCreateNamespace(_metadata.Types.OutermostNamespace(typeId));
            var assemblyFullName = _metadata.Modules.AssemblyFullName(
                _metadata.Types.ModuleId(typeId)
            );
            var currentAssembly = GetOrCreateAssembly(
                assemblyFullName,
                assemblyFullName,
                true,
                null
            );
            var genericParameterCount = _metadata.Types.GenericParameterCount(typeId);
            var type = new Type(
                _typeReferences.LeafName(typeReference).Replace('/', '+'),
                _metadata.Types.Name(typeId),
                currentAssembly,
                currentNamespace,
                GetVisibility(attributes),
                TypeCatalog.IsNested(attributes),
                genericParameterCount > 0,
                !IsLoaded(typeId),
                _metadata.Types.IsCompilerGeneratedDefinition(typeId)
            );

            var isAbstract = (attributes & TypeAttributes.Abstract) != 0;
            var isSealed = (attributes & TypeAttributes.Sealed) != 0;
            ITypeInstance<IType> createdTypeInstance;
            switch (_metadata.Types.GetKind(typeId))
            {
                case TypeDefinitionKind.Interface:
                    createdTypeInstance = new TypeInstance<Interface>(new Interface(type));
                    break;
                case TypeDefinitionKind.Attribute:
                    createdTypeInstance = new TypeInstance<Attribute>(
                        new Attribute(type, isAbstract, isSealed)
                    );
                    break;
                case TypeDefinitionKind.Enum:
                    createdTypeInstance = new TypeInstance<Enum>(new Enum(type));
                    break;
                case TypeDefinitionKind.Struct:
                    createdTypeInstance = new TypeInstance<Struct>(new Struct(type));
                    break;
                default:
                    createdTypeInstance = new TypeInstance<Class>(
                        new Class(type, isAbstract, isSealed, _metadata.Types.IsRecord(typeId))
                    );
                    break;
            }

            // Register before resolving the generic parameters: their constraints may refer
            // back to this type.
            Register(typeReference, createdTypeInstance);
            _types.Add(createdTypeInstance.Type);

            // The declarer of a generic parameter is assigned by its declarer, not when the
            // parameter is created: creating the declarer from the parameter would resolve
            // the declarer's signature while the type that led to the parameter is still
            // being created (e.g. List<T> for the T of a method returning List<T>).
            for (var i = 0; i < genericParameterCount; i++)
            {
                var genericParameter = (GenericParameter)
                    GetTypeInstance(_metadata.Types.TypeParameterReference(typeId, i)).Type;
                genericParameter.AssignDeclarer(createdTypeInstance.Type);
                type.GenericParameters.Add(genericParameter);
            }

            return createdTypeInstance;
        }

        private ITypeInstance<IType> CreateUnavailableType(TypeReferenceId typeReference)
        {
            // When assemblies are loaded by path, there are cases where a dependent type cannot be resolved because
            // the assembly dependency is not available. In this case, we create a stub type.
            var unresolvedType = _metadata.Types.GetUnresolved(
                _typeReferences.UnresolvedTypeId(typeReference)
            );
            var type = new UnavailableType(
                new Type(
                    unresolvedType.FullName.Replace('/', '+'),
                    unresolvedType.Name,
                    GetOrCreateAssembly(
                        unresolvedType.ScopeName,
                        unresolvedType.ScopeFullName,
                        true,
                        null
                    ),
                    GetOrCreateNamespace(unresolvedType.Namespace),
                    NotAccessible,
                    unresolvedType.IsNested,
                    unresolvedType.Name.IndexOf('`') >= 0,
                    true,
                    _metadata.Types.IsCompilerGenerated(typeReference)
                )
            );
            _types.Add(type);
            return new TypeInstance<UnavailableType>(type);
        }

        private ITypeInstance<IType> CreateGenericParameter(TypeReferenceId typeReference)
        {
            var declarerIsMethod =
                _typeReferences.Kind(typeReference) == TypeReferenceKind.MethodParameter;
            var attributes = _metadata.Types.GenericParameterFlags(typeReference);
            GenericParameterVariance variance;
            switch (attributes & GenericParameterAttributes.VarianceMask)
            {
                case GenericParameterAttributes.Covariant:
                    variance = GenericParameterVariance.Covariant;
                    break;
                case GenericParameterAttributes.Contravariant:
                    variance = GenericParameterVariance.Contravariant;
                    break;
                default:
                    variance = GenericParameterVariance.NonVariant;
                    break;
            }

            var name = _typeReferences.LeafName(typeReference);
            var typeConstraints = new List<ITypeInstance<IType>>();
            var hasReferenceTypeConstraint =
                (attributes & GenericParameterAttributes.ReferenceTypeConstraint) != 0;
            var hasNotNullableValueTypeConstraint =
                (attributes & GenericParameterAttributes.NotNullableValueTypeConstraint) != 0;
            var hasDefaultConstructorConstraint =
                (attributes & GenericParameterAttributes.DefaultConstructorConstraint) != 0;
            var isCompilerGenerated = _metadata.Types.IsCompilerGenerated(typeReference);
            var genericParameter = declarerIsMethod
                ? new GenericParameter(
                    _metadata.Methods.GetFullName(
                        _metadata.Methods.DefinitionReference(
                            _typeReferences.GenericParameterOwnerMethod(typeReference)
                        )
                    ),
                    name,
                    variance,
                    typeConstraints,
                    hasReferenceTypeConstraint,
                    hasNotNullableValueTypeConstraint,
                    hasDefaultConstructorConstraint,
                    isCompilerGenerated,
                    true
                )
                : new GenericParameter(
                    _typeReferences
                        .LeafName(
                            _metadata.Types.DefinitionReference(
                                _typeReferences.GenericParameterOwnerType(typeReference)
                            )
                        )
                        .Replace('/', '+'),
                    name,
                    variance,
                    typeConstraints,
                    hasReferenceTypeConstraint,
                    hasNotNullableValueTypeConstraint,
                    hasDefaultConstructorConstraint,
                    isCompilerGenerated,
                    false
                );

            // Register before resolving the constraints: they may refer back to the
            // parameter (where T : IComparable<T>).
            var result = Register(
                typeReference,
                new TypeInstance<GenericParameter>(genericParameter)
            );
            _types.Add(genericParameter);
            foreach (
                var constraintReference in _metadata.Types.GetConstraintReferences(typeReference)
            )
            {
                typeConstraints.Add(GetTypeInstance(constraintReference));
            }

            return result;
        }

        private ITypeInstance<IType> Register(
            TypeReferenceId typeReference,
            ITypeInstance<IType> instance
        )
        {
            var index = typeReference.Value;
            if (index >= _typeInstances.Length)
            {
                Array.Resize(ref _typeInstances, Math.Max(_typeInstances.Length * 2, index + 1));
            }

            _typeInstances[index] = instance;
            return instance;
        }

        private ITypeInstance<IType> CreateUnboundGenericParameter(TypeReferenceId typeReference)
        {
            // Positional generic parameter of a member whose definition is not available.
            var genericParameter = new GenericParameter(
                string.Empty,
                _typeReferences.LeafName(typeReference),
                GenericParameterVariance.NonVariant,
                new List<ITypeInstance<IType>>(),
                false,
                false,
                false,
                true,
                _typeReferences.Kind(typeReference) == TypeReferenceKind.UnboundMethodParameter
            );
            _types.Add(genericParameter);
            return new TypeInstance<GenericParameter>(genericParameter);
        }

        private ITypeInstance<IType> CreateGenericInstance(TypeReferenceId typeReference)
        {
            var elementType = GetTypeInstance(_typeReferences.ElementType(typeReference)).Type;
            var count = _typeReferences.GenericArgumentCount(typeReference);
            var genericArguments = new List<GenericArgument>(count);
            for (var i = 0; i < count; i++)
            {
                var argument = GetGenericArgument(
                    _typeReferences.GenericArgument(typeReference, i)
                );
                if (!argument.Type.IsCompilerGenerated)
                {
                    genericArguments.Add(argument);
                }
            }

            return CreateTypeInstance(elementType, genericArguments, NoArrayDimensions);
        }

        private ITypeInstance<IType> CreateArrayInstance(TypeReferenceId typeReference)
        {
            var dimensions = new List<int>();
            var elementReference = typeReference;
            do
            {
                dimensions.Add(_typeReferences.ArrayRank(elementReference));
                elementReference = _typeReferences.ElementType(elementReference);
            } while (_typeReferences.IsArray(elementReference));
            var elementTypeInstance = GetTypeInstance(elementReference);
            return CreateTypeInstance(
                elementTypeInstance.Type,
                elementTypeInstance.GenericArguments,
                dimensions
            );
        }

        [NotNull]
        private static ITypeInstance<IType> CreateTypeInstance(
            IType type,
            IEnumerable<GenericArgument> genericArguments,
            IEnumerable<int> arrayDimensions
        )
        {
            switch (type)
            {
                case Interface intf:
                    return new TypeInstance<Interface>(intf, genericArguments, arrayDimensions);
                case Attribute att:
                    return new TypeInstance<Attribute>(att, genericArguments, arrayDimensions);
                case Class cls:
                    return new TypeInstance<Class>(cls, genericArguments, arrayDimensions);
                case Struct str:
                    return new TypeInstance<Struct>(str, genericArguments, arrayDimensions);
                case Enum en:
                    return new TypeInstance<Enum>(en, genericArguments, arrayDimensions);
                case GenericParameter gen:
                    return new TypeInstance<GenericParameter>(
                        gen,
                        genericArguments,
                        arrayDimensions
                    );
                case UnavailableType unavailableType:
                    return new TypeInstance<UnavailableType>(
                        unavailableType,
                        genericArguments,
                        arrayDimensions
                    );
                case FunctionPointer functionPointer:
                    return new TypeInstance<FunctionPointer>(
                        functionPointer,
                        genericArguments,
                        arrayDimensions
                    );
                default:
                    throw new ArgumentException("Subtype of IType not recognized");
            }
        }

        private ITypeInstance<IType> CreateFunctionPointer(TypeReferenceId typeReference)
        {
            var type = new Type(
                _typeReferences.FullName(typeReference),
                "method",
                null,
                null,
                Public,
                false,
                false,
                true,
                false
            );
            var returnTypeInstance = GetTypeInstance(
                _typeReferences.FunctionPointerReturnType(typeReference)
            );
            var count = _typeReferences.FunctionPointerParameterCount(typeReference);
            var parameterTypeInstances = new List<ITypeInstance<IType>>(count);
            for (var i = 0; i < count; i++)
            {
                parameterTypeInstances.Add(
                    GetTypeInstance(_typeReferences.FunctionPointerParameter(typeReference, i))
                );
            }

            var functionPointer = new FunctionPointer(
                type,
                returnTypeInstance,
                parameterTypeInstances
            );
            _types.Add(functionPointer);
            return new TypeInstance<FunctionPointer>(functionPointer);
        }

        /// <summary>
        /// Returns (or creates and caches) the generic argument for a type reference.
        /// </summary>
        internal GenericArgument GetGenericArgument(TypeReferenceId typeReference)
        {
            var index = typeReference.Value;
            if (index >= _genericArguments.Length)
            {
                Array.Resize(
                    ref _genericArguments,
                    Math.Max(_genericArguments.Length * 2, index + 1)
                );
            }

            return _genericArguments[index]
                ?? (_genericArguments[index] = new GenericArgument(GetTypeInstance(typeReference)));
        }

        // ── Methods ─────────────────────────────────────────────────────────

        /// <summary>
        /// Returns (or creates and caches) the method instance for a call target (see
        /// <see cref="Metadata.HandleResolver.CallTarget"/>): the method member together with the
        /// generic arguments of its declaring type and of the method itself.
        /// </summary>
        [NotNull]
        internal MethodMemberInstance GetCallTarget(CallTargetId callTarget)
        {
            var index = callTarget.Value;
            if (index < _methodInstances.Length)
            {
                var existing = _methodInstances[index];
                if (existing != null)
                {
                    return existing;
                }
            }

            var member = GetMethodMember(_metadata.Methods.CallTargetMethod(callTarget));
            var declaringTypeArguments = GetTypeInstance(
                _metadata.Methods.CallTargetDeclaringTypeReference(callTarget)
            ).GenericArguments;
            var count = _metadata.Methods.CallTargetArgumentCount(callTarget);
            MethodMemberInstance result;
            if (count == 0 && ReferenceEquals(declaringTypeArguments, member.GenericArguments))
            {
                result = member;
            }
            else
            {
                var genericArguments =
                    count == 0 ? NoGenericArguments : new List<GenericArgument>(count);
                for (var i = 0; i < count; i++)
                {
                    var argument = GetGenericArgument(
                        _metadata.Methods.CallTargetArgument(callTarget, i)
                    );
                    if (!argument.Type.IsCompilerGenerated)
                    {
                        genericArguments.Add(argument);
                    }
                }

                result = new MethodMemberInstance(
                    member.Member,
                    declaringTypeArguments,
                    genericArguments
                );
            }

            if (index >= _methodInstances.Length)
            {
                Array.Resize(
                    ref _methodInstances,
                    Math.Max(_methodInstances.Length * 2, index + 1)
                );
            }

            _methodInstances[index] = result;
            return result;
        }

        /// <summary>
        /// Returns (or creates and caches) a <see cref="MethodMemberInstance"/> for the
        /// given method reference.
        /// </summary>
        [NotNull]
        internal MethodMemberInstance GetMethodMember(MethodReferenceId methodReference)
        {
            var index = methodReference.Value;
            if (index < _methods.Length)
            {
                var existing = _methods[index];
                if (existing != null)
                {
                    return existing;
                }
            }
            else
            {
                Array.Resize(ref _methods, Math.Max(_methods.Length * 2, index + 1));
            }

            var typeInstance = GetTypeInstance(
                _metadata.Methods.DeclaringTypeReference(methodReference)
            );
            var arity = _metadata.Methods.GenericArity(methodReference);
            var isCompilerGenerated = _metadata.Methods.IsCompilerGenerated(methodReference);
            MethodForm methodForm;
            Visibility visibility;
            bool isVirtual;
            bool isStub;
            bool? isIterator;
            bool? isStatic;

            var methodId = _metadata.Methods.Definition(methodReference);
            if (methodId.IsNone)
            {
                var name = _metadata.Methods.Name(methodReference);
                visibility = Public;
                methodForm =
                    name == ".ctor" || name == ".cctor"
                        ? MethodForm.Constructor
                        : MethodForm.Normal;
                isVirtual = false;
                isIterator = null;
                isStatic = null;
                isStub = true;
            }
            else
            {
                var attributes = _metadata.Methods.Flags(methodId);
                visibility = GetVisibility(attributes);
                methodForm = GetMethodForm(methodId);
                isVirtual = (attributes & MethodAttributes.Virtual) != 0;
                isIterator = _metadata.Methods.IsIterator(methodId);
                isStatic = (attributes & MethodAttributes.Static) != 0;
                isStub = false;
            }

            var fullName = _metadata.Methods.GetFullName(methodReference, out var memberName);
            var methodMember = new MethodMember(
                memberName,
                fullName,
                typeInstance.Type,
                visibility,
                isVirtual,
                methodForm,
                arity > 0,
                isStub,
                isCompilerGenerated,
                isIterator,
                isStatic
            );

            var result = new MethodMemberInstance(
                methodMember,
                typeInstance.GenericArguments,
                NoGenericArguments
            );

            if (index >= _methods.Length)
            {
                Array.Resize(ref _methods, Math.Max(_methods.Length * 2, index + 1));
            }

            _methods[index] = result;

            // The generic parameters belong to the method definition. A reference to the
            // definition through a derived type is a member of its own with the same
            // parameters, so they are assigned to the member of the definition (see
            // CreateTypeFromDefinition for why they are assigned here).
            var isDefinition =
                !methodId.IsNone
                && methodReference == _metadata.Methods.DefinitionReference(methodId);
            for (var i = 0; i < arity; i++)
            {
                var genericParameter = (GenericParameter)
                    GetTypeInstance(
                        _metadata.Methods.GenericParameterReference(methodReference, i)
                    ).Type;
                if (isDefinition)
                {
                    genericParameter.AssignDeclarer(methodMember);
                }

                methodMember.GenericParameters.Add(genericParameter);
            }

            if (!methodId.IsNone && !isDefinition && arity > 0)
            {
                GetMethodMember(_metadata.Methods.DefinitionReference(methodId));
            }

            methodMember.ReturnTypeInstance = GetTypeInstance(
                _metadata.Methods.ReturnTypeReference(methodReference)
            );

            var parameterCount = _metadata.Methods.ParameterCount(methodReference);
            for (var i = 0; i < parameterCount; i++)
            {
                methodMember.ParameterInstances.Add(
                    GetTypeInstance(_metadata.Methods.ParameterTypeReference(methodReference, i))
                );
            }

            return result;
        }

        internal MethodForm GetMethodForm(MethodDefinitionId methodId)
        {
            switch (_metadata.Methods.GetForm(methodId))
            {
                case MethodDefinitionForm.Constructor:
                    return MethodForm.Constructor;
                case MethodDefinitionForm.Getter:
                    return MethodForm.Getter;
                case MethodDefinitionForm.Setter:
                    return MethodForm.Setter;
                default:
                    return MethodForm.Normal;
            }
        }

        // ── Fields ──────────────────────────────────────────────────────────

        /// <summary>
        /// Returns (or creates and caches) a <see cref="FieldMember"/> for the given field
        /// reference. If the reference resolves to a field definition, the field is created
        /// with full fidelity (visibility, writability). Otherwise a stub with default
        /// visibility (<see cref="Public"/>) is created.
        /// </summary>
        [NotNull]
        internal FieldMember GetFieldMember(FieldReferenceId fieldReference)
        {
            var index = fieldReference.Value;
            if (index < _fields.Length)
            {
                var existing = _fields[index];
                if (existing != null)
                {
                    return existing;
                }
            }

            var declaringType = GetTypeInstance(
                _metadata.Fields.DeclaringTypeReference(fieldReference)
            ).Type;
            var fieldType = GetTypeInstance(_metadata.Fields.TypeReference(fieldReference));
            var isCompilerGenerated = _metadata.Fields.IsCompilerGenerated(fieldReference);
            Visibility visibility;
            bool? isStatic;
            Writability writeAccessor;

            var fieldId = _metadata.Fields.Definition(fieldReference);
            if (!fieldId.IsNone)
            {
                var attributes = _metadata.Fields.Flags(fieldId);
                visibility = GetVisibility(attributes);
                isStatic = (attributes & FieldAttributes.Static) != 0;
                writeAccessor =
                    (attributes & FieldAttributes.InitOnly) != 0
                        ? Writability.ReadOnly
                        : Writability.Writable;
            }
            else
            {
                visibility = Public;
                isStatic = null;
                writeAccessor = Writability.Writable;
            }

            var fieldMember = new FieldMember(
                declaringType,
                _metadata.Fields.Name(fieldReference),
                _metadata.Fields.GetFullName(fieldReference),
                visibility,
                fieldType,
                isCompilerGenerated,
                isStatic,
                writeAccessor
            );

            if (index >= _fields.Length)
            {
                Array.Resize(ref _fields, Math.Max(_fields.Length * 2, index + 1));
            }

            _fields[index] = fieldMember;
            return fieldMember;
        }

        private static Visibility GetVisibility(TypeAttributes attributes)
        {
            switch (attributes & TypeAttributes.VisibilityMask)
            {
                case TypeAttributes.Public:
                case TypeAttributes.NestedPublic:
                    return Public;
                case TypeAttributes.NestedPrivate:
                    return Private;
                case TypeAttributes.NestedFamily:
                    return Protected;
                case TypeAttributes.NestedFamORAssem:
                    return ProtectedInternal;
                case TypeAttributes.NestedFamANDAssem:
                    return PrivateProtected;
                default:
                    return Internal;
            }
        }

        private static Visibility GetVisibility(MethodAttributes attributes)
        {
            switch (attributes & MethodAttributes.MemberAccessMask)
            {
                case MethodAttributes.Public:
                    return Public;
                case MethodAttributes.Private:
                    return Private;
                case MethodAttributes.Family:
                    return Protected;
                case MethodAttributes.Assembly:
                    return Internal;
                case MethodAttributes.FamORAssem:
                    return ProtectedInternal;
                case MethodAttributes.FamANDAssem:
                    return PrivateProtected;
                default:
                    throw new ArgumentException(
                        "The method definition seems to have no visibility."
                    );
            }
        }

        private static Visibility GetVisibility(FieldAttributes attributes)
        {
            switch (attributes & FieldAttributes.FieldAccessMask)
            {
                case FieldAttributes.Public:
                    return Public;
                case FieldAttributes.Private:
                    return Private;
                case FieldAttributes.Family:
                    return Protected;
                case FieldAttributes.Assembly:
                    return Internal;
                case FieldAttributes.FamORAssem:
                    return ProtectedInternal;
                case FieldAttributes.FamANDAssem:
                    return PrivateProtected;
                default:
                    throw new ArgumentException(
                        "The field definition seems to have no visibility."
                    );
            }
        }

        // ── Properties ──────────────────────────────────────────────────────

        /// <summary>
        /// Returns (or creates and caches) the <see cref="PropertyMember"/> for a property
        /// definition, linked to its getter and setter.
        /// </summary>
        [NotNull]
        internal PropertyMember GetPropertyMember(PropertyDefinitionId propertyId)
        {
            var index = propertyId.Value;
            if (index < _properties.Length)
            {
                var existing = _properties[index];
                if (existing != null)
                {
                    return existing;
                }
            }
            else
            {
                Array.Resize(ref _properties, Math.Max(_properties.Length * 2, index + 1));
            }

            var properties = _metadata.Properties;
            var declaringType = GetTypeInstance(
                _metadata.Types.DefinitionReference(properties.DeclaringType(propertyId))
            ).Type;
            var fullName = properties.GetFullName(propertyId, out var typeReference);
            var writability =
                properties.Setter(propertyId).IsNone ? Writability.ReadOnly
                : properties.HasInitSetter(propertyId) ? Writability.InitOnly
                : Writability.Writable;
            var propertyMember = new PropertyMember(
                declaringType,
                properties.Name(propertyId),
                fullName,
                GetTypeInstance(typeReference),
                properties.IsCompilerGenerated(propertyId),
                properties.IsStatic(propertyId),
                writability
            )
            {
                IsAutoProperty = properties.IsAutoProperty(propertyId),
            };
            _properties[index] = propertyMember;

            LinkAccessor(propertyMember, properties.Getter(propertyId));
            LinkAccessor(propertyMember, properties.Setter(propertyId));
            return propertyMember;
        }

        /// <summary>
        /// Makes the method the getter or setter of the property, as its form says. Accessors
        /// that are compiler generated or not used as accessors are not linked.
        /// </summary>
        private void LinkAccessor(PropertyMember propertyMember, MethodDefinitionId methodId)
        {
            if (methodId.IsNone)
            {
                return;
            }

            var methodMember = GetMethodMember(
                _metadata.Methods.DefinitionReference(methodId)
            ).Member;
            if (methodMember.IsCompilerGenerated)
            {
                return;
            }

            switch (methodMember.MethodForm)
            {
                case MethodForm.Getter:
                    propertyMember.Getter = methodMember;
                    break;
                case MethodForm.Setter:
                    propertyMember.Setter = methodMember;
                    break;
                default:
                    return;
            }

            propertyMember.IsVirtual |= methodMember.IsVirtual;
        }
    }
}
