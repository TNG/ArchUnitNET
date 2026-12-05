using System.Reflection.Metadata;
using ArchUnitNET.Loader.Metadata.Modules;
using EcmaTypeReferenceHandle = System.Reflection.Metadata.TypeReferenceHandle;

namespace ArchUnitNET.Loader.Metadata.Attributes
{
    /// <summary>
    /// Recognizes custom attributes by the name of their type, without resolving the type.
    /// </summary>
    internal static class AttributeMatcher
    {
        public const string CompilerServices = "System.Runtime.CompilerServices";

        /// <summary>
        /// True if the attribute's type is the top-level type with the given namespace and name.
        /// </summary>
        public static bool IsAttributeOfType(
            ModuleData module,
            CustomAttribute attribute,
            string @namespace,
            string name
        )
        {
            var reader = module.Reader;
            var comparer = reader.StringComparer;
            var constructor = attribute.Constructor;
            if (constructor.Kind == HandleKind.MemberReference)
            {
                var parent = reader.GetMemberReference((MemberReferenceHandle)constructor).Parent;
                if (parent.Kind == HandleKind.TypeReference)
                {
                    var type = reader.GetTypeReference((EcmaTypeReferenceHandle)parent);
                    return comparer.Equals(type.Name, name)
                        && comparer.Equals(type.Namespace, @namespace)
                        && type.ResolutionScope.Kind != HandleKind.TypeReference;
                }

                if (parent.Kind != HandleKind.TypeDefinition)
                {
                    return false;
                }

                return IsTypeDefinitionNamed(
                    module,
                    (TypeDefinitionHandle)parent,
                    @namespace,
                    name
                );
            }

            if (constructor.Kind == HandleKind.MethodDefinition)
            {
                var declaringType = reader
                    .GetMethodDefinition((MethodDefinitionHandle)constructor)
                    .GetDeclaringType();
                return IsTypeDefinitionNamed(module, declaringType, @namespace, name);
            }

            return false;
        }

        public static bool HasAttribute(
            ModuleData module,
            CustomAttributeHandleCollection attributes,
            string @namespace,
            string name
        )
        {
            foreach (var handle in attributes)
            {
                if (
                    IsAttributeOfType(
                        module,
                        module.Reader.GetCustomAttribute(handle),
                        @namespace,
                        name
                    )
                )
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTypeDefinitionNamed(
            ModuleData module,
            TypeDefinitionHandle handle,
            string @namespace,
            string name
        )
        {
            var comparer = module.Reader.StringComparer;
            var type = module.Reader.GetTypeDefinition(handle);
            return comparer.Equals(type.Name, name)
                && comparer.Equals(type.Namespace, @namespace)
                && !ModuleData.IsNested(type.Attributes);
        }
    }
}
