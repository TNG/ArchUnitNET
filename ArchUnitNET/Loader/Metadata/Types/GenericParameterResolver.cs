using System.Collections.Generic;
using System.Reflection.Metadata;
using ArchUnitNET.Loader.Metadata.Modules;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Type references of generic parameters: positional references (!0, !!0) are bound to the
    /// parameters of their owning type or method definition.
    /// </summary>
    internal sealed class GenericParameterResolver
    {
        private readonly TypeReferenceTable _typeReferences;
        private readonly ModuleRegistry _modules;
        private readonly Dictionary<long, int> _rootRedirects = new Dictionary<long, int>();

        public GenericParameterResolver(TypeReferenceTable typeReferences, ModuleRegistry modules)
        {
            _typeReferences = typeReferences;
            _modules = modules;
        }

        public int TypeParameterReference(int ownerTypeId, int index)
        {
            if (ownerTypeId < 0)
            {
                return UnboundParameterReference(TypeReferenceKind.UnboundTypeParameter, index);
            }

            var typeReference = _typeReferences.InternTypeParameter(ownerTypeId, index);
            if (_typeReferences.LeafName(typeReference) != null)
            {
                return typeReference;
            }

            var parameters = _modules
                .GetTypeDefinition(ownerTypeId, out var module)
                .GetGenericParameters();
            if (index >= parameters.Count)
            {
                return UnboundParameterReference(TypeReferenceKind.UnboundTypeParameter, index);
            }

            _typeReferences.SetLeafName(
                typeReference,
                module.GetString(module.Reader.GetGenericParameter(parameters[index]).Name)
            );
            return typeReference;
        }

        public int MethodParameterReference(int ownerMethodId, int index)
        {
            if (ownerMethodId < 0)
            {
                return UnboundParameterReference(TypeReferenceKind.UnboundMethodParameter, index);
            }

            var typeReference = _typeReferences.InternMethodParameter(ownerMethodId, index);
            if (_typeReferences.LeafName(typeReference) != null)
            {
                return typeReference;
            }

            var parameters = _modules
                .GetMethodDefinition(ownerMethodId, out var module)
                .GetGenericParameters();
            if (index >= parameters.Count)
            {
                return UnboundParameterReference(TypeReferenceKind.UnboundMethodParameter, index);
            }

            _typeReferences.SetLeafName(
                typeReference,
                module.GetString(module.Reader.GetGenericParameter(parameters[index]).Name)
            );
            return typeReference;
        }

        /// <summary>
        /// The compiler copies the generic parameters of a method and its declaring type to
        /// the closure classes, state machines and local functions it generates for that
        /// method, in the same order: first those of the declaring type, then those of the
        /// method. Maps such a copy back to the original parameter by its position, so that
        /// code in a lambda refers to the same T as the code around it, even if a parameter
        /// of the method has the same name as one of the declaring type.
        /// </summary>
        public int RedirectToRoot(int typeReference, int rootMethodId)
        {
            if (rootMethodId < 0 || !IsParameterOfGeneratedCode(typeReference, rootMethodId))
            {
                return typeReference;
            }

            var key = ((long)typeReference << 32) | (uint)rootMethodId;
            if (_rootRedirects.TryGetValue(key, out var redirected))
            {
                return redirected;
            }

            redirected = typeReference;
            var rootMethod = _modules.GetMethodDefinition(rootMethodId, out var module);
            var rootTypeHandle = rootMethod.GetDeclaringType();
            var typeParameters = module
                .Reader.GetTypeDefinition(rootTypeHandle)
                .GetGenericParameters();
            var methodParameters = rootMethod.GetGenericParameters();
            var index = _typeReferences.GenericParameterIndex(typeReference);
            if (
                _typeReferences.Kind(typeReference) == TypeReferenceKind.TypeParameter
                && index < typeParameters.Count
            )
            {
                if (IsSameName(module, typeParameters[index], typeReference))
                {
                    redirected = TypeParameterReference(module.TypeId(rootTypeHandle), index);
                }
            }
            else
            {
                // The parameters of a generated method are those of the original method,
                // followed by its own (local functions). Those of a generated type are
                // the parameters of the declaring type, followed by those of the method.
                var methodIndex =
                    _typeReferences.Kind(typeReference) == TypeReferenceKind.TypeParameter
                        ? index - typeParameters.Count
                        : index;
                if (
                    methodIndex < methodParameters.Count
                    && IsSameName(module, methodParameters[methodIndex], typeReference)
                )
                {
                    redirected = MethodParameterReference(rootMethodId, methodIndex);
                }
            }

            _rootRedirects.Add(key, redirected);
            return redirected;
        }

        /// <summary>
        /// True if the type reference is a generic parameter owned by a compiler-generated type or
        /// method other than the root method.
        /// </summary>
        private bool IsParameterOfGeneratedCode(int typeReference, int rootMethodId)
        {
            switch (_typeReferences.Kind(typeReference))
            {
                case TypeReferenceKind.TypeParameter:
                {
                    var ownerTypeId = _typeReferences.GenericParameterOwner(typeReference);
                    var module = _modules.ModuleOfType(ownerTypeId);
                    return CompilerGeneratedNames.IsCompilerGeneratedType(
                        module,
                        module.TypeHandle(ownerTypeId)
                    );
                }
                case TypeReferenceKind.MethodParameter:
                {
                    var ownerMethodId = _typeReferences.GenericParameterOwner(typeReference);
                    if (ownerMethodId == rootMethodId)
                    {
                        return false;
                    }

                    var module = _modules.ModuleOfMethod(ownerMethodId);
                    return CompilerGeneratedNames.IsCompilerGeneratedMethod(
                        module,
                        module.MethodHandle(ownerMethodId)
                    );
                }
                default:
                    return false;
            }
        }

        private bool IsSameName(ModuleData module, GenericParameterHandle original, int copy)
        {
            return module.Reader.StringComparer.Equals(
                module.Reader.GetGenericParameter(original).Name,
                _typeReferences.LeafName(copy)
            );
        }

        private int UnboundParameterReference(TypeReferenceKind kind, int index)
        {
            var typeReference =
                kind == TypeReferenceKind.UnboundMethodParameter
                    ? _typeReferences.InternUnboundMethodParameter(index)
                    : _typeReferences.InternUnboundTypeParameter(index);
            if (_typeReferences.LeafName(typeReference) == null)
            {
                _typeReferences.SetLeafName(
                    typeReference,
                    (kind == TypeReferenceKind.UnboundMethodParameter ? "!!" : "!") + index
                );
            }

            return typeReference;
        }
    }
}
