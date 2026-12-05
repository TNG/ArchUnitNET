using System;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// A method as it is referenced on a type: the type may be a generic instance or a type
    /// derived from the declaring type. It is resolved to its <see cref="MethodDefinitionId"/>
    /// if that is available. Not to be confused with a <see cref="CallTargetId"/>, which adds
    /// the generic arguments of a call.
    /// </summary>
    internal readonly struct MethodReferenceId : IEquatable<MethodReferenceId>
    {
        /// <summary>No method reference.</summary>
        public static readonly MethodReferenceId None = new MethodReferenceId(-1);

        public MethodReferenceId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the method reference, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(MethodReferenceId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is MethodReferenceId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(MethodReferenceId left, MethodReferenceId right) =>
            left.Equals(right);

        public static bool operator !=(MethodReferenceId left, MethodReferenceId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
