namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>The kind of a type definition, as far as the domain distinguishes it.</summary>
    internal enum TypeDefinitionKind : byte
    {
        Unknown = 0,
        Class,
        Interface,
        Attribute,
        Struct,
        Enum,
    }
}
