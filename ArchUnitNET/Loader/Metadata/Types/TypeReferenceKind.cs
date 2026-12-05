namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Shape of a type reference in the <see cref="TypeReferenceTable"/>. The layouts in
    /// brackets are how the table stores them; only the table reads and writes them, the
    /// rest of the loader uses its accessors.
    /// </summary>
    internal enum TypeReferenceKind
    {
        /// <summary>[Definition, typeId]: a type definition of a loaded module.</summary>
        Definition = 1,

        /// <summary>[Unresolved, unresolvedTypeId]: a type whose assembly is not available.</summary>
        Unresolved,

        /// <summary>[GenericInstance, elementReference, arg0, ...]</summary>
        GenericInstance,

        /// <summary>[SzArray, elementReference]</summary>
        SzArray,

        /// <summary>[Array, elementReference, rank, sizeCount, sizes..., lowerBoundCount, lowerBounds...]</summary>
        Array,

        /// <summary>[ByReference, elementReference]</summary>
        ByReference,

        /// <summary>[Pointer, elementReference]</summary>
        Pointer,

        /// <summary>[Pinned, elementReference]</summary>
        Pinned,

        /// <summary>[RequiredModifier, modifierReference, elementReference]</summary>
        RequiredModifier,

        /// <summary>[OptionalModifier, modifierReference, elementReference]</summary>
        OptionalModifier,

        /// <summary>
        /// [FunctionPointer, signatureHeader, requiredParameterCount, returnTypeReference, param0, ...]:
        /// the raw signature header holds the calling convention, so that
        /// <c>delegate*&lt;void&gt;</c> and <c>delegate* unmanaged&lt;void&gt;</c> differ.
        /// </summary>
        FunctionPointer,

        /// <summary>[TypeParameter, ownerTypeId, index]: generic parameter of a type definition.</summary>
        TypeParameter,

        /// <summary>[MethodParameter, ownerMethodId, index]: generic parameter of a method definition.</summary>
        MethodParameter,

        /// <summary>[UnboundTypeParameter, index]: positional type parameter without known owner (!0).</summary>
        UnboundTypeParameter,

        /// <summary>[UnboundMethodParameter, index]: positional method parameter without known owner (!!0).</summary>
        UnboundMethodParameter,
    }
}
