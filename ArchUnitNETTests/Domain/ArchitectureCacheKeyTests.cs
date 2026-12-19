using System;
using ArchUnitNET.Domain;
using ArchUnitNETTests.Domain.Dependencies.Attributes;
using ArchUnitNETTests.Domain.Dependencies.Members;
using Xunit;

namespace ArchUnitNETTests.Domain
{
    public class ArchitectureCacheKeyTests
    {
        public ArchitectureCacheKeyTests()
        {
            _baseClassModuleName = typeof(BaseClass).Assembly.ManifestModule.ScopeName;

            _architectureCacheTestsClassModuleName = typeof(ArchitectureCacheTests)
                .Assembly
                .ManifestModule
                .ScopeName;

            _memberDependencyTests = typeof(BodyTypeMemberDependencyTests).Namespace;
            _attributeDependencyTests = typeof(AttributeDependencyTests).Namespace;
            _architectureCacheKey = new ArchitectureCacheKey();
            _duplicateArchitectureCacheKey = new ArchitectureCacheKey();
        }

        private readonly string _baseClassModuleName;
        private readonly string _architectureCacheTestsClassModuleName;
        private readonly string _memberDependencyTests;
        private readonly string _attributeDependencyTests;
        private readonly ArchitectureCacheKey _architectureCacheKey;
        private readonly ArchitectureCacheKey _duplicateArchitectureCacheKey;

        [Fact]
        public void ArchitectureCacheKeyContentEquivalentsAreEqual()
        {
            object contentEquivalent = new ArchitectureCacheKey();
            Assert.True(_architectureCacheKey.Equals(contentEquivalent));
        }

        [Fact]
        public void ArchitectureCacheKeyDoesNotEqualNull()
        {
            Assert.False(_architectureCacheKey.Equals((object)null));
        }

        [Fact]
        public void ArchitectureCacheKeyIsEqualToItself()
        {
            Assert.True(_architectureCacheKey.Equals(_architectureCacheKey));
        }

        [Fact]
        public void DifferentBuildsOfAModuleAreNotEqual()
        {
            _architectureCacheKey.Add(_baseClassModuleName, Guid.NewGuid(), null);
            _duplicateArchitectureCacheKey.Add(_baseClassModuleName, Guid.NewGuid(), null);

            Assert.NotEqual(_architectureCacheKey, _duplicateArchitectureCacheKey);
        }

        [Fact]
        public void SameBuildOfAModuleIsEqual()
        {
            var moduleVersionId = Guid.NewGuid();
            _architectureCacheKey.Add(_baseClassModuleName, moduleVersionId, null);
            _duplicateArchitectureCacheKey.Add(_baseClassModuleName, moduleVersionId, null);

            Assert.Equal(_architectureCacheKey, _duplicateArchitectureCacheKey);
            Assert.Equal(
                _architectureCacheKey.GetHashCode(),
                _duplicateArchitectureCacheKey.GetHashCode()
            );
        }

        [Fact]
        public void KeysOfDifferentlyResolvedReferencesAreNotEqual()
        {
            const string reference =
                "Library, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null";
            _architectureCacheKey.Add(_baseClassModuleName, null);
            _architectureCacheKey.AddResolvedReference(reference, Guid.NewGuid());
            _duplicateArchitectureCacheKey.Add(_baseClassModuleName, null);
            _duplicateArchitectureCacheKey.AddResolvedReference(reference, Guid.Empty);

            Assert.NotEqual(_architectureCacheKey, _duplicateArchitectureCacheKey);
            Assert.True(_architectureCacheKey.HasSameModules(_duplicateArchitectureCacheKey));
        }

        [Fact]
        public void KeysOfAlikeResolvedReferencesAreEqual()
        {
            const string reference =
                "Library, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null";
            var moduleVersionId = Guid.NewGuid();
            _architectureCacheKey.Add(_baseClassModuleName, null);
            _architectureCacheKey.AddResolvedReference(reference, moduleVersionId);
            _duplicateArchitectureCacheKey.Add(_baseClassModuleName, null);
            _duplicateArchitectureCacheKey.AddResolvedReference(reference, moduleVersionId);

            Assert.Equal(_architectureCacheKey, _duplicateArchitectureCacheKey);
            Assert.Equal(
                _architectureCacheKey.GetHashCode(),
                _duplicateArchitectureCacheKey.GetHashCode()
            );
        }

        [Fact]
        public void DuplicateAssemblies()
        {
            _architectureCacheKey.Add(_baseClassModuleName, null);

            var duplicateCacheKey = new ArchitectureCacheKey();
            duplicateCacheKey.Add(_baseClassModuleName, null);
            duplicateCacheKey.Add(_baseClassModuleName, null);

            Assert.Equal(_architectureCacheKey, duplicateCacheKey);
        }

        [Fact]
        public void DuplicateAssembliesDifferentOrder()
        {
            _architectureCacheKey.Add(_baseClassModuleName, null);
            _architectureCacheKey.Add(_architectureCacheTestsClassModuleName, null);

            var reverseOrderCacheKey = new ArchitectureCacheKey();
            reverseOrderCacheKey.Add(_architectureCacheTestsClassModuleName, null);
            reverseOrderCacheKey.Add(_baseClassModuleName, null);

            Assert.Equal(_architectureCacheKey, reverseOrderCacheKey);
        }

        [Fact]
        public void DuplicateFilteredNamespaces()
        {
            _architectureCacheKey.Add(_baseClassModuleName, _memberDependencyTests);

            var duplicateCacheKey = new ArchitectureCacheKey();
            duplicateCacheKey.Add(_baseClassModuleName, _memberDependencyTests);
            duplicateCacheKey.Add(_baseClassModuleName, _memberDependencyTests);

            Assert.Equal(_architectureCacheKey, duplicateCacheKey);
        }

        [Fact]
        public void DuplicateNamespacesDifferentOrder()
        {
            _architectureCacheKey.Add(_baseClassModuleName, _memberDependencyTests);
            _architectureCacheKey.Add(_baseClassModuleName, _attributeDependencyTests);

            var reverseOrderCacheKey = new ArchitectureCacheKey();
            reverseOrderCacheKey.Add(_baseClassModuleName, _attributeDependencyTests);
            reverseOrderCacheKey.Add(_baseClassModuleName, _memberDependencyTests);

            Assert.Equal(_architectureCacheKey, reverseOrderCacheKey);
        }

        [Fact]
        public void SameArchitecturesProduceSameArchitectureCacheKey()
        {
            _architectureCacheKey.Add(_baseClassModuleName, null);
            _duplicateArchitectureCacheKey.Add(_baseClassModuleName, null);

            Assert.Equal(_architectureCacheKey, _duplicateArchitectureCacheKey);
        }

        [Fact]
        public void SameObjectReferenceIsSameArchitectureCacheKet()
        {
            _architectureCacheKey.Add(_baseClassModuleName, null);
            object referenceDuplicate = _architectureCacheKey;

            Assert.True(_architectureCacheKey.Equals(referenceDuplicate));
        }

        [Fact]
        public void KeysWithDifferentRuleEvaluationCacheSettingsAreNotEqual()
        {
            _architectureCacheKey.Add(_baseClassModuleName, null);
            // cache enabled (default)

            _duplicateArchitectureCacheKey.Add(_baseClassModuleName, null);
            _duplicateArchitectureCacheKey.SetRuleEvaluationCacheDisabled();

            Assert.NotEqual(_architectureCacheKey, _duplicateArchitectureCacheKey);
            Assert.NotEqual(
                _architectureCacheKey.GetHashCode(),
                _duplicateArchitectureCacheKey.GetHashCode()
            );
        }

        [Fact]
        public void KeysBothWithCacheDisabledAreEqual()
        {
            _architectureCacheKey.Add(_baseClassModuleName, null);
            _architectureCacheKey.SetRuleEvaluationCacheDisabled();

            _duplicateArchitectureCacheKey.Add(_baseClassModuleName, null);
            _duplicateArchitectureCacheKey.SetRuleEvaluationCacheDisabled();

            Assert.Equal(_architectureCacheKey, _duplicateArchitectureCacheKey);
            Assert.Equal(
                _architectureCacheKey.GetHashCode(),
                _duplicateArchitectureCacheKey.GetHashCode()
            );
        }
    }
}
