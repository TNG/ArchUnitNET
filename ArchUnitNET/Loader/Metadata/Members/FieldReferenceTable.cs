using System;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// The fields that are referenced anywhere in the loaded code, each identified by a
    /// dense integer id. Holds what is needed to build a field's name.
    /// </summary>
    internal sealed class FieldReferenceTable
    {
        private readonly TypeReferenceTable _typeReferences;
        private int[] _declaringTypeReferences = new int[1 << 12];
        private int[] _definitions = new int[1 << 12];
        private int[] _fieldTypeReferences = new int[1 << 12];
        private string[] _names = new string[1 << 12];
        private int _count;

        public FieldReferenceTable(TypeReferenceTable typeReferences)
        {
            _typeReferences = typeReferences;
        }

        public int Add(int declaringTypeReference, int fieldId, int typeReference, string name)
        {
            if (_count == _declaringTypeReferences.Length)
            {
                var capacity = _count * 2;
                Array.Resize(ref _declaringTypeReferences, capacity);
                Array.Resize(ref _definitions, capacity);
                Array.Resize(ref _fieldTypeReferences, capacity);
                Array.Resize(ref _names, capacity);
            }

            var fieldReference = _count++;
            _declaringTypeReferences[fieldReference] = declaringTypeReference;
            _definitions[fieldReference] = fieldId;
            _fieldTypeReferences[fieldReference] = typeReference;
            _names[fieldReference] = name;
            return fieldReference;
        }

        /// <summary>The type the field is referenced on.</summary>
        public int DeclaringTypeReference(int fieldReference) =>
            _declaringTypeReferences[fieldReference];

        /// <summary>The field definition the reference resolves to, or -1.</summary>
        public int Definition(int fieldReference) => _definitions[fieldReference];

        public int TypeReference(int fieldReference) => _fieldTypeReferences[fieldReference];

        public string Name(int fieldReference) => _names[fieldReference];

        /// <summary>FieldType DeclaringType::Name</summary>
        public string GetFieldFullName(int fieldReference)
        {
            var builder = NameBuilder.Acquire();
            _typeReferences.AppendFullName(builder, _fieldTypeReferences[fieldReference]);
            builder.Append(' ');
            _typeReferences.AppendFullName(builder, _declaringTypeReferences[fieldReference]);
            builder.Append("::");
            builder.Append(_names[fieldReference]);
            return NameBuilder.Release(builder);
        }
    }
}
