using System;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    internal readonly struct TypeNameKey : IEquatable<TypeNameKey>
    {
        private readonly string _namespace;
        private readonly string _name;

        public TypeNameKey(string @namespace, string name)
        {
            _namespace = @namespace;
            _name = name;
        }

        public bool Equals(TypeNameKey other)
        {
            return string.Equals(_name, other._name, StringComparison.Ordinal)
                && string.Equals(_namespace, other._namespace, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) => obj is TypeNameKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (_namespace.GetHashCode() * 397) ^ _name.GetHashCode();
            }
        }
    }
}
