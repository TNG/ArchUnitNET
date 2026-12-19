using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using ArchUnitNETTests.Domain.Dependencies.Attributes;
using ArchUnitNETTests.Domain.Dependencies.Members;
using TestAssembly;
using TypeNamespace;

// ReSharper disable InconsistentNaming

namespace ArchUnitNETTests
{
    public static class StaticTestArchitectures
    {
        public static readonly Architecture AttributeDependencyTestArchitecture = new ArchLoader()
            .LoadAssemblies(typeof(ClassWithExampleAttribute).Assembly, typeof(Class1).Assembly)
            .Build();

        public static readonly Architecture ArchUnitNETTestArchitecture = new ArchLoader()
            .LoadAssemblies(typeof(BaseClass).Assembly)
            .Build();

        public static readonly Architecture AttributeArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(typeof(AttributeNamespace.ClassWithoutAttributes).Assembly)
            .Build();

        public static readonly Architecture TypeDependencyArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(typeof(TypeDependencyNamespace.BaseClass).Assembly)
            .Build();

        public static readonly Architecture MethodDependencyArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(typeof(MethodDependencyNamespace.MethodDependencyClass).Assembly)
            .Build();

        public static readonly Architecture LoaderTestArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(
                typeof(DuplicateFullNameAssembly.DuplicateFullNameAssembly).Assembly,
                typeof(OtherDuplicateFullNameAssembly.OtherDuplicateFullNameAssembly).Assembly
            )
            .Build();

        public static readonly Architecture VisibilityArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(typeof(VisibilityNamespace.PublicClass).Assembly)
            .Build();

        public static readonly Architecture TypeArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(typeof(TypeNamespace.RegularClass).Assembly)
            .Build();

        /// <summary>
        /// Two loaded assemblies, so that the moreAssemblies slot of ResideInAssembly and
        /// NotResideInAssembly can be exercised with an assembly that is loaded but does not match.
        /// Against a single-assembly architecture every such argument either matches or throws
        /// AssemblyDoesNotExistInArchitecture.
        /// </summary>
        public static readonly Architecture TypeAndClassArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(
                typeof(TypeNamespace.RegularClass).Assembly,
                typeof(ClassNamespace.RegularClass).Assembly
            )
            .Build();

        public static readonly Architecture MethodMemberArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(
                typeof(MethodMemberNamespace.RegularClass).Assembly,
                typeof(DuplicateFullNameAssembly.DuplicateFullNameAssembly).Assembly,
                typeof(OtherDuplicateFullNameAssembly.OtherDuplicateFullNameAssembly).Assembly
            )
            .Build();

        public static readonly Architecture PropertyMemberArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(typeof(PropertyMemberNamespace.ClassWithWritableProperty).Assembly)
            .Build();

        public static readonly Architecture ClassArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(typeof(ClassNamespace.RegularClass).Assembly)
            .Build();

        public static readonly Architecture SlicesTestArchitecture = new ArchLoader()
            .LoadAssemblies(
                typeof(SlicesTestAssembly.MultipleSubnamespaces.Slice1.Slice1Class).Assembly
            )
            .Build();

        public static readonly Architecture OptimizedArchitecture = new ArchLoader()
            .LoadAssemblies(typeof(OptimizedAssembly.ClassWithAsyncMethod).Assembly)
            .Build();

        public static readonly Architecture LoaderArchitecture = new ArchLoader()
            .WithoutRuleEvaluationCache()
            .WithoutArchitectureCache()
            .LoadAssemblies(
                typeof(LoaderNamespace.FunctionPointers.ClassWithFunctionPointerField).Assembly
            )
            .Build();

        public static readonly Architecture ArchUnitNETTestAssemblyArchitecture = new ArchLoader()
            .LoadAssemblies(typeof(Class1).Assembly)
            .Build();

        public static readonly Architecture FullArchUnitNETArchitecture = new ArchLoader()
            .LoadAssemblies(
                typeof(Architecture).Assembly,
                typeof(BaseClass).Assembly,
                typeof(Class1).Assembly,
                typeof(FailedArchRuleException).Assembly
            )
            .Build();

        public static readonly Architecture ArchUnitNETTestArchitectureWithDependencies =
            new ArchLoader()
                .LoadAssembliesIncludingDependencies(typeof(BaseClass).Assembly)
                .Build();

        public static readonly Architecture ArchUnitNETTestAssemblyArchitectureWithDependencies =
            new ArchLoader().LoadAssembliesIncludingDependencies(typeof(Class1).Assembly).Build();

        public static readonly Architecture FullArchUnitNETArchitectureWithDependencies =
            new ArchLoader()
                .LoadAssembliesIncludingDependencies(
                    typeof(Architecture).Assembly,
                    typeof(BaseClass).Assembly,
                    typeof(Class1).Assembly,
                    typeof(FailedArchRuleException).Assembly
                )
                .Build();
    }
}
