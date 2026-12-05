using System;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// Identity of a member reference that cannot be resolved to a definition: the type it is
    /// referenced on, its signature and its name.
    /// </summary>
    internal readonly struct UnresolvedMemberKey : IEquatable<UnresolvedMemberKey>
    {
        private readonly int _declaringTypeReference;
        private readonly int _signature;
        private readonly string _name;

        public UnresolvedMemberKey(int declaringTypeReference, int signature, string name)
        {
            _declaringTypeReference = declaringTypeReference;
            _signature = signature;
            _name = name;
        }

        public bool Equals(UnresolvedMemberKey other)
        {
            return _declaringTypeReference == other._declaringTypeReference
                && _signature == other._signature
                && string.Equals(_name, other._name, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) =>
            obj is UnresolvedMemberKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (((_declaringTypeReference * 397) ^ _signature) * 397) ^ _name.GetHashCode();
            }
        }
    }
}
