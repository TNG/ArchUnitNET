using System.Reflection.Metadata;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// Recognizes compiler-generated definitions by their names: the compiler names the types
    /// and members it generates with a leading '&lt;' or '!'.
    /// </summary>
    internal static class CompilerGeneratedNames
    {
        // Not taken from the domain's StaticConstants: the metadata layer does not depend on
        // the domain, and the compiler would inline the constant, hiding that dependency from
        // the architecture tests.
        private const string BackingFieldSuffix = "k__BackingField";

        public static bool IsCompilerGeneratedName(string name)
        {
            return name.Length > 0 && (name[0] == '<' || name[0] == '!');
        }

        public static bool IsCompilerGeneratedName(ModuleData module, StringHandle name)
        {
            var comparer = module.Reader.StringComparer;
            return comparer.StartsWith(name, "<") || comparer.StartsWith(name, "!");
        }

        /// <summary>
        /// True for the name of the backing field of an auto-property, e.g.
        /// <c>&lt;Name&gt;k__BackingField</c>.
        /// </summary>
        public static bool IsBackingFieldName(ModuleData module, StringHandle name)
        {
            return module.StringContains(name, BackingFieldSuffix);
        }

        /// <summary>
        /// A type definition is compiler generated if its name or the name of its declaring
        /// type is.
        /// </summary>
        public static bool IsCompilerGeneratedType(ModuleData module, TypeDefinitionHandle handle)
        {
            var definition = module.Reader.GetTypeDefinition(handle);
            if (IsCompilerGeneratedName(module, definition.Name))
            {
                return true;
            }

            var declaringType = definition.GetDeclaringType();
            return !declaringType.IsNil
                && IsCompilerGeneratedName(
                    module,
                    module.Reader.GetTypeDefinition(declaringType).Name
                );
        }

        /// <summary>
        /// A method definition is compiler generated if its name or the name of the type that
        /// declares it is.
        /// </summary>
        public static bool IsCompilerGeneratedMethod(
            ModuleData module,
            MethodDefinitionHandle handle
        )
        {
            var definition = module.Reader.GetMethodDefinition(handle);
            return IsCompilerGeneratedName(module, definition.Name)
                || IsCompilerGeneratedName(
                    module,
                    module.Reader.GetTypeDefinition(definition.GetDeclaringType()).Name
                );
        }

        /// <summary>
        /// A field definition is compiler generated if its name or the name of the type that
        /// declares it is.
        /// </summary>
        public static bool IsCompilerGeneratedField(ModuleData module, FieldDefinitionHandle handle)
        {
            var definition = module.Reader.GetFieldDefinition(handle);
            return IsCompilerGeneratedName(module, definition.Name)
                || IsCompilerGeneratedName(
                    module,
                    module.Reader.GetTypeDefinition(definition.GetDeclaringType()).Name
                );
        }
    }
}
