using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
#if !NETSTANDARD2_0
using System.Text;
#endif

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// Finds the file of a referenced assembly. Looks in the search directories first (in
    /// the order they were added), then in the working directory, then among the
    /// assemblies of the running framework.
    /// </summary>
    internal sealed class AssemblyLocator
    {
        private static readonly string[] DefaultDirectories = { ".", "bin" };
        private static readonly string[] Extensions = { ".dll", ".exe" };

#if NETSTANDARD2_0
        private static readonly Lazy<Dictionary<string, string>> TrustedPlatformAssemblies =
            new Lazy<Dictionary<string, string>>(CreateTrustedPlatformAssemblyMap);
#endif

        private readonly List<SearchDirectory> _searchDirectories = new List<SearchDirectory>();
        private readonly Dictionary<string, AssemblyFileInfo> _fileInfos = new Dictionary<
            string,
            AssemblyFileInfo
        >(StringComparer.Ordinal);

        /// <summary>
        /// Adds a directory that is searched before the default locations. Returns false if
        /// it is already searched.
        /// </summary>
        public bool AddSearchDirectory(string directory, bool recursive)
        {
            var path = Path.GetFullPath(directory);
            foreach (var searchDirectory in _searchDirectories)
            {
                if (searchDirectory.Path == path && (searchDirectory.Recursive || !recursive))
                {
                    return false;
                }
            }

            _searchDirectories.Add(new SearchDirectory(path, recursive));
            return true;
        }

        /// <summary>
        /// Candidate files for the reference, in the order they should be tried.
        /// </summary>
        public IEnumerable<string> FindCandidates(AssemblyReferenceData reference)
        {
            foreach (var searchDirectory in _searchDirectories)
            {
                foreach (var file in searchDirectory.Find(reference.Name))
                {
                    yield return file;
                }
            }

            foreach (var file in SearchIn(reference.Name, DefaultDirectories))
            {
                yield return file;
            }

#if NETSTANDARD2_0
            if (TrustedPlatformAssemblies.Value.TryGetValue(reference.Name, out var path))
            {
                yield return path;
            }
#else
            foreach (var file in FindInFramework(reference))
            {
                yield return file;
            }
#endif
        }

        /// <summary>
        /// Reads the identity of the assembly in the file. Returns null if the file cannot
        /// be read or is not an assembly.
        /// </summary>
        public AssemblyFileInfo GetFileInfo(string file)
        {
            var path = Path.GetFullPath(file);
            if (_fileInfos.TryGetValue(path, out var info))
            {
                return info;
            }

            try
            {
                using (var peReader = new PEReader(File.OpenRead(path)))
                {
                    if (peReader.HasMetadata)
                    {
                        var reader = peReader.GetMetadataReader();
                        if (reader.IsAssembly)
                        {
                            info = new AssemblyFileInfo(
                                reader.GetString(reader.GetAssemblyDefinition().Name),
                                AssemblyNames.FullName(reader),
                                reader.GetAssemblyDefinition().Version,
                                AssemblyNames.IsReferenceAssembly(reader)
                            );
                        }
                    }
                }
            }
            catch (Exception e)
                when (e is BadImageFormatException
                    || e is InvalidOperationException
                    || e is IOException
                    || e is UnauthorizedAccessException
                )
            {
                info = null;
            }

            _fileInfos.Add(path, info);
            return info;
        }

        /// <summary>
        /// A directory to search for assembly files. The files of a recursively searched
        /// directory are indexed by name once, when the first reference is looked up.
        /// </summary>
        private sealed class SearchDirectory
        {
            private Dictionary<string, List<string>> _filesByName;

            public SearchDirectory(string path, bool recursive)
            {
                Path = path;
                Recursive = recursive;
            }

            public string Path { get; }
            public bool Recursive { get; }

            public IEnumerable<string> Find(string assemblyName)
            {
                if (!Recursive)
                {
                    return SearchIn(assemblyName, new[] { Path });
                }

                if (_filesByName == null)
                {
                    _filesByName = IndexFiles(Path);
                }

                return _filesByName.TryGetValue(assemblyName, out var files)
                    ? files
                    : Enumerable.Empty<string>();
            }

            private static Dictionary<string, List<string>> IndexFiles(string root)
            {
                var filesByName = new Dictionary<string, List<string>>(
                    StringComparer.OrdinalIgnoreCase
                );
                var directories = new Queue<string>();
                directories.Enqueue(root);
                while (directories.Count > 0)
                {
                    var directory = directories.Dequeue();
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(directory))
                        {
                            var extension = System.IO.Path.GetExtension(file);
                            if (
                                !extension.Equals(".dll", StringComparison.OrdinalIgnoreCase)
                                && !extension.Equals(".exe", StringComparison.OrdinalIgnoreCase)
                            )
                            {
                                continue;
                            }

                            var name = System.IO.Path.GetFileNameWithoutExtension(file);
                            if (!filesByName.TryGetValue(name, out var files))
                            {
                                files = new List<string>();
                                filesByName.Add(name, files);
                            }

                            files.Add(file);
                        }

                        foreach (var subdirectory in Directory.EnumerateDirectories(directory))
                        {
                            directories.Enqueue(subdirectory);
                        }
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        // An inaccessible directory does not contain candidates.
                    }
                }

                return filesByName;
            }
        }

        private static IEnumerable<string> SearchIn(string name, IEnumerable<string> directories)
        {
            foreach (var directory in directories)
            {
                foreach (var extension in Extensions)
                {
                    var file = Path.Combine(directory, name + extension);
                    if (File.Exists(file))
                    {
                        yield return file;
                    }
                }
            }
        }

#if NETSTANDARD2_0
        private static Dictionary<string, string> CreateTrustedPlatformAssemblyMap()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string paths;
            try
            {
                paths = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
            }
            catch
            {
                paths = null;
            }

            if (paths == null)
            {
                return result;
            }

            foreach (var path in paths.Split(Path.PathSeparator))
            {
                if (
                    string.Equals(
                        Path.GetExtension(path),
                        ".dll",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    result[Path.GetFileNameWithoutExtension(path)] = path;
                }
            }

            return result;
        }
#else
        private static readonly bool OnMono = System.Type.GetType("Mono.Runtime") != null;

        private static IEnumerable<string> FindInFramework(AssemblyReferenceData reference)
        {
            var version = reference.IsRetargetable ? new Version(0, 0, 0, 0) : reference.Version;
            var publicKeyToken = reference.IsRetargetable
                ? Array.Empty<byte>()
                : reference.PublicKeyToken;
            var corlibFile = typeof(object).Module.FullyQualifiedName;
            var frameworkDirectory = Path.GetDirectoryName(corlibFile);
            var frameworkDirectories = OnMono
                ? new[] { frameworkDirectory, Path.Combine(frameworkDirectory, "Facades") }
                : new[] { frameworkDirectory };

            var isZeroVersion =
                version.Major == 0
                && version.Minor == 0
                && version.Build == 0
                && version.Revision == 0;
            if (isZeroVersion)
            {
                foreach (var file in SearchIn(reference.Name, frameworkDirectories))
                {
                    yield return file;
                }
            }

            if (reference.Name == "mscorlib")
            {
                var corlibVersion = typeof(object).Assembly.GetName().Version;
                if (corlibVersion == version || isZeroVersion)
                {
                    yield return corlibFile;
                }
            }

            if (publicKeyToken != null && publicKeyToken.Length > 0)
            {
                foreach (var file in FindInGac(reference.Name, version, publicKeyToken))
                {
                    yield return file;
                }
            }

            foreach (var file in SearchIn(reference.Name, frameworkDirectories))
            {
                yield return file;
            }
        }

        /// <summary>
        /// Looks the assembly up in the Global Assembly Cache (GAC): the machine-wide store
        /// of strong-named (signed) assemblies used by .NET Framework and Mono. Assemblies
        /// there are stored by name, version and public key token, e.g.
        /// <c>%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\System.Xml\v4.0_4.0.0.0__b77a5c561934e089\System.Xml.dll</c>
        /// on Windows or <c>&lt;mono&gt;/lib/mono/gac/System.Xml/4.0.0.0__b77a5c561934e089/System.Xml.dll</c>
        /// on Mono. Only used on the net462 target; .NET Core has no GAC.
        /// </summary>
        private static IEnumerable<string> FindInGac(
            string name,
            Version version,
            byte[] publicKeyToken
        )
        {
            var token = new StringBuilder();
            foreach (var b in publicKeyToken)
            {
                token.Append(b.ToString("x2"));
            }

            if (OnMono)
            {
                var monoGac = Path.Combine(
                    Directory
                        .GetParent(Path.GetDirectoryName(typeof(object).Module.FullyQualifiedName))
                        .FullName,
                    "gac"
                );
                var file = Path.Combine(monoGac, name, version + "__" + token, name + ".dll");
                if (File.Exists(file))
                {
                    yield return file;
                }

                yield break;
            }

            var windowsDirectory = Environment.GetEnvironmentVariable("WINDIR");
            if (windowsDirectory == null)
            {
                yield break;
            }

            var gacRoots = new[]
            {
                Path.Combine(windowsDirectory, "assembly"),
                Path.Combine(windowsDirectory, "Microsoft.NET", "assembly"),
            };
            var prefixes = new[] { string.Empty, "v4.0_" };
            var gacs = new[] { "GAC_MSIL", "GAC_32", "GAC_64", "GAC" };
            for (var i = 0; i < gacRoots.Length; i++)
            {
                foreach (var gac in gacs)
                {
                    var file = Path.Combine(
                        gacRoots[i],
                        gac,
                        name,
                        prefixes[i] + version + "__" + token,
                        name + ".dll"
                    );
                    if (File.Exists(file))
                    {
                        yield return file;
                    }
                }
            }
        }
#endif
    }
}
