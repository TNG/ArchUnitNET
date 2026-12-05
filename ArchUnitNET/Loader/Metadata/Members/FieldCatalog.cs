using System.Reflection;
using System.Reflection.Metadata;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// Everything the loader asks about fields. Fields are identified by
    /// <see cref="FieldDefinitionId"/>, a field defined in a loaded module, or by
    /// <see cref="FieldReferenceId"/>, a field as it is referenced on a type, which is resolved
    /// to its definition if that is available. A <see cref="FieldAccessId"/> is a field
    /// reference as it is used in a method body, together with the type it is accessed on.
    /// </summary>
    internal sealed class FieldCatalog
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeResolver _typeResolver;
        private readonly FieldReferenceTable _fieldReferences;
        private readonly FieldAccessTable _fieldAccesses;
        private readonly FieldResolver _fieldResolver;

        public FieldCatalog(
            ModuleRegistry modules,
            TypeResolver typeResolver,
            FieldReferenceTable fieldReferences,
            FieldAccessTable fieldAccesses,
            FieldResolver fieldResolver
        )
        {
            _modules = modules;
            _typeResolver = typeResolver;
            _fieldReferences = fieldReferences;
            _fieldAccesses = fieldAccesses;
            _fieldResolver = fieldResolver;
        }

        /// <summary>
        /// True for the compiler-generated backing field of an auto-property, named
        /// <c>&lt;Name&gt;k__BackingField</c>.
        /// </summary>
        public bool IsBackingField(FieldDefinitionId fieldId)
        {
            var definition = GetDefinition(fieldId, out var module);
            return CompilerGeneratedNames.IsBackingFieldName(module, definition.Name);
        }

        public FieldAttributes Flags(FieldDefinitionId fieldId) =>
            GetDefinition(fieldId, out _).Attributes;

        /// <summary>True if the field's name ends with the given ASCII suffix.</summary>
        public bool NameEndsWith(FieldDefinitionId fieldId, string asciiSuffix)
        {
            var definition = GetDefinition(fieldId, out var module);
            return module.StringEndsWith(definition.Name, asciiSuffix);
        }

        /// <summary>The field's type, decoded in the given generic context.</summary>
        public TypeReferenceId DecodeTypeReference(
            FieldDefinitionId fieldId,
            GenericContext context
        )
        {
            var definition = GetDefinition(fieldId, out var module);
            return new TypeReferenceId(
                definition.DecodeSignature(module.SignatureProvider, context)
            );
        }

        private FieldDefinition GetDefinition(FieldDefinitionId fieldId, out ModuleData module) =>
            _modules.GetFieldDefinition(fieldId.Value, out module);

        /// <summary>The reference that denotes a field definition on its own declaring type.</summary>
        public FieldReferenceId DefinitionReference(FieldDefinitionId fieldId) =>
            new FieldReferenceId(_fieldResolver.DefinitionReference(fieldId.Value));

        /// <summary>The type the field is referenced on.</summary>
        public TypeReferenceId DeclaringTypeReference(FieldReferenceId fieldReference) =>
            new TypeReferenceId(_fieldReferences.DeclaringTypeReference(fieldReference.Value));

        /// <summary>The field definition the reference resolves to, or none.</summary>
        public FieldDefinitionId Definition(FieldReferenceId fieldReference) =>
            new FieldDefinitionId(_fieldReferences.Definition(fieldReference.Value));

        public TypeReferenceId TypeReference(FieldReferenceId fieldReference) =>
            new TypeReferenceId(_fieldReferences.TypeReference(fieldReference.Value));

        public string Name(FieldReferenceId fieldReference) =>
            _fieldReferences.Name(fieldReference.Value);

        /// <summary>The field reference a field access refers to.</summary>
        public FieldReferenceId AccessedField(FieldAccessId fieldAccess) =>
            new FieldReferenceId(_fieldAccesses.Field(fieldAccess.Value));

        /// <summary>
        /// The type a field access accesses the field on, including its generic arguments.
        /// </summary>
        public TypeReferenceId AccessDeclaringTypeReference(FieldAccessId fieldAccess) =>
            new TypeReferenceId(_fieldAccesses.DeclaringTypeReference(fieldAccess.Value));

        /// <summary>FieldType DeclaringType::Name</summary>
        public string GetFullName(FieldReferenceId fieldReference) =>
            _fieldReferences.GetFieldFullName(fieldReference.Value);

        /// <summary>
        /// A field is considered compiler generated if its name or the name of the type that
        /// declares it starts with '&lt;' or '!'.
        /// </summary>
        public bool IsCompilerGenerated(FieldReferenceId fieldReferenceId)
        {
            var fieldReference = fieldReferenceId.Value;
            var fieldId = _fieldReferences.Definition(fieldReference);
            if (fieldId >= 0)
            {
                var module = _modules.ModuleOfField(fieldId);
                return CompilerGeneratedNames.IsCompilerGeneratedField(
                    module,
                    module.FieldHandle(fieldId)
                );
            }

            return CompilerGeneratedNames.IsCompilerGeneratedName(
                    _fieldReferences.Name(fieldReference)
                )
                || CompilerGeneratedNames.IsCompilerGeneratedName(
                    _typeResolver.ElementName(
                        _fieldReferences.DeclaringTypeReference(fieldReference)
                    )
                );
        }
    }
}
