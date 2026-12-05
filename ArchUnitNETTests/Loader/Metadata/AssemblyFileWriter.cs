using System;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace ArchUnitNETTests.Loader.Metadata
{
    /// <summary>
    /// Writes minimal assembly files (an assembly manifest and the &lt;Module&gt; type) with
    /// a given identity, for tests of how assembly files are found and opened.
    /// </summary>
    internal static class AssemblyFileWriter
    {
        public static string Write(string directory, string name, Version version)
        {
            var path = Path.Combine(directory, name + ".dll");
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(path, Image(name, version));
            return path;
        }

        /// <summary>
        /// Writes an assembly whose name refers past the end of the string heap: the file
        /// opens as an assembly, but reading its identity fails.
        /// </summary>
        public static string WriteWithInvalidName(string directory, string name)
        {
            var image = Image(name, new Version(1, 0, 0, 0));
            int nameOffset;
            using (var peReader = new PEReader(new MemoryStream(image)))
            {
                var reader = peReader.GetMetadataReader();
                // An Assembly row starts with the hash algorithm (4 bytes), the version (4 x 2
                // bytes) and the flags (4 bytes), followed by the public key (a blob index)
                // and the name (a string index).
                var blobIndexSize = reader.GetHeapSize(HeapIndex.Blob) < 0x10000 ? 2 : 4;
                nameOffset =
                    peReader.PEHeaders.MetadataStartOffset
                    + reader.GetTableMetadataOffset(TableIndex.Assembly)
                    + 16
                    + blobIndexSize;
                if (reader.GetHeapSize(HeapIndex.String) >= 0x10000)
                {
                    throw new InvalidOperationException("Expected 2-byte string indices.");
                }
            }

            image[nameOffset] = 0xFF;
            image[nameOffset + 1] = 0x7F;
            var path = Path.Combine(directory, name + ".dll");
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(path, image);
            return path;
        }

        private static byte[] Image(string name, Version version)
        {
            var metadata = new MetadataBuilder();
            metadata.AddModule(
                0,
                metadata.GetOrAddString(name + ".dll"),
                metadata.GetOrAddGuid(Guid.NewGuid()),
                default,
                default
            );
            metadata.AddAssembly(
                metadata.GetOrAddString(name),
                version,
                default,
                default,
                0,
                AssemblyHashAlgorithm.Sha1
            );
            metadata.AddTypeDefinition(
                default,
                default,
                metadata.GetOrAddString("<Module>"),
                default,
                MetadataTokens.FieldDefinitionHandle(1),
                MetadataTokens.MethodDefinitionHandle(1)
            );

            var image = new BlobBuilder();
            new ManagedPEBuilder(
                PEHeaderBuilder.CreateLibraryHeader(),
                new MetadataRootBuilder(metadata),
                new BlobBuilder()
            ).Serialize(image);
            return image.ToArray();
        }
    }
}
