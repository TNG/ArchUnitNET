using System;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// A type as it is used in the metadata, interned by its structure in the
    /// <see cref="TypeReferenceTable"/>: a type definition, a type that is not available, a
    /// generic instantiation, an array, a generic parameter, and so on.
    /// </summary>
    internal readonly struct TypeReferenceId : IEquatable<TypeReferenceId>
    {
        /// <summary>No type reference.</summary>
        public static readonly TypeReferenceId None = new TypeReferenceId(-1);

        public TypeReferenceId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the type reference, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(TypeReferenceId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is TypeReferenceId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(TypeReferenceId left, TypeReferenceId right) =>
            left.Equals(right);

        public static bool operator !=(TypeReferenceId left, TypeReferenceId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
