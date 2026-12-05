using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Exceptions;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Modules;
using static System.IO.SearchOption;
using Assembly = System.Reflection.Assembly;

namespace ArchUnitNET.Loader
{
    public class ArchLoader
    {
        private bool _skipRuleEvaluationCache;
        private bool _skipArchitectureCache;
        private readonly List<LoadInstruction> _loadInstructions = new List<LoadInstruction>();

        // ---------------------------------------------------------------------------
        // LoadInstruction hierarchy — replaces the old tagged-union struct
        // ---------------------------------------------------------------------------

        private abstract class LoadInstruction
        {
            public bool IncludeDependencies { get; }
            public bool Recursive { get; }

            protected LoadInstruction(bool includeDependencies, bool recursive)
            {
                IncludeDependencies = includeDependencies;
                Recursive = recursive;
            }
        }

        private sealed class FileLoadInstruction : LoadInstruction
        {
            public string FileName { get; }
            public string NamespaceFilter { get; }
            public FilterFunc FilterFunc { get; }

            public FileLoadInstruction(
                string fileName,
                string namespaceFilter,
                bool includeDependencies,
                bool recursive,
                FilterFunc filterFunc = null
            )
                : base(includeDependencies, recursive)
            {
                FileName = fileName;
                NamespaceFilter = namespaceFilter;
                FilterFunc = filterFunc;
            }
        }

        private sealed class DirectoryLoadInstruction : LoadInstruction
        {
            public string Directory { get; }
            public string DirectoryFilter { get; }
            public SearchOption SearchOption { get; }

            public DirectoryLoadInstruction(
                string directory,
                string directoryFilter,
                SearchOption searchOption,
                bool includeDependencies,
                bool recursive
            )
                : base(includeDependencies, recursive)
            {
                Directory = directory;
                DirectoryFilter = directoryFilter;
                SearchOption = searchOption;
            }
        }

        // ---------------------------------------------------------------------------
        // Cache configuration
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Configures this loader to disable rule evaluation caching in the built architecture.
        /// Each call to <see cref="Architecture.GetOrCreateObjects{T}"/> will invoke the providing
        /// function directly instead of returning a cached result.
        /// </summary>
        /// <returns>This loader instance for method chaining.</returns>
        public ArchLoader WithoutRuleEvaluationCache()
        {
            _skipRuleEvaluationCache = true;
            return this;
        }

        /// <summary>
        /// Configures this loader to skip the global <see cref="ArchitectureCache"/> when
        /// building the architecture. Each call to <see cref="Build"/> will create a fresh
        /// architecture instance instead of returning a cached one.
        /// </summary>
        /// <returns>This loader instance for method chaining.</returns>
        public ArchLoader WithoutArchitectureCache()
        {
            _skipArchitectureCache = true;
            return this;
        }

        // ---------------------------------------------------------------------------
        // Build
        // ---------------------------------------------------------------------------

        public Architecture Build()
        {
            // The metadata keeps the assembly files open; they are closed again as soon as the
            // architecture is built, so that no file stays locked.
            using (var metadata = new MetadataStore())
            {
                // All requested files are opened before any reference is resolved, so that a
                // reference resolves to a requested assembly whenever there is one, no matter
                // in which order the files were requested.
                var requestedModules = new List<RequestedModule>();
                foreach (var instruction in _loadInstructions)
                {
                    if (instruction is DirectoryLoadInstruction dir)
                    {
                        OpenFiles(metadata, dir, requestedModules);
                    }
                    else
                    {
                        OpenFile(metadata, (FileLoadInstruction)instruction, requestedModules);
                    }
                }

                var archBuilder = new ArchBuilder(metadata);
                foreach (var requestedModule in requestedModules)
                {
                    AddModule(metadata, archBuilder, requestedModule);
                }

                return archBuilder.Build(_skipRuleEvaluationCache, _skipArchitectureCache);
            }
        }

        // ---------------------------------------------------------------------------
        // Instruction processing
        // ---------------------------------------------------------------------------

        private sealed class RequestedModule
        {
            public RequestedModule(int moduleId, LoadInstruction instruction)
            {
                ModuleId = moduleId;
                Instruction = instruction;
            }

            public int ModuleId { get; }
            public LoadInstruction Instruction { get; }
        }

        private static void OpenFiles(
            MetadataStore metadata,
            DirectoryLoadInstruction instruction,
            List<RequestedModule> requestedModules
        )
        {
            var path = Path.GetFullPath(instruction.Directory);
            metadata.AddSearchDirectory(path, true);
            var files = System.IO.Directory.GetFiles(
                path,
                instruction.DirectoryFilter,
                instruction.SearchOption
            );
            foreach (var file in files)
            {
                // Reference assemblies (e.g. in obj/ref) are other builds of the assemblies
                // in the output directories, without method bodies.
                if (metadata.IsLoadableAssembly(file))
                {
                    requestedModules.Add(
                        new RequestedModule(LoadFile(metadata, file), instruction)
                    );
                }
            }
        }

        private static void OpenFile(
            MetadataStore metadata,
            FileLoadInstruction instruction,
            List<RequestedModule> requestedModules
        )
        {
            var path = Path.GetFullPath(instruction.FileName);
            metadata.AddSearchDirectory(Path.GetDirectoryName(path), false);
            try
            {
                requestedModules.Add(new RequestedModule(LoadFile(metadata, path), instruction));
            }
            catch (BadImageFormatException)
            {
                // invalid file format of DLL or executable, therefore ignored
            }
        }

        // ---------------------------------------------------------------------------
        // Public loading API
        // ---------------------------------------------------------------------------

        public ArchLoader LoadAssemblies(params Assembly[] assemblies)
        {
            foreach (var assembly in new HashSet<Assembly>(assemblies))
            {
                _loadInstructions.Add(
                    new FileLoadInstruction(assembly.Location, null, false, false)
                );
            }
            return this;
        }

        public ArchLoader LoadAssembly(Assembly assembly) => LoadAssemblies(assembly);

        public ArchLoader LoadAssembliesIncludingDependencies(params Assembly[] assemblies) =>
            LoadAssembliesIncludingDependencies(assemblies, false);

        public ArchLoader LoadAssembliesIncludingDependencies(
            IEnumerable<Assembly> assemblies,
            bool recursive
        )
        {
            foreach (var assembly in new HashSet<Assembly>(assemblies))
            {
                _loadInstructions.Add(
                    new FileLoadInstruction(assembly.Location, null, true, recursive)
                );
            }
            return this;
        }

        public ArchLoader LoadAssemblyIncludingDependencies(
            Assembly assembly,
            bool recursive = false
        ) => LoadAssembliesIncludingDependencies(new[] { assembly }, recursive);

        public ArchLoader LoadNamespacesWithinAssembly(Assembly assembly, params string[] namespc)
        {
            foreach (var nameSpace in new HashSet<string>(namespc))
            {
                _loadInstructions.Add(
                    new FileLoadInstruction(assembly.Location, nameSpace, false, false)
                );
            }
            return this;
        }

        /// <summary>
        /// Loads assemblies from dependency tree with user-defined filtration logic
        /// </summary>
        /// <param name="assemblies">Assemblies to start traversal from</param>
        /// <param name="filterFunc">Delegate to control loading and traversal logic</param>
        /// <returns></returns>
        public ArchLoader LoadAssembliesRecursively(
            IEnumerable<Assembly> assemblies,
            FilterFunc filterFunc
        )
        {
            foreach (var assembly in assemblies)
            {
                _loadInstructions.Add(
                    new FileLoadInstruction(assembly.Location, null, true, true, filterFunc)
                );
            }
            return this;
        }

        public ArchLoader LoadFilteredDirectory(
            string directory,
            string filter,
            SearchOption searchOption = TopDirectoryOnly
        )
        {
            _loadInstructions.Add(
                new DirectoryLoadInstruction(directory, filter, searchOption, false, false)
            );
            return this;
        }

        public ArchLoader LoadFilteredDirectoryIncludingDependencies(
            string directory,
            string filter,
            bool recursive = false,
            SearchOption searchOption = TopDirectoryOnly
        )
        {
            _loadInstructions.Add(
                new DirectoryLoadInstruction(directory, filter, searchOption, true, recursive)
            );
            return this;
        }

        // ---------------------------------------------------------------------------
        // Core module loading
        // ---------------------------------------------------------------------------

        private static void AddModule(
            MetadataStore metadata,
            ArchBuilder archBuilder,
            RequestedModule requestedModule
        )
        {
            var modules = metadata.Modules;
            var moduleId = requestedModule.ModuleId;
            var instruction = requestedModule.Instruction;
            var fileInstruction = instruction as FileLoadInstruction;
            var processedAssemblies = new HashSet<string> { modules.AssemblyFullName(moduleId) };
            var resolvedModuleIds = new List<int>();
            archBuilder.AddAssembly(moduleId, false);
            if (instruction.IncludeDependencies)
            {
                foreach (var assemblyReference in modules.AssemblyReferences(moduleId))
                {
                    if (instruction.Recursive)
                    {
                        AddReferencedAssembliesRecursively(
                            metadata,
                            archBuilder,
                            assemblyReference,
                            processedAssemblies,
                            resolvedModuleIds,
                            fileInstruction?.FilterFunc
                        );
                    }
                    else
                    {
                        var referencedModuleId = metadata.Resolve(assemblyReference);
                        if (referencedModuleId < 0)
                        {
                            //Failed to resolve assembly, skip it
                            continue;
                        }

                        archBuilder.AddAssembly(referencedModuleId, false);
                        resolvedModuleIds.Add(referencedModuleId);
                    }
                }
            }

            archBuilder.LoadTypesForModule(moduleId, fileInstruction?.NamespaceFilter);
            foreach (var resolvedModuleId in resolvedModuleIds)
            {
                archBuilder.LoadTypesForModule(resolvedModuleId, null);
            }
        }

        private static int LoadFile(MetadataStore metadata, string fileName)
        {
            try
            {
                return metadata.Load(fileName);
            }
            catch (AmbiguousModuleException e)
            {
                throw new AmbiguousAssemblyException(
                    $"The files \"{e.LoadedPath}\" and \"{e.Path}\" are different builds "
                        + $"of the assembly \"{e.AssemblyFullName}\". Only one build of "
                        + "an assembly can be loaded into an architecture. Make sure that only "
                        + "one of these files is loaded, for example by narrowing the directory "
                        + "or file filter to the output of a single configuration and target "
                        + "framework, or by removing outdated build outputs."
                );
            }
        }

        private static void AddReferencedAssembliesRecursively(
            MetadataStore metadata,
            ArchBuilder archBuilder,
            AssemblyReferenceData currentAssemblyReference,
            ICollection<string> processedAssemblies,
            List<int> resolvedModuleIds,
            FilterFunc filterFunc
        )
        {
            if (processedAssemblies.Contains(currentAssemblyReference.FullName))
            {
                return;
            }

            processedAssemblies.Add(currentAssemblyReference.FullName);
            var modules = metadata.Modules;
            var referencedModuleId = metadata.Resolve(currentAssemblyReference);
            if (referencedModuleId < 0)
            {
                //Failed to resolve assembly, skip it
                return;
            }

            var filterResult = filterFunc?.Invoke(CreateCandidate(modules, referencedModuleId));
            if (filterResult?.LoadThisAssembly != false)
            {
                archBuilder.AddAssembly(referencedModuleId, false);
                resolvedModuleIds.Add(referencedModuleId);
            }

            if (filterResult?.TraverseDependencies == false)
            {
                return;
            }

            foreach (var reference in modules.AssemblyReferences(referencedModuleId))
            {
                AddReferencedAssembliesRecursively(
                    metadata,
                    archBuilder,
                    reference,
                    processedAssemblies,
                    resolvedModuleIds,
                    filterFunc
                );
            }
        }

        private static AssemblyCandidate CreateCandidate(ModuleCatalog modules, int moduleId)
        {
            var publicKeyToken = new StringBuilder(16);
            foreach (var b in modules.AssemblyPublicKeyToken(moduleId))
            {
                publicKeyToken.Append(b.ToString("x2"));
            }

            return new AssemblyCandidate(
                modules.AssemblyName(moduleId),
                modules.AssemblyFullName(moduleId),
                modules.AssemblyVersion(moduleId),
                modules.AssemblyCulture(moduleId),
                publicKeyToken.ToString(),
                modules.FilePath(moduleId)
            );
        }
    }
}
