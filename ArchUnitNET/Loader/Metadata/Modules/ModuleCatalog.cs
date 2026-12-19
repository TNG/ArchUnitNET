using System;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// Answers questions about the loaded assemblies. Modules are identified by module ids
    /// (moduleId), assigned in the order the modules are loaded; they are loaded through
    /// <see cref="MetadataStore"/>.
    /// </summary>
    internal sealed class ModuleCatalog
    {
        private readonly ModuleRegistry _registry;

        public ModuleCatalog(ModuleRegistry registry)
        {
            _registry = registry;
        }

        /// <summary>Simple name of the module's assembly.</summary>
        public string AssemblyName(int moduleId) => _registry.Module(moduleId).AssemblyName;

        public string AssemblyFullName(int moduleId) => _registry.Module(moduleId).AssemblyFullName;

        public string ModuleName(int moduleId) => _registry.Module(moduleId).ModuleName;

        /// <summary>The module version id, which is unique per build of the module.</summary>
        public Guid Mvid(int moduleId) => _registry.Module(moduleId).Mvid;

        public AssemblyReferenceData[] AssemblyReferences(int moduleId) =>
            _registry.Module(moduleId).AssemblyReferences;

        public Version AssemblyVersion(int moduleId) => _registry.Module(moduleId).AssemblyVersion;

        /// <summary>The culture of the module's assembly; empty if it is culture neutral.</summary>
        public string AssemblyCulture(int moduleId) => _registry.Module(moduleId).AssemblyCulture;

        /// <summary>The public key token of the module's assembly; empty if it is not signed.</summary>
        public byte[] AssemblyPublicKeyToken(int moduleId) =>
            _registry.Module(moduleId).AssemblyPublicKeyToken;

        /// <summary>The full path of the module's file.</summary>
        public string FilePath(int moduleId) => _registry.Module(moduleId).Path;
    }
}
