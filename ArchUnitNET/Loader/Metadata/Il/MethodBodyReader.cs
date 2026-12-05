using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Il
{
    /// <summary>
    /// Reads the IL bodies of method definitions: the types of the local variables and the
    /// operands that refer to types, fields and methods, resolved to ids.
    /// </summary>
    internal sealed class MethodBodyReader
    {
        private readonly ModuleRegistry _modules;
        private readonly HandleResolver _handles;
        private IlTokenOperand[] _tokens = new IlTokenOperand[256];

        public MethodBodyReader(ModuleRegistry modules, HandleResolver handles)
        {
            _modules = modules;
            _handles = handles;
        }

        /// <summary>
        /// Adds the types of the local variables to <paramref name="localTypeReferences"/> and
        /// writes the operands to <paramref name="operands"/>, starting at
        /// <paramref name="start"/>, in the order of the instructions. Returns the index
        /// behind the last operand written. Everything is decoded in the given generic
        /// context. A method without IL body has neither.
        /// </summary>
        public int Read(
            int methodId,
            GenericContext context,
            List<TypeReferenceId> localTypeReferences,
            ref BodyOperand[] operands,
            int start
        )
        {
            var definition = _modules.GetMethodDefinition(methodId, out var module);
            if (!HasIlBody(definition))
            {
                return start;
            }

            var body = module.GetMethodBody(definition.RelativeVirtualAddress);
            if (!body.LocalSignature.IsNil)
            {
                var locals = module
                    .Reader.GetStandaloneSignature(body.LocalSignature)
                    .DecodeLocalSignature(module.SignatureProvider, context);
                foreach (var local in locals)
                {
                    localTypeReferences.Add(new TypeReferenceId(local));
                }
            }

            var tokens = _tokens;
            var count = IlScanner.Scan(body.GetILReader(), ref tokens, 0);
            _tokens = tokens;
            if (operands.Length < start + count)
            {
                Array.Resize(ref operands, Math.Max(operands.Length * 2, start + count));
            }

            var end = start;
            for (var i = 0; i < count; i++)
            {
                var opCode = tokens[i].OpCode;
                var token = tokens[i].Token;
                var row = token & 0xFFFFFF;
                switch ((TableIndex)((uint)token >> 24))
                {
                    case TableIndex.TypeDef:
                    case TableIndex.TypeRef:
                    case TableIndex.TypeSpec:
                        operands[end++] = new BodyOperand(
                            opCode,
                            BodyOperandKind.Type,
                            _handles.ResolveType(
                                module,
                                (EntityHandle)MetadataTokens.Handle(token),
                                context
                            )
                        );
                        break;
                    case TableIndex.Field:
                        operands[end++] = new BodyOperand(
                            opCode,
                            BodyOperandKind.Field,
                            _handles.FieldDefinitionAccess(module.FieldBase + row - 1)
                        );
                        break;
                    case TableIndex.MemberRef:
                        operands[end++] = new BodyOperand(
                            opCode,
                            module.IsFieldReference(row)
                                ? BodyOperandKind.Field
                                : BodyOperandKind.Method,
                            _handles.ResolveMemberReference(module, row, context)
                        );
                        break;
                    case TableIndex.MethodDef:
                        operands[end++] = new BodyOperand(
                            opCode,
                            BodyOperandKind.Method,
                            _handles.MethodDefinitionTarget(module.MethodBase + row - 1)
                        );
                        break;
                    case TableIndex.MethodSpec:
                        operands[end++] = new BodyOperand(
                            opCode,
                            BodyOperandKind.Method,
                            _handles.CallTarget(
                                module,
                                (EntityHandle)MetadataTokens.Handle(token),
                                context
                            )
                        );
                        break;
                }
            }

            return end;
        }

        /// <summary>
        /// Whether the method has a body of IL code. Methods of mixed-mode assemblies can have
        /// a body of native code, which must not be read as IL.
        /// </summary>
        public static bool HasIlBody(MethodDefinition definition)
        {
            return definition.RelativeVirtualAddress != 0
                && (definition.ImplAttributes & MethodImplAttributes.CodeTypeMask)
                    == MethodImplAttributes.IL;
        }
    }
}
