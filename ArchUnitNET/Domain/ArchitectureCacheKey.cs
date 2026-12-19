using System;
using System.Collections.Generic;
using System.Linq;
using ArchUnitNET.Domain.Extensions;

namespace ArchUnitNET.Domain
{
    /// <summary>
    /// Identifies a cached <see cref="Architecture"/> by the set of loaded modules (by name
    /// and build), their namespace filters, whether rule evaluation caching is disabled, and
    /// the builds the assembly references were resolved to while the architecture was built.
    /// Two keys are equal when they represent the same combination of modules, filters,
    /// and caching flag, regardless of insertion order, and their references were resolved
    /// alike.
    /// </summary>
    public class ArchitectureCacheKey : IEquatable<ArchitectureCacheKey>
    {
        private readonly SortedSet<(
            string moduleName,
            Guid moduleVersionId,
            string filter
        )> _architectureCacheKey = new SortedSet<(
            string moduleName,
            Guid moduleVersionId,
            string filter
        )>(new ArchitectureCacheKeyComparer());

        private readonly List<(
            string ReferenceFullName,
            Guid ModuleVersionId
        )> _resolvedReferences = new List<(string ReferenceFullName, Guid ModuleVersionId)>();

        private bool _ruleEvaluationCacheDisabled;

        /// <summary>
        /// The assembly references that were resolved by searching for their files while the
        /// architecture was built, in the order they were resolved, with the module version
        /// id of the module found (<see cref="Guid.Empty"/> if none was found).
        /// </summary>
        internal IReadOnlyList<(
            string ReferenceFullName,
            Guid ModuleVersionId
        )> ResolvedReferences => _resolvedReferences;

        public bool Equals(ArchitectureCacheKey other)
        {
            return HasSameModules(other)
                && _resolvedReferences.SequenceEqual(other._resolvedReferences);
        }

        /// <summary>
        /// Whether the other key represents the same combination of modules, filters and
        /// caching flag, however their references were resolved.
        /// </summary>
        internal bool HasSameModules(ArchitectureCacheKey other)
        {
            return other != null
                && _ruleEvaluationCacheDisabled == other._ruleEvaluationCacheDisabled
                && _architectureCacheKey.SequenceEqual(other._architectureCacheKey);
        }

        /// <summary>
        /// Adds a module and optional namespace filter to this key.
        /// </summary>
        /// <param name="moduleName">The name of the loaded module.</param>
        /// <param name="filter">
        /// The namespace filter applied when loading, or <c>null</c> if no filter was used.
        /// </param>
        public void Add(string moduleName, string filter)
        {
            Add(moduleName, Guid.Empty, filter);
        }

        /// <summary>
        /// Adds a build of a module and optional namespace filter to this key. Different
        /// builds of a module, e.g. its Debug and Release builds, have the same name but
        /// different module version ids.
        /// </summary>
        /// <param name="moduleName">The name of the loaded module.</param>
        /// <param name="moduleVersionId">
        /// The module version id (MVID) of the loaded module, which identifies its build.
        /// </param>
        /// <param name="filter">
        /// The namespace filter applied when loading, or <c>null</c> if no filter was used.
        /// </param>
        public void Add(string moduleName, Guid moduleVersionId, string filter)
        {
            _architectureCacheKey.Add((moduleName, moduleVersionId, filter));
        }

        /// <summary>
        /// Adds an assembly reference that was resolved by searching while the architecture
        /// was built (see <see cref="ResolvedReferences"/>). An architecture whose references
        /// resolve to other builds, or no longer or only now resolve, is cached separately.
        /// </summary>
        internal void AddResolvedReference(string referenceFullName, Guid moduleVersionId)
        {
            _resolvedReferences.Add((referenceFullName, moduleVersionId));
        }

        /// <summary>
        /// Marks this key as representing an architecture with rule evaluation caching disabled.
        /// Architectures with caching disabled are stored separately in the cache.
        /// </summary>
        public void SetRuleEvaluationCacheDisabled()
        {
            _ruleEvaluationCacheDisabled = true;
        }

        public override bool Equals(object obj)
        {
            if (ReferenceEquals(null, obj))
            {
                return false;
            }

            if (ReferenceEquals(this, obj))
            {
                return true;
            }

            return obj.GetType() == GetType() && Equals((ArchitectureCacheKey)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hashCode = 397;
                _architectureCacheKey.ForEach(tuple =>
                {
                    hashCode = (hashCode * 131) ^ tuple.GetHashCode();
                });
                hashCode = (hashCode * 131) ^ _ruleEvaluationCacheDisabled.GetHashCode();
                foreach (var resolvedReference in _resolvedReferences)
                {
                    hashCode = (hashCode * 131) ^ resolvedReference.GetHashCode();
                }

                return hashCode;
            }
        }
    }

    internal class ArchitectureCacheKeyComparer
        : IComparer<(string moduleName, Guid moduleVersionId, string filter)>
    {
        public int Compare(
            (string moduleName, Guid moduleVersionId, string filter) x,
            (string moduleName, Guid moduleVersionId, string filter) y
        )
        {
            var moduleNameComparison = string.Compare(
                x.moduleName,
                y.moduleName,
                StringComparison.Ordinal
            );
            if (moduleNameComparison != 0)
            {
                return moduleNameComparison;
            }

            var moduleVersionIdComparison = x.moduleVersionId.CompareTo(y.moduleVersionId);
            return moduleVersionIdComparison != 0
                ? moduleVersionIdComparison
                : string.Compare(x.filter, y.filter, StringComparison.Ordinal);
        }
    }
}
