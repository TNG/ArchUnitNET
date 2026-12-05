using System;

namespace ArchUnitNET.Loader.Metadata.Attributes
{
    /// <summary>
    /// Thrown while decoding a custom attribute whose argument is an enum that is defined in
    /// an assembly that is not available: the size of the value is unknown then.
    /// </summary>
    internal sealed class UnknownEnumTypeException : Exception { }
}
