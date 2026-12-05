using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Attributes
{
    /// <summary>A decoded argument of a custom attribute.</summary>
    internal readonly struct AttributeArgumentData
    {
        public AttributeArgumentData(string name, TypeReferenceId typeReference, object value)
        {
            Name = name;
            TypeReference = typeReference;
            Value = value;
        }

        /// <summary>The name of the field or property a named argument sets; null for a
        /// constructor argument.</summary>
        public string Name { get; }

        /// <summary>The argument's type.</summary>
        public TypeReferenceId TypeReference { get; }

        /// <summary>
        /// A boxed primitive, a string, an <see cref="AttributeTypeValue"/> for a type, an
        /// object[] of such values for an array, or null.
        /// </summary>
        public object Value { get; }
    }
}
