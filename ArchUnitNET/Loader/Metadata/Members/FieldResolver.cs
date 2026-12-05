using System.Collections.Generic;
using System.Reflection.Metadata;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// Resolves field references to the field definitions they denote and records them in
    /// the <see cref="FieldReferenceTable"/>. References that cannot be resolved keep the
    /// field type as written at the reference.
    /// </summary>
    internal sealed class FieldResolver
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeResolver _types;
        private readonly FieldReferenceTable _fields;
        private readonly Dictionary<long, int> _resolvedReferences = new Dictionary<long, int>();
        private readonly Dictionary<UnresolvedMemberKey, int> _unresolvedReferences =
            new Dictionary<UnresolvedMemberKey, int>();

        public FieldResolver(ModuleRegistry modules, TypeResolver types, FieldReferenceTable fields)
        {
            _modules = modules;
            _types = types;
            _fields = fields;
        }

        /// <summary>The reference that denotes a field definition on its own declaring type.</summary>
        public int DefinitionReference(int fieldId)
        {
            var module = _modules.ModuleOfField(fieldId);
            var row = module.FieldRow(fieldId);
            var cached = module.FieldDefinitionCache[row];
            if (cached != 0)
            {
                return cached - 1;
            }

            var definition = module.Reader.GetFieldDefinition(module.FieldHandle(fieldId));
            var fieldReference = ResolvedReference(
                module.TypeId(definition.GetDeclaringType()),
                fieldId
            );
            module.FieldDefinitionCache[row] = fieldReference + 1;
            return fieldReference;
        }

        /// <summary>
        /// Resolves a MemberRef to a field. <paramref name="declaringTypeId"/> is the type
        /// definition that declares the members of <paramref name="declaringTypeReference"/>, or -1.
        /// </summary>
        public int Resolve(
            ModuleData module,
            MemberReference reference,
            int declaringTypeReference,
            int declaringTypeId
        )
        {
            var name = module.GetString(reference.Name);
            var provider = module.SignatureProvider;
            if (declaringTypeId >= 0)
            {
                var matchType = reference.DecodeFieldSignature(provider, GenericContext.None);
                var fieldId = FindField(declaringTypeId, name, matchType);
                if (fieldId >= 0)
                {
                    return ResolvedReference(declaringTypeId, fieldId);
                }
            }

            var typeReference = reference.DecodeFieldSignature(
                provider,
                new GenericContext(declaringTypeId, -1)
            );
            var key = new UnresolvedMemberKey(declaringTypeReference, typeReference, name);
            if (!_unresolvedReferences.TryGetValue(key, out var fieldReference))
            {
                fieldReference = _fields.Add(declaringTypeReference, -1, typeReference, name);
                _unresolvedReferences.Add(key, fieldReference);
            }

            return fieldReference;
        }

        /// <summary>
        /// The reference for a field definition as seen on the given type. That is the type
        /// declaring the field, or a type derived from it if the field was referenced through
        /// the derived type.
        /// </summary>
        private int ResolvedReference(int referencedTypeId, int fieldId)
        {
            var key = ((long)referencedTypeId << 32) | (uint)fieldId;
            if (_resolvedReferences.TryGetValue(key, out var fieldReference))
            {
                return fieldReference;
            }

            var definition = _modules.GetFieldDefinition(fieldId, out var module);
            var declaringTypeId = module.TypeId(definition.GetDeclaringType());
            var typeReference = definition.DecodeSignature(
                module.SignatureProvider,
                new GenericContext(declaringTypeId, -1)
            );
            fieldReference = _fields.Add(
                _types.DefinitionReference(referencedTypeId),
                fieldId,
                typeReference,
                module.GetString(definition.Name)
            );
            _resolvedReferences.Add(key, fieldReference);
            return fieldReference;
        }

        /// <summary>
        /// Finds the field definition matching name and type in the type or its base types.
        /// </summary>
        private int FindField(int typeId, string name, int matchType)
        {
            for (var depth = 0; typeId >= 0 && depth < 256; depth++)
            {
                var definition = _modules.GetTypeDefinition(typeId, out var module);
                var comparer = module.Reader.StringComparer;
                foreach (var handle in definition.GetFields())
                {
                    var field = module.Reader.GetFieldDefinition(handle);
                    if (
                        comparer.Equals(field.Name, name)
                        && field.DecodeSignature(module.SignatureProvider, GenericContext.None)
                            == matchType
                    )
                    {
                        return module.FieldId(handle);
                    }
                }

                var baseTypeReference = _types.BaseTypeReference(typeId);
                if (baseTypeReference < 0)
                {
                    return -1;
                }

                typeId = _types.ResolveToDefinition(baseTypeReference);
            }

            return -1;
        }
    }
}
