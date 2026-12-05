using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Il;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Types;
using LoaderNamespace.FunctionPointers;
using Xunit;

namespace ArchUnitNETTests.Loader.Metadata
{
    /// <summary>
    /// Methods, fields and properties as the metadata layer reads them from the test
    /// assembly, and how the references in method bodies resolve to their definitions.
    /// </summary>
    public sealed class MemberMetadataTests : IDisposable
    {
        private readonly MetadataStore _metadata = new MetadataStore();
        private readonly int _moduleId;

        public MemberMetadataTests()
        {
            _moduleId = _metadata.Load(typeof(MemberMetadataTests).Assembly.Location);
        }

        public void Dispose()
        {
            _metadata.Dispose();
        }

        [Fact]
        public void MethodDefinitionsHaveTheirSignatures()
        {
            var methodId = MethodId(typeof(MemberExample<>), "Convert");
            var method = _metadata.Methods.DefinitionReference(methodId);

            Assert.Equal(
                TypeId(typeof(MemberExample<>)),
                _metadata.Methods.DeclaringType(methodId)
            );
            Assert.Equal(methodId, _metadata.Methods.Definition(method));
            Assert.Equal(1, _metadata.Methods.GenericArity(method));
            Assert.Equal(2, _metadata.Methods.ParameterCount(method));
            Assert.Equal("TResult", FullName(_metadata.Methods.ReturnTypeReference(method)));
            Assert.Equal("T", FullName(_metadata.Methods.ParameterTypeReference(method, 0)));
            Assert.Equal(
                "System.Func`2<T,TResult>",
                FullName(_metadata.Methods.ParameterTypeReference(method, 1))
            );
            Assert.Equal(
                "TResult ArchUnitNETTests.Loader.Metadata.MemberExample`1::Convert(T,System.Func`2<T,TResult>)<TResult>",
                _metadata.Methods.GetFullName(method)
            );
        }

        [Fact]
        public void CallsResolveToTheMethodDefinitionAndKeepTheirGenericArguments()
        {
            var operands = ReadBody(MethodId(typeof(MemberExampleUser), "CallConvert"));

            var call = operands.Single(operand =>
                operand.Kind == BodyOperandKind.Method
                && _metadata.Methods.Name(_metadata.Methods.CallTargetMethod(operand.CallTarget))
                    == "Convert"
            );
            var method = _metadata.Methods.CallTargetMethod(call.CallTarget);

            Assert.Equal(
                MethodId(typeof(MemberExample<>), "Convert"),
                _metadata.Methods.Definition(method)
            );
            Assert.Equal(
                "ArchUnitNETTests.Loader.Metadata.MemberExample`1<System.Int32>",
                FullName(_metadata.Methods.CallTargetDeclaringTypeReference(call.CallTarget))
            );
            Assert.Equal(1, _metadata.Methods.CallTargetArgumentCount(call.CallTarget));
            Assert.Equal(
                "System.String",
                FullName(_metadata.Methods.CallTargetArgument(call.CallTarget, 0))
            );
        }

        [Fact]
        public void FieldAccessesResolveToTheFieldDefinitionAndKeepTheirDeclaringType()
        {
            var operands = ReadBody(MethodId(typeof(MemberExampleUser), "CallConvert"));

            // The other field access loads the cached delegate of the lambda.
            var access = operands.Single(operand =>
                operand.Kind == BodyOperandKind.Field
                && _metadata.Fields.Name(_metadata.Fields.AccessedField(operand.FieldAccess))
                    == "Value"
            );
            var field = _metadata.Fields.AccessedField(access.FieldAccess);

            Assert.Equal(
                FieldId(typeof(MemberExample<>), "Value"),
                _metadata.Fields.Definition(field)
            );
            Assert.Equal("T", FullName(_metadata.Fields.TypeReference(field)));
            Assert.Equal(
                "T ArchUnitNETTests.Loader.Metadata.MemberExample`1::Value",
                _metadata.Fields.GetFullName(field)
            );
            Assert.Equal(
                "ArchUnitNETTests.Loader.Metadata.MemberExample`1<System.Int32>",
                FullName(_metadata.Fields.AccessDeclaringTypeReference(access.FieldAccess))
            );
        }

        /// <summary>
        /// Calls to a method of another assembly are resolved by matching their signature
        /// against the definitions, by type reference. Function pointers that differ only in
        /// their calling convention must therefore be different type references, even though
        /// their names are the same.
        /// </summary>
        [Fact]
        public void FunctionPointersWithDifferentCallingConventionsAreDifferentTypeReferences()
        {
            var moduleId = _metadata.Load(typeof(FunctionPointerOverloads).Assembly.Location);
            var parameterTypes = _metadata
                .Types.GetMethodIds(TypeId(moduleId, typeof(FunctionPointerOverloads).FullName))
                .Select(methodId => _metadata.Methods.DefinitionReference(methodId))
                .Where(method => _metadata.Methods.Name(method) == "Take")
                .Select(method => _metadata.Methods.ParameterTypeReference(method, 0))
                .ToList();

            Assert.Equal(2, parameterTypes.Count);
            Assert.NotEqual(parameterTypes[0], parameterTypes[1]);
            Assert.All(
                parameterTypes,
                parameterType => Assert.Equal("method System.Void *()", FullName(parameterType))
            );
        }

        [Fact]
        public void TypeOperandsAreTypeReferences()
        {
            var operands = ReadBody(MethodId(typeof(MemberExampleUser), "IsExample"));

            Assert.Contains(
                operands,
                operand =>
                    operand.Kind == BodyOperandKind.Type
                    && FullName(operand.TypeReference)
                        == "ArchUnitNETTests.Loader.Metadata.MemberExample`1<System.Int32>"
            );
        }

        [Fact]
        public void PropertiesKnowTheirAccessors()
        {
            var autoProperty = PropertyId(typeof(MemberExampleUser), "AutoProperty");
            var initProperty = PropertyId(typeof(MemberExampleUser), "InitProperty");
            var computedProperty = PropertyId(typeof(MemberExampleUser), "ComputedProperty");

            Assert.Equal(
                MethodId(typeof(MemberExampleUser), "get_AutoProperty"),
                _metadata.Properties.Getter(autoProperty)
            );
            Assert.True(_metadata.Properties.IsAutoProperty(autoProperty));
            Assert.False(_metadata.Properties.HasInitSetter(autoProperty));
            Assert.True(_metadata.Properties.HasInitSetter(initProperty));
            Assert.False(_metadata.Properties.IsAutoProperty(computedProperty));
            Assert.True(_metadata.Properties.Setter(computedProperty).IsNone);
            Assert.Equal(
                "System.Int32 ArchUnitNETTests.Loader.Metadata.MemberExampleUser::ComputedProperty()",
                _metadata.Properties.GetFullName(computedProperty, out _)
            );
        }

        [Fact]
        public void MethodsHaveTheirFormInTheDeclaringType()
        {
            var type = typeof(MemberExampleUser);

            Assert.Equal(
                "Constructor",
                _metadata.Methods.GetForm(MethodId(type, ".ctor")).ToString()
            );
            Assert.Equal(
                "Getter",
                _metadata.Methods.GetForm(MethodId(type, "get_AutoProperty")).ToString()
            );
            Assert.Equal(
                "Setter",
                _metadata.Methods.GetForm(MethodId(type, "set_InitProperty")).ToString()
            );
            Assert.Equal(
                "Normal",
                _metadata.Methods.GetForm(MethodId(type, "CallConvert")).ToString()
            );
            Assert.Equal(
                "Constructor",
                _metadata
                    .Methods.GetForm(MethodId(typeof(StateMachineExample), ".cctor"))
                    .ToString()
            );
        }

        [Fact]
        public void AsyncAndIteratorMethodsKnowTheirStateMachine()
        {
            var type = typeof(StateMachineExample);
            var asyncMethod = MethodId(type, "WaitAsync");
            var iterator = MethodId(type, "Count");
            var normal = MethodId(type, "Normal");

            Assert.True(_metadata.Methods.IsAsync(asyncMethod));
            Assert.False(_metadata.Methods.IsIterator(asyncMethod));
            Assert.True(_metadata.Methods.IsIterator(iterator));
            Assert.False(_metadata.Methods.IsAsync(iterator));
            Assert.True(_metadata.Methods.GetStateMachineType(normal).IsNone);

            var stateMachine = _metadata.Methods.GetStateMachineType(iterator);
            Assert.StartsWith(type.FullName + "/<Count>", _metadata.Types.FullName(stateMachine));
            Assert.True(_metadata.Types.IsCompilerGeneratedDefinition(stateMachine));
            var moveNext = _metadata.Methods.FindMoveNext(stateMachine);
            Assert.Equal(stateMachine, _metadata.Methods.DeclaringType(moveNext));
            Assert.Equal(
                "MoveNext",
                _metadata.Methods.Name(_metadata.Methods.DefinitionReference(moveNext))
            );
            Assert.True(_metadata.Methods.FindMoveNext(TypeId(type)).IsNone);
        }

        [Fact]
        public void LambdasAreCompilerGeneratedMethods()
        {
            // The lambda is passed as a delegate created from a compiler-generated method.
            var lambda = ReadBody(MethodId(typeof(MemberExampleUser), "CallConvert"))
                .Where(operand => operand.Kind == BodyOperandKind.Method)
                .Select(operand => _metadata.Methods.CallTargetMethod(operand.CallTarget))
                .Single(method =>
                    _metadata
                        .Methods.Name(method)
                        .StartsWith("<CallConvert>", StringComparison.Ordinal)
                );

            Assert.True(_metadata.Methods.IsCompilerGenerated(lambda));
            Assert.False(
                _metadata.Methods.IsCompilerGenerated(
                    _metadata.Methods.DefinitionReference(
                        MethodId(typeof(MemberExampleUser), "CallConvert")
                    )
                )
            );
        }

        [Fact]
        public void BackingFieldsOfAutoPropertiesAreRecognized()
        {
            var backingField = _metadata
                .Types.GetFieldIds(TypeId(typeof(MemberExampleUser)))
                .Single(fieldId =>
                    _metadata.Fields.NameEndsWith(fieldId, "AutoProperty>k__BackingField")
                );
            var value = FieldId(typeof(MemberExample<>), "Value");

            Assert.True(_metadata.Fields.IsBackingField(backingField));
            Assert.True(
                _metadata.Fields.IsCompilerGenerated(
                    _metadata.Fields.DefinitionReference(backingField)
                )
            );
            Assert.False(_metadata.Fields.IsBackingField(value));
            Assert.False(_metadata.Fields.NameEndsWith(value, "k__BackingField"));
        }

        [Fact]
        public void FieldsHaveTheirFlagsAndTypes()
        {
            var counter = FieldId(typeof(StateMachineExample), "Counter");
            var value = FieldId(typeof(MemberExample<>), "Value");
            var context = new GenericContext(
                TypeId(typeof(MemberExample<>)),
                MethodDefinitionId.None
            );

            Assert.NotEqual(0, (int)(_metadata.Fields.Flags(counter) & FieldAttributes.Static));
            Assert.Equal(0, (int)(_metadata.Fields.Flags(value) & FieldAttributes.Static));
            Assert.Equal(
                "System.Int32",
                FullName(_metadata.Fields.DecodeTypeReference(counter, context))
            );
            Assert.Equal(
                TypeReferenceKind.TypeParameter,
                _metadata.TypeReferences.Kind(_metadata.Fields.DecodeTypeReference(value, context))
            );
            Assert.Equal(
                _metadata.Types.DefinitionReference(TypeId(typeof(MemberExample<>))),
                _metadata.Fields.DeclaringTypeReference(_metadata.Fields.DefinitionReference(value))
            );
        }

        [Fact]
        public void PropertiesKnowTheirDeclaringTypeAndWhetherTheyAreStatic()
        {
            var counter = PropertyId(typeof(StateMachineExample), "StaticCounter");
            var autoProperty = PropertyId(typeof(MemberExampleUser), "AutoProperty");

            Assert.True(_metadata.Properties.IsStatic(counter));
            Assert.False(_metadata.Properties.IsStatic(autoProperty));
            Assert.Equal(
                TypeId(typeof(MemberExampleUser)),
                _metadata.Properties.DeclaringType(autoProperty)
            );
            Assert.False(_metadata.Properties.IsCompilerGenerated(autoProperty));
            Assert.Equal(
                MethodId(typeof(MemberExampleUser), "set_AutoProperty"),
                _metadata.Properties.Setter(autoProperty)
            );
            Assert.Equal(
                "System.Int32 ArchUnitNETTests.Loader.Metadata.MemberExampleUser::AutoProperty()",
                _metadata.Properties.GetFullName(autoProperty, out var typeReference)
            );
            Assert.Equal("System.Int32", FullName(typeReference));
        }

        [Fact]
        public void LocalVariableTypesAreDecodedInTheContextOfTheMethod()
        {
            var locals = new List<TypeReferenceId>();
            ReadBody(MethodId(typeof(StateMachineExample), "Normal"), locals);

            Assert.Contains(
                "System.Collections.Generic.List`1<System.String>",
                locals.Select(FullName)
            );
        }

        [Fact]
        public void CallsToMethodsOfOtherAssembliesResolveToTheirDefinitions()
        {
            var add = Calls(MethodId(typeof(StateMachineExample), "Normal"), "Add").Single();
            var method = _metadata.Methods.CallTargetMethod(add.CallTarget);
            var definition = _metadata.Methods.Definition(method);

            Assert.False(definition.IsNone);
            Assert.Equal(
                typeof(List<>).Assembly.GetName().Name,
                _metadata.Modules.AssemblyName(
                    _metadata.Types.ModuleId(_metadata.Methods.DeclaringType(definition))
                )
            );
            Assert.Equal(
                "System.Collections.Generic.List`1<System.String>",
                FullName(_metadata.Methods.CallTargetDeclaringTypeReference(add.CallTarget))
            );
            Assert.Equal(0, _metadata.Methods.CallTargetArgumentCount(add.CallTarget));
        }

        [Fact]
        public void EqualCallsHaveEqualCallTargets()
        {
            var calls = Calls(MethodId(typeof(StateMachineExample), "Normal"), "Add");
            var other = Calls(MethodId(typeof(StateMachineExample), "AddTwice"), "Add");

            Assert.Single(calls);
            Assert.Equal(2, other.Count);
            Assert.All(other, call => Assert.Equal(calls[0].CallTarget, call.CallTarget));
        }

        [Fact]
        public void ReferencesToMembersOfAssembliesThatAreNotAvailableAreUnresolved()
        {
            var moduleId = _metadata.Load(FilteredDirectoryLoaderTestAssemblyPath());
            var typeId = TypeId(
                moduleId,
                "FilteredDirectoryLoaderTestAssembly.UnavailableFieldAssigner"
            );
            var methodId = _metadata
                .Types.GetMethodIds(typeId)
                .Single(id =>
                    _metadata.Methods.Name(_metadata.Methods.DefinitionReference(id))
                    == "AssignUnavailableField"
                );

            var field = _metadata.Fields.AccessedField(
                ReadBody(methodId)
                    .Single(operand => operand.Kind == BodyOperandKind.Field)
                    .FieldAccess
            );

            Assert.True(_metadata.Fields.Definition(field).IsNone);
            Assert.Equal("Value", _metadata.Fields.Name(field));
            Assert.Equal("System.Int32", FullName(_metadata.Fields.TypeReference(field)));
            Assert.Equal(
                TypeReferenceKind.Unresolved,
                _metadata.TypeReferences.Kind(_metadata.Fields.DeclaringTypeReference(field))
            );
            Assert.Equal(
                "FilteredDirectoryUnavailableTypesAssembly.UnavailableFieldHolder",
                FullName(_metadata.Fields.DeclaringTypeReference(field))
            );
        }

        [Fact]
        public void MethodsWithoutBodyHaveNoOperands()
        {
            var methodId = MethodId(typeof(IMemberExample), "Run");
            var operands = new BodyOperand[1];
            var locals = new List<TypeReferenceId>();

            Assert.False(_metadata.Methods.HasIlBody(methodId));
            Assert.Equal(
                3,
                _metadata.Methods.ReadBody(
                    methodId,
                    new GenericContext(TypeId(typeof(IMemberExample)), methodId),
                    locals,
                    ref operands,
                    3
                )
            );
            Assert.Empty(locals);
        }

        [Fact]
        public void GenericParametersOfMethodsBelongToTheirMethod()
        {
            var methodId = MethodId(typeof(MemberExample<>), "Convert");
            var method = _metadata.Methods.DefinitionReference(methodId);
            var parameter = _metadata.Methods.GenericParameterReference(method, 0);

            Assert.Equal(
                TypeReferenceKind.MethodParameter,
                _metadata.TypeReferences.Kind(parameter)
            );
            Assert.Equal("TResult", FullName(parameter));
            Assert.Equal(parameter, _metadata.Methods.ReturnTypeReference(method));
        }

        private MethodDefinitionId MethodId(System.Type type, string name)
        {
            return _metadata
                .Types.GetMethodIds(TypeId(type))
                .Single(methodId =>
                    _metadata.Methods.Name(_metadata.Methods.DefinitionReference(methodId)) == name
                );
        }

        private FieldDefinitionId FieldId(System.Type type, string name)
        {
            return _metadata
                .Types.GetFieldIds(TypeId(type))
                .Single(fieldId =>
                    _metadata.Fields.Name(_metadata.Fields.DefinitionReference(fieldId)) == name
                );
        }

        private PropertyDefinitionId PropertyId(System.Type type, string name)
        {
            return _metadata
                .Types.GetPropertyIds(TypeId(type))
                .Single(propertyId => _metadata.Properties.Name(propertyId) == name);
        }

        private TypeDefinitionId TypeId(System.Type type)
        {
            return TypeId(_moduleId, type.FullName);
        }

        private TypeDefinitionId TypeId(int moduleId, string fullName)
        {
            return _metadata
                .Types.GetLoadableTypeIds(moduleId, null)
                .Single(typeId => _metadata.Types.FullName(typeId) == fullName);
        }

        private List<BodyOperand> Calls(MethodDefinitionId methodId, string name)
        {
            return ReadBody(methodId)
                .Where(operand =>
                    operand.Kind == BodyOperandKind.Method
                    && _metadata.Methods.Name(
                        _metadata.Methods.CallTargetMethod(operand.CallTarget)
                    ) == name
                )
                .ToList();
        }

        private List<BodyOperand> ReadBody(MethodDefinitionId methodId)
        {
            return ReadBody(methodId, new List<TypeReferenceId>());
        }

        private List<BodyOperand> ReadBody(
            MethodDefinitionId methodId,
            List<TypeReferenceId> localTypeReferences
        )
        {
            var operands = new BodyOperand[4];
            var context = new GenericContext(_metadata.Methods.DeclaringType(methodId), methodId);
            var count = _metadata.Methods.ReadBody(
                methodId,
                context,
                localTypeReferences,
                ref operands,
                0
            );
            return operands.Take(count).ToList();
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

    internal class MemberExample<T>
    {
        public T Value = default;

        public TResult Convert<TResult>(T value, Func<T, TResult> converter)
        {
            return converter(value);
        }
    }

    internal class MemberExampleUser
    {
        public int AutoProperty { get; set; }

        public int InitProperty { get; init; }

        public int ComputedProperty => AutoProperty + 1;

        public string CallConvert()
        {
            var example = new MemberExample<int>();
            return example.Convert<string>(example.Value, value => value.ToString());
        }

        public bool IsExample(object value)
        {
            return value is MemberExample<int>;
        }
    }

    internal interface IMemberExample
    {
        void Run();
    }

    internal class StateMachineExample
    {
        public static int Counter = 1;

        public static int StaticCounter => Counter;

        public async Task WaitAsync()
        {
            await Task.Yield();
        }

        public IEnumerable<int> Count()
        {
            yield return Counter;
        }

        public List<string> Normal()
        {
            var list = new List<string>();
            list.Add("one");
            return list;
        }

        public void AddTwice(List<string> list)
        {
            list.Add("one");
            list.Add("two");
        }
    }
}
