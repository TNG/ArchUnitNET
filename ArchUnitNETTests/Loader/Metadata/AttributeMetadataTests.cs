using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Attributes;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Types;
using Xunit;

namespace ArchUnitNETTests.Loader.Metadata
{
    /// <summary>
    /// Custom attributes and their arguments, as the metadata layer reads them from the test
    /// assembly, without creating domain objects.
    /// </summary>
    public sealed class AttributeMetadataTests : IDisposable
    {
        private readonly MetadataStore _metadata = new MetadataStore();
        private readonly int _moduleId;

        public AttributeMetadataTests()
        {
            _moduleId = _metadata.Load(typeof(AttributeMetadataTests).Assembly.Location);
        }

        public void Dispose()
        {
            _metadata.Dispose();
        }

        [Fact]
        public void AttributesOfTypesAreListedInMetadataOrder()
        {
            var attributeIds = new List<int>();
            _metadata.Attributes.OfType(Id(typeof(AttributeExample)), attributeIds);

            Assert.Equal(
                new[]
                {
                    typeof(ValueArgumentAttribute).FullName,
                    typeof(TypeArgumentAttribute).FullName,
                    typeof(DescriptionAttribute).FullName,
                },
                TypeNames(attributeIds)
            );
            Assert.Equal(attributeIds.OrderBy(id => id), attributeIds);
        }

        [Fact]
        public void AttributeTypesResolveToTheirDefinitions()
        {
            var attributeIds = new List<int>();
            _metadata.Attributes.OfType(Id(typeof(AttributeExample)), attributeIds);

            var own = _metadata.Attributes.TypeReference(attributeIds[0]);
            var description = _metadata.Attributes.TypeReference(attributeIds[2]);

            Assert.Equal(TypeReferenceKind.Definition, _metadata.TypeReferences.Kind(own));
            Assert.Equal(
                Id(typeof(ValueArgumentAttribute)),
                _metadata.Types.ResolveToDefinition(own)
            );
            Assert.Equal(
                typeof(DescriptionAttribute).Assembly.GetName().Name,
                _metadata.Modules.AssemblyName(
                    _metadata.Types.ModuleId(_metadata.Types.ResolveToDefinition(description))
                )
            );
        }

        [Fact]
        public void AttributesOfMethodsComeBeforeThoseOfParametersAndReturnValue()
        {
            var attributeIds = new List<int>();
            _metadata.Attributes.OfMethod(
                Id(Method(nameof(AttributeExample.Annotated))),
                attributeIds
            );

            Assert.Equal(
                new[]
                {
                    typeof(MethodMarkerAttribute).FullName,
                    typeof(FirstParameterMarkerAttribute).FullName,
                    typeof(SecondParameterMarkerAttribute).FullName,
                    typeof(ReturnValueMarkerAttribute).FullName,
                },
                TypeNames(attributeIds)
            );
        }

        [Fact]
        public void AttributesOfGenericParametersBelongToTheirParameter()
        {
            var typeAttributes = new List<int>();
            _metadata.Attributes.OfTypeGenericParameter(
                Id(typeof(AttributeExample<,>)),
                1,
                typeAttributes
            );
            var otherParameter = new List<int>();
            _metadata.Attributes.OfTypeGenericParameter(
                Id(typeof(AttributeExample<,>)),
                0,
                otherParameter
            );
            var methodAttributes = new List<int>();
            _metadata.Attributes.OfMethodGenericParameter(
                Id(typeof(AttributeExample<,>).GetMethod("Generic")),
                0,
                methodAttributes
            );

            Assert.Equal(
                new[] { typeof(SecondParameterMarkerAttribute).FullName },
                TypeNames(typeAttributes)
            );
            Assert.Empty(otherParameter);
            Assert.Equal(
                new[] { typeof(FirstParameterMarkerAttribute).FullName },
                TypeNames(methodAttributes)
            );
        }

        [Fact]
        public void AttributesOfFieldsAndPropertiesAreRead()
        {
            var fieldAttributes = new List<int>();
            _metadata.Attributes.OfField(
                Id(typeof(AttributeExample).GetField(nameof(AttributeExample.Field))),
                fieldAttributes
            );
            var propertyAttributes = new List<int>();
            _metadata.Attributes.OfProperty(
                Id(typeof(AttributeExample).GetProperty(nameof(AttributeExample.Property))),
                propertyAttributes
            );

            Assert.Equal(
                new[] { typeof(FieldMarkerAttribute).FullName },
                TypeNames(fieldAttributes)
            );
            Assert.Equal(
                new[] { typeof(MethodMarkerAttribute).FullName },
                TypeNames(propertyAttributes)
            );
        }

        [Fact]
        public void AttributesOfAssembliesIncludeThoseOfTheCompiler()
        {
            var attributeIds = new List<int>();
            _metadata.Attributes.OfAssembly(_moduleId, attributeIds);

            var names = TypeNames(attributeIds);
            Assert.Contains(
                "System.Runtime.CompilerServices.CompilationRelaxationsAttribute",
                names
            );
            Assert.Contains("System.Runtime.Versioning.TargetFrameworkAttribute", names);
        }

        [Fact]
        public void AttributesOfAssembliesThatAreNotAvailableHaveUnresolvedTypes()
        {
            var moduleId = _metadata.Load(FilteredDirectoryLoaderTestAssemblyPath());
            var attributeIds = new List<int>();
            _metadata.Attributes.OfAssembly(moduleId, attributeIds);

            var attributeId = attributeIds.Single(id =>
                FullName(_metadata.Attributes.TypeReference(id))
                == "FilteredDirectoryUnavailableTypesAssembly.AssemblyAttribute"
            );

            Assert.Equal(
                TypeReferenceKind.Unresolved,
                _metadata.TypeReferences.Kind(_metadata.Attributes.TypeReference(attributeId))
            );
            Assert.Empty(Arguments(attributeId));
        }

        [Fact]
        public void PrimitiveStringAndEnumArgumentsAreDecoded()
        {
            var arguments = ArgumentsOfType(
                typeof(AttributeExample),
                typeof(ValueArgumentAttribute)
            );

            Assert.All(arguments.Take(5), argument => Assert.Null(argument.Name));
            Assert.Equal(
                new object[] { 42, "text", true, 'c', (int)AttributeTargets.Method },
                arguments.Take(5).Select(argument => argument.Value)
            );
            Assert.Equal(
                new[]
                {
                    "System.Int32",
                    "System.String",
                    "System.Boolean",
                    "System.Char",
                    "System.AttributeTargets",
                },
                arguments.Take(5).Select(argument => FullName(argument.TypeReference))
            );
        }

        [Fact]
        public void NamedArgumentsFollowTheConstructorArgumentsFieldsFirst()
        {
            var arguments = ArgumentsOfType(
                typeof(AttributeExample),
                typeof(ValueArgumentAttribute)
            );

            Assert.Equal(
                new[] { (string)null, null, null, null, null, "Field", "Property" },
                arguments.Select(argument => argument.Name)
            );
            Assert.Equal(1L, arguments[5].Value);
            Assert.Equal("property", arguments[6].Value);
        }

        [Fact]
        public void ArrayArgumentsAreDecodedToObjectArrays()
        {
            var arguments = ArgumentsOfType(
                typeof(AttributeExample<,>),
                typeof(ArrayArgumentAttribute)
            );

            Assert.Equal(new object[] { 1, 2, 3 }, (object[])arguments[0].Value);
            Assert.Equal("System.Int32[]", FullName(arguments[0].TypeReference));
            Assert.Null(arguments[1].Value);
            var objects = (object[])arguments[2].Value;
            Assert.Equal("a", objects[0]);
            Assert.Equal(1, objects[1]);
            Assert.Equal(
                typeof(int).FullName,
                FullName(((AttributeTypeValue)objects[2]).TypeReference)
            );
        }

        [Fact]
        public void TypeArgumentsAreDecodedToTypeReferences()
        {
            var arguments = ArgumentsOfType(
                typeof(AttributeExample),
                typeof(TypeArgumentAttribute)
            );

            var types = arguments
                .Select(argument => ((AttributeTypeValue)argument.Value).TypeReference)
                .ToList();
            Assert.Equal(
                new[]
                {
                    "System.Collections.Generic.Dictionary`2<System.String,System.Int32>[]",
                    "System.Int32[,]",
                    "ArchUnitNETTests.Loader.Metadata.AttributeExample/Nested",
                    "System.Collections.Generic.List`1",
                    "ArchUnitNET.Domain.Architecture",
                },
                types.Select(FullName)
            );
            Assert.True(_metadata.TypeReferences.IsArray(types[1]));
            Assert.Equal(2, _metadata.TypeReferences.ArrayRank(types[1]));
            Assert.Equal(
                Id(typeof(AttributeExample.Nested)),
                _metadata.Types.ResolveToDefinition(types[2])
            );
        }

        [Fact]
        public void TypeArgumentsOfOtherAssembliesResolveOnceTheAssemblyIsLoaded()
        {
            var architectureModuleId = _metadata.Load(typeof(Architecture).Assembly.Location);
            var arguments = ArgumentsOfType(
                typeof(AttributeExample),
                typeof(TypeArgumentAttribute)
            );

            var architecture = ((AttributeTypeValue)arguments[4].Value).TypeReference;
            var definition = _metadata.Types.ResolveToDefinition(architecture);

            Assert.Equal(architectureModuleId, _metadata.Types.ModuleId(definition));
            Assert.Equal(typeof(Architecture).FullName, _metadata.Types.FullName(definition));
        }

        [Fact]
        public void NullTypeArgumentsAreDecodedToNull()
        {
            var arguments = ArgumentsOfType(
                typeof(AttributeExample.Nested),
                typeof(TypeArgumentAttribute)
            );

            Assert.All(arguments, argument => Assert.Null(argument.Value));
            Assert.All(
                arguments,
                argument => Assert.Equal("System.Type", FullName(argument.TypeReference))
            );
        }

        private static MethodInfo Method(string name)
        {
            return typeof(AttributeExample).GetMethod(name);
        }

        private List<string> TypeNames(List<int> attributeIds)
        {
            return attributeIds
                .Select(id => FullName(_metadata.Attributes.TypeReference(id)))
                .ToList();
        }

        private List<AttributeArgumentData> ArgumentsOfType(
            System.Type type,
            System.Type attributeType
        )
        {
            var attributeIds = new List<int>();
            _metadata.Attributes.OfType(Id(type), attributeIds);
            return Arguments(
                attributeIds.Single(id =>
                    FullName(_metadata.Attributes.TypeReference(id)) == attributeType.FullName
                )
            );
        }

        // The test assembly is the first module, so the id of each of its definitions is
        // the definition's row number minus 1.
        private static MethodDefinitionId Id(MethodBase method)
        {
            return new MethodDefinitionId(Row(method) - 1);
        }

        private static FieldDefinitionId Id(FieldInfo field)
        {
            return new FieldDefinitionId(Row(field) - 1);
        }

        private static PropertyDefinitionId Id(PropertyInfo property)
        {
            return new PropertyDefinitionId(Row(property) - 1);
        }

        private static TypeDefinitionId Id(System.Type type)
        {
            return new TypeDefinitionId(Row(type) - 1);
        }

        private static int Row(MemberInfo member)
        {
            return member.MetadataToken & 0xFFFFFF;
        }

        private List<AttributeArgumentData> Arguments(int attributeId)
        {
            var arguments = new List<AttributeArgumentData>();
            Assert.True(_metadata.Attributes.TryDecodeArguments(attributeId, arguments));
            return arguments;
        }

        private string FullName(TypeReferenceId typeReference)
        {
            return _metadata.TypeReferences.FullName(typeReference);
        }

        private static string FilteredDirectoryLoaderTestAssemblyPath()
        {
            return Path.Combine(
                UnresolvableAssemblyTests.FilteredDirectoryLoaderTestAssemblyDir,
                "FilteredDirectoryLoaderTestAssembly.dll"
            );
        }
    }

    internal class ValueArgumentAttribute : System.Attribute
    {
        public ValueArgumentAttribute(
            int number,
            string text,
            bool flag,
            char character,
            AttributeTargets targets
        ) { }

        public string Property { get; set; }

        public long Field = 0;
    }

    internal class TypeArgumentAttribute : System.Attribute
    {
        public TypeArgumentAttribute(
            System.Type first,
            System.Type second,
            System.Type third,
            System.Type fourth,
            System.Type fifth
        ) { }
    }

    internal class ArrayArgumentAttribute : System.Attribute
    {
        public ArrayArgumentAttribute(int[] numbers, string[] none, object[] objects) { }
    }

    internal class MethodMarkerAttribute : System.Attribute { }

    internal class FirstParameterMarkerAttribute : System.Attribute { }

    internal class SecondParameterMarkerAttribute : System.Attribute { }

    internal class ReturnValueMarkerAttribute : System.Attribute { }

    internal class FieldMarkerAttribute : System.Attribute { }

    [ValueArgument(
        42,
        "text",
        true,
        'c',
        AttributeTargets.Method,
        Property = "property",
        Field = 1
    )]
    [TypeArgument(
        typeof(Dictionary<string, int>[]),
        typeof(int[,]),
        typeof(Nested),
        typeof(List<>),
        typeof(Architecture)
    )]
    [Description("example")]
    internal class AttributeExample
    {
        [FieldMarker]
        public int Field = 1;

        [MethodMarker]
        public int Property { get; set; }

        [MethodMarker]
        [return: ReturnValueMarker]
        public int Annotated([FirstParameterMarker] int first, [SecondParameterMarker] int second)
        {
            return first + second + Field;
        }

        [TypeArgument(null, null, null, null, null)]
        internal class Nested { }
    }

    [ArrayArgument(new[] { 1, 2, 3 }, null, new object[] { "a", 1, typeof(int) })]
    internal class AttributeExample<TFirst, [SecondParameterMarker] TSecond>
    {
        public void Generic<[FirstParameterMarker] T>() { }
    }
}
