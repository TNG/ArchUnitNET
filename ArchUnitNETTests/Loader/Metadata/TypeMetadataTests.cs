using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Types;
using Xunit;

namespace ArchUnitNETTests.Loader.Metadata
{
    /// <summary>
    /// Type definitions and the type references between them, as the metadata layer reads
    /// them from the test assembly, without creating domain objects.
    /// </summary>
    public sealed class TypeMetadataTests : IDisposable
    {
        private readonly MetadataStore _metadata = new MetadataStore();
        private readonly int _moduleId;

        public TypeMetadataTests()
        {
            _moduleId = _metadata.Load(typeof(TypeMetadataTests).Assembly.Location);
        }

        public void Dispose()
        {
            _metadata.Dispose();
        }

        [Fact]
        public void LoadableTypesAreTopLevelTypesFollowedByNestedTypes()
        {
            var typeIds = _metadata.Types.GetLoadableTypeIds(_moduleId, null);
            var names = typeIds.Select(_metadata.Types.FullName).ToList();

            Assert.DoesNotContain("<Module>", names);
            Assert.Equal(names.Count, names.Distinct().Count());
            var firstNested = names.FindIndex(name => name.Contains('/'));
            Assert.True(firstNested > 0);
            Assert.All(names.Skip(firstNested), name => Assert.Contains("/", name));
            Assert.Contains("ArchUnitNETTests.Loader.Metadata.MetadataExample`1", names);
            Assert.Contains("ArchUnitNETTests.Loader.Metadata.MetadataExample`1/Nested", names);
        }

        [Fact]
        public void LoadableTypesCanBeFilteredByNamespace()
        {
            var names = _metadata
                .Types.GetLoadableTypeIds(_moduleId, "ArchUnitNETTests.Loader.Metadata")
                .Select(_metadata.Types.FullName)
                .ToList();

            Assert.Contains("ArchUnitNETTests.Loader.Metadata.MetadataExample`1", names);
            Assert.All(names, name => Assert.StartsWith("ArchUnitNETTests.Loader.Metadata", name));
            // Nested types have no namespace of their own, so a filter excludes them.
            Assert.DoesNotContain(names, name => name.Contains('/'));
        }

        [Fact]
        public void TypeDefinitionsHaveTheirNamesAndFlags()
        {
            var typeId = TypeId(typeof(MetadataExample<>));
            var nestedId = TypeId(typeof(MetadataExample<>.Nested));

            Assert.Equal("MetadataExample`1", _metadata.Types.Name(typeId));
            Assert.Equal(_moduleId, _metadata.Types.ModuleId(typeId));
            Assert.Equal(1, _metadata.Types.GenericParameterCount(typeId));
            Assert.False(TypeCatalog.IsNested(_metadata.Types.Flags(typeId)));
            Assert.True(TypeCatalog.IsNested(_metadata.Types.Flags(nestedId)));
            Assert.Equal(
                "ArchUnitNETTests.Loader.Metadata.MetadataExample`1/Nested",
                _metadata.Types.FullName(nestedId)
            );
            Assert.Equal(
                "ArchUnitNETTests.Loader.Metadata",
                _metadata.Types.OutermostNamespace(nestedId)
            );
        }

        [Theory]
        [InlineData(typeof(MetadataExample<>), nameof(TypeDefinitionKind.Class))]
        [InlineData(typeof(IMetadataExample), nameof(TypeDefinitionKind.Interface))]
        [InlineData(typeof(MetadataStructExample), nameof(TypeDefinitionKind.Struct))]
        [InlineData(typeof(MetadataEnumExample), nameof(TypeDefinitionKind.Enum))]
        [InlineData(typeof(MetadataTypeArgumentAttribute), nameof(TypeDefinitionKind.Attribute))]
        [InlineData(typeof(DerivedMetadataAttribute), nameof(TypeDefinitionKind.Attribute))]
        public void TypeDefinitionsHaveTheirKind(System.Type type, string expected)
        {
            Assert.Equal(expected, _metadata.Types.GetKind(TypeId(type)).ToString());
        }

        [Fact]
        public void MembersOfTypeDefinitionsAreListedInMetadataOrder()
        {
            var typeId = TypeId(typeof(MetadataExample<>));
            const BindingFlags declared =
                BindingFlags.DeclaredOnly
                | BindingFlags.Public
                | BindingFlags.NonPublic
                | BindingFlags.Instance
                | BindingFlags.Static;

            Assert.Equal(
                typeof(MetadataExample<>).GetFields(declared).Length,
                _metadata.Types.GetFieldIds(typeId).Count()
            );
            Assert.Equal(
                typeof(MetadataExample<>).GetMethods(declared).Length
                    + typeof(MetadataExample<>).GetConstructors(declared).Length,
                _metadata.Types.GetMethodIds(typeId).Count()
            );
            Assert.Single(_metadata.Types.GetPropertyIds(typeId));
            var fieldIds = _metadata.Types.GetFieldIds(typeId).ToList();
            Assert.Equal(fieldIds.OrderBy(id => id), fieldIds);
        }

        [Fact]
        public void BaseTypeAndInterfacesAreInTheContextOfTheType()
        {
            var typeId = TypeId(typeof(MetadataExample<>));

            Assert.Equal(
                "System.Collections.Generic.List`1<T>",
                FullName(_metadata.Types.BaseTypeReference(typeId))
            );
            Assert.Equal(
                new[]
                {
                    "System.IComparable`1<ArchUnitNETTests.Loader.Metadata.MetadataExample`1<T>>",
                },
                _metadata.Types.GetInterfaceReferences(typeId).Select(FullName)
            );
        }

        [Fact]
        public void InterfacesHaveNoBaseType()
        {
            Assert.True(_metadata.Types.BaseTypeReference(TypeId(typeof(IMetadataExample))).IsNone);
        }

        [Fact]
        public void ConstraintsOfGenericParametersAreInTheContextOfTheirOwner()
        {
            var typeId = TypeId(typeof(MetadataExample<>));
            var typeParameter = _metadata.Types.TypeParameterReference(typeId, 0);

            Assert.Equal(TypeReferenceKind.TypeParameter, Kind(typeParameter));
            Assert.Equal("T", FullName(typeParameter));
            Assert.Equal(
                GenericParameterAttributes.DefaultConstructorConstraint,
                _metadata.Types.GenericParameterFlags(typeParameter)
                    & GenericParameterAttributes.SpecialConstraintMask
            );
            Assert.Equal(
                new[] { "System.IEquatable`1<T>" },
                _metadata.Types.GetConstraintReferences(typeParameter).Select(FullName)
            );
        }

        [Fact]
        public void NestedTypesOfGenericTypesHaveTheGenericParametersOfTheirDeclaringType()
        {
            var nestedId = TypeId(typeof(MetadataExample<>.Nested));

            Assert.Equal(1, _metadata.Types.GenericParameterCount(nestedId));
            var typeParameter = _metadata.Types.TypeParameterReference(nestedId, 0);
            Assert.Equal("T", FullName(typeParameter));
            Assert.Equal(
                nestedId,
                _metadata.TypeReferences.GenericParameterOwnerType(typeParameter)
            );
            Assert.NotEqual(
                _metadata.Types.TypeParameterReference(TypeId(typeof(MetadataExample<>)), 0),
                typeParameter
            );
        }

        [Fact]
        public void TypeReferencesAreInternedByStructure()
        {
            var typeId = TypeId(typeof(MetadataExample<>));

            // The interface IComparable<MetadataExample<T>> refers to the type itself,
            // instantiated with its own type parameter.
            var comparable = _metadata.Types.GetInterfaceReferences(typeId).Single();
            var self = _metadata.TypeReferences.GenericArgument(comparable, 0);

            Assert.Equal(TypeReferenceKind.GenericInstance, Kind(comparable));
            Assert.Equal(1, _metadata.TypeReferences.GenericArgumentCount(comparable));
            Assert.Equal(
                _metadata.Types.TypeParameterReference(typeId, 0),
                _metadata.TypeReferences.GenericArgument(self, 0)
            );
            Assert.Equal(typeId, _metadata.Types.ResolveToDefinition(self));
            Assert.Equal(comparable, _metadata.Types.GetInterfaceReferences(typeId).Single());
        }

        [Fact]
        public void ReferencesToTypesOfOtherAssembliesResolveToTheirDefinitions()
        {
            var archUnitNetId = _metadata.Load(typeof(Architecture).Assembly.Location);
            var baseType = _metadata.Types.BaseTypeReference(
                TypeId(typeof(DerivedFromArchUnitNetType))
            );

            var definition = _metadata.Types.ResolveToDefinition(baseType);

            Assert.Equal(TypeReferenceKind.Definition, Kind(baseType));
            Assert.Equal(archUnitNetId, _metadata.Types.ModuleId(definition));
            Assert.Equal(typeof(Slice).FullName, _metadata.Types.FullName(definition));
        }

        [Fact]
        public void ReferencesToForwardedTypesResolveToTheirDefinitions()
        {
            // List<T> is referenced through System.Collections, which forwards it to
            // System.Private.CoreLib.
            var baseType = _metadata.Types.BaseTypeReference(TypeId(typeof(MetadataExample<>)));
            var list = _metadata.TypeReferences.ElementType(baseType);

            var definition = _metadata.Types.ResolveToDefinition(list);

            Assert.False(definition.IsNone);
            Assert.Equal(
                typeof(List<>).Assembly.GetName().Name,
                _metadata.Modules.AssemblyName(_metadata.Types.ModuleId(definition))
            );
            Assert.Equal("System.Collections.Generic.List`1", _metadata.Types.FullName(definition));
        }

        [Fact]
        public void TypesOfAssembliesThatAreNotAvailableAreUnresolved()
        {
            var moduleId = _metadata.Load(FilteredDirectoryLoaderTestAssemblyPath());
            var typeId = TypeId(moduleId, "FilteredDirectoryLoaderTestAssembly.DerivedAttribute");

            var baseType = _metadata.Types.BaseTypeReference(typeId);

            Assert.Equal(TypeReferenceKind.Unresolved, Kind(baseType));
            Assert.Equal(
                "FilteredDirectoryUnavailableTypesAssembly.BaseAttribute",
                FullName(baseType)
            );
            Assert.True(_metadata.Types.ResolveToDefinition(baseType).IsNone);
            var unresolved = _metadata.Types.GetUnresolved(
                _metadata.TypeReferences.UnresolvedTypeId(baseType)
            );
            Assert.Equal("BaseAttribute", unresolved.Name);
            Assert.Equal("FilteredDirectoryUnavailableTypesAssembly", unresolved.Namespace);
            Assert.Equal("FilteredDirectoryUnavailableTypesAssembly", unresolved.ScopeName);
            Assert.False(unresolved.IsNested);
            Assert.Equal(TypeDefinitionKind.Class, _metadata.Types.GetKind(typeId));
        }

        [Fact]
        public void CompilerGeneratedTypesAreRecognizedButNotLoadable()
        {
            // The closure class of the lambda in MetadataExample<T>.CountLater. Type ids of
            // the first module are row numbers minus 1.
            var closure = typeof(MetadataExample<>)
                .GetNestedTypes(BindingFlags.NonPublic)
                .Single(type => type.Name.StartsWith("<", StringComparison.Ordinal));
            var closureId = new TypeDefinitionId((closure.MetadataToken & 0xFFFFFF) - 1);

            Assert.Equal(
                typeof(MetadataExample<>).FullName + "/" + closure.Name,
                _metadata.Types.FullName(closureId)
            );
            Assert.True(_metadata.Types.IsCompilerGeneratedDefinition(closureId));
            Assert.DoesNotContain(closureId, _metadata.Types.GetLoadableTypeIds(_moduleId, null));
            Assert.False(
                _metadata.Types.IsCompilerGeneratedDefinition(TypeId(typeof(MetadataExample<>)))
            );
            Assert.False(
                _metadata.Types.IsCompilerGenerated(
                    _metadata.Types.BaseTypeReference(TypeId(typeof(MetadataExample<>)))
                )
            );
        }

        private TypeDefinitionId TypeId(System.Type type)
        {
            return TypeId(_moduleId, type.FullName.Replace('+', '/'));
        }

        private TypeDefinitionId TypeId(int moduleId, string fullName)
        {
            return _metadata
                .Types.GetLoadableTypeIds(moduleId, null)
                .Single(typeId => _metadata.Types.FullName(typeId) == fullName);
        }

        private string FullName(TypeReferenceId typeReference)
        {
            return _metadata.TypeReferences.FullName(typeReference);
        }

        private TypeReferenceKind Kind(TypeReferenceId typeReference)
        {
            return _metadata.TypeReferences.Kind(typeReference);
        }

        private static string FilteredDirectoryLoaderTestAssemblyPath()
        {
            return Path.Combine(
                UnresolvableAssemblyTests.FilteredDirectoryLoaderTestAssemblyDir,
                "FilteredDirectoryLoaderTestAssembly.dll"
            );
        }
    }

    [AttributeUsage(AttributeTargets.Class)]
    internal class MetadataTypeArgumentAttribute : System.Attribute
    {
        public MetadataTypeArgumentAttribute(
            System.Type first,
            System.Type second,
            System.Type third,
            System.Type fourth
        ) { }
    }

    internal class DerivedMetadataAttribute : MetadataTypeArgumentAttribute
    {
        public DerivedMetadataAttribute()
            : base(null, null, null, null) { }
    }

    internal interface IMetadataExample { }

    internal struct MetadataStructExample { }

    internal enum MetadataEnumExample
    {
        First,
    }

    internal class DerivedFromArchUnitNetType : Slice
    {
        public DerivedFromArchUnitNetType()
            : base(null, null) { }
    }

    internal class MetadataExample<T> : List<T>, IComparable<MetadataExample<T>>
        where T : IEquatable<T>, new()
    {
        private int _count = 1;

        public int Count2 => _count;

        public Func<int> CountLater()
        {
            return () => 1;
        }

        public int CompareTo(MetadataExample<T> other)
        {
            return 0;
        }

        internal class Nested { }
    }
}
