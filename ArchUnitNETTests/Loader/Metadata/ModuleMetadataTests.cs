using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Modules;
using ClassNamespace;
using Xunit;

namespace ArchUnitNETTests.Loader.Metadata
{
    /// <summary>
    /// Loading assembly files and resolving assembly references, as the metadata layer does
    /// it before any type is read.
    /// </summary>
    public sealed class ModuleMetadataTests : IDisposable
    {
        private static readonly string TestAssemblyPath = typeof(ModuleMetadataTests)
            .Assembly
            .Location;
        private static readonly string ArchUnitNetPath = typeof(Architecture).Assembly.Location;
        private static readonly string ClassAssemblyPath = typeof(RegularClass).Assembly.Location;

        private readonly MetadataStore _metadata = new MetadataStore();
        private readonly string _directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N")
        );

        public void Dispose()
        {
            _metadata.Dispose();
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Fact]
        public void ModulesHaveTheIdentityOfTheirAssembly()
        {
            var moduleId = _metadata.Load(ArchUnitNetPath);
            var expected = typeof(Architecture).Assembly.GetName();

            Assert.Equal(0, moduleId);
            Assert.Equal(expected.Name, _metadata.Modules.AssemblyName(moduleId));
            Assert.Equal(expected.FullName, _metadata.Modules.AssemblyFullName(moduleId));
            Assert.Equal(expected.Version, _metadata.Modules.AssemblyVersion(moduleId));
            Assert.Equal(string.Empty, _metadata.Modules.AssemblyCulture(moduleId));
            Assert.Equal(
                expected.GetPublicKeyToken(),
                _metadata.Modules.AssemblyPublicKeyToken(moduleId)
            );
            Assert.Equal(
                typeof(Architecture).Assembly.ManifestModule.ScopeName,
                _metadata.Modules.ModuleName(moduleId)
            );
            Assert.Equal(Path.GetFullPath(ArchUnitNetPath), _metadata.Modules.FilePath(moduleId));
        }

        [Fact]
        public void ModuleIdsAreAssignedInLoadOrder()
        {
            Assert.Equal(0, _metadata.Load(TestAssemblyPath));
            Assert.Equal(1, _metadata.Load(ArchUnitNetPath));
            Assert.Equal(2, _metadata.Load(ClassAssemblyPath));
            Assert.Equal("ClassAssembly", _metadata.Modules.AssemblyName(2));
        }

        [Fact]
        public void LoadingAFileAgainReturnsItsModule()
        {
            var moduleId = _metadata.Load(ArchUnitNetPath);
            var relativePath = Path.GetRelativePath(
                Directory.GetCurrentDirectory(),
                ArchUnitNetPath
            );

            Assert.Equal(moduleId, _metadata.Load(ArchUnitNetPath));
            Assert.Equal(moduleId, _metadata.Load(relativePath));
        }

        [Fact]
        public void AFileOfALoadedAssemblyIsThatAssembly()
        {
            var moduleId = _metadata.Load(ClassAssemblyPath);
            Directory.CreateDirectory(_directory);
            var copy = Path.Combine(_directory, Path.GetFileName(ClassAssemblyPath));
            File.Copy(ClassAssemblyPath, copy);

            Assert.Equal(moduleId, _metadata.Load(copy));
            Assert.Equal(Path.GetFullPath(ClassAssemblyPath), _metadata.Modules.FilePath(moduleId));
        }

        [Fact]
        public void ADifferentBuildOfALoadedAssemblyIsRejected()
        {
            var moduleId = _metadata.Load(ClassAssemblyPath);
            Directory.CreateDirectory(_directory);
            var otherBuild = Path.Combine(_directory, Path.GetFileName(ClassAssemblyPath));
            File.WriteAllBytes(otherBuild, AssemblyFileTests.OtherBuildOf(ClassAssemblyPath));

            var exception = Assert.Throws<AmbiguousModuleException>(() =>
                _metadata.Load(otherBuild)
            );
            Assert.Equal(Path.GetFullPath(ClassAssemblyPath), exception.LoadedPath);
            Assert.Equal(otherBuild, exception.Path);
            Assert.Equal(_metadata.Modules.AssemblyFullName(moduleId), exception.AssemblyFullName);
        }

        [Fact]
        public void AFileWithoutMetadataIsRejected()
        {
            Directory.CreateDirectory(_directory);
            var file = Path.Combine(_directory, "NotAnAssembly.dll");
            File.WriteAllText(file, "This is not an assembly.");

            Assert.Throws<BadImageFormatException>(() => _metadata.Load(file));
        }

        [Fact]
        public void AssemblyReferencesHaveTheIdentityOfTheReferencedAssembly()
        {
            var moduleId = _metadata.Load(TestAssemblyPath);
            var expected = typeof(Architecture).Assembly.GetName();

            var reference = Reference(moduleId, expected.Name);

            Assert.Equal(expected.FullName, reference.FullName);
            Assert.Equal(expected.Version, reference.Version);
            Assert.Equal(expected.GetPublicKeyToken(), reference.PublicKeyToken);
            Assert.False(reference.IsRetargetable);
        }

        [Fact]
        public void ReferencesResolveToTheFileNextToTheLoadedAssembly()
        {
            var moduleId = _metadata.Load(TestAssemblyPath);
            _metadata.AddSearchDirectory(Path.GetDirectoryName(TestAssemblyPath), false);

            var resolved = _metadata.Resolve(Reference(moduleId, "ArchUnitNET"));

            Assert.Equal(1, resolved);
            Assert.Equal(Path.GetFullPath(ArchUnitNetPath), _metadata.Modules.FilePath(resolved));
            Assert.Equal(resolved, _metadata.Resolve(Reference(moduleId, "ArchUnitNET")));
        }

        [Fact]
        public void ReferencesResolveToALoadedAssemblyOfTheSameIdentity()
        {
            var archUnitNetId = _metadata.Load(ArchUnitNetPath);
            var moduleId = _metadata.Load(TestAssemblyPath);

            Assert.Equal(archUnitNetId, _metadata.Resolve(Reference(moduleId, "ArchUnitNET")));
        }

        [Fact]
        public void ReferencesResolveToALoadedAssemblyBeforeFilesInSearchDirectories()
        {
            Directory.CreateDirectory(_directory);
            var copy = Path.Combine(_directory, Path.GetFileName(ArchUnitNetPath));
            File.Copy(ArchUnitNetPath, copy);
            var loadedId = _metadata.Load(copy);
            var moduleId = _metadata.Load(TestAssemblyPath);
            _metadata.AddSearchDirectory(Path.GetDirectoryName(TestAssemblyPath), false);

            Assert.Equal(loadedId, _metadata.Resolve(Reference(moduleId, "ArchUnitNET")));
            Assert.Equal(copy, _metadata.Modules.FilePath(loadedId));
        }

        [Fact]
        public void ReferencesResolveToALoadedNewerVersionOfTheAssembly()
        {
            Directory.CreateDirectory(_directory);
            var newer = Path.Combine(_directory, Path.GetFileName(ClassAssemblyPath));
            File.WriteAllBytes(newer, AssemblyFileTests.WithMajorVersion(ClassAssemblyPath, 99));
            var newerId = _metadata.Load(newer);
            var moduleId = _metadata.Load(TestAssemblyPath);
            _metadata.AddSearchDirectory(Path.GetDirectoryName(TestAssemblyPath), false);

            var resolved = _metadata.Resolve(Reference(moduleId, "ClassAssembly"));

            Assert.Equal(newerId, resolved);
            Assert.Equal(99, _metadata.Modules.AssemblyVersion(resolved).Major);
        }

        [Fact]
        public void ReferencesDoNotResolveToALoadedLowerVersionOfTheAssembly()
        {
            Directory.CreateDirectory(_directory);
            var lower = Path.Combine(_directory, Path.GetFileName(ClassAssemblyPath));
            File.WriteAllBytes(lower, AssemblyFileTests.WithMajorVersion(ClassAssemblyPath, 0));
            var lowerId = _metadata.Load(lower);
            var moduleId = _metadata.Load(TestAssemblyPath);

            var resolved = _metadata.Resolve(Reference(moduleId, "ClassAssembly"));

            Assert.NotEqual(lowerId, resolved);
            Assert.Equal(
                typeof(RegularClass).Assembly.FullName,
                _metadata.Modules.AssemblyFullName(resolved)
            );
        }

        [Fact]
        public void ReferenceAssembliesAreNotLoadable()
        {
            var referenceAssembly = Path.Combine(
                AppContext.BaseDirectory,
                "FilteredDirectoryLoaderTestAssemblyReference",
                "FilteredDirectoryLoaderTestAssembly.dll"
            );
            Directory.CreateDirectory(_directory);
            var notAnAssembly = Path.Combine(_directory, "NotAnAssembly.dll");
            File.WriteAllText(notAnAssembly, "not an assembly");

            Assert.True(_metadata.IsLoadableAssembly(ClassAssemblyPath));
            Assert.False(_metadata.IsLoadableAssembly(referenceAssembly));
            Assert.False(_metadata.IsLoadableAssembly(notAnAssembly));
        }

        [Fact]
        public void FrameworkReferencesResolveToTheRunningFramework()
        {
            var moduleId = _metadata.Load(ClassAssemblyPath);

            var resolved = _metadata.Resolve(Reference(moduleId, "System.Runtime"));

            Assert.True(resolved >= 0);
            Assert.Equal("System.Runtime", _metadata.Modules.AssemblyName(resolved));
        }

        [Fact]
        public void ReferencesToAssembliesThatAreNotAvailableDoNotResolve()
        {
            var moduleId = _metadata.Load(FilteredDirectoryLoaderTestAssemblyPath());
            var reference = Reference(moduleId, "FilteredDirectoryUnavailableTypesAssembly");

            Assert.Equal(-1, _metadata.Resolve(reference));
            Assert.Equal(-1, _metadata.Resolve(reference));
        }

        /// <summary>
        /// Candidate files are found by their file name. A file named like the referenced
        /// assembly that contains another assembly is no candidate.
        /// </summary>
        [Fact]
        public void ReferencesDoNotResolveToAFileOfAnotherAssembly()
        {
            var moduleId = _metadata.Load(FilteredDirectoryLoaderTestAssemblyPath());
            Directory.CreateDirectory(_directory);
            var impostor = Path.Combine(
                _directory,
                "FilteredDirectoryUnavailableTypesAssembly.dll"
            );
            File.Copy(ClassAssemblyPath, impostor);
            _metadata.AddSearchDirectory(_directory, false);

            var resolved = _metadata.Resolve(
                Reference(moduleId, "FilteredDirectoryUnavailableTypesAssembly")
            );

            Assert.Equal(-1, resolved);
            AssertClosed(impostor);
        }

        [Fact]
        public void MscorlibResolvesToTheRunningFramework()
        {
            var reference = new AssemblyReferenceData(
                "mscorlib",
                "mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089",
                new Version(4, 0, 0, 0),
                new byte[] { 0xb7, 0x7a, 0x5c, 0x56, 0x19, 0x34, 0xe0, 0x89 },
                false
            );

            Assert.True(_metadata.Resolve(reference) >= 0);
        }

        [Fact]
        public void AFileWhoseIdentityCannotBeReadIsClosed()
        {
            var file = AssemblyFileWriter.WriteWithInvalidName(_directory, "Library");

            Assert.Throws<BadImageFormatException>(() => _metadata.Load(file));
            AssertClosed(file);
        }

        [Fact]
        public void AFileWhoseModuleCannotBeInitializedIsClosed()
        {
            var file = AssemblyFileWriter.Write(_directory, "Library", new Version(1, 0, 0, 0));
            using var modules = new ModuleRegistry(_ => throw new InvalidOperationException());

            Assert.Throws<InvalidOperationException>(() => modules.LoadFile(file));
            AssertClosed(file);
        }

        [Fact]
        public void DefinitionIdsOfModulesFollowEachOther()
        {
            using var registry = new ModuleRegistry(module => { });
            var first = registry.LoadFile(ClassAssemblyPath);
            var second = registry.LoadFile(ArchUnitNetPath);

            Assert.Equal(0, first.TypeBase);
            Assert.Equal(first.TypeCount, second.TypeBase);
            Assert.Equal(first.MethodCount, second.MethodBase);
            Assert.Equal(first.FieldCount, second.FieldBase);
            Assert.Equal(first.PropertyCount, second.PropertyBase);
            Assert.Equal(first.AttributeCount, second.AttributeBase);

            Assert.Same(first, registry.ModuleOfType(first.TypeCount - 1));
            Assert.Same(second, registry.ModuleOfType(first.TypeCount));
            Assert.Same(
                second,
                registry.ModuleOfMethod(second.MethodBase + second.MethodCount - 1)
            );
        }

        [Fact]
        public void DefinitionIdsMapToTheirRowsAndBack()
        {
            using var registry = new ModuleRegistry(module => { });
            registry.LoadFile(ClassAssemblyPath);
            var module = registry.LoadFile(ArchUnitNetPath);

            var typeId = module.TypeBase + 5;
            var definition = registry.GetTypeDefinition(typeId, out var owner);

            Assert.Same(module, owner);
            Assert.Equal(6, module.TypeRow(typeId));
            Assert.Equal(typeId, module.TypeId(module.TypeHandle(typeId)));
            Assert.Equal(module.GetString(definition.Name), registry.TypeName(typeId));
            foreach (var handle in definition.GetMethods())
            {
                var methodId = module.MethodId(handle);
                Assert.Same(module, registry.ModuleOfMethod(methodId));
                Assert.Equal(handle, module.MethodHandle(methodId));
            }
        }

        [Fact]
        public void StringsAreReadOnce()
        {
            using var registry = new ModuleRegistry(module => { });
            var module = registry.LoadFile(ClassAssemblyPath);
            var name = module.Reader.GetTypeDefinition(module.TypeHandle(1)).Name;

            Assert.Same(module.GetString(name), module.GetString(name));
            Assert.Equal(string.Empty, module.GetString(default(StringHandle)));
        }

        [Theory]
        [InlineData("<Main>$", true)]
        [InlineData("<>c__DisplayClass0_0", true)]
        [InlineData("!0", true)]
        [InlineData("Main", false)]
        [InlineData("", false)]
        public void CompilerGeneratedNamesStartWithAngleBracketOrExclamationMark(
            string name,
            bool expected
        )
        {
            Assert.Equal(expected, CompilerGeneratedNames.IsCompilerGeneratedName(name));
        }

        [Fact]
        public void PublicKeyTokensAreComputedFromThePublicKey()
        {
            var name = typeof(Architecture).Assembly.GetName();

            Assert.Equal(
                name.GetPublicKeyToken(),
                AssemblyNames.ComputePublicKeyToken(name.GetPublicKey())
            );
            Assert.Empty(AssemblyNames.ComputePublicKeyToken(Array.Empty<byte>()));
        }

        [Theory]
        [InlineData("Example,Library")]
        [InlineData("Example=Library")]
        [InlineData("Example\\Library")]
        [InlineData("Example'Library")]
        [InlineData("Example\"Library")]
        [InlineData(" Example ")]
        public void NamesAreEscapedLikeTheRuntimeEscapesThem(string name)
        {
            var expected = new System.Reflection.AssemblyName
            {
                Name = name,
                Version = new Version(1, 2, 3, 4),
                CultureName = "",
            };
            expected.SetPublicKeyToken(Array.Empty<byte>());

            Assert.Equal(
                expected.FullName,
                AssemblyNames.FormatFullName(
                    name,
                    new Version(1, 2, 3, 4),
                    "",
                    Array.Empty<byte>(),
                    false
                )
            );
        }

        [Fact]
        public void FullNamesAreFormattedLikeTheRuntimeFormatsThem()
        {
            var name = typeof(Architecture).Assembly.GetName();

            Assert.Equal(
                name.FullName,
                AssemblyNames.FormatFullName(
                    name.Name,
                    name.Version,
                    "",
                    name.GetPublicKeyToken(),
                    false
                )
            );
            Assert.Equal(
                "Example, Version=1.2.3.4, Culture=de-DE, PublicKeyToken=null, Retargetable=Yes",
                AssemblyNames.FormatFullName(
                    "Example",
                    new Version(1, 2, 3, 4),
                    "de-DE",
                    Array.Empty<byte>(),
                    true
                )
            );
        }

        private static string FilteredDirectoryLoaderTestAssemblyPath()
        {
            return Path.Combine(
                UnresolvableAssemblyTests.FilteredDirectoryLoaderTestAssemblyDir,
                "FilteredDirectoryLoaderTestAssembly.dll"
            );
        }

        /// <summary>Fails if the file is still open, as it can then not be opened exclusively.</summary>
        private static void AssertClosed(string path)
        {
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        private AssemblyReferenceData Reference(int moduleId, string name)
        {
            return _metadata.Modules.AssemblyReferences(moduleId).Single(r => r.Name == name);
        }
    }
}
