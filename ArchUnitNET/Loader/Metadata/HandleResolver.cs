using System;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata
{
    /// <summary>
    /// Resolves the handles of a module, as they appear in signatures, custom attributes and
    /// IL code, to the ids of the metadata layer: type handles to type references, method handles
    /// to call targets, field handles to field accesses and MemberRef rows to call targets or
    /// field accesses. Handles whose
    /// meaning depends on generic parameters are resolved in the given generic context.
    /// </summary>
    internal sealed class HandleResolver
    {
        private readonly TypeReferenceTable _typeReferences;
        private readonly TupleTable _tuples;
        private readonly TypeResolver _types;
        private readonly UnresolvedTypeTable _unresolvedTypes;
        private readonly MethodReferenceTable _methods;
        private readonly CallTargetTable _callTargets;
        private readonly FieldReferenceTable _fields;
        private readonly FieldAccessTable _fieldAccesses;
        private readonly MethodResolver _methodResolver;
        private readonly FieldResolver _fieldResolver;
        private int[] _buffer = new int[16];

        public HandleResolver(
            TypeReferenceTable typeReferences,
            TupleTable tuples,
            TypeResolver types,
            UnresolvedTypeTable unresolvedTypes,
            MethodReferenceTable methods,
            CallTargetTable callTargets,
            FieldReferenceTable fields,
            FieldAccessTable fieldAccesses,
            MethodResolver methodResolver,
            FieldResolver fieldResolver
        )
        {
            _typeReferences = typeReferences;
            _tuples = tuples;
            _types = types;
            _unresolvedTypes = unresolvedTypes;
            _methods = methods;
            _callTargets = callTargets;
            _fields = fields;
            _fieldAccesses = fieldAccesses;
            _methodResolver = methodResolver;
            _fieldResolver = fieldResolver;
        }

        /// <summary>
        /// The type a TypeDef, TypeRef or TypeSpec handle refers to.
        /// </summary>
        public int ResolveType(ModuleData module, EntityHandle handle, GenericContext context) =>
            _types.ResolveType(module, handle, context);

        /// <summary>
        /// Resolves a method operand (MethodDef, MemberRef or MethodSpec token) to a call
        /// target: the method together with the instantiation it is used with.
        /// </summary>
        public int CallTarget(ModuleData module, EntityHandle handle, GenericContext context)
        {
            switch (handle.Kind)
            {
                case HandleKind.MethodDefinition:
                    return MethodDefinitionTarget(module.MethodId((MethodDefinitionHandle)handle));
                case HandleKind.MemberReference:
                    return ResolveMemberReference(
                        module,
                        MetadataTokens.GetRowNumber(handle),
                        context
                    );
                case HandleKind.MethodSpecification:
                    return ResolveMethodSpecification(
                        module,
                        MetadataTokens.GetRowNumber(handle),
                        context
                    );
                default:
                    throw new BadImageFormatException(
                        $"Unexpected method handle kind {handle.Kind} in {module.Path}."
                    );
            }
        }

        /// <summary>The call target for a direct use of a method definition.</summary>
        public int MethodDefinitionTarget(int methodId)
        {
            var methodReference = _methodResolver.DefinitionReference(methodId);
            return _callTargets.Intern(
                methodReference,
                _methods.DeclaringTypeReference(methodReference),
                -1
            );
        }

        /// <summary>The field access for a direct use of a field definition.</summary>
        public int FieldDefinitionAccess(int fieldId)
        {
            var fieldReference = _fieldResolver.DefinitionReference(fieldId);
            return _fieldAccesses.Intern(
                fieldReference,
                _fields.DeclaringTypeReference(fieldReference)
            );
        }

        /// <summary>
        /// Resolves a MemberRef row to a call target or a field access
        /// (see <see cref="ModuleData.IsFieldReference"/>).
        /// </summary>
        public int ResolveMemberReference(ModuleData module, int row, GenericContext context)
        {
            var lookup = new ContextualRowLookup(
                module,
                module.MemberReferenceCache,
                TableIndex.MemberRef,
                row,
                context
            );
            if (lookup.TryGetCached(out var result))
            {
                return result;
            }

            var reference = module.Reader.GetMemberReference(
                MetadataTokens.MemberReferenceHandle(row)
            );
            var parent = reference.Parent;
            if (parent.Kind == HandleKind.MethodDefinition)
            {
                // Call site of a vararg method defined in this module.
                return lookup.Store(
                    MethodDefinitionTarget(module.MethodId((MethodDefinitionHandle)parent))
                );
            }

            var declaringTypeReference = DeclaringTypeReference(module, parent, context);

            // Only the declaring type depends on the context: resolving the member decodes its
            // signature without a context or in the context of its declaring type.
            var memberScope = module.SignatureProvider.BeginDecode();
            var declaringTypeId = MemberDeclaringDefinition(declaringTypeReference);
            result = module.IsFieldReference(row)
                ? _fieldAccesses.Intern(
                    _fieldResolver.Resolve(
                        module,
                        reference,
                        declaringTypeReference,
                        declaringTypeId
                    ),
                    declaringTypeReference
                )
                : _callTargets.Intern(
                    _methodResolver.Resolve(
                        module,
                        reference,
                        declaringTypeReference,
                        declaringTypeId
                    ),
                    declaringTypeReference,
                    -1
                );
            memberScope.CompleteIndependently();
            return lookup.Store(result);
        }

        private int ResolveMethodSpecification(ModuleData module, int row, GenericContext context)
        {
            var lookup = new ContextualRowLookup(
                module,
                module.MethodSpecificationCache,
                TableIndex.MethodSpec,
                row,
                context
            );
            if (lookup.TryGetCached(out var instance))
            {
                return instance;
            }

            var specification = module.Reader.GetMethodSpecification(
                MetadataTokens.MethodSpecificationHandle(row)
            );
            var method = CallTarget(module, specification.Method, context);
            var arguments = specification.DecodeSignature(module.SignatureProvider, context);
            var buffer = RentBuffer(arguments.Length);
            for (var i = 0; i < arguments.Length; i++)
            {
                buffer[i] = arguments[i];
            }

            return lookup.Store(
                _callTargets.Intern(
                    _callTargets.Method(method),
                    _callTargets.DeclaringTypeReference(method),
                    _tuples.Intern(buffer, arguments.Length)
                )
            );
        }

        private int DeclaringTypeReference(
            ModuleData module,
            EntityHandle parent,
            GenericContext context
        )
        {
            if (parent.Kind != HandleKind.ModuleReference)
            {
                return _types.ResolveType(module, parent, context);
            }

            // Global member of another module.
            var moduleName = module.GetString(
                module.Reader.GetModuleReference((ModuleReferenceHandle)parent).Name
            );
            return _unresolvedTypes.Intern(moduleName, moduleName, "", "<Module>", -1);
        }

        /// <summary>
        /// The type definition that declares the members referenced through the given
        /// declaring type, or -1. A generic instantiation refers to the members of its generic
        /// type. Other constructed types have no definition: the members of an array type
        /// (its constructors, Get, Set and Address) are provided by the runtime and must not
        /// be looked up on the element type.
        /// </summary>
        private int MemberDeclaringDefinition(int declaringTypeReference)
        {
            if (_typeReferences.Kind(declaringTypeReference) == TypeReferenceKind.GenericInstance)
            {
                declaringTypeReference = _typeReferences.ElementType(declaringTypeReference);
            }

            return _typeReferences.Kind(declaringTypeReference) == TypeReferenceKind.Definition
                ? _typeReferences.DefinitionId(declaringTypeReference)
                : -1;
        }

        private int[] RentBuffer(int length)
        {
            if (_buffer.Length < length)
            {
                _buffer = new int[Math.Max(_buffer.Length * 2, length)];
            }

            return _buffer;
        }
    }
}
