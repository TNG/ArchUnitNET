using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.Loader;
using ClassNamespace;
using LoaderNamespace.AssemblyCopies;
using Xunit;

namespace ArchUnitNETTests.Loader
{
    /// <summary>
    /// Loading assemblies from files: copies of an assembly, other versions of it, and files
    /// that are gone once the architecture is built. Each test works on copies of ClassAssembly
    /// in its own temporary directory.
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
        /// As above, but the loaded file is a different build of the referenced assembly. It
        /// has the same identity, so it is the already loaded assembly as well.
        /// </summary>
        [Fact]
        public void OtherBuildOfAResolvedReferenceIsTheReferencedAssembly()
        {
            var otherBuild = CopyAsOtherBuild("other-build", ClassAssemblyPath);

            var architecture = LoadUserOfRegularClass()
                .LoadFilteredDirectory(_directory, "ClassAssembly.dll", SearchOption.AllDirectories)
                .Build();

            AssertDependencyTargetsLoadedRegularClass(architecture);
            AssertClosed(otherBuild);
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
            var regularClass = architecture.GetClassOfType(typeof(RegularClass));
            var dependency = architecture
                .GetClassOfType(typeof(UserOfRegularClass))
                .GetFieldMembers()
                .Single()
                .MemberDependencies.OfType<FieldTypeDependency>()
                .Single();
            Assert.Same(regularClass, dependency.Target);
            Assert.Contains(dependency, regularClass.BackwardsDependencies);
            Assert.Single(architecture.Assemblies, x => x.Name == "ClassAssembly");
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
            WriteTo(subdirectory, file, bytes);
        }

        /// <summary>
        /// Copies the assembly with a different module version id, as if it had been built
        /// from different sources.
        /// </summary>
        private string CopyAsOtherBuild(string subdirectory, string file)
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
            return WriteTo(subdirectory, file, bytes);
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
