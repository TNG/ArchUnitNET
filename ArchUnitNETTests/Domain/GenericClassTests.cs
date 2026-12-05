using System;
using System.Collections.Generic;
using System.Linq;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.Loader;
using Xunit;
using static ArchUnitNET.Domain.Visibility;
using Type = ArchUnitNET.Loader.Type;

namespace ArchUnitNETTests.Domain
{
    public class GenericClassTests
    {
        private const string GuidClassName = "Guid";
        private const string SystemGuidFullName =
            StaticConstants.SystemNamespace + "." + GuidClassName;

        private static readonly Architecture Architecture = new ArchLoader()
            .LoadAssembly(typeof(GenericClassTests).Assembly)
            .Build();

        private readonly Class _classWithGenericParameters;
        private readonly IType _expectedGenericArgument;
        private readonly FieldMember _genericallyTypedField;

        public GenericClassTests()
        {
            _classWithGenericParameters = Architecture.GetClassOfType(
                typeof(ClassWithGenericParameters<>)
            );
            var systemType = Architecture.GetClassOfType(typeof(string));
            var invokesGenericClass = Architecture.GetClassOfType(typeof(InvokesGenericClass));
            _genericallyTypedField = invokesGenericClass
                .GetFieldMembersWithName(nameof(InvokesGenericClass.GuidGenericArgument))
                .SingleOrDefault();
            var guidMock = new Type(
                SystemGuidFullName,
                GuidClassName,
                systemType.Assembly,
                new Namespace(StaticConstants.SystemNamespace, new List<IType>()),
                Public,
                false,
                false,
                true,
                false
            );
            _expectedGenericArgument = new Struct(guidMock);
        }

        [Fact]
        public void GenericTypeArgumentsAsExpected()
        {
            var genericTypeArgumentClass = _genericallyTypedField.GenericArguments.First().Type;

            Assert.NotNull(genericTypeArgumentClass);
            Assert.Equal(_expectedGenericArgument, genericTypeArgumentClass);
        }

        [Fact]
        public void GenericTypeArgumentsFound()
        {
            Assert.Single(_genericallyTypedField.GenericArguments);
        }

        [Fact]
        public void GenericTypeAsExpected()
        {
            var invokedGenericType = _genericallyTypedField.Type;

            Assert.Equal(_classWithGenericParameters, invokedGenericType);
        }

        [Fact]
        public void GenericArgumentKeepsArrayDimensions()
        {
            var field = Architecture
                .GetClassOfType(typeof(InvokesGenericClassWithArrays))
                .GetFieldMembersWithName(
                    nameof(InvokesGenericClassWithArrays.ArrayGenericArguments)
                )
                .Single();

            var arguments = field.GenericArguments.ToList();
            Assert.Equal(2, arguments.Count);
            Assert.True(arguments[0].IsArray);
            Assert.Equal(new[] { 1 }, arguments[0].ArrayDimensions);
            Assert.True(arguments[1].IsArray);
            Assert.Equal(new[] { 2, 1 }, arguments[1].ArrayDimensions);
            Assert.All(arguments, argument => Assert.Equal("System.Int32", argument.Type.FullName));
            Assert.NotEqual(arguments[0], arguments[1]);
        }

        [Fact]
        public void GenericTypeParametersFound()
        {
            Assert.NotEmpty(_classWithGenericParameters.GenericParameters);
            Assert.Single(_classWithGenericParameters.GenericParameters);
        }
    }

    public class ClassWithGenericParameters<T>
    {
        public void Add(T item) { }
    }

    public class InvokesGenericClass
    {
        public ClassWithGenericParameters<Guid> GuidGenericArgument =
            new ClassWithGenericParameters<Guid>();
    }

    public class InvokesGenericClassWithArrays
    {
        public Dictionary<int[], int[,][]> ArrayGenericArguments;
    }
}
