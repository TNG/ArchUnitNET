using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;

namespace ArchUnitNET.Loader.Metadata.Il
{
    /// <summary>
    /// An instruction operand that refers to a type, field or method.
    /// </summary>
    internal readonly struct IlTokenOperand
    {
        public IlTokenOperand(ushort opCode, int token)
        {
            OpCode = opCode;
            Token = token;
        }

        /// <summary>Opcode value; two-byte opcodes are 0xFE00 | second byte.</summary>
        public ushort OpCode { get; }

        public int Token { get; }
    }

    /// <summary>
    /// Decodes IL in a single pass without creating instruction objects and reports the
    /// operands that are metadata tokens.
    /// </summary>
    internal static class IlScanner
    {
        public const ushort Castclass = 0x74;
        public const ushort Isinst = 0x75;
        public const ushort Ldtoken = 0xD0;
        public const ushort Box = 0x8C;
        public const ushort Newarr = 0x8D;
        public const ushort Initobj = 0xFE15;
        public const ushort Unbox = 0x79;
        public const ushort UnboxAny = 0xA5;
        public const ushort LdelemAny = 0xA3;
        public const ushort Ldobj = 0x71;
        public const ushort StelemAny = 0xA4;
        public const ushort Ldelema = 0x8F;
        public const ushort Stobj = 0x81;

        private const byte OperandNone = 0;
        private const byte OperandToken = 1;
        private const byte OperandSwitch = 2;

        // Operand kind in the low two bits, operand size in bytes in the upper bits.
        private static readonly byte[] OneByteOpCodes = new byte[256];
        private static readonly byte[] TwoByteOpCodes = new byte[256];

        static IlScanner()
        {
            foreach (
                var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            )
            {
                if (!(field.GetValue(null) is OpCode opCode))
                {
                    continue;
                }

                var value = unchecked((ushort)opCode.Value);
                var table = opCode.Size == 1 ? OneByteOpCodes : TwoByteOpCodes;
                table[value & 0xFF] = Describe(opCode.OperandType);
            }
        }

        private static byte Describe(OperandType operandType)
        {
            switch (operandType)
            {
                case OperandType.InlineNone:
                    return OperandNone;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    return 1 << 2;
                case OperandType.InlineVar:
                    return 2 << 2;
                case OperandType.InlineBrTarget:
                case OperandType.InlineI:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.ShortInlineR:
                    return 4 << 2;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    return 8 << 2;
                case OperandType.InlineField:
                case OperandType.InlineMethod:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                    return (4 << 2) | OperandToken;
                case OperandType.InlineSwitch:
                    return OperandSwitch;
                default:
                    throw new NotSupportedException($"Unknown operand type {operandType}.");
            }
        }

        /// <summary>
        /// Appends all token operands of the IL stream to <paramref name="buffer"/> (growing
        /// it as needed) starting at <paramref name="count"/>, and returns the new count.
        /// </summary>
        public static int Scan(BlobReader il, ref IlTokenOperand[] buffer, int count)
        {
            while (il.RemainingBytes > 0)
            {
                ushort opCode = il.ReadByte();
                byte description;
                if (opCode == 0xFE)
                {
                    var second = il.ReadByte();
                    opCode = (ushort)(0xFE00 | second);
                    description = TwoByteOpCodes[second];
                }
                else
                {
                    description = OneByteOpCodes[opCode];
                }

                switch (description & 3)
                {
                    case OperandToken:
                        if (count == buffer.Length)
                        {
                            Array.Resize(ref buffer, count * 2);
                        }

                        buffer[count++] = new IlTokenOperand(opCode, il.ReadInt32());
                        break;
                    case OperandSwitch:
                    {
                        var targetCount = il.ReadInt32();
                        il.Offset += 4 * targetCount;
                        break;
                    }
                    default:
                        il.Offset += description >> 2;
                        break;
                }
            }

            return count;
        }
    }
}
