using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Il;
using ArchUnitNET.Loader.Metadata.Modules;
using Xunit;

namespace ArchUnitNETTests.Loader.Metadata
{
    /// <summary>
    /// Scanning method bodies for the metadata tokens they refer to.
    /// </summary>
    public sealed class IlMetadataTests : IDisposable
    {
        private const ushort Call = 0x28;
        private const ushort Newobj = 0x73;
        private const ushort Ldfld = 0x7B;
        private const ushort Stsfld = 0x80;

        private readonly ModuleRegistry _modules = new ModuleRegistry(module => { });
        private readonly ModuleData _module;

        public IlMetadataTests()
        {
            _module = _modules.LoadFile(typeof(IlMetadataTests).Assembly.Location);
        }

        public void Dispose()
        {
            _modules.Dispose();
        }

        [Fact]
        public void OnlyTokensOfTypesFieldsAndMethodsAreReported()
        {
            var il = new byte[]
            {
                0x00, // nop
                0x1F,
                0x05, // ldc.i4.s 5
                0x20,
                0x01,
                0x02,
                0x03,
                0x04, // ldc.i4
                0x21,
                1,
                2,
                3,
                4,
                5,
                6,
                7,
                8, // ldc.i8
                0x23,
                1,
                2,
                3,
                4,
                5,
                6,
                7,
                8, // ldc.r8
                0x72,
                0x01,
                0x00,
                0x00,
                0x70, // ldstr: a string token is not reported
                0x28,
                0x01,
                0x00,
                0x00,
                0x0A, // call MemberRef 1
                0xFE,
                0x09,
                0x01,
                0x00, // ldarg 1
                0xFE,
                0x15,
                0x02,
                0x00,
                0x00,
                0x01, // initobj TypeRef 2
                0x7B,
                0x03,
                0x00,
                0x00,
                0x04, // ldfld Field 3
                0xD0,
                0x04,
                0x00,
                0x00,
                0x02, // ldtoken TypeDef 4
                0x2A, // ret
            };

            var operands = Scan(il);

            Assert.Equal(
                new ushort[] { Call, IlScanner.Initobj, Ldfld, IlScanner.Ldtoken },
                operands.Select(operand => operand.OpCode)
            );
            Assert.Equal(
                new[] { 0x0A000001, 0x01000002, 0x04000003, 0x02000004 },
                operands.Select(operand => operand.Token)
            );
        }

        [Fact]
        public void SwitchTargetsAreSkipped()
        {
            var il = new byte[]
            {
                0x45,
                0x02,
                0x00,
                0x00,
                0x00, // switch with two targets
                0x28,
                0x00,
                0x00,
                0x00,
                0x0A, // first target: looks like a call
                0x28,
                0x00,
                0x00,
                0x00,
                0x0A, // second target
                0x73,
                0x05,
                0x00,
                0x00,
                0x0A, // newobj MemberRef 5
                0x2A, // ret
            };

            var operands = Scan(il);

            Assert.Equal(new[] { new IlTokenOperand(Newobj, 0x0A000005) }, operands);
        }

        [Fact]
        public void EmptyBodiesHaveNoOperands()
        {
            Assert.Empty(Scan(Array.Empty<byte>()));
            Assert.Empty(Scan(new byte[] { 0x00, 0x2A }));
        }

        [Fact]
        public void TheBufferGrowsAndOperandsAreAppended()
        {
            var il = Enumerable
                .Range(1, 10)
                .SelectMany(i => new byte[] { 0x28, (byte)i, 0x00, 0x00, 0x0A })
                .ToArray();

            var operands = Scan(il, 1);

            Assert.Equal(
                Enumerable.Range(1, 10).Select(i => 0x0A000000 | i),
                operands.Select(o => o.Token)
            );
        }

        [Fact]
        public unsafe void ScanningAppendsAfterTheGivenCount()
        {
            var buffer = new IlTokenOperand[2];
            buffer[0] = new IlTokenOperand(Call, 42);
            var il = new byte[] { 0x8C, 0x07, 0x00, 0x00, 0x01, 0x2A };

            int count;
            fixed (byte* start = il)
            {
                count = IlScanner.Scan(new BlobReader(start, il.Length), ref buffer, 1);
            }

            Assert.Equal(2, count);
            Assert.Equal(new IlTokenOperand(Call, 42), buffer[0]);
            Assert.Equal(new IlTokenOperand(IlScanner.Box, 0x01000007), buffer[1]);
        }

        [Fact]
        public void AllOpcodesOfCompiledMethodsAreDecoded()
        {
            // Scanning succeeds only if every instruction's size is known.
            foreach (var handle in _module.Reader.MethodDefinitions)
            {
                var definition = _module.Reader.GetMethodDefinition(handle);
                if (definition.RelativeVirtualAddress == 0)
                {
                    continue;
                }

                var body = _module.GetMethodBody(definition.RelativeVirtualAddress);
                var buffer = new IlTokenOperand[16];
                IlScanner.Scan(body.GetILReader(), ref buffer, 0);
            }
        }

        [Fact]
        public void TokensOfACompiledMethodReferToWhatItUses()
        {
            var operands = Scan(typeof(IlExample).GetMethod(nameof(IlExample.UseEverything)));

            Assert.Equal(
                new[]
                {
                    (IlScanner.Ldtoken, "IlExample"),
                    (Call, "GetTypeFromHandle"),
                    (IlScanner.Isinst, "String"),
                    (Ldfld, "_value"),
                    (Newobj, ".ctor"),
                    (Stsfld, "Last"),
                    (Call, "Helper"),
                    (IlScanner.Box, "Int32"),
                },
                operands.Select(operand => (operand.OpCode, Name(operand.Token)))
            );
        }

        [Fact]
        public void StringsOfACompiledMethodAreNotReported()
        {
            var operands = Scan(typeof(IlExample).GetMethod(nameof(IlExample.ReturnText)));

            Assert.Empty(operands);
        }

        private static unsafe IlTokenOperand[] Scan(byte[] il, int bufferSize = 8)
        {
            var buffer = new IlTokenOperand[bufferSize];
            int count;
            fixed (byte* start = il)
            {
                count = IlScanner.Scan(new BlobReader(start, il.Length), ref buffer, 0);
            }

            return buffer.Take(count).ToArray();
        }

        private IlTokenOperand[] Scan(MethodInfo method)
        {
            var handle = MetadataTokens.MethodDefinitionHandle(method.MetadataToken & 0xFFFFFF);
            var definition = _module.Reader.GetMethodDefinition(handle);
            var body = _module.GetMethodBody(definition.RelativeVirtualAddress);
            var buffer = new IlTokenOperand[4];
            var count = IlScanner.Scan(body.GetILReader(), ref buffer, 0);
            return buffer.Take(count).ToArray();
        }

        private string Name(int token)
        {
            var reader = _module.Reader;
            var handle = MetadataTokens.EntityHandle(token);
            switch (handle.Kind)
            {
                case HandleKind.TypeDefinition:
                    return reader.GetString(
                        reader.GetTypeDefinition((TypeDefinitionHandle)handle).Name
                    );
                case HandleKind.TypeReference:
                    return reader.GetString(
                        reader.GetTypeReference((TypeReferenceHandle)handle).Name
                    );
                case HandleKind.MethodDefinition:
                    return reader.GetString(
                        reader.GetMethodDefinition((MethodDefinitionHandle)handle).Name
                    );
                case HandleKind.FieldDefinition:
                    return reader.GetString(
                        reader.GetFieldDefinition((FieldDefinitionHandle)handle).Name
                    );
                case HandleKind.MemberReference:
                    return reader.GetString(
                        reader.GetMemberReference((MemberReferenceHandle)handle).Name
                    );
                default:
                    return handle.Kind.ToString();
            }
        }
    }

    internal class IlExample
    {
        public static object Last;

        private readonly int _value = 1;

        public object UseEverything(object argument)
        {
            var type = typeof(IlExample);
            if (argument is string)
            {
                return type;
            }

            Last = new List<int>(_value);
            return Helper();
        }

        public static string ReturnText()
        {
            return "text";
        }

        private static int Helper()
        {
            return 0;
        }
    }
}
