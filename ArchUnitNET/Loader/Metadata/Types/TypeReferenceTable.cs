using System;
using System.Collections.Immutable;
using System.Text;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Interned type references. A type reference (typeReference) is a type as it is used in
    /// the metadata: a type definition, a type that is not available, a generic instantiation,
    /// an array, a pointer, a by-reference or modified type, a function pointer or a generic
    /// parameter (see <see cref="TypeReferenceKind"/>), like a TypeReference in Mono.Cecil.
    /// Every structurally distinct type reference has exactly one integer id, which serves as
    /// its identity throughout the loader. The domain represents a type reference by an
    /// ITypeInstance, which leaves out pointers, by-references and modifiers, so several type
    /// references can share a type instance.
    /// <para>
    /// Not to be confused with a row of the TypeRef table of ECMA-335, a reference to a type
    /// of another module, which is one source of type references. Where both appear, the
    /// System.Reflection.Metadata types of that table are aliased with the prefix Ecma (e.g.
    /// EcmaTypeReferenceHandle), and so are the names of the code that handles it (e.g.
    /// <see cref="TypeResolver.ResolveEcmaTypeReference"/>).
    /// </para>
    /// </summary>
    internal sealed class TypeReferenceTable
    {
        private readonly TupleTable _tuples = new TupleTable();
        private string[] _leafNames = new string[1 << 11];
        private int[] _scratch = new int[16];
        private int[] _payload = new int[16];

        public int Count => _tuples.Count;

        public TypeReferenceKind Kind(int typeReference) =>
            (TypeReferenceKind)_tuples[typeReference, 0];

        /// <summary>The type definition of a <see cref="TypeReferenceKind.Definition"/>.</summary>
        public int DefinitionId(int typeReference) => Arg(typeReference, 0);

        /// <summary>
        /// The <see cref="UnresolvedTypeTable"/> entry of a
        /// <see cref="TypeReferenceKind.Unresolved"/>.
        /// </summary>
        public int UnresolvedTypeId(int typeReference) => Arg(typeReference, 0);

        /// <summary>
        /// The type that a generic instance instantiates, the element type of an array,
        /// by-reference, pointer or pinned type, or the unmodified type of a modified type.
        /// </summary>
        public int ElementType(int typeReference)
        {
            switch (Kind(typeReference))
            {
                case TypeReferenceKind.RequiredModifier:
                case TypeReferenceKind.OptionalModifier:
                    return Arg(typeReference, 1);
                default:
                    return Arg(typeReference, 0);
            }
        }

        /// <summary>The modifier type of a modified type.</summary>
        public int ModifierType(int typeReference) => Arg(typeReference, 0);

        public int GenericArgumentCount(int typeReference) => ArgCount(typeReference) - 1;

        public int GenericArgument(int typeReference, int index) => Arg(typeReference, index + 1);

        /// <summary>
        /// The type definition that declares a <see cref="TypeReferenceKind.TypeParameter"/>,
        /// or the method definition that declares a
        /// <see cref="TypeReferenceKind.MethodParameter"/>.
        /// </summary>
        public int GenericParameterOwner(int typeReference) => Arg(typeReference, 0);

        /// <summary>The position of a generic parameter among those of its owner.</summary>
        public int GenericParameterIndex(int typeReference)
        {
            switch (Kind(typeReference))
            {
                case TypeReferenceKind.UnboundTypeParameter:
                case TypeReferenceKind.UnboundMethodParameter:
                    return Arg(typeReference, 0);
                default:
                    return Arg(typeReference, 1);
            }
        }

        public int FunctionPointerReturnType(int typeReference) => Arg(typeReference, 2);

        public int FunctionPointerParameterCount(int typeReference) => ArgCount(typeReference) - 3;

        public int FunctionPointerParameter(int typeReference, int index) =>
            Arg(typeReference, index + 3);

        /// <summary>
        /// The number of parameters before the sentinel of a vararg function pointer, or -1
        /// if it has no sentinel.
        /// </summary>
        public int FunctionPointerRequiredParameterCount(int typeReference) =>
            Arg(typeReference, 1);

        /// <summary>
        /// Name of a leaf type reference: the full name (nested types separated by '/') of a
        /// definition or unresolved type, or the name of a generic parameter.
        /// </summary>
        public string LeafName(int typeReference) =>
            typeReference < _leafNames.Length ? _leafNames[typeReference] : null;

        public void SetLeafName(int typeReference, string name)
        {
            if (typeReference >= _leafNames.Length)
            {
                Array.Resize(ref _leafNames, Math.Max(_leafNames.Length * 2, typeReference + 1));
            }

            _leafNames[typeReference] = name;
        }

        public int InternDefinition(int typeId) => Intern(TypeReferenceKind.Definition, typeId);

        public int InternUnresolved(int unresolvedTypeId) =>
            Intern(TypeReferenceKind.Unresolved, unresolvedTypeId);

        public int InternGenericInstance(int genericType, ImmutableArray<int> genericArguments)
        {
            var payload = Rent(genericArguments.Length + 1);
            payload[0] = genericType;
            genericArguments.CopyTo(payload, 1);
            return Intern(TypeReferenceKind.GenericInstance, payload, genericArguments.Length + 1);
        }

        public int InternSzArray(int elementType) => Intern(TypeReferenceKind.SzArray, elementType);

        public int InternArray(
            int elementType,
            int rank,
            ImmutableArray<int> sizes,
            ImmutableArray<int> lowerBounds
        )
        {
            var length = 4 + sizes.Length + lowerBounds.Length;
            var payload = Rent(length);
            payload[0] = elementType;
            payload[1] = rank;
            payload[2] = sizes.Length;
            sizes.CopyTo(payload, 3);
            payload[3 + sizes.Length] = lowerBounds.Length;
            lowerBounds.CopyTo(payload, 4 + sizes.Length);
            return Intern(TypeReferenceKind.Array, payload, length);
        }

        public int InternByReference(int elementType) =>
            Intern(TypeReferenceKind.ByReference, elementType);

        public int InternPointer(int elementType) => Intern(TypeReferenceKind.Pointer, elementType);

        public int InternPinned(int elementType) => Intern(TypeReferenceKind.Pinned, elementType);

        public int InternModified(int modifierType, int unmodifiedType, bool isRequired) =>
            Intern(
                isRequired
                    ? TypeReferenceKind.RequiredModifier
                    : TypeReferenceKind.OptionalModifier,
                modifierType,
                unmodifiedType
            );

        /// <param name="signatureHeader">
        /// The raw signature header, which holds the calling convention, so that
        /// <c>delegate*&lt;void&gt;</c> and <c>delegate* unmanaged&lt;void&gt;</c> differ.
        /// </param>
        /// <param name="requiredParameterCount">
        /// The number of parameters before the sentinel of a vararg signature, or -1.
        /// </param>
        public int InternFunctionPointer(
            int signatureHeader,
            int requiredParameterCount,
            int returnType,
            ImmutableArray<int> parameterTypes
        )
        {
            var length = parameterTypes.Length + 3;
            var payload = Rent(length);
            payload[0] = signatureHeader;
            payload[1] = requiredParameterCount;
            payload[2] = returnType;
            parameterTypes.CopyTo(payload, 3);
            return Intern(TypeReferenceKind.FunctionPointer, payload, length);
        }

        public int InternTypeParameter(int ownerTypeId, int index) =>
            Intern(TypeReferenceKind.TypeParameter, ownerTypeId, index);

        public int InternMethodParameter(int ownerMethodId, int index) =>
            Intern(TypeReferenceKind.MethodParameter, ownerMethodId, index);

        public int InternUnboundTypeParameter(int index) =>
            Intern(TypeReferenceKind.UnboundTypeParameter, index);

        public int InternUnboundMethodParameter(int index) =>
            Intern(TypeReferenceKind.UnboundMethodParameter, index);

        private int Intern(TypeReferenceKind kind, int a)
        {
            _scratch[0] = (int)kind;
            _scratch[1] = a;
            return _tuples.Intern(_scratch, 2);
        }

        private int Intern(TypeReferenceKind kind, int a, int b)
        {
            _scratch[0] = (int)kind;
            _scratch[1] = a;
            _scratch[2] = b;
            return _tuples.Intern(_scratch, 3);
        }

        /// <summary>
        /// Interns [kind, payload[0], ..., payload[length - 1]].
        /// </summary>
        private int Intern(TypeReferenceKind kind, int[] payload, int length)
        {
            if (_scratch.Length < length + 1)
            {
                _scratch = new int[Math.Max(_scratch.Length * 2, length + 1)];
            }

            _scratch[0] = (int)kind;
            Array.Copy(payload, 0, _scratch, 1, length);
            return _tuples.Intern(_scratch, length + 1);
        }

        private int[] Rent(int length)
        {
            if (_payload.Length < length)
            {
                _payload = new int[Math.Max(_payload.Length * 2, length)];
            }

            return _payload;
        }

        /// <summary>
        /// The innermost element type, following Mono.Cecil's <c>GetElementType()</c>: strips
        /// arrays, by-reference, pointer, pinned, modifier and generic-instance wrappers.
        /// Function pointers and generic parameters are their own element type.
        /// </summary>
        public int InnermostElement(int typeReference)
        {
            while (true)
            {
                switch (Kind(typeReference))
                {
                    case TypeReferenceKind.GenericInstance:
                    case TypeReferenceKind.SzArray:
                    case TypeReferenceKind.Array:
                    case TypeReferenceKind.ByReference:
                    case TypeReferenceKind.Pointer:
                    case TypeReferenceKind.Pinned:
                    case TypeReferenceKind.RequiredModifier:
                    case TypeReferenceKind.OptionalModifier:
                        typeReference = ElementType(typeReference);
                        break;
                    default:
                        return typeReference;
                }
            }
        }

        /// <summary>
        /// Full name of a type reference in Mono.Cecil's notation, which is what ArchUnitNET
        /// has always exposed: nested types are separated by '/', generic arguments are
        /// written in angle brackets.
        /// </summary>
        public string FullName(int typeReference)
        {
            var leafName = LeafName(typeReference);
            if (leafName != null)
            {
                return leafName;
            }

            var builder = NameBuilder.Acquire();
            AppendFullName(builder, typeReference);
            return NameBuilder.Release(builder);
        }

        public void AppendFullName(StringBuilder builder, int typeReference)
        {
            switch (Kind(typeReference))
            {
                case TypeReferenceKind.GenericInstance:
                {
                    AppendFullName(builder, ElementType(typeReference));
                    builder.Append('<');
                    var count = GenericArgumentCount(typeReference);
                    for (var i = 0; i < count; i++)
                    {
                        if (i > 0)
                        {
                            builder.Append(',');
                        }

                        AppendFullName(builder, GenericArgument(typeReference, i));
                    }

                    builder.Append('>');
                    return;
                }
                case TypeReferenceKind.SzArray:
                    AppendFullName(builder, ElementType(typeReference));
                    builder.Append("[]");
                    return;
                case TypeReferenceKind.Array:
                    AppendFullName(builder, ElementType(typeReference));
                    AppendArrayDimensions(builder, typeReference);
                    return;
                case TypeReferenceKind.ByReference:
                    AppendFullName(builder, ElementType(typeReference));
                    builder.Append('&');
                    return;
                case TypeReferenceKind.Pointer:
                    AppendFullName(builder, ElementType(typeReference));
                    builder.Append('*');
                    return;
                case TypeReferenceKind.Pinned:
                    AppendFullName(builder, ElementType(typeReference));
                    return;
                case TypeReferenceKind.RequiredModifier:
                    AppendFullName(builder, ElementType(typeReference));
                    builder.Append(" modreq(");
                    AppendFullName(builder, ModifierType(typeReference));
                    builder.Append(')');
                    return;
                case TypeReferenceKind.OptionalModifier:
                    AppendFullName(builder, ElementType(typeReference));
                    builder.Append(" modopt(");
                    AppendFullName(builder, ModifierType(typeReference));
                    builder.Append(')');
                    return;
                case TypeReferenceKind.FunctionPointer:
                {
                    builder.Append("method ");
                    AppendFullName(builder, FunctionPointerReturnType(typeReference));
                    builder.Append(" *(");
                    var required = FunctionPointerRequiredParameterCount(typeReference);
                    var count = FunctionPointerParameterCount(typeReference);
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

                        AppendFullName(builder, FunctionPointerParameter(typeReference, i));
                    }

                    builder.Append(')');
                    return;
                }
                default:
                    builder.Append(LeafName(typeReference));
                    return;
            }
        }

        private void AppendArrayDimensions(StringBuilder builder, int typeReference)
        {
            var rank = ArrayRank(typeReference);
            var sizeCount = Arg(typeReference, 2);
            var lowerBoundCount = Arg(typeReference, 3 + sizeCount);
            if (rank == 1 && sizeCount == 0 && lowerBoundCount == 0)
            {
                builder.Append("[]");
                return;
            }

            builder.Append('[');
            for (var i = 0; i < rank; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                // A dimension is written as "lower...upper" if it has a lower bound; the upper
                // bound is only known if the dimension also has a size.
                if (i >= lowerBoundCount)
                {
                    continue;
                }

                var lowerBound = Arg(typeReference, 4 + sizeCount + i);
                builder.Append(lowerBound);
                builder.Append("...");
                if (i < sizeCount)
                {
                    builder.Append(lowerBound + Arg(typeReference, 3 + i) - 1);
                }
            }

            builder.Append(']');
        }

        /// <summary>Rank of an array type reference.</summary>
        public int ArrayRank(int typeReference)
        {
            return Kind(typeReference) == TypeReferenceKind.SzArray ? 1 : Arg(typeReference, 1);
        }

        public bool IsArray(int typeReference)
        {
            var kind = Kind(typeReference);
            return kind == TypeReferenceKind.SzArray || kind == TypeReferenceKind.Array;
        }

        /// <summary>The payload element at the index; see <see cref="TypeReferenceKind"/>.</summary>
        private int Arg(int typeReference, int index) => _tuples[typeReference, index + 1];

        /// <summary>The number of payload elements (not counting the kind).</summary>
        private int ArgCount(int typeReference) => _tuples.Length(typeReference) - 1;
    }
}
