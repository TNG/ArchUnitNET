using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Slices;
using ArchUnitNET.Loader;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;
using ArchUnitNET.xUnit;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace ArchUnitNETTests.ArchitectureTests
{
    public class ArchUnitArchitectureTests
    {
        private static readonly string DomainNamespace = typeof(Architecture).Namespace;
        private static readonly string LoaderNamespace = typeof(ArchLoader).Namespace;
        private static readonly string FluentNamespace = typeof(IArchRule).Namespace;
        private static readonly string MetadataNamespace = LoaderNamespace + ".Metadata";

        private readonly Architecture _architecture = new ArchLoader()
            .LoadAssembly(typeof(Architecture).Assembly)
            .Build();

        [Fact]
        public void DomainHasNoDependencyOnFluent()
        {
            Types()
                .That()
                .ResideInNamespace(DomainNamespace)
                .Should()
                .NotDependOnAny(Types().That().ResideInNamespace(FluentNamespace))
                .Check(_architecture);
        }

        [Fact]
        public void DomainHasNoDependencyOnLoader()
        {
            Types()
                .That()
                .ResideInNamespace(DomainNamespace)
                .Should()
                .NotDependOnAny(Types().That().ResideInNamespace(LoaderNamespace))
                .Check(_architecture);
        }

        [Fact]
        public void LoaderHasNoDependencyOnFluent()
        {
            Types()
                .That()
                .ResideInNamespace(LoaderNamespace)
                .Should()
                .NotDependOnAny(Types().That().ResideInNamespace(FluentNamespace))
                .Check(_architecture);
        }

        [Fact]
        public void FluentHasNoDependencyOnLoader()
        {
            Types()
                .That()
                .ResideInNamespace(FluentNamespace)
                .Should()
                .NotDependOnAny(Types().That().ResideInNamespace(LoaderNamespace))
                .Check(_architecture);
        }

        [Fact]
        public void MetadataHasNoDependencyOnDomain()
        {
            Types()
                .That()
                .ResideInNamespaceOrBelow(MetadataNamespace)
                .Should()
                .NotDependOnAnyTypesThat()
                .ResideInNamespaceOrBelow(DomainNamespace)
                .Check(_architecture);
        }

        /// <summary>
        /// The rest of the loader reads the metadata only through the views of the
        /// <see cref="MetadataStore"/>, by ids and type references: it never sees the
        /// metadata reader, its handles, a <see cref="ModuleData"/> or the tables behind the
        /// views.
        /// </summary>
        [Fact]
        public void LoaderUsesMetadataOnlyThroughTheMetadataStore()
        {
            Types()
                .That()
                .ResideInNamespace(LoaderNamespace)
                .Should()
                .NotDependOnAny(
                    Types(true)
                        .That()
                        .ResideInNamespaceOrBelow("System.Reflection.Metadata")
                        .Or()
                        .ResideInNamespaceOrBelow("System.Reflection.PortableExecutable")
                        .Or()
                        .Are(
                            typeof(ModuleData),
                            typeof(ModuleRegistry),
                            typeof(TypeReferenceTable),
                            typeof(HandleResolver)
                        )
                )
                .Check(_architecture);
        }
    }
}
