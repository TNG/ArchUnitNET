using System;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// Thrown when a file is a different build (same identity, different module version id)
    /// of an assembly that is already loaded.
    /// </summary>
    internal sealed class AmbiguousModuleException : Exception
    {
        public AmbiguousModuleException(string loadedPath, string path, string assemblyFullName)
            : base(
                $"The files \"{loadedPath}\" and \"{path}\" are different builds of the assembly \"{assemblyFullName}\"."
            )
        {
            LoadedPath = loadedPath;
            Path = path;
            AssemblyFullName = assemblyFullName;
        }

        /// <summary>The file of the build that is already loaded.</summary>
        public string LoadedPath { get; }

        /// <summary>The file of the other build.</summary>
        public string Path { get; }

        public string AssemblyFullName { get; }
    }
}
