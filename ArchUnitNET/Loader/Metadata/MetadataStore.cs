using System;
using System.Collections.Generic;
using ArchUnitNET.Loader.Metadata.Attributes;
using ArchUnitNET.Loader.Metadata.Il;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata
{
    /// <summary>
    /// The metadata of all loaded modules, read through a few views by topic:
    /// <see cref="Types"/>, <see cref="Methods"/>, <see cref="Fields"/>,
    /// <see cref="Properties"/> and <see cref="Attributes"/> answer questions about the
    /// entities identified by integer ids, and <see cref="TypeReferences"/> describes type references.
    /// <see cref="Modules"/> describes the loaded assemblies. Identity is expressed by integer
    /// ids only; strings are created once per entity.
    /// <para>
    /// Assembly files are loaded with <see cref="Load"/> and assembly references are resolved
    /// with <see cref="Resolve"/>; the views are read-only. The store may load the files of
    /// further, referenced assemblies itself, to resolve type references to their
    /// definitions.
    /// </para>
    /// <para>
    /// The views are the only way into the metadata: the rest of the loader never sees the
    /// metadata reader, its handles or a <see cref="ModuleData"/>.
    /// </para>
    /// <para>
    /// The store owns the opened assembly files; disposing it closes them.
    /// </para>
    /// </summary>
    internal sealed class MetadataStore : IDisposable
    {
        private readonly TupleTable _tuples = new TupleTable();
        private readonly TypeReferenceTable _typeReferenceTable;
        private readonly ModuleRegistry _modules;
        private readonly UnresolvedTypeTable _unresolvedTypes;
        private readonly GenericParameterResolver _genericParameters;
        private readonly TypeResolver _typeResolver;

        public MetadataStore()
        {
            _typeReferenceTable = new TypeReferenceTable();
            TypeReferences = new TypeReferenceReader(_typeReferenceTable);
            var methodReferences = new MethodReferenceTable(_typeReferenceTable, _tuples);
            var fieldReferences = new FieldReferenceTable(_typeReferenceTable);
            var callTargets = new CallTargetTable(_tuples);
            var fieldAccesses = new FieldAccessTable();

            _modules = new ModuleRegistry(InitializeModule);
            Modules = new ModuleCatalog(_modules);
            _unresolvedTypes = new UnresolvedTypeTable(_typeReferenceTable, _modules);
            _genericParameters = new GenericParameterResolver(_typeReferenceTable, _modules);
            _typeResolver = new TypeResolver(_modules, _typeReferenceTable, _unresolvedTypes);
            var methodResolver = new MethodResolver(
                _modules,
                _typeResolver,
                _genericParameters,
                _tuples,
                methodReferences
            );
            var fieldResolver = new FieldResolver(_modules, _typeResolver, fieldReferences);

            var handles = new HandleResolver(
                _typeReferenceTable,
                _tuples,
                _typeResolver,
                _unresolvedTypes,
                methodReferences,
                callTargets,
                fieldReferences,
                fieldAccesses,
                methodResolver,
                fieldResolver
            );
            Types = new TypeCatalog(
                _modules,
                _typeReferenceTable,
                _typeResolver,
                _genericParameters,
                _unresolvedTypes
            );
            Methods = new MethodCatalog(
                _modules,
                _typeResolver,
                methodReferences,
                callTargets,
                methodResolver,
                handles,
                new MethodBodyReader(_modules, handles)
            );
            Fields = new FieldCatalog(
                _modules,
                _typeResolver,
                fieldReferences,
                fieldAccesses,
                fieldResolver
            );
            Properties = new PropertyCatalog(_modules, _typeReferenceTable, _typeResolver, Methods);
            Attributes = new AttributeCatalog(_modules, _typeResolver);
        }

        /// <summary>
        /// Adds a directory that is searched for the files of referenced assemblies before
        /// the default locations, recursively if <paramref name="recursive"/> is set.
        /// </summary>
        public void AddSearchDirectory(string directory, bool recursive) =>
            _modules.AddSearchDirectory(directory, recursive);

        /// <summary>
        /// Whether the file can be loaded as an assembly that has method bodies, i.e. is
        /// readable and not a reference assembly.
        /// </summary>
        public bool IsLoadableAssembly(string path) => _modules.IsLoadableAssembly(path);

        /// <summary>
        /// Opens the assembly file (or returns the already opened module for that file) and
        /// returns its module id. A copy of an assembly that is already loaded (same identity,
        /// same build) is treated as that assembly.
        /// Throws <see cref="BadImageFormatException"/> if the file is not a .NET assembly and
        /// <see cref="AmbiguousModuleException"/> if another build of the same assembly is
        /// already loaded.
        /// </summary>
        public int Load(string path) => _modules.LoadFile(path).Index;

        /// <summary>
        /// Resolves an assembly reference to the id of a loaded module, loading the file of
        /// the referenced assembly if necessary. Returns -1 when the assembly cannot be found.
        /// </summary>
        public int Resolve(AssemblyReferenceData reference) =>
            _modules.ResolveModule(reference)?.Index ?? -1;

        /// <summary>
        /// Resolves the assembly reference with the given full name, like
        /// <see cref="Resolve(AssemblyReferenceData)"/>.
        /// </summary>
        public int Resolve(string referenceFullName) =>
            Resolve(AssemblyNames.ParseReference(referenceFullName));

        /// <summary>
        /// The references that were resolved by searching, with the module version ids of
        /// the modules found (see <see cref="ModuleRegistry.SearchedReferences"/>).
        /// </summary>
        public IReadOnlyList<(string ReferenceFullName, Guid ModuleVersionId)> SearchedReferences =>
            _modules.SearchedReferences;

        /// <summary>The loaded modules.</summary>
        public ModuleCatalog Modules { get; }

        /// <summary>The structure of type references (see <see cref="TypeReferenceTable"/>).</summary>
        public TypeReferenceReader TypeReferences { get; }

        public TypeCatalog Types { get; }

        public MethodCatalog Methods { get; }

        public FieldCatalog Fields { get; }

        public PropertyCatalog Properties { get; }

        public AttributeCatalog Attributes { get; }

        private void InitializeModule(ModuleData module)
        {
            module.SignatureProvider = new SignatureProvider(
                _typeResolver,
                _genericParameters,
                _typeReferenceTable,
                module
            );
            module.AttributeTypeProvider = new AttributeTypeProvider(
                _modules,
                _typeResolver,
                _unresolvedTypes,
                _typeReferenceTable,
                module
            );
        }

        public void Dispose()
        {
            _modules.Dispose();
        }
    }
}
