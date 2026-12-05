using System;

namespace ArchUnitNET.Loader.Metadata.Types
{
    internal readonly struct ContextualRowKey : IEquatable<ContextualRowKey>
    {
        private readonly int _token;
        private readonly int _contextType;
        private readonly int _contextMethod;
        private readonly int _contextRoot;

        public ContextualRowKey(int token, GenericContext context)
        {
            _token = token;
            _contextType = context.Type;
            _contextMethod = context.Method;
            _contextRoot = context.Root;
        }

        public bool Equals(ContextualRowKey other)
        {
            return _token == other._token
                && _contextType == other._contextType
                && _contextMethod == other._contextMethod
                && _contextRoot == other._contextRoot;
        }

        public override bool Equals(object obj) => obj is ContextualRowKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (((((_token * 397) ^ _contextType) * 397) ^ _contextMethod) * 397)
                    ^ _contextRoot;
            }
        }
    }
}
