using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Modules;
using EcmaTypeReferenceHandle = System.Reflection.Metadata.TypeReferenceHandle;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Translates signature blobs of one module into interned type references.
    /// </summary>
    internal sealed class SignatureProvider : ISignatureTypeProvider<int, GenericContext>
    {
        private readonly TypeResolver _types;
        private readonly GenericParameterResolver _genericParameters;
        private readonly TypeReferenceTable _typeReferences;
        private readonly ModuleData _module;

        public SignatureProvider(
            TypeResolver types,
            GenericParameterResolver genericParameters,
            TypeReferenceTable typeReferences,
            ModuleData module
        )
        {
            _types = types;
            _genericParameters = genericParameters;
            _typeReferences = typeReferences;
            _module = module;
        }

        /// <summary>
        /// Whether a generic parameter was read in the current decode scope, i.e. whether
        /// what was decoded depends on the generic context.
        /// </summary>
        private bool _sawGenericParameter;

        /// <summary>
        /// Starts a decode scope, which tracks whether what is decoded until the scope is
        /// completed depends on the generic context. Scopes nest: every scope must be
        /// completed, the innermost first.
        /// </summary>
        public DecodeScope BeginDecode()
        {
            var scope = new DecodeScope(this, _sawGenericParameter);
            _sawGenericParameter = false;
            return scope;
        }

        /// <summary>
        /// Marks what is decoded in the current scope as depending on the generic context,
        /// e.g. because it uses a cached result that does.
        /// </summary>
        public void MarkContextDependent()
        {
            _sawGenericParameter = true;
        }

        public int GetPrimitiveType(PrimitiveTypeCode typeCode)
        {
            return _types.PrimitiveTypeReference(_module, typeCode);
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

        public int GetTypeFromSpecification(
            MetadataReader reader,
            GenericContext genericContext,
            TypeSpecificationHandle handle,
            byte rawTypeKind
        )
        {
            return _types.ResolveTypeSpecification(
                _module,
                MetadataTokens.GetRowNumber(handle),
                genericContext
            );
        }

        public int GetSZArrayType(int elementType)
        {
            return _typeReferences.InternSzArray(elementType);
        }

        public int GetArrayType(int elementType, ArrayShape shape)
        {
            return _typeReferences.InternArray(
                elementType,
                shape.Rank,
                shape.Sizes,
                shape.LowerBounds
            );
        }

        public int GetByReferenceType(int elementType)
        {
            return _typeReferences.InternByReference(elementType);
        }

        public int GetPointerType(int elementType)
        {
            return _typeReferences.InternPointer(elementType);
        }

        public int GetPinnedType(int elementType)
        {
            return _typeReferences.InternPinned(elementType);
        }

        public int GetGenericInstantiation(int genericType, ImmutableArray<int> typeArguments)
        {
            return _typeReferences.InternGenericInstance(genericType, typeArguments);
        }

        public int GetGenericTypeParameter(GenericContext genericContext, int index)
        {
            _sawGenericParameter = true;
            return _genericParameters.RedirectToRoot(
                _genericParameters.TypeParameterReference(genericContext.Type, index),
                genericContext.Root
            );
        }

        public int GetGenericMethodParameter(GenericContext genericContext, int index)
        {
            _sawGenericParameter = true;
            return _genericParameters.RedirectToRoot(
                _genericParameters.MethodParameterReference(genericContext.Method, index),
                genericContext.Root
            );
        }

        public int GetModifiedType(int modifier, int unmodifiedType, bool isRequired)
        {
            return _typeReferences.InternModified(modifier, unmodifiedType, isRequired);
        }

        public int GetFunctionPointerType(MethodSignature<int> signature)
        {
            return _typeReferences.InternFunctionPointer(
                signature.Header.RawValue,
                signature.RequiredParameterCount < signature.ParameterTypes.Length
                    ? signature.RequiredParameterCount
                    : -1,
                signature.ReturnType,
                signature.ParameterTypes
            );
        }

        /// <summary>
        /// A decode scope started by <see cref="BeginDecode"/>.
        /// </summary>
        public readonly struct DecodeScope
        {
            private readonly SignatureProvider _provider;
            private readonly bool _outerSawGenericParameter;

            public DecodeScope(SignatureProvider provider, bool outerSawGenericParameter)
            {
                _provider = provider;
                _outerSawGenericParameter = outerSawGenericParameter;
            }

            /// <summary>
            /// Completes the scope. Returns whether what was decoded in it depends on the
            /// generic context; if so, what is decoded in the enclosing scope does as well.
            /// </summary>
            public bool Complete()
            {
                var dependsOnContext = _provider._sawGenericParameter;
                _provider._sawGenericParameter = _outerSawGenericParameter || dependsOnContext;
                return dependsOnContext;
            }

            /// <summary>
            /// Completes the scope without passing on to the enclosing scope whether what was
            /// decoded in it depends on the generic context: for decoding that does not use
            /// the context of the enclosing scope.
            /// </summary>
            public void CompleteIndependently()
            {
                _provider._sawGenericParameter = _outerSawGenericParameter;
            }
        }
    }
}
