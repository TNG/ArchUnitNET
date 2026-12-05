using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Il
{
    /// <summary>
    /// An instruction operand of a method body that refers to a type, field or method,
    /// resolved to an id of the metadata layer.
    /// </summary>
    internal readonly struct BodyOperand
    {
        private readonly int _id;

        public BodyOperand(ushort opCode, BodyOperandKind kind, int id)
        {
            OpCode = opCode;
            Kind = kind;
            _id = id;
        }

        /// <summary>Opcode value; two-byte opcodes are 0xFE00 | second byte.</summary>
        public ushort OpCode { get; }

        public BodyOperandKind Kind { get; }

        /// <summary>The type of a <see cref="BodyOperandKind.Type"/> operand.</summary>
        public TypeReferenceId TypeReference => new TypeReferenceId(_id);

        /// <summary>The field access of a <see cref="BodyOperandKind.Field"/> operand.</summary>
        public FieldAccessId FieldAccess => new FieldAccessId(_id);

        /// <summary>The call target of a <see cref="BodyOperandKind.Method"/> operand.</summary>
        public CallTargetId CallTarget => new CallTargetId(_id);
    }
}
