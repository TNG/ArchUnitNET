using System;
using System.Text;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// The methods that are referenced anywhere in the loaded code, each identified by a
    /// dense integer id. Holds what is needed to build a method's name.
    /// </summary>
    internal sealed class MethodReferenceTable
    {
        // Layout of a method signature tuple:
        // [genericArity, requiredParameterCount or -1, returnTypeReference, parameterTypeReferences..., genericParameterReferences...]
        public const int SignatureArity = 0;
        public const int SignatureRequiredParameterCount = 1;
        public const int SignatureReturn = 2;
        public const int SignatureParameters = 3;

        private readonly TypeReferenceTable _typeReferences;
        private readonly TupleTable _tuples;
        private int[] _declaringTypeReferences = new int[1 << 12];
        private int[] _definitions = new int[1 << 12];
        private int[] _signatures = new int[1 << 12];
        private string[] _names = new string[1 << 12];
        private int _count;

        public MethodReferenceTable(TypeReferenceTable typeReferences, TupleTable tuples)
        {
            _typeReferences = typeReferences;
            _tuples = tuples;
        }

        public int Count => _count;

        public int Add(int declaringTypeReference, int methodId, int signature, string name)
        {
            if (_count == _declaringTypeReferences.Length)
            {
                var capacity = _count * 2;
                Array.Resize(ref _declaringTypeReferences, capacity);
                Array.Resize(ref _definitions, capacity);
                Array.Resize(ref _signatures, capacity);
                Array.Resize(ref _names, capacity);
            }

            var methodReference = _count++;
            _declaringTypeReferences[methodReference] = declaringTypeReference;
            _definitions[methodReference] = methodId;
            _signatures[methodReference] = signature;
            _names[methodReference] = name;
            return methodReference;
        }

        /// <summary>The type the method is referenced on.</summary>
        public int DeclaringTypeReference(int methodReference) =>
            _declaringTypeReferences[methodReference];

        /// <summary>The method definition the reference resolves to, or -1.</summary>
        public int Definition(int methodReference) => _definitions[methodReference];

        public string Name(int methodReference) => _names[methodReference];

        public int GenericArity(int methodReference) =>
            _tuples[_signatures[methodReference], SignatureArity];

        public int ReturnTypeReference(int methodReference) =>
            _tuples[_signatures[methodReference], SignatureReturn];

        public int ParameterCount(int methodReference)
        {
            var signature = _signatures[methodReference];
            return _tuples.Length(signature)
                - SignatureParameters
                - _tuples[signature, SignatureArity];
        }

        public int ParameterTypeReference(int methodReference, int index) =>
            _tuples[_signatures[methodReference], SignatureParameters + index];

        public int GenericParameterReference(int methodReference, int index)
        {
            var signature = _signatures[methodReference];
            return _tuples[
                signature,
                _tuples.Length(signature) - _tuples[signature, SignatureArity] + index
            ];
        }

        /// <summary>
        /// ReturnType DeclaringType::Name(ParameterTypes), followed by &lt;T&gt; for every
        /// generic parameter of the method.
        /// </summary>
        public string GetMethodFullName(int methodReference)
        {
            return BuildMethodFullName(methodReference, out _, out _);
        }

        /// <summary>
        /// The full name as in <see cref="GetMethodFullName(int)"/>, and the member name
        /// Name(ParameterTypes) contained in it, building the parameter list only once.
        /// </summary>
        public string GetMethodFullName(int methodReference, out string memberName)
        {
            var fullName = BuildMethodFullName(
                methodReference,
                out var nameStart,
                out var nameLength
            );
            memberName = fullName.Substring(nameStart, nameLength);
            return fullName;
        }

        private string BuildMethodFullName(
            int methodReference,
            out int nameStart,
            out int nameLength
        )
        {
            var builder = NameBuilder.Acquire();
            _typeReferences.AppendFullName(builder, ReturnTypeReference(methodReference));
            builder.Append(' ');
            _typeReferences.AppendFullName(builder, _declaringTypeReferences[methodReference]);
            builder.Append("::");
            nameStart = builder.Length;
            AppendName(builder, methodReference);
            nameLength = builder.Length - nameStart;
            var arity = GenericArity(methodReference);
            for (var i = 0; i < arity; i++)
            {
                builder
                    .Append('<')
                    .Append(_typeReferences.LeafName(GenericParameterReference(methodReference, i)))
                    .Append('>');
            }

            return NameBuilder.Release(builder);
        }

        private void AppendName(StringBuilder builder, int methodReference)
        {
            builder.Append(_names[methodReference]);
            builder.Append('(');
            var count = ParameterCount(methodReference);
            var required = _tuples[_signatures[methodReference], SignatureRequiredParameterCount];
            for (var i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                if (i == required)
                {
                    builder.Append("...,");
                }

                _typeReferences.AppendFullName(builder, ParameterTypeReference(methodReference, i));
            }

            builder.Append(')');
        }
    }
}
