using System;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// The identity of an assembly file, read without loading the file as a module.
    /// </summary>
    internal sealed class AssemblyFileInfo
    {
        public AssemblyFileInfo(
            string name,
            string fullName,
            Version version,
            bool isReferenceAssembly
        )
        {
            Name = name;
            FullName = fullName;
            Version = version;
            IsReferenceAssembly = isReferenceAssembly;
        }

        public string Name { get; }
        public string FullName { get; }
        public Version Version { get; }
        public bool IsReferenceAssembly { get; }
    }
}
