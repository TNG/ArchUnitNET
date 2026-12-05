using System;

namespace ArchUnitNET.Domain.Exceptions
{
    /// <summary>
    /// Thrown when different builds of the same assembly (same identity, different module
    /// version id) are loaded into one architecture.
    /// </summary>
    public class AmbiguousAssemblyException : Exception
    {
        public AmbiguousAssemblyException(string message)
            : base(message) { }
    }
}
