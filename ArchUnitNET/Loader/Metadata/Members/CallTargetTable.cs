using System;
using System.Collections.Generic;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// The methods as they are used at call sites, each identified by a dense integer id: a
    /// method reference together with the type it is called on and the generic arguments
    /// passed to the method itself.
    /// </summary>
    internal sealed class CallTargetTable
    {
        private readonly TupleTable _tuples;
        private readonly Dictionary<Key, int> _ids = new Dictionary<Key, int>();
        private int[] _methods = new int[1 << 12];
        private int[] _declaringTypeReferences = new int[1 << 12];
        private int[] _arguments = new int[1 << 12];
        private int _count;

        public CallTargetTable(TupleTable tuples)
        {
            _tuples = tuples;
        }

        /// <summary>
        /// The id of the call target. <paramref name="arguments"/> is the tuple id of the
        /// generic arguments of the method, or -1 if none are passed.
        /// </summary>
        public int Intern(int methodReference, int declaringTypeReference, int arguments)
        {
            var key = new Key(methodReference, declaringTypeReference, arguments);
            if (_ids.TryGetValue(key, out var callTarget))
            {
                return callTarget;
            }

            if (_count == _methods.Length)
            {
                var capacity = _count * 2;
                Array.Resize(ref _methods, capacity);
                Array.Resize(ref _declaringTypeReferences, capacity);
                Array.Resize(ref _arguments, capacity);
            }

            callTarget = _count++;
            _methods[callTarget] = methodReference;
            _declaringTypeReferences[callTarget] = declaringTypeReference;
            _arguments[callTarget] = arguments;
            _ids.Add(key, callTarget);
            return callTarget;
        }

        /// <summary>The method reference a call target refers to.</summary>
        public int Method(int callTarget) => _methods[callTarget];

        /// <summary>
        /// The type the method is called on, including its generic arguments.
        /// </summary>
        public int DeclaringTypeReference(int callTarget) => _declaringTypeReferences[callTarget];

        /// <summary>Number of generic arguments passed to the method itself.</summary>
        public int ArgumentCount(int callTarget)
        {
            var arguments = _arguments[callTarget];
            return arguments < 0 ? 0 : _tuples.Length(arguments);
        }

        public int Argument(int callTarget, int index) => _tuples[_arguments[callTarget], index];

        private readonly struct Key : IEquatable<Key>
        {
            private readonly int _method;
            private readonly int _declaringTypeReference;
            private readonly int _arguments;

            public Key(int method, int declaringTypeReference, int arguments)
            {
                _method = method;
                _declaringTypeReference = declaringTypeReference;
                _arguments = arguments;
            }

            public bool Equals(Key other)
            {
                return _method == other._method
                    && _declaringTypeReference == other._declaringTypeReference
                    && _arguments == other._arguments;
            }

            public override bool Equals(object obj) => obj is Key other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return (((_method * 397) ^ _declaringTypeReference) * 397) ^ _arguments;
                }
            }
        }
    }
}
