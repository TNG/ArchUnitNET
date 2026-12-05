using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// A type used in a method body: either by the body itself (a local variable, an operand
    /// or a hoisted local of a state machine), or as a generic argument passed to a called
    /// method.
    /// </summary>
    internal readonly struct BodyTypeUse
    {
        private BodyTypeUse(TypeReferenceId typeReference, bool isGenericArgument)
        {
            TypeReference = typeReference;
            IsGenericArgument = isGenericArgument;
        }

        public TypeReferenceId TypeReference { get; }

        /// <summary>
        /// True if the type is passed as generic argument to a called method. Such a use
        /// becomes a dependency on the generic argument instead of on the type.
        /// </summary>
        public bool IsGenericArgument { get; }

        public static BodyTypeUse Type(TypeReferenceId typeReference) =>
            new BodyTypeUse(typeReference, false);

        public static BodyTypeUse GenericArgument(TypeReferenceId typeReference) =>
            new BodyTypeUse(typeReference, true);
    }
}
