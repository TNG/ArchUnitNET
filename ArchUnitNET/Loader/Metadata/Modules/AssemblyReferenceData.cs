using System;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// Identity of an assembly reference as stored in the referencing module.
    /// </summary>
    internal sealed class AssemblyReferenceData
    {
        public AssemblyReferenceData(
            string name,
            string fullName,
            Version version,
            byte[] publicKeyToken,
            bool isRetargetable
        )
        {
            Name = name;
            FullName = fullName;
            Version = version;
            PublicKeyToken = publicKeyToken;
            IsRetargetable = isRetargetable;
        }

        public string Name { get; }
        public string FullName { get; }
        public Version Version { get; }
        public byte[] PublicKeyToken { get; }
        public bool IsRetargetable { get; }

        /// <summary>The module this reference was resolved to; null if not (yet) resolved.</summary>
        public ModuleData Resolved;
    }
}
