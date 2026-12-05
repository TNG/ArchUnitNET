using System;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// A <see cref="FieldReferenceId"/> as it is used in a method body, together with the type
    /// it is accessed on.
    /// </summary>
    internal readonly struct FieldAccessId : IEquatable<FieldAccessId>
    {
        /// <summary>No field access.</summary>
        public static readonly FieldAccessId None = new FieldAccessId(-1);

        public FieldAccessId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the field access, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(FieldAccessId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is FieldAccessId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(FieldAccessId left, FieldAccessId right) =>
            left.Equals(right);

        public static bool operator !=(FieldAccessId left, FieldAccessId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
