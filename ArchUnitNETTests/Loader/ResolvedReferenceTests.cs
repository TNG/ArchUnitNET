using System.Linq;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Domain.Extensions;
using LoaderNamespace.ResolvedReferences;
using Xunit;

namespace ArchUnitNETTests.Loader
{
    /// <summary>
    /// How references in method bodies and attribute arguments are resolved to the types and
    /// members they refer to.
    /// </summary>
    public class ResolvedReferenceTests
    {
        private static readonly Architecture Architecture =
            StaticTestArchitectures.LoaderArchitecture;

        /// <summary>
        /// The constructor and the Get method of a multi-dimensional array type are provided
        /// by the runtime. They must not be confused with members of the element type that
        /// have the same name and signature.
        /// </summary>
        [Fact]
        public void MembersOfArrayTypesAreNotResolvedToMembersOfTheElementType()
        {
            var elementType = Architecture.GetITypeOfType(typeof(ArrayElement));
            var method = GetMethod(typeof(ResolvedReferenceExamples), "UseMultiDimensionalArray");

            var calls = method.MemberDependencies.OfType<MethodCallDependency>().ToList();

            Assert.Equal(2, calls.Count);
            Assert.All(
                calls,
                call =>
                {
                    Assert.DoesNotContain(call.TargetMember, elementType.Members);
                    Assert.Contains(
                        "LoaderNamespace.ResolvedReferences.ArrayElement[0...,0...]::",
                        call.TargetMember.FullName
                    );
                }
            );
            Assert.All(
                elementType.GetMethodMembers(),
                member => Assert.Empty(member.MemberBackwardsDependencies)
            );
        }

        [Fact]
        public void TypeArgumentsOfAttributesAreResolved()
        {
            var arguments = Architecture
                .GetITypeOfType(typeof(TypeArgumentExamples))
                .AttributeInstances.Single(instance =>
                    instance.Type.FullName == typeof(TypeArgumentAttribute).FullName
                )
                .AttributeArguments.Select(argument => (ITypeInstance<IType>)argument.Value)
                .ToList();

            Assert.Equal(5, arguments.Count);

            var dictionaryArray = arguments[0];
            Assert.Equal("System.Collections.Generic.Dictionary`2", dictionaryArray.Type.FullName);
            Assert.True(dictionaryArray.IsArray);
            Assert.Equal(new[] { 1 }, dictionaryArray.ArrayDimensions);
            var dictionaryArguments = dictionaryArray.GenericArguments.ToList();
            Assert.Equal("System.String", dictionaryArguments[0].Type.FullName);
            Assert.Equal("System.Collections.Generic.List`1", dictionaryArguments[1].Type.FullName);
            Assert.Equal(
                "System.Int32",
                Assert.Single(dictionaryArguments[1].GenericArguments).Type.FullName
            );

            var nested = arguments[1];
            Assert.Equal(typeof(TypeArgumentExamples.Nested).FullName, nested.Type.FullName);
            Assert.False(nested.Type is UnavailableType);

            var multiDimensional = arguments[2];
            Assert.Equal("System.Int32", multiDimensional.Type.FullName);
            Assert.Equal(new[] { 2 }, multiDimensional.ArrayDimensions);

            var otherAssembly = arguments[3];
            Assert.Equal(typeof(ClassNamespace.RegularClass).FullName, otherAssembly.Type.FullName);
            Assert.Equal("ClassAssembly", otherAssembly.Type.Assembly.Name.Split(',')[0]);

            var openGeneric = arguments[4];
            Assert.Equal("System.Collections.Generic.List`1", openGeneric.Type.FullName);
            Assert.Empty(openGeneric.GenericArguments);
        }

        private static MethodMember GetMethod(System.Type type, string name)
        {
            return Architecture
                .GetITypeOfType(type)
                .GetMethodMembers()
                .Single(method => method.Name.StartsWith(name + "("));
        }
    }
}
