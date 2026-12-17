using System;
using System.IO;
using ArchUnitNET.Loader;
using ClassNamespace;
using Xunit;

namespace ArchUnitNETTests.Loader
{
    /// <summary>
    /// Loading assemblies from files. Each test works on copies of ClassAssembly in its own
    /// temporary directory.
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

        /// <summary>
        /// Opening the file exclusively fails while the loader still has it open, also on
        /// Unix, where .NET locks files opened by FileStream.
        /// </summary>
        private static void AssertClosed(string file)
        {
            using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        private string CopyTo(string subdirectory, string file)
        {
            var directory = Path.Combine(_directory, subdirectory);
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, Path.GetFileName(file));
            File.Copy(file, path);
            return path;
        }
    }
}
