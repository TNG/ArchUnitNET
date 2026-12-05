using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Attributes
{
    /// <summary>
    /// The value of an attribute argument of type System.Type (<c>typeof(...)</c>): the
    /// referenced type.
    /// </summary>
    internal readonly struct AttributeTypeValue
    {
        public AttributeTypeValue(TypeReferenceId typeReference)
        {
            TypeReference = typeReference;
        }

        public TypeReferenceId TypeReference { get; }
    }
}
