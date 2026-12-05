namespace ArchUnitNET.Loader.Metadata.Il
{
    /// <summary>What the id of a <see cref="BodyOperand"/> denotes.</summary>
    internal enum BodyOperandKind : byte
    {
        /// <summary>A <see cref="BodyOperand.TypeReference"/>.</summary>
        Type,

        /// <summary>A <see cref="BodyOperand.FieldAccess"/>.</summary>
        Field,

        /// <summary>A <see cref="BodyOperand.CallTarget"/>.</summary>
        Method,
    }
}
