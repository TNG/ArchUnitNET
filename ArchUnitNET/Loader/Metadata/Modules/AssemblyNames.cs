using System;
using System.Reflection;
using System.Reflection.Metadata;
using System.Security.Cryptography;
using System.Text;

namespace ArchUnitNET.Loader.Metadata.Modules
{
    /// <summary>
    /// Formats assembly identities the way they are written in full assembly names.
    /// </summary>
    internal static class AssemblyNames
    {
        /// <summary>The full name of the assembly that the reader reads.</summary>
        public static string FullName(MetadataReader reader)
        {
            var assembly = reader.GetAssemblyDefinition();
            return FormatFullName(
                reader.GetString(assembly.Name),
                assembly.Version,
                reader.GetString(assembly.Culture),
                ComputePublicKeyToken(reader.GetBlobBytes(assembly.PublicKey)),
                (assembly.Flags & AssemblyFlags.Retargetable) != 0
            );
        }

        /// <summary>
        /// The assembly reference with the given full name, as it would be read from the
        /// metadata of a referencing module.
        /// </summary>
        public static AssemblyReferenceData ParseReference(string fullName)
        {
            var name = new AssemblyName(fullName);
            return new AssemblyReferenceData(
                name.Name,
                fullName,
                name.Version ?? new Version(0, 0, 0, 0),
                name.GetPublicKeyToken() ?? Array.Empty<byte>(),
                (name.Flags & AssemblyNameFlags.Retargetable) != 0
            );
        }

        /// <summary>
        /// Whether the assembly is a reference assembly, which only contains the public API
        /// of an assembly without method bodies (e.g. the files in obj/ref of a project).
        /// </summary>
        public static bool IsReferenceAssembly(MetadataReader reader)
        {
            foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
            {
                var constructor = reader.GetCustomAttribute(handle).Constructor;
                EntityHandle type;
                if (constructor.Kind == HandleKind.MemberReference)
                {
                    type = reader.GetMemberReference((MemberReferenceHandle)constructor).Parent;
                }
                else if (constructor.Kind == HandleKind.MethodDefinition)
                {
                    type = reader
                        .GetMethodDefinition((MethodDefinitionHandle)constructor)
                        .GetDeclaringType();
                }
                else
                {
                    continue;
                }

                StringHandle name;
                StringHandle @namespace;
                if (type.Kind == HandleKind.TypeReference)
                {
                    var reference = reader.GetTypeReference((TypeReferenceHandle)type);
                    name = reference.Name;
                    @namespace = reference.Namespace;
                }
                else if (type.Kind == HandleKind.TypeDefinition)
                {
                    var definition = reader.GetTypeDefinition((TypeDefinitionHandle)type);
                    name = definition.Name;
                    @namespace = definition.Namespace;
                }
                else
                {
                    continue;
                }

                if (
                    reader.StringComparer.Equals(name, "ReferenceAssemblyAttribute")
                    && reader.StringComparer.Equals(@namespace, "System.Runtime.CompilerServices")
                )
                {
                    return true;
                }
            }

            return false;
        }

        public static byte[] ComputePublicKeyToken(byte[] publicKey)
        {
            if (publicKey == null || publicKey.Length == 0)
            {
                return Array.Empty<byte>();
            }

            byte[] hash;
            using (var sha1 = SHA1.Create())
            {
                hash = sha1.ComputeHash(publicKey);
            }

            var token = new byte[8];
            Array.Copy(hash, hash.Length - 8, token, 0, 8);
            Array.Reverse(token, 0, 8);
            return token;
        }

        public static string FormatFullName(
            string name,
            Version version,
            string culture,
            byte[] publicKeyToken,
            bool isRetargetable
        )
        {
            var builder = new StringBuilder(name.Length + 64);
            AppendQuoted(builder, name);
            builder.Append(", Version=");
            builder.Append(version.ToString(4));
            builder.Append(", Culture=");
            if (string.IsNullOrEmpty(culture))
            {
                builder.Append("neutral");
            }
            else
            {
                AppendQuoted(builder, culture);
            }

            builder.Append(", PublicKeyToken=");
            if (publicKeyToken != null && publicKeyToken.Length > 0)
            {
                foreach (var b in publicKeyToken)
                {
                    builder.Append(b.ToString("x2"));
                }
            }
            else
            {
                builder.Append("null");
            }

            if (isRetargetable)
            {
                builder.Append(", Retargetable=Yes");
            }

            return builder.ToString();
        }

        /// <summary>
        /// Appends a name or culture the way the runtime writes it into a full assembly name:
        /// the characters that delimit the parts of a full name are escaped with a backslash,
        /// and a value with surrounding white space or with quotes is enclosed in double quotes.
        /// </summary>
        private static void AppendQuoted(StringBuilder builder, string value)
        {
            var needsQuotes =
                value.Trim().Length != value.Length
                || value.IndexOf('"') >= 0
                || value.IndexOf('\'') >= 0;
            if (needsQuotes)
            {
                builder.Append('"');
            }

            foreach (var c in value)
            {
                switch (c)
                {
                    case '\\':
                    case ',':
                    case '=':
                    case '\'':
                    case '"':
                        builder.Append('\\').Append(c);
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    default:
                        builder.Append(c);
                        break;
                }
            }

            if (needsQuotes)
            {
                builder.Append('"');
            }
        }
    }
}
