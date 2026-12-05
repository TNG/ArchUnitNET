using System;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// A type definition of a loaded module. The ids of the type definitions of all modules
    /// form one range (see <see cref="Modules.ModuleData.TypeBase"/>). Not to be confused
    /// with a <see cref="TypeReferenceId"/>, which denotes a type as it is used.
    /// </summary>
    internal readonly struct TypeDefinitionId : IEquatable<TypeDefinitionId>
    {
        /// <summary>No type definition.</summary>
        public static readonly TypeDefinitionId None = new TypeDefinitionId(-1);

        public TypeDefinitionId(int value)
        {
            Value = value;
        }

        /// <summary>The dense index of the type definition, e.g. for tables indexed by it.</summary>
        public int Value { get; }

        public bool IsNone => Value < 0;

        public bool Equals(TypeDefinitionId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is TypeDefinitionId other && Equals(other);

        public override int GetHashCode() => Value;

        public static bool operator ==(TypeDefinitionId left, TypeDefinitionId right) =>
            left.Equals(right);

        public static bool operator !=(TypeDefinitionId left, TypeDefinitionId right) =>
            !left.Equals(right);

        public override string ToString() => Value.ToString();
    }
}
