using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Exceptions;
using ArchUnitNETTests.AssemblyTestHelper;
using MethodMemberNamespace;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace ArchUnitNETTests.Fluent.Syntax.Elements
{
    // csharpier-ignore
    public class MethodMemberSyntaxElementsTests
    {
        [Fact]
        public async Task BeConstructorTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.ClassWithVirtualMethodConstructor).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeConstructor().AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreConstructors()).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.VirtualMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeConstructor().AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreConstructors()).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.ClassWithVirtualMethodConstructor, helper.ClassWithNonVirtualMethodConstructor).Should().BeConstructor().AssertNoViolations(helper);
            MethodMembers().That().Are(helper.ClassWithVirtualMethodConstructor, helper.VirtualMethod).Should().BeConstructor().AssertAnyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task NotBeConstructorTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.VirtualMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeConstructor().AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotConstructors()).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.ClassWithVirtualMethodConstructor).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeConstructor().AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotConstructors()).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.VirtualMethod, helper.NonVirtualMethod).Should().NotBeConstructor().AssertNoViolations(helper);
            MethodMembers().That().Are(helper.VirtualMethod, helper.ClassWithVirtualMethodConstructor).Should().NotBeConstructor().AssertAnyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public void ObsoleteNoConstructorMethodsKeepBehaviorAndDescription()
        {
            var helper = new MethodMemberAssemblyTestHelper();
            var method = MethodMembers().That().Are(helper.VirtualMethod);
            var constructor = MethodMembers().That().Are(helper.ClassWithVirtualMethodConstructor);

#pragma warning disable CS0618 // Type or member is obsolete
            var predicate = MethodMembers().That().AreNoConstructors();
            var methodRule = method.Should().BeNoConstructor();
            var constructorRule = constructor.Should().BeNoConstructor();
#pragma warning restore CS0618

            var selected = predicate.GetObjects(helper.Architecture).ToList();
            Assert.Contains(helper.VirtualMethod, selected);
            Assert.DoesNotContain(helper.ClassWithVirtualMethodConstructor, selected);
            Assert.True(methodRule.HasNoViolations(helper.Architecture));
            Assert.False(constructorRule.HasNoViolations(helper.Architecture));

            // Frozen rules are stored by description, so these must not change.
            Assert.EndsWith("are no constructors", predicate.Description);
            Assert.EndsWith("should be no constructor", methodRule.Description);
        }

        [Fact]
        public async Task BeVirtualTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.VirtualMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeVirtual().AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreVirtual()).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.NonVirtualMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeVirtual().AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreVirtual()).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.VirtualMethod, helper.OtherVirtualMethod).Should().BeVirtual().AssertNoViolations(helper);
            MethodMembers().That().Are(helper.VirtualMethod, helper.NonVirtualMethod).Should().BeVirtual().AssertAnyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task NotBeVirtualTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.NonVirtualMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeVirtual().AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotVirtual()).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.VirtualMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeVirtual().AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotVirtual()).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.NonVirtualMethod, helper.MethodReturningString).Should().NotBeVirtual().AssertNoViolations(helper);
            MethodMembers().That().Are(helper.NonVirtualMethod, helper.VirtualMethod).Should().NotBeVirtual().AssertAnyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task BeCalledByTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.CalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeCalledBy(helper.MethodDependencyClass).AssertNoViolations(helper);
            should.BeCalledBy(helper.MethodDependencyClassSystemType).AssertNoViolations(helper);
            should.BeCalledBy(Types().That().Are(helper.MethodDependencyClass)).AssertNoViolations(helper);
            should.BeCalledBy(new List<IType> { helper.MethodDependencyClass }).AssertNoViolations(helper);
            should.BeCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreCalledBy(helper.MethodDependencyClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(helper.MethodDependencyClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(Types().That().Are(helper.MethodDependencyClass))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(new List<IType> { helper.MethodDependencyClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.MethodWithoutDependencies).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeCalledBy(helper.MethodDependencyClass).AssertOnlyViolations(helper);
            should.BeCalledBy(helper.MethodDependencyClassSystemType).AssertOnlyViolations(helper);
            should.BeCalledBy(Types().That().Are(helper.MethodDependencyClass)).AssertOnlyViolations(helper);
            should.BeCalledBy(new List<IType> { helper.MethodDependencyClass }).AssertOnlyViolations(helper);
            should.BeCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreCalledBy(helper.MethodDependencyClass)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(helper.MethodDependencyClassSystemType)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(Types().That().Are(helper.MethodDependencyClass))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(new List<IType> { helper.MethodDependencyClass })).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple arguments");
            should = MethodMembers().That().Are(helper.CalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeCalledBy(helper.MethodDependencyClass, helper.OtherCallingClass).AssertNoViolations(helper);
            should.BeCalledBy(new List<IType> { helper.MethodDependencyClass, helper.OtherCallingClass }).AssertNoViolations(helper);
            should.BeCalledBy(helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType).AssertNoViolations(helper);
            should.BeCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreCalledBy(helper.MethodDependencyClass, helper.OtherCallingClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(new List<IType> { helper.MethodDependencyClass, helper.OtherCallingClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Empty arguments");
            should = MethodMembers().That().Are(helper.CalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeCalledBy().AssertOnlyViolations(helper);
            should.BeCalledBy(new List<IType>()).AssertOnlyViolations(helper);
            should.BeCalledBy(new List<System.Type>()).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreCalledBy()).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(new List<IType>())).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreCalledBy(new List<System.Type>())).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Type not in architecture");
            should = MethodMembers().That().Are(helper.CalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.BeCalledBy(new List<System.Type> { typeof(AttributeNamespace.ClassWithoutAttributes) }).AssertException<TypeDoesNotExistInArchitecture>(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreCalledBy(new List<System.Type> { typeof(AttributeNamespace.ClassWithoutAttributes) })).AssertException<TypeDoesNotExistInArchitecture>(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.CalledMethod, helper.OtherCalledMethod).Should().BeCalledBy(helper.MethodDependencyClass).AssertNoViolations(helper);
            MethodMembers().That().Are(helper.CalledMethod, helper.MethodWithoutDependencies).Should().BeCalledBy(helper.MethodDependencyClass).AssertAnyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task NotBeCalledByTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.MethodWithoutDependencies).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeCalledBy(helper.MethodDependencyClass).AssertNoViolations(helper);
            should.NotBeCalledBy(helper.MethodDependencyClassSystemType).AssertNoViolations(helper);
            should.NotBeCalledBy(Types().That().Are(helper.MethodDependencyClass)).AssertNoViolations(helper);
            should.NotBeCalledBy(new List<IType> { helper.MethodDependencyClass }).AssertNoViolations(helper);
            should.NotBeCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotCalledBy(helper.MethodDependencyClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(helper.MethodDependencyClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(Types().That().Are(helper.MethodDependencyClass))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(new List<IType> { helper.MethodDependencyClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.CalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeCalledBy(helper.MethodDependencyClass).AssertOnlyViolations(helper);
            should.NotBeCalledBy(helper.MethodDependencyClassSystemType).AssertOnlyViolations(helper);
            should.NotBeCalledBy(Types().That().Are(helper.MethodDependencyClass)).AssertOnlyViolations(helper);
            should.NotBeCalledBy(new List<IType> { helper.MethodDependencyClass }).AssertOnlyViolations(helper);
            should.NotBeCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotCalledBy(helper.MethodDependencyClass)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(helper.MethodDependencyClassSystemType)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(Types().That().Are(helper.MethodDependencyClass))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(new List<IType> { helper.MethodDependencyClass })).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple arguments");
            should = MethodMembers().That().Are(helper.MethodWithoutDependencies).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeCalledBy(helper.MethodDependencyClass, helper.OtherCallingClass).AssertNoViolations(helper);
            should.NotBeCalledBy(new List<IType> { helper.MethodDependencyClass, helper.OtherCallingClass }).AssertNoViolations(helper);
            should.NotBeCalledBy(helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType).AssertNoViolations(helper);
            should.NotBeCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotCalledBy(helper.MethodDependencyClass, helper.OtherCallingClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(new List<IType> { helper.MethodDependencyClass, helper.OtherCallingClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(new List<System.Type> { helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Empty arguments");
            should = MethodMembers().That().Are(helper.CalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeCalledBy().AssertNoViolations(helper);
            should.NotBeCalledBy(new List<IType>()).AssertNoViolations(helper);
            should.NotBeCalledBy(new List<System.Type>()).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotCalledBy()).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(new List<IType>())).AssertNoViolations(helper);
            should.Be(MethodMembers().That().AreNotCalledBy(new List<System.Type>())).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Type not in architecture");
            should = MethodMembers().That().Are(helper.CalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotBeCalledBy(new List<System.Type> { typeof(AttributeNamespace.ClassWithoutAttributes) }).AssertException<TypeDoesNotExistInArchitecture>(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().AreNotCalledBy(new List<System.Type> { typeof(AttributeNamespace.ClassWithoutAttributes) })).AssertException<TypeDoesNotExistInArchitecture>(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.MethodWithoutDependencies, helper.MethodCallingCalledMethod).Should().NotBeCalledBy(helper.MethodDependencyClass).AssertNoViolations(helper);
            MethodMembers().That().Are(helper.CalledMethod, helper.MethodWithoutDependencies).Should().NotBeCalledBy(helper.MethodDependencyClass).AssertAnyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task HaveDependencyInMethodBodyToTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.MethodCallingCalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveDependencyInMethodBodyTo(helper.MethodDependencyClass).AssertNoViolations(helper);
            should.HaveDependencyInMethodBodyTo(helper.MethodDependencyClassSystemType).AssertNoViolations(helper);
            should.HaveDependencyInMethodBodyTo(Types().That().Are(helper.MethodDependencyClass)).AssertNoViolations(helper);
            should.HaveDependencyInMethodBodyTo(new List<IType> { helper.MethodDependencyClass }).AssertNoViolations(helper);
            should.HaveDependencyInMethodBodyTo(new List<System.Type> { helper.MethodDependencyClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(helper.MethodDependencyClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(helper.MethodDependencyClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(Types().That().Are(helper.MethodDependencyClass))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<IType> { helper.MethodDependencyClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<System.Type> { helper.MethodDependencyClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.MethodWithoutDependencies).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveDependencyInMethodBodyTo(helper.OtherCallingClass).AssertOnlyViolations(helper);
            should.HaveDependencyInMethodBodyTo(helper.OtherCallingClassSystemType).AssertOnlyViolations(helper);
            should.HaveDependencyInMethodBodyTo(Types().That().Are(helper.OtherCallingClass)).AssertOnlyViolations(helper);
            should.HaveDependencyInMethodBodyTo(new List<IType> { helper.OtherCallingClass }).AssertOnlyViolations(helper);
            should.HaveDependencyInMethodBodyTo(new List<System.Type> { helper.OtherCallingClassSystemType }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(helper.OtherCallingClass)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(helper.OtherCallingClassSystemType)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(Types().That().Are(helper.OtherCallingClass))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<IType> { helper.OtherCallingClass })).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<System.Type> { helper.OtherCallingClassSystemType })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple arguments");
            should = MethodMembers().That().Are(helper.MethodCallingCalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveDependencyInMethodBodyTo(helper.MethodDependencyClass, helper.OtherCallingClass).AssertNoViolations(helper);
            should.HaveDependencyInMethodBodyTo(new List<IType> { helper.MethodDependencyClass, helper.OtherCallingClass }).AssertNoViolations(helper);
            should.HaveDependencyInMethodBodyTo(helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType).AssertNoViolations(helper);
            should.HaveDependencyInMethodBodyTo(new List<System.Type> { helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(helper.MethodDependencyClass, helper.OtherCallingClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<IType> { helper.MethodDependencyClass, helper.OtherCallingClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<System.Type> { helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Empty arguments");
            should = MethodMembers().That().Are(helper.MethodCallingCalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveDependencyInMethodBodyTo().AssertOnlyViolations(helper);
            should.HaveDependencyInMethodBodyTo(new List<IType>()).AssertOnlyViolations(helper);
            should.HaveDependencyInMethodBodyTo(new List<System.Type>()).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo()).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<IType>())).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<System.Type>())).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Type not in architecture");
            should = MethodMembers().That().Are(helper.MethodCallingCalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveDependencyInMethodBodyTo(new List<System.Type> { typeof(AttributeNamespace.ClassWithoutAttributes) }).AssertException<TypeDoesNotExistInArchitecture>(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveDependencyInMethodBodyTo(new List<System.Type> { typeof(AttributeNamespace.ClassWithoutAttributes) })).AssertException<TypeDoesNotExistInArchitecture>(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.MethodCallingCalledMethod, helper.AnotherMethodCallingCalledMethod).Should().HaveDependencyInMethodBodyTo(helper.MethodDependencyClass).AssertNoViolations(helper);
            MethodMembers().That().Are(helper.MethodCallingCalledMethod, helper.MethodWithoutDependencies).Should().HaveDependencyInMethodBodyTo(helper.MethodDependencyClass).AssertAnyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task NotHaveDependencyInMethodBodyToTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.MethodWithoutDependencies).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveDependencyInMethodBodyTo(helper.OtherCallingClass).AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(helper.OtherCallingClassSystemType).AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(Types().That().Are(helper.OtherCallingClass)).AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(new List<IType> { helper.OtherCallingClass }).AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(new List<System.Type> { helper.OtherCallingClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(helper.OtherCallingClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(helper.OtherCallingClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(Types().That().Are(helper.OtherCallingClass))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<IType> { helper.OtherCallingClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<System.Type> { helper.OtherCallingClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.MethodCallingCalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveDependencyInMethodBodyTo(helper.MethodDependencyClass).AssertOnlyViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(helper.MethodDependencyClassSystemType).AssertOnlyViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(Types().That().Are(helper.MethodDependencyClass)).AssertOnlyViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(new List<IType> { helper.MethodDependencyClass }).AssertOnlyViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(new List<System.Type> { helper.MethodDependencyClassSystemType }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(helper.MethodDependencyClass)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(helper.MethodDependencyClassSystemType)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(Types().That().Are(helper.MethodDependencyClass))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<IType> { helper.MethodDependencyClass })).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<System.Type> { helper.MethodDependencyClassSystemType })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple arguments");
            should = MethodMembers().That().Are(helper.MethodWithoutDependencies).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveDependencyInMethodBodyTo(helper.MethodDependencyClass, helper.OtherCallingClass).AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(new List<IType> { helper.MethodDependencyClass, helper.OtherCallingClass }).AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType).AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(new List<System.Type> { helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(helper.MethodDependencyClass, helper.OtherCallingClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<IType> { helper.MethodDependencyClass, helper.OtherCallingClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<System.Type> { helper.MethodDependencyClassSystemType, helper.OtherCallingClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Empty arguments");
            should = MethodMembers().That().Are(helper.MethodCallingCalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveDependencyInMethodBodyTo().AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(new List<IType>()).AssertNoViolations(helper);
            should.NotHaveDependencyInMethodBodyTo(new List<System.Type>()).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo()).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<IType>())).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<System.Type>())).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Type not in architecture");
            should = MethodMembers().That().Are(helper.MethodCallingCalledMethod).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveDependencyInMethodBodyTo(new List<System.Type> { typeof(AttributeNamespace.ClassWithoutAttributes) }).AssertException<TypeDoesNotExistInArchitecture>(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveDependencyInMethodBodyTo(new List<System.Type> { typeof(AttributeNamespace.ClassWithoutAttributes) })).AssertException<TypeDoesNotExistInArchitecture>(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.MethodWithoutDependencies, helper.CalledMethod).Should().NotHaveDependencyInMethodBodyTo(helper.OtherCallingClass).AssertNoViolations(helper);
            MethodMembers().That().Are(helper.MethodCallingCalledMethod, helper.MethodWithoutDependencies).Should().NotHaveDependencyInMethodBodyTo(helper.MethodDependencyClass).AssertAnyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task HaveReturnTypeTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.MethodReturningRegularClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveReturnType(helper.RegularClass).AssertNoViolations(helper);
            should.HaveReturnType(helper.RegularClassSystemType).AssertNoViolations(helper);
            should.HaveReturnType(Types().That().Are(helper.RegularClass)).AssertNoViolations(helper);
            should.HaveReturnType(new List<IType> { helper.RegularClass }).AssertNoViolations(helper);
            should.HaveReturnType(new List<System.Type> { helper.RegularClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveReturnType(helper.RegularClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(helper.RegularClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(Types().That().Are(helper.RegularClass))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<IType> { helper.RegularClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<System.Type> { helper.RegularClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.MethodReturningRegularClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveReturnType(helper.OtherRegularClass).AssertOnlyViolations(helper);
            should.HaveReturnType(helper.OtherRegularClassSystemType).AssertOnlyViolations(helper);
            should.HaveReturnType(Types().That().Are(helper.OtherRegularClass)).AssertOnlyViolations(helper);
            should.HaveReturnType(new List<IType> { helper.OtherRegularClass }).AssertOnlyViolations(helper);
            should.HaveReturnType(new List<System.Type> { helper.OtherRegularClassSystemType }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveReturnType(helper.OtherRegularClass)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(helper.OtherRegularClassSystemType)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(Types().That().Are(helper.OtherRegularClass))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<IType> { helper.OtherRegularClass })).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<System.Type> { helper.OtherRegularClassSystemType })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple arguments");
            should = MethodMembers().That().Are(helper.MethodReturningRegularClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveReturnType(helper.RegularClass, helper.OtherRegularClass).AssertNoViolations(helper);
            should.HaveReturnType(new List<IType> { helper.RegularClass, helper.OtherRegularClass }).AssertNoViolations(helper);
            should.HaveReturnType(helper.RegularClassSystemType, helper.OtherRegularClassSystemType).AssertNoViolations(helper);
            should.HaveReturnType(new List<System.Type> { helper.RegularClassSystemType, helper.OtherRegularClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveReturnType(helper.RegularClass, helper.OtherRegularClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<IType> { helper.RegularClass, helper.OtherRegularClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(helper.RegularClassSystemType, helper.OtherRegularClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<System.Type> { helper.RegularClassSystemType, helper.OtherRegularClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Empty arguments");
            should = MethodMembers().That().Are(helper.MethodReturningRegularClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveReturnType().AssertOnlyViolations(helper);
            should.HaveReturnType(Types().That().Are(new List<IType>())).AssertOnlyViolations(helper);
            should.HaveReturnType(new List<IType>()).AssertOnlyViolations(helper);
            should.HaveReturnType(new List<System.Type>()).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveReturnType()).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(Types().That().Are(new List<IType>()))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<IType>())).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<System.Type>())).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.MethodReturningRegularClass, helper.MethodReturningOtherRegularClass).Should().HaveReturnType(helper.RegularClass).AssertAnyViolations(helper);
            MethodMembers().That().Are(helper.MethodReturningRegularClass, helper.MethodReturningOtherRegularClass).Should().HaveReturnType(helper.RegularClass, helper.OtherRegularClass).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Open generic System.Type matches closed generic IType");
            should = MethodMembers().That().Are(helper.MethodReturningGenericClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveReturnType(typeof(GenericClass<>)).AssertNoViolations(helper);
            should.HaveReturnType(new List<System.Type> { typeof(GenericClass<>) }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveReturnType(typeof(GenericClass<>))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<System.Type> { typeof(GenericClass<>) })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Specific closed generic System.Type matches exact return type");
            should = MethodMembers().That().Are(helper.MethodReturningGenericClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveReturnType(typeof(GenericClass<RegularClass>)).AssertNoViolations(helper);
            should.HaveReturnType(new List<System.Type> { typeof(GenericClass<RegularClass>) }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveReturnType(typeof(GenericClass<RegularClass>))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<System.Type> { typeof(GenericClass<RegularClass>) })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Specific closed generic System.Type rejects wrong generic argument");
            should = MethodMembers().That().Are(helper.MethodReturningGenericClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveReturnType(typeof(GenericClass<OtherRegularClass>)).AssertOnlyViolations(helper);
            should.HaveReturnType(new List<System.Type> { typeof(GenericClass<OtherRegularClass>) }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveReturnType(typeof(GenericClass<OtherRegularClass>))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().HaveReturnType(new List<System.Type> { typeof(GenericClass<OtherRegularClass>) })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Two-arg open generic System.Type matches two-arg closed generic");
            should = MethodMembers().That().Are(helper.MethodReturningTwoArgGenericClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.HaveReturnType(typeof(GenericClass<,>)).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().HaveReturnType(typeof(GenericClass<,>))).AssertNoViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task DoNotHaveReturnTypeTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            var should = MethodMembers().That().Are(helper.MethodReturningRegularClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveReturnType(helper.OtherRegularClass).AssertNoViolations(helper);
            should.NotHaveReturnType(helper.OtherRegularClassSystemType).AssertNoViolations(helper);
            should.NotHaveReturnType(Types().That().Are(helper.OtherRegularClass)).AssertNoViolations(helper);
            should.NotHaveReturnType(new List<IType> { helper.OtherRegularClass }).AssertNoViolations(helper);
            should.NotHaveReturnType(new List<System.Type> { helper.OtherRegularClassSystemType }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveReturnType(helper.OtherRegularClass)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(helper.OtherRegularClassSystemType)).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(Types().That().Are(helper.OtherRegularClass))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<IType> { helper.OtherRegularClass })).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<System.Type> { helper.OtherRegularClassSystemType })).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            should = MethodMembers().That().Are(helper.MethodReturningRegularClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveReturnType(helper.RegularClass).AssertOnlyViolations(helper);
            should.NotHaveReturnType(helper.RegularClassSystemType).AssertOnlyViolations(helper);
            should.NotHaveReturnType(Types().That().Are(helper.RegularClass)).AssertOnlyViolations(helper);
            should.NotHaveReturnType(new List<IType> { helper.RegularClass }).AssertOnlyViolations(helper);
            should.NotHaveReturnType(new List<System.Type> { helper.RegularClassSystemType }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveReturnType(helper.RegularClass)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(helper.RegularClassSystemType)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(Types().That().Are(helper.RegularClass))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<IType> { helper.RegularClass })).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<System.Type> { helper.RegularClassSystemType })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Multiple arguments");
            should = MethodMembers().That().Are(helper.MethodReturningRegularClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveReturnType(helper.OtherRegularClass, helper.RegularClass).AssertOnlyViolations(helper);
            should.NotHaveReturnType(new List<IType> { helper.OtherRegularClass, helper.RegularClass }).AssertOnlyViolations(helper);
            should.NotHaveReturnType(helper.OtherRegularClassSystemType, helper.RegularClassSystemType).AssertOnlyViolations(helper);
            should.NotHaveReturnType(new List<System.Type> { helper.OtherRegularClassSystemType, helper.RegularClassSystemType }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveReturnType(helper.OtherRegularClass, helper.RegularClass)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<IType> { helper.OtherRegularClass, helper.RegularClass })).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(helper.OtherRegularClassSystemType, helper.RegularClassSystemType)).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<System.Type> { helper.OtherRegularClassSystemType, helper.RegularClassSystemType })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Empty arguments");
            should = MethodMembers().That().Are(helper.MethodReturningRegularClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveReturnType().AssertNoViolations(helper);
            should.NotHaveReturnType(Types().That().Are(new List<IType>())).AssertNoViolations(helper);
            should.NotHaveReturnType(new List<IType>()).AssertNoViolations(helper);
            should.NotHaveReturnType(new List<System.Type>()).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveReturnType()).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(Types().That().Are(new List<IType>()))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<IType>())).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<System.Type>())).AssertNoViolations(helper);

            helper.AddSnapshotHeader("Multiple inputs");
            MethodMembers().That().Are(helper.MethodReturningRegularClass, helper.MethodReturningOtherRegularClass).Should().NotHaveReturnType(helper.RegularClass).AssertAnyViolations(helper);

            helper.AddSnapshotHeader("Open generic System.Type matches closed generic for negation");
            should = MethodMembers().That().Are(helper.MethodReturningGenericClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveReturnType(typeof(GenericClass<>)).AssertOnlyViolations(helper);
            should.NotHaveReturnType(new List<System.Type> { typeof(GenericClass<>) }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveReturnType(typeof(GenericClass<>))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<System.Type> { typeof(GenericClass<>) })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Specific closed generic System.Type for negation");
            should = MethodMembers().That().Are(helper.MethodReturningGenericClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveReturnType(typeof(GenericClass<RegularClass>)).AssertOnlyViolations(helper);
            should.NotHaveReturnType(new List<System.Type> { typeof(GenericClass<RegularClass>) }).AssertOnlyViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveReturnType(typeof(GenericClass<RegularClass>))).AssertOnlyViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<System.Type> { typeof(GenericClass<RegularClass>) })).AssertOnlyViolations(helper);

            helper.AddSnapshotHeader("Wrong closed generic System.Type is not a violation for negation");
            should = MethodMembers().That().Are(helper.MethodReturningGenericClass).Should();

            helper.AddSnapshotSubHeader("Conditions");
            should.NotHaveReturnType(typeof(GenericClass<OtherRegularClass>)).AssertNoViolations(helper);
            should.NotHaveReturnType(new List<System.Type> { typeof(GenericClass<OtherRegularClass>) }).AssertNoViolations(helper);

            helper.AddSnapshotSubHeader("Predicates");
            should.Be(MethodMembers().That().DoNotHaveReturnType(typeof(GenericClass<OtherRegularClass>))).AssertNoViolations(helper);
            should.Be(MethodMembers().That().DoNotHaveReturnType(new List<System.Type> { typeof(GenericClass<OtherRegularClass>) })).AssertNoViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task HaveReturnTypeWithAmbiguousReturnTypeTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader(
                "Failure message disambiguates return type with the same full name in multiple assemblies"
            );
            var should = MethodMembers().That().Are(helper.MethodWithAmbiguousReturnType).Should();

            should.HaveReturnType(helper.RegularClass).AssertOnlyViolations(helper);
            should.NotHaveReturnType(helper.AmbiguousReturnType).AssertOnlyViolations(helper);

            await helper.AssertSnapshotMatches();
        }

        [Fact]
        public async Task BeMethodMembersThatTest()
        {
            var helper = new MethodMemberAssemblyTestHelper();

            helper.AddSnapshotHeader("No violations");
            MethodMembers().That().Are(helper.ClassWithVirtualMethodConstructor).Should().BeMethodMembersThat().AreConstructors().AssertNoViolations(helper);

            helper.AddSnapshotHeader("Violations");
            MethodMembers().That().Are(helper.VirtualMethod).Should().BeMethodMembersThat().AreConstructors().AssertOnlyViolations(helper);

            await helper.AssertSnapshotMatches();
        }
    }
}
