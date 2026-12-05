using System;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// A field as it is referenced on a type. It is resolved to its
    /// <see cref="FieldDefinitionId"/> if that is available. Not to be confused with a
    /// <see cref="FieldAccessId"/>, which adds the type the field is accessed on.
    /// </summary>
    internal readonly struct FieldReferenceId : IEquatable<FieldReferenceId>
    {
        /// <summary>No field reference.</summary>
        public static readonly FieldReferenceId None = new FieldReferenceId(-1);

        public FieldReferenceId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the field reference, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(FieldReferenceId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is FieldReferenceId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(FieldReferenceId left, FieldReferenceId right) =>
            left.Equals(right);

        public static bool operator !=(FieldReferenceId left, FieldReferenceId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
