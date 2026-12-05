using System.Collections.Generic;
using ArchUnitNET.Loader.Metadata.Modules;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// The types that are referenced but not available, each identified by a dense integer
    /// id and represented by a type reference of kind <see cref="TypeReferenceKind.Unresolved"/>.
    /// </summary>
    internal sealed class UnresolvedTypeTable
    {
        private readonly TypeReferenceTable _typeReferences;
        private readonly ModuleRegistry _modules;
        private readonly List<UnresolvedType> _types = new List<UnresolvedType>();
        private readonly Dictionary<TypeNameKey, int> _typeReferencesByName =
            new Dictionary<TypeNameKey, int>();

        public UnresolvedTypeTable(TypeReferenceTable typeReferences, ModuleRegistry modules)
        {
            _typeReferences = typeReferences;
            _modules = modules;
        }

        public UnresolvedType this[int unresolvedTypeId] => _types[unresolvedTypeId];

        /// <summary>
        /// The type reference of the unavailable type with the given name in the given scope.
        /// <paramref name="declaringTypeReference"/> is the declaring type of a nested
        /// type, otherwise -1.
        /// </summary>
        public int Intern(
            string scopeName,
            string scopeFullName,
            string @namespace,
            string name,
            int declaringTypeReference
        )
        {
            string fullName;
            if (declaringTypeReference >= 0)
            {
                fullName = _typeReferences.LeafName(declaringTypeReference) + "/" + name;
            }
            else
            {
                fullName = @namespace.Length == 0 ? name : @namespace + "." + name;
            }

            var key = new TypeNameKey(scopeName, fullName);
            if (_typeReferencesByName.TryGetValue(key, out var existing))
            {
                return existing;
            }

            string declaringTypeName = null;
            if (declaringTypeReference >= 0)
            {
                declaringTypeName =
                    _typeReferences.Kind(declaringTypeReference) == TypeReferenceKind.Definition
                        ? _modules.TypeName(_typeReferences.DefinitionId(declaringTypeReference))
                        : _types[_typeReferences.UnresolvedTypeId(declaringTypeReference)].Name;
            }

            _types.Add(
                new UnresolvedType
                {
                    ScopeName = scopeName,
                    ScopeFullName = scopeFullName,
                    Namespace = @namespace,
                    Name = name,
                    FullName = fullName,
                    IsNested = declaringTypeReference >= 0,
                    DeclaringTypeName = declaringTypeName,
                }
            );
            var typeReference = _typeReferences.InternUnresolved(_types.Count - 1);
            _typeReferences.SetLeafName(typeReference, fullName);
            _typeReferencesByName.Add(key, typeReference);
            return typeReference;
        }
    }
}
