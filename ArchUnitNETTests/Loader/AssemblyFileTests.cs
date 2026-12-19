using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Domain.Exceptions;
using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.Loader;
using ClassNamespace;
using LoaderNamespace.AssemblyCopies;
using Xunit;

namespace ArchUnitNETTests.Loader
{
    /// <summary>
    /// Loading assemblies from files: copies of an assembly, other versions and other builds
    /// of it, and files that are gone once the architecture is built. An assembly identity maps
    /// to a single module of an architecture: copies of the same build are the same assembly,
    /// different builds of the same assembly cannot be loaded together. References resolve
    /// to the requested assemblies first. Each test works on copies of ClassAssembly in its
    /// own temporary directory.
    /// </summary>
    public sealed class AssemblyFileTests : IDisposable
    {
        private static readonly string ClassAssemblyPath = typeof(RegularClass).Assembly.Location;

        private readonly string _directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N")
        );

        public void Dispose()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Fact]
        public void FileLoadedTwiceIsClosedAfterBuild()
        {
            var copy = CopyTo("copy", ClassAssemblyPath);

            new ArchLoader()
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll", SearchOption.AllDirectories)
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll", SearchOption.AllDirectories)
                .WithoutArchitectureCache()
                .Build();

            AssertClosed(copy);
        }

        [Fact]
        public void CopiesOfTheSameBuildAreLoadedOnce()
        {
            CopyTo("first", ClassAssemblyPath);
            CopyTo("second", ClassAssemblyPath);

            var architecture = new ArchLoader()
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll", SearchOption.AllDirectories)
                .WithoutArchitectureCache()
                .Build();

            Assert.Single(architecture.Assemblies, x => x.Name == "ClassAssembly");
            Assert.Single(
                architecture.Types,
                type => type.FullName == typeof(RegularClass).FullName
            );
        }

        [Fact]
        public void DifferentBuildsOfAnAssemblyCannotBeLoadedTogether()
        {
            CopyTo("first", ClassAssemblyPath);
            CopyAsOtherBuild("second", ClassAssemblyPath);

            var loader = new ArchLoader()
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll", SearchOption.AllDirectories)
                .WithoutArchitectureCache();

            var exception = Assert.Throws<AmbiguousAssemblyException>(() => loader.Build());
            Assert.Contains(Path.Combine(_directory, "first"), exception.Message);
            Assert.Contains(Path.Combine(_directory, "second"), exception.Message);
        }

        [Fact]
        public void DifferentVersionsOfAnAssemblyCanBeLoadedTogether()
        {
            CopyTo("first", ClassAssemblyPath);
            CopyWithMajorVersion("second", ClassAssemblyPath, 99);

            var architecture = new ArchLoader()
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll", SearchOption.AllDirectories)
                .WithoutArchitectureCache()
                .Build();

            var types = architecture
                .Types.Where(type => type.FullName == typeof(RegularClass).FullName)
                .ToList();
            Assert.Equal(2, types.Count);
            Assert.NotEqual(types[0].Assembly, types[1].Assembly);
            Assert.Contains(types, type => type.Assembly.FullName.Contains("Version=99."));
        }

        /// <summary>
        /// The reference of LoaderAssembly to ClassAssembly is resolved to the file in the
        /// output directory. The copy that is loaded afterwards is the same assembly, so the
        /// dependency targets the loaded type.
        /// </summary>
        [Fact]
        public void CopyOfTheSameBuildAsAResolvedReferenceIsTheReferencedAssembly()
        {
            var copy = CopyTo("copy", ClassAssemblyPath);

            var architecture = LoadUserOfRegularClass()
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll", SearchOption.AllDirectories)
                .Build();

            AssertDependencyTargetsLoadedRegularClass(architecture);
            AssertClosed(copy);
        }

        /// <summary>
        /// All requested files are loaded before references are resolved, so the reference
        /// of LoaderAssembly to ClassAssembly resolves to the requested build, no matter in
        /// which order the files were requested.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReferenceResolvesToTheRequestedBuild(bool requestOtherBuildFirst)
        {
            var otherBuild = CopyAsOtherBuild("other-build", ClassAssemblyPath);
            var otherBuildDirectory = Path.GetDirectoryName(otherBuild);

            var loader = new ArchLoader().WithoutArchitectureCache();
            if (requestOtherBuildFirst)
            {
                loader = loader.LoadFilteredDirectory(otherBuildDirectory, "ClassAssembly.dll");
            }

            loader = loader.LoadNamespacesWithinAssembly(
                typeof(UserOfRegularClass).Assembly,
                typeof(UserOfRegularClass).Namespace
            );
            if (!requestOtherBuildFirst)
            {
                loader = loader.LoadFilteredDirectory(otherBuildDirectory, "ClassAssembly.dll");
            }

            AssertDependencyTargetsLoadedRegularClass(loader.Build());
            AssertClosed(otherBuild);
        }

        /// <summary>
        /// A file in a search directory is only used for a reference if the referenced
        /// assembly is not requested. Another build of a requested assembly in a search
        /// directory is never opened.
        /// </summary>
        [Fact]
        public void OtherBuildInASearchDirectoryIsIgnoredForARequestedAssembly()
        {
            CopyAsOtherBuild("stale", ClassAssemblyPath);

            var architecture = new ArchLoader()
                .LoadFilteredDirectory(
                    _directory,
                    "NoSuchAssembly*.dll",
                    SearchOption.AllDirectories
                )
                .LoadNamespacesWithinAssembly(
                    typeof(UserOfRegularClass).Assembly,
                    typeof(UserOfRegularClass).Namespace
                )
                .LoadAssembly(typeof(RegularClass).Assembly)
                .WithoutArchitectureCache()
                .Build();

            AssertDependencyTargetsLoadedRegularClass(architecture);
        }

        /// <summary>
        /// Another version of a requested assembly in a search directory is never used for a
        /// reference to the requested version.
        /// </summary>
        [Fact]
        public void OtherVersionInASearchDirectoryIsIgnoredForARequestedAssembly()
        {
            CopyWithMajorVersion("", ClassAssemblyPath, 99);

            var architecture = new ArchLoader()
                .LoadFilteredDirectory(_directory, "NoSuchAssembly*.dll")
                .LoadNamespacesWithinAssembly(
                    typeof(UserOfRegularClass).Assembly,
                    typeof(UserOfRegularClass).Namespace
                )
                .LoadAssembly(typeof(RegularClass).Assembly)
                .WithoutArchitectureCache()
                .Build();

            AssertDependencyTargetsLoadedRegularClass(architecture);
        }

        /// <summary>
        /// A referenced assembly that is not requested is searched in the search directories.
        /// A file with the referenced version is preferred over other versions.
        /// </summary>
        [Fact]
        public void ReferencedVersionIsPreferredOverOtherVersions()
        {
            // The directory with the other version is searched first.
            CopyWithMajorVersion("other", ClassAssemblyPath, 99);
            CopyTo("referenced", ClassAssemblyPath);

            var architecture = new ArchLoader()
                .LoadFilteredDirectory(Path.Combine(_directory, "other"), "NoSuchAssembly*.dll")
                .LoadFilteredDirectory(
                    Path.Combine(_directory, "referenced"),
                    "NoSuchAssembly*.dll"
                )
                .LoadNamespacesWithinAssembly(
                    typeof(UserOfRegularClass).Assembly,
                    typeof(UserOfRegularClass).Namespace
                )
                .WithoutArchitectureCache()
                .Build();

            var regularClass = architecture.ReferencedTypes.Single(type =>
                type.FullName == typeof(RegularClass).FullName
            );
            Assert.Equal(typeof(RegularClass).Assembly.FullName, regularClass.Assembly.FullName);
        }

        /// <summary>
        /// Like the runtime, a reference is never resolved to a lower version of the
        /// referenced assembly, even if that version is loaded. The reference resolves to the
        /// referenced version in the output directory instead, which is not requested.
        /// </summary>
        [Fact]
        public void LowerLoadedVersionIsNotUsedForAReference()
        {
            CopyWithMajorVersion("", ClassAssemblyPath, 0);

            var architecture = new ArchLoader()
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll")
                .LoadNamespacesWithinAssembly(
                    typeof(UserOfRegularClass).Assembly,
                    typeof(UserOfRegularClass).Namespace
                )
                .WithoutArchitectureCache()
                .Build();

            var loadedClass = architecture.Types.Single(type =>
                type.FullName == typeof(RegularClass).FullName
            );
            Assert.Contains("Version=0.", loadedClass.Assembly.FullName);
            var dependency = architecture
                .GetClassOfType(typeof(UserOfRegularClass))
                .GetFieldMembers()
                .Single()
                .MemberDependencies.OfType<FieldTypeDependency>()
                .Single();
            Assert.NotSame(loadedClass, dependency.Target);
            Assert.Equal(
                typeof(RegularClass).Assembly.FullName,
                dependency.Target.Assembly.FullName
            );
            Assert.Empty(loadedClass.BackwardsDependencies);
        }

        /// <summary>
        /// Reference assemblies (e.g. in obj/ref) have the identity of the assembly they were
        /// built with, but no method bodies. They are skipped when a directory is loaded.
        /// </summary>
        [Fact]
        public void ReferenceAssembliesAreNotLoaded()
        {
            var output = Path.Combine(
                AppContext.BaseDirectory,
                "FilteredDirectoryLoaderTestAssembly"
            );
            var reference = Path.Combine(
                AppContext.BaseDirectory,
                "FilteredDirectoryLoaderTestAssemblyReference"
            );
            const string fileName = "FilteredDirectoryLoaderTestAssembly.dll";
            CopyTo("bin", Path.Combine(output, fileName));
            CopyTo(Path.Combine("obj", "ref"), Path.Combine(reference, fileName));

            var architecture = new ArchLoader()
                .LoadFilteredDirectory(_directory, fileName, SearchOption.AllDirectories)
                .WithoutArchitectureCache()
                .Build();

            var constructor = architecture
                .Types.Single(type => type.FullName == "FilteredDirectoryLoaderTestAssembly.Class1")
                .GetMethodMembers()
                .Single(method => method.IsConstructor());
            Assert.Contains(
                constructor.MemberDependencies.OfType<MethodCallDependency>(),
                dependency => dependency.Target.Name == "LoggerConfiguration"
            );
        }

        /// <summary>
        /// The architecture cache tells the builds of an assembly apart, e.g. its Debug and
        /// Release builds, which have the same name.
        /// </summary>
        [Fact]
        public void CachedArchitectureOfOneBuildIsNotReturnedForAnotherBuild()
        {
            CopyTo("build", ClassAssemblyPath);
            CopyAsOtherBuild("other-build", ClassAssemblyPath);

            var architecture = LoadWithArchitectureCache("build");
            var otherArchitecture = LoadWithArchitectureCache("other-build");

            Assert.NotSame(architecture, otherArchitecture);
            Assert.Same(architecture, LoadWithArchitectureCache("build"));
            Assert.Same(otherArchitecture, LoadWithArchitectureCache("other-build"));
        }

        /// <summary>
        /// The architecture cache tells apart the builds that references were resolved to.
        /// LoaderAssembly references ClassAssembly, which is found next to it in one directory
        /// and in the test output for the other.
        /// </summary>
        [Fact]
        public void CachedArchitectureIsNotReturnedIfAReferenceResolvesToAnotherBuild()
        {
            var loaderAssemblyPath = typeof(UserOfRegularClass).Assembly.Location;
            CopyTo("alone", loaderAssemblyPath);
            CopyTo("with-other-build", loaderAssemblyPath);
            CopyAsOtherBuild("with-other-build", ClassAssemblyPath);

            var architecture = LoadWithArchitectureCache("alone", "LoaderAssembly.dll");
            var otherArchitecture = LoadWithArchitectureCache(
                "with-other-build",
                "LoaderAssembly.dll"
            );

            Assert.NotSame(architecture, otherArchitecture);
            Assert.Same(architecture, LoadWithArchitectureCache("alone", "LoaderAssembly.dll"));
            Assert.Same(
                otherArchitecture,
                LoadWithArchitectureCache("with-other-build", "LoaderAssembly.dll")
            );
        }

        [Fact]
        public void NamesAreAvailableAfterTheAssemblyFileIsGone()
        {
            var copy = CopyTo("copy", ClassAssemblyPath);

            var architecture = new ArchLoader()
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll", SearchOption.AllDirectories)
                .WithoutArchitectureCache()
                .Build();

            // The loader must not keep the file open ...
            AssertClosed(copy);
            File.Delete(copy);

            // ... and the names of the loaded members must not need it.
            var methods = architecture.Types.SelectMany(type => type.GetMethodMembers());
            Assert.All(
                methods,
                method =>
                {
                    Assert.EndsWith(method.Name, method.FullName);
                    Assert.StartsWith(method.FullName, method.AssemblyQualifiedName);
                }
            );
        }

        /// <summary>
        /// Opening the file exclusively fails while the loader still has it open, also on
        /// Unix, where .NET locks files opened by FileStream.
        /// </summary>
        private static void AssertClosed(string file)
        {
            using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        private static void AssertDependencyTargetsLoadedRegularClass(Architecture architecture)
        {
            var regularClass = architecture.Types.Single(type =>
                type.FullName == typeof(RegularClass).FullName
            );
            var dependency = architecture
                .GetClassOfType(typeof(UserOfRegularClass))
                .GetFieldMembers()
                .Single()
                .MemberDependencies.OfType<FieldTypeDependency>()
                .Single();
            Assert.Same(regularClass, dependency.Target);
            Assert.Contains(dependency, regularClass.BackwardsDependencies);
        }

        private static ArchLoader LoadUserOfRegularClass()
        {
            return new ArchLoader()
                .LoadNamespacesWithinAssembly(
                    typeof(UserOfRegularClass).Assembly,
                    typeof(UserOfRegularClass).Namespace
                )
                .WithoutArchitectureCache();
        }

        private Architecture LoadWithArchitectureCache(
            string subdirectory,
            string fileName = "ClassAssembly.dll"
        )
        {
            return new ArchLoader()
                .LoadFilteredDirectory(Path.Combine(_directory, subdirectory), fileName)
                .Build();
        }

        private string CopyTo(string subdirectory, string file)
        {
            return WriteTo(subdirectory, file, File.ReadAllBytes(file));
        }

        /// <summary>
        /// Copies the assembly with another major version, as if a newer version of it had
        /// been built.
        /// </summary>
        private void CopyWithMajorVersion(string subdirectory, string file, ushort major)
        {
            WriteTo(subdirectory, file, WithMajorVersion(file, major));
        }

        /// <summary>
        /// The bytes of the assembly with another major version, as if a newer version of it
        /// had been built.
        /// </summary>
        internal static byte[] WithMajorVersion(string file, ushort major)
        {
            int offset;
            using (var peReader = new PEReader(File.OpenRead(file)))
            {
                var reader = peReader.GetMetadataReader();
                // An Assembly row starts with HashAlgId (4 bytes), followed by MajorVersion.
                offset =
                    peReader.PEHeaders.MetadataStartOffset
                    + reader.GetTableMetadataOffset(TableIndex.Assembly)
                    + 4;
            }

            var bytes = File.ReadAllBytes(file);
            BitConverter.GetBytes(major).CopyTo(bytes, offset);
            return bytes;
        }

        /// <summary>
        /// Copies the assembly with a different module version id, as if it had been built
        /// from different sources.
        /// </summary>
        private string CopyAsOtherBuild(string subdirectory, string file)
        {
            return WriteTo(subdirectory, file, OtherBuildOf(file));
        }

        /// <summary>
        /// The bytes of the assembly with a different module version id, as if it had been
        /// built from different sources.
        /// </summary>
        internal static byte[] OtherBuildOf(string file)
        {
            Guid mvid;
            using (var peReader = new PEReader(File.OpenRead(file)))
            {
                var reader = peReader.GetMetadataReader();
                mvid = reader.GetGuid(reader.GetModuleDefinition().Mvid);
            }

            var bytes = File.ReadAllBytes(file);
            var pattern = mvid.ToByteArray();
            var index = IndexOf(bytes, pattern, 0);
            Assert.True(index >= 0);
            Assert.Equal(-1, IndexOf(bytes, pattern, index + 1));
            bytes[index] ^= 0xFF;
            return bytes;
        }

        private string WriteTo(string subdirectory, string file, byte[] bytes)
        {
            var directory = Path.Combine(_directory, subdirectory);
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, Path.GetFileName(file));
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static int IndexOf(byte[] bytes, byte[] pattern, int start)
        {
            for (var i = start; i <= bytes.Length - pattern.Length; i++)
            {
                if (bytes.AsSpan(i, pattern.Length).SequenceEqual(pattern))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
