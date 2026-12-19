using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Metadata;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// The loaded modules: opens assembly files, resolves assembly references to modules and
    /// maps the global ids of type, method, field and property definitions and of custom
    /// attributes to their modules. The rest of the loader reaches the modules through
    /// <see cref="MetadataStore"/> and <see cref="ModuleCatalog"/>, by module id.
    /// </summary>
    internal sealed class ModuleRegistry : IDisposable
    {
        private readonly List<ModuleData> _modules = new List<ModuleData>();
        private readonly Dictionary<string, ModuleData> _modulesByPath = new Dictionary<
            string,
            ModuleData
        >(StringComparer.Ordinal);
        private readonly Dictionary<string, ModuleData> _modulesByIdentity = new Dictionary<
            string,
            ModuleData
        >(StringComparer.Ordinal);
        private readonly Dictionary<string, ModuleData> _resolvedReferences = new Dictionary<
            string,
            ModuleData
        >(StringComparer.Ordinal);
        private readonly HashSet<string> _unresolvableReferences = new HashSet<string>(
            StringComparer.Ordinal
        );
        private readonly List<(
            string ReferenceFullName,
            Guid ModuleVersionId
        )> _searchedReferences = new List<(string ReferenceFullName, Guid ModuleVersionId)>();
        private readonly AssemblyLocator _locator = new AssemblyLocator();
        private readonly Action<ModuleData> _initializeModule;
        private int _typeCount;
        private int _methodCount;
        private int _fieldCount;
        private int _propertyCount;
        private int _attributeCount;

        /// <param name="initializeModule">Called once for every newly loaded module.</param>
        public ModuleRegistry(Action<ModuleData> initializeModule)
        {
            _initializeModule = initializeModule;
        }

        /// <summary>
        /// Adds a directory that is searched for the files of referenced assemblies before
        /// the default locations.
        /// </summary>
        public void AddSearchDirectory(string directory, bool recursive)
        {
            if (_locator.AddSearchDirectory(directory, recursive))
            {
                _unresolvableReferences.Clear();
            }
        }

        /// <summary>
        /// Whether the file can be loaded as an assembly that has method bodies, i.e. is
        /// readable and not a reference assembly.
        /// </summary>
        public bool IsLoadableAssembly(string path)
        {
            var info = _locator.GetFileInfo(path);
            return info != null && !info.IsReferenceAssembly;
        }

        /// <summary>
        /// Opens the assembly file (or returns the already opened module for that file).
        /// A copy of an assembly that is already loaded (same identity, same build) is treated
        /// as that assembly, so its types exist once. This includes an assembly that was first
        /// loaded to resolve a reference.
        /// Throws <see cref="BadImageFormatException"/> if the file is not a .NET assembly and
        /// <see cref="AmbiguousModuleException"/> if another build of the same assembly is
        /// already loaded.
        /// </summary>
        public ModuleData LoadFile(string path)
        {
            return OpenFile(path, null);
        }

        /// <summary>
        /// Opens the assembly file like <see cref="LoadFile"/>, as a candidate for the
        /// <paramref name="reference"/> if one is given. A candidate is only accepted if it
        /// contains the referenced assembly (see <see cref="IsAssemblyOf(ModuleData, AssemblyReferenceData)"/>); otherwise null
        /// is returned. If another build of the same assembly is already loaded, that module
        /// is returned for a candidate instead: a reference resolves to the module that is
        /// loaded for the referenced identity.
        /// </summary>
        private ModuleData OpenFile(string path, AssemblyReferenceData reference)
        {
            var fullPath = Path.GetFullPath(path);
            if (_modulesByPath.TryGetValue(fullPath, out var existing))
            {
                return reference == null || IsAssemblyOf(existing, reference) ? existing : null;
            }

            var module = new ModuleData(
                fullPath,
                _modules.Count,
                _typeCount,
                _methodCount,
                _fieldCount,
                _propertyCount,
                _attributeCount
            );
            if (reference != null && !IsAssemblyOf(module, reference))
            {
                module.Dispose();
                return null;
            }

            // An assembly identity maps to a single module: references to it resolve to one
            // module only, and its types must not exist twice.
            if (_modulesByIdentity.TryGetValue(module.AssemblyFullName, out var loaded))
            {
                var isSameBuild = loaded.Mvid == module.Mvid;
                module.Dispose();
                if (isSameBuild)
                {
                    _modulesByPath.Add(fullPath, loaded);
                    return loaded;
                }

                if (reference != null)
                {
                    return loaded;
                }

                throw new AmbiguousModuleException(loaded.Path, fullPath, loaded.AssemblyFullName);
            }

            try
            {
                _initializeModule(module);
            }
            catch
            {
                module.Dispose();
                throw;
            }

            _modules.Add(module);
            _modulesByPath.Add(fullPath, module);
            _modulesByIdentity.Add(module.AssemblyFullName, module);
            _typeCount += module.TypeCount;
            _methodCount += module.MethodCount;
            _fieldCount += module.FieldCount;
            _propertyCount += module.PropertyCount;
            _attributeCount += module.AttributeCount;
            return module;
        }

        /// <summary>
        /// Resolves an assembly reference to a module, accepting the referenced version or a
        /// higher one, as the runtime does. Prefers a loaded module: the one with the
        /// referenced identity, otherwise the nearest higher loaded version. Only if no such
        /// module is loaded, its file is searched; a file with the referenced identity is
        /// preferred over a higher version, and reference assemblies and files that contain
        /// another assembly are skipped. Returns null when no suitable version can be found.
        /// </summary>
        public ModuleData ResolveModule(AssemblyReferenceData reference)
        {
            if (reference.Resolved != null)
            {
                return reference.Resolved;
            }

            if (
                _modulesByIdentity.TryGetValue(reference.FullName, out var module)
                || _resolvedReferences.TryGetValue(reference.FullName, out module)
            )
            {
                return reference.Resolved = module;
            }

            if (_unresolvableReferences.Contains(reference.FullName))
            {
                return null;
            }

            module = FindLoadedVersion(reference) ?? OpenCandidate(reference);
            _searchedReferences.Add((reference.FullName, module?.Mvid ?? Guid.Empty));
            if (module == null)
            {
                _unresolvableReferences.Add(reference.FullName);
                return null;
            }

            _resolvedReferences.Add(reference.FullName, module);
            return reference.Resolved = module;
        }

        /// <summary>
        /// The references that were not resolved to a requested assembly of their identity,
        /// but by searching, in the order they were resolved. Each comes with the module
        /// version id of the module it was resolved to, or <see cref="Guid.Empty"/> if it
        /// could not be resolved. Which module a search finds depends on the search
        /// directories, the files in them and the modules loaded before.
        /// </summary>
        public IReadOnlyList<(string ReferenceFullName, Guid ModuleVersionId)> SearchedReferences =>
            _searchedReferences;

        /// <summary>
        /// The loaded module of the referenced assembly with the lowest version that is not
        /// lower than the referenced one. Like the runtime, a reference is never resolved to
        /// a lower version.
        /// </summary>
        private ModuleData FindLoadedVersion(AssemblyReferenceData reference)
        {
            ModuleData result = null;
            foreach (var module in _modules)
            {
                if (
                    string.Equals(
                        module.AssemblyName,
                        reference.Name,
                        StringComparison.OrdinalIgnoreCase
                    )
                    && module.AssemblyVersion >= reference.Version
                    && (result == null || module.AssemblyVersion < result.AssemblyVersion)
                )
                {
                    result = module;
                }
            }

            return result;
        }

        private ModuleData OpenCandidate(AssemblyReferenceData reference)
        {
            string exactMatch = null;
            string newerVersion = null;
            string otherAssembly = null;
            foreach (var candidate in _locator.FindCandidates(reference))
            {
                var info = _locator.GetFileInfo(candidate);
                if (info == null || info.IsReferenceAssembly)
                {
                    continue;
                }

                if (info.FullName == reference.FullName)
                {
                    exactMatch = candidate;
                    break;
                }

                if (!string.Equals(info.Name, reference.Name, StringComparison.OrdinalIgnoreCase))
                {
                    // A file named like the referenced assembly may contain another one.
                    // Only an alias of the referenced assembly is accepted, e.g.
                    // System.Private.CoreLib for mscorlib.
                    if (IsAssemblyOf(info.Name, reference))
                    {
                        otherAssembly = otherAssembly ?? candidate;
                    }
                }
                else if (info.Version >= reference.Version)
                {
                    newerVersion = newerVersion ?? candidate;
                }

                // A lower version of the referenced assembly is never used.
            }

            foreach (var candidate in new[] { exactMatch, newerVersion, otherAssembly })
            {
                if (candidate == null)
                {
                    continue;
                }

                try
                {
                    return OpenFile(candidate, reference);
                }
                catch (Exception e)
                    when (e is BadImageFormatException
                        || e is IOException
                        || e is UnauthorizedAccessException
                    )
                {
                    // Try the next candidate.
                }
            }

            return null;
        }

        /// <summary>
        /// Whether the module contains the referenced assembly. The candidate files are found
        /// by their file name, which need not be the name of the assembly they contain. The
        /// only other assembly accepted is the core library of .NET (Core) for mscorlib: the
        /// framework's mscorlib is a facade that forwards its types there (see
        /// <see cref="AssemblyLocator"/>).
        /// </summary>
        private static bool IsAssemblyOf(ModuleData module, AssemblyReferenceData reference)
        {
            return IsAssemblyOf(module.AssemblyName, reference);
        }

        private static bool IsAssemblyOf(string assemblyName, AssemblyReferenceData reference)
        {
            return string.Equals(assemblyName, reference.Name, StringComparison.OrdinalIgnoreCase)
                || (
                    string.Equals(reference.Name, "mscorlib", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(
                        assemblyName,
                        "System.Private.CoreLib",
                        StringComparison.OrdinalIgnoreCase
                    )
                );
        }

        /// <summary>The module with the given module id.</summary>
        public ModuleData Module(int moduleId) => _modules[moduleId];

        public ModuleData ModuleOfType(int typeId) => FindModule(typeId, m => m.TypeBase);

        public ModuleData ModuleOfMethod(int methodId) => FindModule(methodId, m => m.MethodBase);

        public ModuleData ModuleOfField(int fieldId) => FindModule(fieldId, m => m.FieldBase);

        public ModuleData ModuleOfProperty(int propertyId) =>
            FindModule(propertyId, m => m.PropertyBase);

        public ModuleData ModuleOfAttribute(int attributeId) =>
            FindModule(attributeId, m => m.AttributeBase);

        /// <summary>
        /// The module whose id range contains the id. Ids are assigned in the order the
        /// modules are loaded, so the ranges are sorted.
        /// </summary>
        private ModuleData FindModule(int id, Func<ModuleData, int> baseOf)
        {
            var low = 0;
            var high = _modules.Count - 1;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (baseOf(_modules[middle]) <= id)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return _modules[low];
        }

        public TypeDefinition GetTypeDefinition(int typeId, out ModuleData module)
        {
            module = ModuleOfType(typeId);
            return module.Reader.GetTypeDefinition(module.TypeHandle(typeId));
        }

        public MethodDefinition GetMethodDefinition(int methodId, out ModuleData module)
        {
            module = ModuleOfMethod(methodId);
            return module.Reader.GetMethodDefinition(module.MethodHandle(methodId));
        }

        public FieldDefinition GetFieldDefinition(int fieldId, out ModuleData module)
        {
            module = ModuleOfField(fieldId);
            return module.Reader.GetFieldDefinition(module.FieldHandle(fieldId));
        }

        public PropertyDefinition GetPropertyDefinition(int propertyId, out ModuleData module)
        {
            module = ModuleOfProperty(propertyId);
            return module.Reader.GetPropertyDefinition(module.PropertyHandle(propertyId));
        }

        /// <summary>Simple name of a type definition, e.g. <c>List`1</c>.</summary>
        public string TypeName(int typeId)
        {
            var definition = GetTypeDefinition(typeId, out var module);
            return module.GetString(definition.Name);
        }

        public void Dispose()
        {
            foreach (var module in _modules)
            {
                module.Dispose();
            }
        }
    }
}
