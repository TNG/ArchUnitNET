using System;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// A method definition of a loaded module. The ids of the method definitions of all
    /// modules form one range. Not to be confused with a <see cref="MethodReferenceId"/>, which
    /// denotes a method as it is referenced on a type.
    /// </summary>
    internal readonly struct MethodDefinitionId : IEquatable<MethodDefinitionId>
    {
        /// <summary>No method definition.</summary>
        public static readonly MethodDefinitionId None = new MethodDefinitionId(-1);

        public MethodDefinitionId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the method definition, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(MethodDefinitionId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is MethodDefinitionId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(MethodDefinitionId left, MethodDefinitionId right) =>
            left.Equals(right);

        public static bool operator !=(MethodDefinitionId left, MethodDefinitionId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
