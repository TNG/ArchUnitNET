namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>The role of a method definition in its declaring type.</summary>
    internal enum MethodDefinitionForm : byte
    {
        Unknown = 0,
        Normal,
        Constructor,
        Getter,
        Setter,
    }
}
