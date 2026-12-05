using System;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// A field definition of a loaded module. The ids of the field definitions of all modules
    /// form one range. Not to be confused with a <see cref="FieldReferenceId"/>, which denotes
    /// a field as it is referenced on a type.
    /// </summary>
    internal readonly struct FieldDefinitionId : IEquatable<FieldDefinitionId>
    {
        /// <summary>No field definition.</summary>
        public static readonly FieldDefinitionId None = new FieldDefinitionId(-1);

        public FieldDefinitionId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the field definition, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(FieldDefinitionId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is FieldDefinitionId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(FieldDefinitionId left, FieldDefinitionId right) =>
            left.Equals(right);

        public static bool operator !=(FieldDefinitionId left, FieldDefinitionId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
