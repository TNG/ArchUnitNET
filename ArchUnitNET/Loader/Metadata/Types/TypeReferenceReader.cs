using ArchUnitNET.Loader.Metadata.Members;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Read-only access to the structure of type references (see
    /// <see cref="TypeReferenceTable"/>): their kind, the types they consist of and their
    /// names.
    /// </summary>
    internal sealed class TypeReferenceReader
    {
        private readonly TypeReferenceTable _table;

        public TypeReferenceReader(TypeReferenceTable table)
        {
            _table = table;
        }

        public TypeReferenceKind Kind(TypeReferenceId typeReference) =>
            _table.Kind(typeReference.Value);

        /// <inheritdoc cref="TypeReferenceTable.DefinitionId"/>
        public TypeDefinitionId DefinitionId(TypeReferenceId typeReference) =>
            new TypeDefinitionId(_table.DefinitionId(typeReference.Value));

        /// <inheritdoc cref="TypeReferenceTable.UnresolvedTypeId"/>
        public int UnresolvedTypeId(TypeReferenceId typeReference) =>
            _table.UnresolvedTypeId(typeReference.Value);

        /// <inheritdoc cref="TypeReferenceTable.ElementType"/>
        public TypeReferenceId ElementType(TypeReferenceId typeReference) =>
            new TypeReferenceId(_table.ElementType(typeReference.Value));

        public int GenericArgumentCount(TypeReferenceId typeReference) =>
            _table.GenericArgumentCount(typeReference.Value);

        public TypeReferenceId GenericArgument(TypeReferenceId typeReference, int index) =>
            new TypeReferenceId(_table.GenericArgument(typeReference.Value, index));

        /// <summary>
        /// The type definition that declares a <see cref="TypeReferenceKind.TypeParameter"/>.
        /// </summary>
        public TypeDefinitionId GenericParameterOwnerType(TypeReferenceId typeReference) =>
            new TypeDefinitionId(_table.GenericParameterOwner(typeReference.Value));

        /// <summary>
        /// The method definition that declares a <see cref="TypeReferenceKind.MethodParameter"/>.
        /// </summary>
        public MethodDefinitionId GenericParameterOwnerMethod(TypeReferenceId typeReference) =>
            new MethodDefinitionId(_table.GenericParameterOwner(typeReference.Value));

        public TypeReferenceId FunctionPointerReturnType(TypeReferenceId typeReference) =>
            new TypeReferenceId(_table.FunctionPointerReturnType(typeReference.Value));

        public int FunctionPointerParameterCount(TypeReferenceId typeReference) =>
            _table.FunctionPointerParameterCount(typeReference.Value);

        public TypeReferenceId FunctionPointerParameter(TypeReferenceId typeReference, int index) =>
            new TypeReferenceId(_table.FunctionPointerParameter(typeReference.Value, index));

        /// <inheritdoc cref="TypeReferenceTable.LeafName"/>
        public string LeafName(TypeReferenceId typeReference) =>
            _table.LeafName(typeReference.Value);

        /// <inheritdoc cref="TypeReferenceTable.FullName"/>
        public string FullName(TypeReferenceId typeReference) =>
            _table.FullName(typeReference.Value);

        /// <inheritdoc cref="TypeReferenceTable.InnermostElement"/>
        public TypeReferenceId InnermostElement(TypeReferenceId typeReference) =>
            new TypeReferenceId(_table.InnermostElement(typeReference.Value));

        public bool IsArray(TypeReferenceId typeReference) => _table.IsArray(typeReference.Value);

        /// <inheritdoc cref="TypeReferenceTable.ArrayRank"/>
        public int ArrayRank(TypeReferenceId typeReference) =>
            _table.ArrayRank(typeReference.Value);
    }
}
