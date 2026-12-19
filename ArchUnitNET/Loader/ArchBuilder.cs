using System;
using System.Collections.Generic;
using System.Linq;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// Internal builder that constructs an <see cref="Architecture"/> from loaded modules.
    /// Coordinates type discovery, type loading (via <see cref="TypeLoader"/>), and
    /// architecture assembly. Manages the <see cref="ArchitectureCache"/> lookup and supports
    /// disabling rule-evaluation caching.
    /// </summary>
    internal class ArchBuilder
    {
        private readonly ArchitectureCache _architectureCache;
        private readonly ArchitectureCacheKey _architectureCacheKey;
        private readonly MetadataStore _metadata;
        private readonly DomainResolver _domainResolver;
        private readonly AttributeLoader _attributeLoader;
        private readonly TypeLoader _typeLoader;

        /// <summary>
        /// Modules whose types are to be loaded, with their optional namespace filter, in
        /// the order they were registered via <see cref="LoadTypesForModule"/>.
        /// </summary>
        private readonly List<(int ModuleId, string NamespaceFilter)> _modulesToLoad =
            new List<(int ModuleId, string NamespaceFilter)>();

        /// <summary>
        /// Assemblies paired with their module ids, registered via <see cref="AddAssembly"/>.
        /// Keyed by assembly full name for deduplication. Used to load the assembly
        /// attributes.
        /// </summary>
        private readonly Dictionary<string, (Assembly Assembly, int ModuleId)> _assemblyData =
            new Dictionary<string, (Assembly Assembly, int ModuleId)>();

        public ArchBuilder(MetadataStore metadata)
        {
            _metadata = metadata;
            _domainResolver = new DomainResolver(metadata);
            _attributeLoader = new AttributeLoader(metadata, _domainResolver);
            _typeLoader = new TypeLoader(metadata, _domainResolver, _attributeLoader);
            _architectureCacheKey = new ArchitectureCacheKey();
            _architectureCache = ArchitectureCache.Instance;
        }

        /// <summary>
        /// Registers an assembly for attribute collection during <see cref="ProcessTypes"/>.
        /// Skips assemblies that have already been registered.
        /// </summary>
        public void AddAssembly(int moduleId, bool isOnlyReferenced)
        {
            var modules = _metadata.Modules;
            var assemblyFullName = modules.AssemblyFullName(moduleId);
            if (_assemblyData.ContainsKey(assemblyFullName))
            {
                return;
            }

            var references = modules
                .AssemblyReferences(moduleId)
                .Select(reference => reference.Name)
                .ToList();

            var assembly = _domainResolver.GetOrCreateAssembly(
                modules.AssemblyName(moduleId),
                assemblyFullName,
                isOnlyReferenced,
                references
            );
            _assemblyData.Add(assemblyFullName, (assembly, moduleId));
        }

        /// <summary>
        /// Registers the types of the given module for loading. The types are discovered and
        /// processed when the architecture is built.
        /// </summary>
        public void LoadTypesForModule(int moduleId, string namespaceFilter)
        {
            _architectureCacheKey.Add(
                _metadata.Modules.ModuleName(moduleId),
                _metadata.Modules.Mvid(moduleId),
                namespaceFilter
            );
            _modulesToLoad.Add((moduleId, namespaceFilter));
        }

        /// <summary>
        /// Builds the <see cref="Architecture"/> from all loaded modules. Returns a cached
        /// instance when available (unless <paramref name="skipArchitectureCache"/> is set).
        /// </summary>
        public Architecture Build(bool skipRuleEvaluationCache, bool skipArchitectureCache)
        {
            if (skipRuleEvaluationCache)
            {
                _architectureCacheKey.SetRuleEvaluationCacheDisabled();
            }

            if (!skipArchitectureCache)
            {
                var architecture = TryGetCachedArchitecture();
                if (architecture != null)
                {
                    return architecture;
                }
            }

            ProcessTypes(DiscoverTypes());

            var allTypes = _domainResolver
                .Types.Where(type => !type.IsCompilerGenerated)
                .Distinct()
                .ToList();
            var types = allTypes
                .Where(type => !type.IsStub && !(type is GenericParameter))
                .ToList();
            var genericParameters = allTypes.OfType<GenericParameter>().ToList();
            var referencedTypes = allTypes
                .Where(type => type.IsStub && !(type is GenericParameter))
                .ToList();
            var namespaces = _domainResolver.Namespaces.Where(ns => ns.Types.Any());
            var newArchitecture = new Architecture(
                _domainResolver.Assemblies,
                namespaces,
                types,
                genericParameters,
                referencedTypes,
                !skipRuleEvaluationCache
            );

            if (!skipArchitectureCache)
            {
                foreach (var (referenceFullName, moduleVersionId) in _metadata.SearchedReferences)
                {
                    _architectureCacheKey.AddResolvedReference(referenceFullName, moduleVersionId);
                }

                _architectureCache.Add(_architectureCacheKey, newArchitecture);
            }

            return newArchitecture;
        }

        /// <summary>
        /// Returns a cached architecture of the same modules whose assembly references
        /// resolve to the same builds as when it was built, or null. The references are
        /// resolved again in the order they were resolved then, as the modules found
        /// before can decide which module a reference resolves to.
        /// </summary>
        private Architecture TryGetCachedArchitecture()
        {
            foreach (
                var key in _architectureCache.KeysWithSameModules(_architectureCacheKey).ToList()
            )
            {
                if (ResolvesAsBefore(key))
                {
                    return _architectureCache.TryGetArchitecture(key);
                }
            }

            return null;
        }

        private bool ResolvesAsBefore(ArchitectureCacheKey key)
        {
            foreach (var (referenceFullName, moduleVersionId) in key.ResolvedReferences)
            {
                var moduleId = _metadata.Resolve(referenceFullName);
                var resolvedModuleVersionId =
                    moduleId < 0 ? Guid.Empty : _metadata.Modules.Mvid(moduleId);
                if (resolvedModuleVersionId != moduleVersionId)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Determines the types to load from the registered modules and creates their domain
        /// types. Filters out compiler-generated types, code-coverage instrumentation types,
        /// nullable context attributes, and types outside the optional namespace filter.
        /// </summary>
        private List<(ITypeInstance<IType> TypeInstance, TypeDefinitionId TypeId)> DiscoverTypes()
        {
            // First determine all types to load, then create them: a type that is created
            // while it is not yet known to be loaded would become a stub.
            var typeIds = new List<TypeDefinitionId>();
            // A module can be registered more than once, e.g. with different namespace filters.
            var discoveredTypes = new HashSet<TypeDefinitionId>();
            foreach (var (moduleId, namespaceFilter) in _modulesToLoad)
            {
                foreach (
                    var typeId in _metadata.Types.GetLoadableTypeIds(moduleId, namespaceFilter)
                )
                {
                    if (
                        discoveredTypes.Add(typeId)
                        && !_metadata.Types.IsCompilerGeneratedDefinition(typeId)
                    )
                    {
                        _domainResolver.MarkAsLoaded(typeId);
                        typeIds.Add(typeId);
                    }
                }
            }

            var typesToProcess = new List<(
                ITypeInstance<IType> TypeInstance,
                TypeDefinitionId TypeId
            )>(typeIds.Count);
            foreach (var typeId in typeIds)
            {
                typesToProcess.Add(
                    (
                        _domainResolver.GetTypeInstance(
                            _metadata.Types.DefinitionReference(typeId)
                        ),
                        typeId
                    )
                );
            }

            return typesToProcess;
        }

        /// <summary>
        /// Loads the assembly attributes and the contents of every discovered type from the
        /// metadata (see <see cref="TypeLoader"/>), then adds the dependencies derived from
        /// them (see <see cref="DerivedDependencies"/>).
        /// </summary>
        private void ProcessTypes(
            List<(ITypeInstance<IType> TypeInstance, TypeDefinitionId TypeId)> typesToProcess
        )
        {
            foreach (var entry in _assemblyData.Values.ToList())
            {
                _attributeLoader.LoadAssemblyAttributes(entry.Assembly, entry.ModuleId);
            }

            foreach (var (typeInstance, typeId) in typesToProcess)
            {
                _typeLoader.Load(typeInstance, typeId);
            }

            foreach (var (typeInstance, _) in typesToProcess)
            {
                DerivedDependencies.Add(typeInstance.Type);
            }
        }
    }
}
