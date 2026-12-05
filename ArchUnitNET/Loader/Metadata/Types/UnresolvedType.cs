namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// A type that is referenced but whose assembly (or definition) could not be found.
    /// </summary>
    internal sealed class UnresolvedType
    {
        /// <summary>
        /// Name of the type's resolution scope, i.e. where the metadata says the type lives:
        /// the simple name of the referenced assembly (e.g. <c>Newtonsoft.Json</c>), or the
        /// file name of a module reference (e.g. <c>Other.netmodule</c>). Nested types use the
        /// scope of their declaring type. Becomes the name of the unavailable type's assembly.
        /// </summary>
        public string ScopeName;

        /// <summary>
        /// Full name of the resolution scope, e.g.
        /// <c>Newtonsoft.Json, Version=13.0.0.0, Culture=neutral, PublicKeyToken=30ad4fe6b2a6aeed</c>
        /// for an assembly. Equal to <see cref="ScopeName"/> for module references.
        /// </summary>
        public string ScopeFullName;

        /// <summary>Namespace of the type; usually empty for nested types.</summary>
        public string Namespace;

        /// <summary>Simple name of the type, e.g. <c>List`1</c>.</summary>
        public string Name;

        /// <summary>
        /// Namespace-qualified name; nested types are separated by <c>/</c>,
        /// e.g. <c>MyApp.Outer/Inner</c>.
        /// </summary>
        public string FullName;

        /// <summary>Whether the type is nested in another type.</summary>
        public bool IsNested;

        /// <summary>Simple name of the declaring type of a nested type, otherwise null.</summary>
        public string DeclaringTypeName;
    }
}
