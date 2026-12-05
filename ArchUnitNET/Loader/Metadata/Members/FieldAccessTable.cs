using System;
using System.Collections.Generic;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// The fields as they are accessed in method bodies, each identified by a dense integer
    /// id: a field reference together with the type it is accessed on. Like a call target
    /// (see <see cref="CallTargetTable"/>), a field access keeps the generic arguments of
    /// that type, which the field reference drops once it is resolved to its definition.
    /// </summary>
    internal sealed class FieldAccessTable
    {
        private readonly Dictionary<long, int> _ids = new Dictionary<long, int>();
        private int[] _fields = new int[1 << 12];
        private int[] _declaringTypeReferences = new int[1 << 12];
        private int _count;

        /// <summary>The id of the access to the field on the given type.</summary>
        public int Intern(int fieldReference, int declaringTypeReference)
        {
            var key = ((long)fieldReference << 32) | (uint)declaringTypeReference;
            if (_ids.TryGetValue(key, out var fieldAccess))
            {
                return fieldAccess;
            }

            if (_count == _fields.Length)
            {
                var capacity = _count * 2;
                Array.Resize(ref _fields, capacity);
                Array.Resize(ref _declaringTypeReferences, capacity);
            }

            fieldAccess = _count++;
            _fields[fieldAccess] = fieldReference;
            _declaringTypeReferences[fieldAccess] = declaringTypeReference;
            _ids.Add(key, fieldAccess);
            return fieldAccess;
        }

        /// <summary>The field reference a field access refers to.</summary>
        public int Field(int fieldAccess) => _fields[fieldAccess];

        /// <summary>
        /// The type the field is accessed on, including its generic arguments.
        /// </summary>
        public int DeclaringTypeReference(int fieldAccess) => _declaringTypeReferences[fieldAccess];
    }
}
