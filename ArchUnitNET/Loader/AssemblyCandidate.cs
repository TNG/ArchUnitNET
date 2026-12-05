using System;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// An assembly that is reached while loading the dependencies of assemblies recursively,
    /// for a <see cref="FilterFunc"/> to decide whether it is loaded and whether its own
    /// dependencies are followed.
    /// </summary>
    public sealed class AssemblyCandidate
    {
        internal AssemblyCandidate(
            string name,
            string fullName,
            Version version,
            string culture,
            string publicKeyToken,
            string filePath
        )
        {
            Name = name;
            FullName = fullName;
            Version = version;
            Culture = culture;
            PublicKeyToken = publicKeyToken;
            FilePath = filePath;
        }

        /// <summary>The simple name of the assembly, e.g. <c>System.Runtime</c>.</summary>
        public string Name { get; }

        /// <summary>
        /// The full name of the assembly, e.g.
        /// <c>System.Runtime, Version=8.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a</c>.
        /// </summary>
        public string FullName { get; }

        public Version Version { get; }

        /// <summary>The culture of the assembly; empty if it is culture neutral.</summary>
        public string Culture { get; }

        /// <summary>
        /// The public key token of the assembly as 16 lowercase hexadecimal digits; empty if
        /// the assembly is not signed.
        /// </summary>
        public string PublicKeyToken { get; }

        /// <summary>The full path of the assembly file.</summary>
        public string FilePath { get; }

        public override string ToString() => FullName;
    }
}
