using System.Linq;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Domain.Extensions;
using LoaderNamespace.ResolvedReferences;
using Xunit;

namespace ArchUnitNETTests.Loader
{
    /// <summary>
    /// References to members are resolved to their definitions: the target of a dependency
    /// is the member as it is declared, and the generic arguments used at the reference are
    /// carried by the dependency.
    /// </summary>
    public class ResolvedReferenceTests
    {
        private static readonly Architecture Architecture =
            StaticTestArchitectures.LoaderArchitecture;

        [Fact]
        public void CallToGenericMethodOfOtherAssemblyTargetsItsDefinition()
        {
            var method = GetMethod(typeof(ResolvedReferenceExamples), "CallGenericFrameworkMethod");

            var call = method
                .MemberDependencies.OfType<MethodCallDependency>()
                .Single(dependency => dependency.TargetMember.Name.StartsWith("Where("));

            Assert.Equal(
                "System.Collections.Generic.IEnumerable`1<TSource> System.Linq.Enumerable::Where("
                    + "System.Collections.Generic.IEnumerable`1<TSource>,"
                    + "System.Func`2<TSource,System.Boolean>)<TSource>",
                call.TargetMember.FullName
            );
            var targetMethod = (MethodMember)call.TargetMember;
            Assert.False(targetMethod.IsStub);
            Assert.True(targetMethod.IsGeneric);
            Assert.Equal("TSource", Assert.Single(targetMethod.GenericParameters).Name);
            Assert.Equal(
                "System.String",
                Assert.Single(call.TargetMemberGenericArguments).Type.FullName
            );
        }

        /// <summary>
        /// The generic parameters of a referenced method are part of the architecture, like
        /// those of loaded types, and know their declarer.
        /// </summary>
        [Fact]
        public void GenericParameterOfMethodOfOtherAssemblyHasItsDeclarer()
        {
            var method = GetMethod(typeof(ResolvedReferenceExamples), "CallGenericFrameworkMethod");
            var targetMethod = (MethodMember)
                method
                    .MemberDependencies.OfType<MethodCallDependency>()
                    .Single(dependency => dependency.TargetMember.Name.StartsWith("Where("))
                    .TargetMember;

            var genericParameter = Assert.Single(targetMethod.GenericParameters);

            Assert.Same(targetMethod, genericParameter.DeclaringMethod);
            Assert.Equal("System.Linq.Enumerable", genericParameter.DeclaringType.FullName);
            Assert.StartsWith(
                genericParameter.FullName + ", System.Linq,",
                genericParameter.AssemblyQualifiedName
            );
            Assert.Contains(genericParameter, Architecture.GenericParameters);
        }

        [Fact]
        public void AllGenericParametersHaveTheirDeclarer()
        {
            Assert.All(
                Architecture.GenericParameters,
                genericParameter =>
                {
                    Assert.NotNull(genericParameter.DeclaringType);
                    Assert.Equal(
                        genericParameter.DeclarerIsMethod,
                        genericParameter.DeclaringMethod != null
                    );
                }
            );
        }

        [Fact]
        public void CallToMethodOfGenericTypeTargetsItsDefinition()
        {
            var method = GetMethod(typeof(ResolvedReferenceExamples), "CallMethodOfGenericType");

            var call = method
                .MemberDependencies.OfType<MethodCallDependency>()
                .Single(dependency => dependency.TargetMember.Name.StartsWith("Add("));

            Assert.Equal(
                "System.Void System.Collections.Generic.List`1::Add(T)",
                call.TargetMember.FullName
            );
            Assert.Equal("System.Collections.Generic.List`1", call.Target.FullName);
            Assert.Equal("System.Int32", Assert.Single(call.TargetGenericArguments).Type.FullName);
        }

        [Fact]
        public void CallWithinGenericTypeTargetsTheMemberOfThatType()
        {
            var type = Architecture.GetITypeOfType(typeof(GenericClassCallingItself<>));
            var caller = type.GetMethodMembers().Single(method => method.Name == "Caller()");
            var callee = type.GetMethodMembers().Single(method => method.Name == "Callee(T)");

            var call = caller.MemberDependencies.OfType<MethodCallDependency>().Single();

            Assert.Same(callee, call.TargetMember);
            Assert.Contains(call, callee.MemberBackwardsDependencies);
        }

        [Fact]
        public void FieldAccessWithinGenericTypeTargetsTheFieldOfThatType()
        {
            var type = Architecture.GetITypeOfType(typeof(GenericClassCallingItself<>));
            var caller = type.GetMethodMembers().Single(method => method.Name == "Caller()");
            var field = type.GetFieldMembers().Single(member => member.Name == "_value");

            var access = caller.MemberDependencies.OfType<AccessFieldDependency>().Single();

            Assert.Same(field, access.TargetMember);
            Assert.Equal(Visibility.Private, field.Visibility);
        }

        /// <summary>
        /// Like a call, a field access targets the field definition and carries the generic
        /// arguments of the type the field is accessed on.
        /// </summary>
        [Fact]
        public void FieldAccessOnGenericTypeKeepsItsGenericArguments()
        {
            var method = GetMethod(typeof(ResolvedReferenceExamples), "AccessFieldOfGenericType");
            var field = Architecture
                .GetITypeOfType(typeof(GenericFieldHolder<>))
                .GetFieldMembers()
                .Single();

            var access = method.MemberDependencies.OfType<AccessFieldDependency>().Single();

            Assert.Same(field, access.TargetMember);
            Assert.Equal(
                "System.UriBuilder",
                Assert.Single(access.TargetGenericArguments).Type.FullName
            );
            Assert.Contains(
                method.MemberDependencies.OfType<GenericArgumentMemberDependency>(),
                dependency => dependency.Target.FullName == "System.UriBuilder"
            );
            Assert.Contains(
                Architecture.ReferencedTypes,
                type => type.FullName == "System.UriBuilder"
            );
        }

        /// <summary>
        /// Generic types share the metadata rows of a reference like List&lt;T&gt;.Add, since
        /// T is written as "the first type parameter of the enclosing type". Each type must
        /// get its own type parameter as generic argument of the call.
        /// </summary>
        [Theory]
        [InlineData(typeof(FirstGenericCaller<>))]
        [InlineData(typeof(SecondGenericCaller<>))]
        public void CallsInGenericTypesUseTheTypeParameterOfTheCallingType(System.Type callerType)
        {
            var type = Architecture.GetITypeOfType(callerType);
            var genericParameter = Assert.Single(type.GenericParameters);
            var calls = type.GetMethodMembers()
                .Single(method => method.Name == "Call()")
                .MemberDependencies.OfType<MethodCallDependency>()
                .Where(dependency => dependency.TargetGenericArguments.Any())
                .ToList();

            Assert.Equal(
                new[]
                {
                    "System.Void System.Collections.Generic.List`1::.ctor()",
                    "System.Void System.Collections.Generic.List`1::Add(T)",
                    "System.Void LoaderNamespace.ResolvedReferences.GenericHolder`1::.ctor()",
                    "System.Void LoaderNamespace.ResolvedReferences.GenericHolder`1::Get()<TResult>",
                },
                calls.Select(call => call.TargetMember.FullName).Distinct()
            );
            Assert.All(
                calls,
                call =>
                    Assert.Same(genericParameter, Assert.Single(call.TargetGenericArguments).Type)
            );
        }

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
        public void GenericParameterUsedInLambdaIsTheParameterOfTheEnclosingMethod()
        {
            var method = GetMethod(
                typeof(ResolvedReferenceExamples),
                "UseGenericParameterInLambda"
            );
            var genericParameter = Assert.Single(method.GenericParameters);

            // The lambda is compiled to a method of a generated class that has its own copy
            // of TItem. The constructor call in the lambda is reported for the method, with
            // the method's TItem as generic argument.
            var constructorCalls = method
                .MemberDependencies.OfType<MethodCallDependency>()
                .Where(dependency =>
                    dependency.Target.FullName == "System.Collections.Generic.List`1"
                )
                .ToList();

            var constructorCall = Assert.Single(constructorCalls);
            Assert.Same(
                genericParameter,
                Assert.Single(constructorCall.TargetGenericArguments).Type
            );
        }

        [Theory]
        [InlineData("UseInLambda")]
        [InlineData("UseInLambdaCapturingOnlyThis")]
        [InlineData("UseInIterator")]
        public void ShadowedGenericParameterUsedInGeneratedCodeKeepsItsOwner(string methodName)
        {
            var type = Architecture.GetITypeOfType(typeof(ShadowedGenericParameterExample<>));
            var method = GetMethod(typeof(ShadowedGenericParameterExample<>), methodName);

            // The generated code has its own copy of the method's T and, in a generated class,
            // of the type's T, all named T. Each copy is mapped back to the parameter it was
            // copied from.
            var calls = method
                .MemberDependencies.OfType<MethodCallDependency>()
                .Where(dependency =>
                    dependency.Target.FullName == "System.Collections.Generic.List`1"
                )
                .ToList();

            var addCall = Assert.Single(calls, call => call.TargetMember.Name.StartsWith("Add("));
            Assert.Same(
                Assert.Single(type.GenericParameters),
                Assert.Single(addCall.TargetGenericArguments).Type
            );
            var constructorCall = Assert.Single(
                calls,
                call => call.TargetMember.Name.StartsWith(".ctor(")
            );
            Assert.Same(
                Assert.Single(method.GenericParameters),
                Assert.Single(constructorCall.TargetGenericArguments).Type
            );
        }

        [Fact]
        public void OwnGenericParameterOfLocalFunctionIsNoDependency()
        {
            var type = Architecture.GetITypeOfType(typeof(GenericLocalFunctionExample));
            var method = GetMethod(typeof(GenericLocalFunctionExample), "Twice");

            // The local function becomes a generic method of the type with a copy of the
            // method's T and a T2 of its own. The local function is not a member, so T2 has
            // no declarer and must not show up as a dependency.
            var genericParameterDependencies = type.GetTypeDependencies()
                .OfType<GenericParameter>()
                .ToList();
            Assert.DoesNotContain(
                genericParameterDependencies,
                parameter => parameter.Name == "T2"
            );
            Assert.All(
                type.GetTypeDependencies(),
                dependency => Assert.NotNull(dependency.Namespace)
            );
            Assert.Contains(Assert.Single(method.GenericParameters), genericParameterDependencies);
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
