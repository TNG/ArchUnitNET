using System;
using System.Reflection.Metadata;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Names of the core library, which defines the primitive types.
    /// </summary>
    internal static class CoreLibrary
    {
        public static bool IsCoreLibraryName(string assemblyName)
        {
            return assemblyName == "mscorlib"
                || assemblyName == "System.Runtime"
                || assemblyName == "System.Private.CoreLib"
                || assemblyName == "netstandard";
        }

        /// <summary>Name of a primitive type in namespace System.</summary>
        public static string PrimitiveTypeName(PrimitiveTypeCode typeCode)
        {
            switch (typeCode)
            {
                case PrimitiveTypeCode.Void:
                    return "Void";
                case PrimitiveTypeCode.Boolean:
                    return "Boolean";
                case PrimitiveTypeCode.Char:
                    return "Char";
                case PrimitiveTypeCode.SByte:
                    return "SByte";
                case PrimitiveTypeCode.Byte:
                    return "Byte";
                case PrimitiveTypeCode.Int16:
                    return "Int16";
                case PrimitiveTypeCode.UInt16:
                    return "UInt16";
                case PrimitiveTypeCode.Int32:
                    return "Int32";
                case PrimitiveTypeCode.UInt32:
                    return "UInt32";
                case PrimitiveTypeCode.Int64:
                    return "Int64";
                case PrimitiveTypeCode.UInt64:
                    return "UInt64";
                case PrimitiveTypeCode.Single:
                    return "Single";
                case PrimitiveTypeCode.Double:
                    return "Double";
                case PrimitiveTypeCode.String:
                    return "String";
                case PrimitiveTypeCode.TypedReference:
                    return "TypedReference";
                case PrimitiveTypeCode.IntPtr:
                    return "IntPtr";
                case PrimitiveTypeCode.UIntPtr:
                    return "UIntPtr";
                case PrimitiveTypeCode.Object:
                    return "Object";
                default:
                    throw new BadImageFormatException($"Unknown primitive type {typeCode}.");
            }
        }
    }
}
