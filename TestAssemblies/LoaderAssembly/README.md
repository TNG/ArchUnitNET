# LoaderAssembly

Example types for the loader tests in ArchUnitNETTests, one namespace per topic:

- `LoaderNamespace.AssemblyCopies`: `AssemblyFileTests`
- `LoaderNamespace.FunctionPointers`: `FunctionPointerTests`, `MemberMetadataTests`
- `LoaderNamespace.ResolvedReferences`: `ResolvedReferenceTests`

The assembly references `ClassAssembly`, so that the examples in
`LoaderNamespace.AssemblyCopies` have a resolved reference to another test assembly.

New examples for loader tests go here, unless they need other build settings. Those
stay in test assemblies of their own:

- `OptimizedAssembly` is built with optimizations.
- `DuplicateFullNameAssembly` and `OtherDuplicateFullNameAssembly` declare types with
  the same full names and are referenced with aliases.
- `FilteredDirectoryLoaderTestAssembly` references
  `FilteredDirectoryUnavailableTypesAssembly`, which is not copied to its output
  directory.

The test assemblies of the fluent syntax tests, such as `AttributeAssembly` or
`ClassAssembly`, are no place for loader examples either: their tests see every type
of the assembly, e.g. in snapshots.
