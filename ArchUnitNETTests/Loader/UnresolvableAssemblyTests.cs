using System;
using System.IO;
using System.Linq;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.Loader;
using Xunit;

namespace ArchUnitNETTests.Loader
{
    /// <summary>
    /// Tests that loader code handles assemblies whose dependencies cannot be resolved
    /// (e.g. when a referenced assembly is not present in the output directory).
    ///
    /// FilteredDirectoryLoaderTestAssembly references FilteredDirectoryUnavailableTypesAssembly,
    /// which is not copied to the output directory (Private=False).
    /// </summary>
    public class UnresolvableAssemblyTests
    {
        private const string UnavailableNamespace = "FilteredDirectoryUnavailableTypesAssembly";

        private static readonly Architecture Architecture = new ArchLoader()
            .LoadFilteredDirectory(
                FilteredDirectoryLoaderTestAssemblyDir,
                "FilteredDirectoryLoaderTestAssembly.dll",
                SearchOption.AllDirectories
            )
            .Build();

        private static string RepoRoot =>
            AppDomain.CurrentDomain.BaseDirectory[
                ..AppDomain.CurrentDomain.BaseDirectory.IndexOf(
                    @"ArchUnitNETTests",
                    StringComparison.InvariantCulture
                )
            ];

        private static string FilteredDirectoryLoaderTestAssemblyDir =>
            Path.Combine(RepoRoot, "TestAssemblies", "FilteredDirectoryLoaderTestAssembly");

        /// <summary>
        /// DerivedAttribute extends BaseAttribute from the unavailable assembly. Whether
        /// BaseAttribute is an attribute cannot be known, so DerivedAttribute is loaded as a
        /// plain class. Building the architecture must not fail on the unresolvable base type.
        /// </summary>
        [Fact]
        public void TypeWithUnresolvableBaseTypeIsLoadedAsClass()
        {
            var derivedAttribute = GetLoadedType("DerivedAttribute");

            Assert.IsType<Class>(derivedAttribute);
            Assert.Contains(
                Architecture.ReferencedTypes,
                type =>
                    type is UnavailableType
                    && type.FullName == UnavailableNamespace + ".BaseAttribute"
            );
        }

        /// <summary>
        /// DerivedAttribute's constructor calls BaseAttribute..ctor(), which is declared in
        /// the unavailable assembly. The call is reported with a stub method as target, which
        /// is not compiler generated, as nothing is known about it.
        /// </summary>
        [Fact]
        public void CallToMethodOfUnresolvableAssemblyTargetsStubMethod()
        {
            var constructor = GetLoadedType("DerivedAttribute")
                .GetMethodMembers()
                .Single(method => method.MethodForm == MethodForm.Constructor);

            var call = constructor.MemberDependencies.OfType<MethodCallDependency>().Single();

            Assert.Equal(UnavailableNamespace + ".BaseAttribute", call.Target.FullName);
            Assert.True(((MethodMember)call.TargetMember).IsStub);
            Assert.False(call.TargetMember.IsCompilerGenerated);
            Assert.Equal(
                "System.Void " + UnavailableNamespace + ".BaseAttribute::.ctor()",
                call.TargetMember.FullName
            );
        }

        /// <summary>
        /// UnavailableFieldAssigner.AssignUnavailableField assigns to UnavailableFieldHolder.Value,
        /// a static field declared in the unavailable assembly. The access is reported with a
        /// stub field as target.
        /// </summary>
        [Fact]
        public void AccessToFieldOfUnresolvableAssemblyTargetsStubField()
        {
            var method = GetLoadedType("UnavailableFieldAssigner")
                .GetMethodMembers()
                .Single(member => member.Name == "AssignUnavailableField()");

            var access = method.MemberDependencies.OfType<AccessFieldDependency>().Single();

            Assert.Equal(UnavailableNamespace + ".UnavailableFieldHolder", access.Target.FullName);
            Assert.Equal("Value", access.TargetMember.Name);
            Assert.Null(access.TargetMember.IsStatic);
        }

        /// <summary>
        /// The size of an enum value in an attribute is only known from the enum's definition.
        /// If that is in the unavailable assembly, the attribute is kept without arguments.
        /// </summary>
        [Fact]
        public void AttributeWithEnumArgumentFromUnresolvableAssemblyHasNoArguments()
        {
            var type = GetLoadedType("ClassWithUnavailableEnumAttribute");

            var attributeInstance = Assert.Single(type.AttributeInstances);
            Assert.Equal(
                UnavailableNamespace + ".EnumArgumentAttribute",
                attributeInstance.Type.FullName
            );
            Assert.Empty(attributeInstance.AttributeArguments);
        }

        /// <summary>
        /// FilteredDirectoryLoaderTestAssembly uses Serilog, which is a package reference
        /// and therefore not in the loaded directory either. Its types are unavailable types
        /// that still know the assembly they come from.
        /// </summary>
        [Fact]
        public void TypeOfUnavailablePackageIsUnavailableTypeOfItsAssembly()
        {
            var loggerType = Architecture.ReferencedTypes.WhereFullNameIs("Serilog.ILogger");

            Assert.IsType<UnavailableType>(loggerType);
            Assert.Equal("Serilog", loggerType.Assembly.Name);
        }

        /// <summary>
        /// End-to-end check that <see cref="ArchLoader" /> can load and build an architecture
        /// from FilteredDirectoryLoaderTestAssembly, including its direct dependencies,
        /// when one of those dependencies (FilteredDirectoryUnavailableTypesAssembly) cannot be
        /// resolved. That assembly is not copied to the output directory (Private=False), so
        /// base types such as BaseAttribute and member and field references into it cannot
        /// be resolved during loading.
        ///
        /// The test passes if loading and building finish without throwing an exception.
        ///
        /// Exercises <see cref="ArchLoader.LoadFilteredDirectoryIncludingDependencies" /> →
        /// ... → <see cref="DotNetCoreAssemblyResolver.Resolve(Mono.Cecil.AssemblyNameReference, Mono.Cecil.ReaderParameters)"/>
        /// </summary>
        [Fact]
        public void ArchLoader_HandlesFallbackToDefaultAssemblyResolverForUnavailableAssemblyWithoutException()
        {
            var assemblyDir = FilteredDirectoryLoaderTestAssemblyDir;
            Assert.True(
                Directory.Exists(assemblyDir),
                $"Test assembly directory not found at {assemblyDir}"
            );

            var architecture = new ArchLoader()
                .LoadFilteredDirectoryIncludingDependencies(
                    assemblyDir,
                    "FilteredDirectoryLoaderTestAssembly.dll",
                    false,
                    SearchOption.AllDirectories
                )
                .Build();
        }

        private static IType GetLoadedType(string name)
        {
            return Architecture.Types.Single(type =>
                type.FullName == "FilteredDirectoryLoaderTestAssembly." + name
            );
        }
    }
}
