using System;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// A property definition of a loaded module. The ids of the property definitions of all
    /// modules form one range.
    /// </summary>
    internal readonly struct PropertyDefinitionId : IEquatable<PropertyDefinitionId>
    {
        /// <summary>No property definition.</summary>
        public static readonly PropertyDefinitionId None = new PropertyDefinitionId(-1);

        public PropertyDefinitionId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the property definition, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(PropertyDefinitionId other) => Value == other.Value;

        public override bool Equals(object obj) =>
            obj is PropertyDefinitionId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(PropertyDefinitionId left, PropertyDefinitionId right) =>
            left.Equals(right);

        public static bool operator !=(PropertyDefinitionId left, PropertyDefinitionId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
