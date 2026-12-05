using System;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// A <see cref="MethodReferenceId"/> as it is used by a call: together with the type it is
    /// called on and the generic arguments passed to the method itself.
    /// </summary>
    internal readonly struct CallTargetId : IEquatable<CallTargetId>
    {
        /// <summary>No call target.</summary>
        public static readonly CallTargetId None = new CallTargetId(-1);

        public CallTargetId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the call target, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(CallTargetId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is CallTargetId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(CallTargetId left, CallTargetId right) => left.Equals(right);

        public static bool operator !=(CallTargetId left, CallTargetId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
