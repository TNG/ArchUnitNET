using System;
using System.Collections.Generic;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Il;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// Adds the dependencies of methods that follow from their signatures and from the IL
    /// of their bodies. The bodies of compiler-generated methods (lambdas, local functions,
    /// async and iterator state machines) are followed, so that their dependencies are
    /// attributed to the method the user wrote.
    /// </summary>
    internal sealed class MethodDependencyLoader
    {
        private static readonly string[] AsyncStateMachineFieldSuffixes =
        {
            "__state",
            "__builder",
            "__this",
        };

        private static readonly string[] IteratorStateMachineFieldSuffixes =
        {
            "__state",
            "__current",
            "__initialThreadId",
            "__this",
        };

        private readonly MetadataStore _metadata;
        private readonly DomainResolver _domainResolver;
        private readonly MethodBodyScratch _scratch = new MethodBodyScratch();

        public MethodDependencyLoader(MetadataStore metadata, DomainResolver domainResolver)
        {
            _metadata = metadata;
            _domainResolver = domainResolver;
        }

        /// <summary>
        /// Adds the signature and body dependencies of the type's methods: method calls,
        /// body types, cast types, type checks, metadata types and accessed fields.
        /// </summary>
        internal void Load(MemberData memberData)
        {
            foreach (var (methodMember, methodId) in memberData.Methods)
            {
                if (methodMember.IsCompilerGenerated)
                {
                    continue;
                }

                var dependencies = methodMember.MemberDependencies;
                AddMethodSignatureDependencies(methodMember, methodId, dependencies);
                AddMethodBodyDependencies(methodMember, methodId, dependencies);
            }
        }

        private void AddMethodSignatureDependencies(
            MethodMember methodMember,
            MethodDefinitionId methodId,
            List<IMemberTypeDependency> output
        )
        {
            var seen = _scratch.SeenTypes;
            seen.Clear();
            var methodReference = _metadata.Methods.DefinitionReference(methodId);

            var returnTypeReference = _metadata.Methods.ReturnTypeReference(methodReference);
            // Only leaf type references have a leaf name, and no other one is named System.Void.
            if (_metadata.TypeReferences.LeafName(returnTypeReference) != "System.Void")
            {
                AddSignatureDependency(methodMember, returnTypeReference, seen, output);
            }

            var parameterCount = _metadata.Methods.ParameterCount(methodReference);
            for (var i = 0; i < parameterCount; i++)
            {
                AddSignatureDependency(
                    methodMember,
                    _metadata.Methods.ParameterTypeReference(methodReference, i),
                    seen,
                    output
                );
            }

            var arity = _metadata.Methods.GenericArity(methodReference);
            for (var i = 0; i < arity; i++)
            {
                AddSignatureDependency(
                    methodMember,
                    _metadata.Methods.GenericParameterReference(methodReference, i),
                    seen,
                    output
                );
            }
        }

        private void AddSignatureDependency(
            MethodMember methodMember,
            TypeReferenceId typeReference,
            HashSet<TypeReferenceId> seen,
            List<IMemberTypeDependency> output
        )
        {
            if (seen.Add(_domainResolver.CanonicalTypeReference(typeReference)))
            {
                output.Add(
                    new MethodSignatureDependency(
                        methodMember,
                        _domainResolver.GetTypeInstance(typeReference)
                    )
                );
            }
        }

        private void AddMethodBodyDependencies(
            MethodMember methodMember,
            MethodDefinitionId methodId,
            List<IMemberTypeDependency> output
        )
        {
            if (!_metadata.Methods.HasIlBody(methodId))
            {
                return;
            }

            var scratch = _scratch;
            scratch.Reset();
            scratch.VisitedMethods.Add(_metadata.Methods.DefinitionCallTarget(methodId));

            // The code of async methods and iterators lives in the MoveNext method of a
            // compiler-generated state machine type.
            var rootMethodId = methodId;
            if (_metadata.Methods.IsAsync(methodId))
            {
                methodId = EnterStateMachine(
                    methodId,
                    rootMethodId,
                    AsyncStateMachineFieldSuffixes
                );
            }

            if (_metadata.Methods.IsIterator(methodId))
            {
                methodId = EnterStateMachine(
                    methodId,
                    rootMethodId,
                    IteratorStateMachineFieldSuffixes
                );
            }

            ScanMethodBody(methodId, rootMethodId);

            var seenCallTargets = scratch.SeenCallTargets;
            seenCallTargets.Clear();
            foreach (var callTarget in scratch.CalledMethods)
            {
                if (seenCallTargets.Add(callTarget))
                {
                    output.Add(
                        new MethodCallDependency(
                            methodMember,
                            _domainResolver.GetCallTarget(callTarget)
                        )
                    );
                }
            }

            var seenTypes = scratch.SeenTypes;
            var seenGenericArguments = scratch.SeenGenericArguments;
            seenTypes.Clear();
            seenGenericArguments.Clear();
            foreach (var bodyType in scratch.BodyTypes)
            {
                var typeReference = bodyType.TypeReference;
                if (!bodyType.IsGenericArgument)
                {
                    var instance = _domainResolver.GetTypeInstance(typeReference);
                    if (
                        !instance.Type.IsCompilerGenerated
                        && seenTypes.Add(_domainResolver.CanonicalTypeReference(typeReference))
                    )
                    {
                        output.Add(new BodyTypeMemberDependency(methodMember, instance));
                    }
                }
                else
                {
                    var argument = _domainResolver.GetGenericArgument(typeReference);
                    if (
                        !argument.Type.IsCompilerGenerated
                        && seenGenericArguments.Add(typeReference)
                    )
                    {
                        output.Add(new BodyTypeMemberDependency(methodMember, argument));
                    }
                }
            }

            AddTypeDependencies(
                scratch.CastTypes,
                instance => new CastTypeDependency(methodMember, instance),
                output
            );
            AddTypeDependencies(
                scratch.TypeCheckTypes,
                instance => new TypeCheckDependency(methodMember, instance),
                output
            );
            AddTypeDependencies(
                scratch.MetaDataTypes,
                instance => new MetaDataDependency(methodMember, instance),
                output
            );

            var seenFieldAccesses = scratch.SeenFieldAccesses;
            seenFieldAccesses.Clear();
            foreach (var fieldAccess in scratch.AccessedFields)
            {
                if (!seenFieldAccesses.Add(fieldAccess))
                {
                    continue;
                }

                var fieldMember = _domainResolver.GetFieldMember(
                    _metadata.Fields.AccessedField(fieldAccess)
                );
                if (!fieldMember.IsCompilerGenerated)
                {
                    var declaringType = _domainResolver.GetTypeInstance(
                        _metadata.Fields.AccessDeclaringTypeReference(fieldAccess)
                    );
                    output.Add(
                        new AccessFieldDependency(
                            methodMember,
                            fieldMember,
                            declaringType.GenericArguments
                        )
                    );
                }
            }
        }

        private void AddTypeDependencies(
            List<TypeReferenceId> typeReferences,
            Func<ITypeInstance<IType>, IMemberTypeDependency> createDependency,
            List<IMemberTypeDependency> output
        )
        {
            if (typeReferences.Count == 0)
            {
                return;
            }

            var seen = _scratch.SeenTypes;
            seen.Clear();
            foreach (var typeReference in typeReferences)
            {
                var instance = _domainResolver.GetTypeInstance(typeReference);
                if (
                    !instance.Type.IsCompilerGenerated
                    && seen.Add(_domainResolver.CanonicalTypeReference(typeReference))
                )
                {
                    output.Add(createDependency(instance));
                }
            }
        }

        /// <summary>
        /// Collects the types, fields and methods used by the body of a method into the
        /// scratch buffers. Calls to compiler-generated methods (lambdas, local functions,
        /// state machines) are followed, so that their dependencies are attributed to the
        /// method the user wrote (<paramref name="rootMethodId"/>).
        /// </summary>
        private void ScanMethodBody(MethodDefinitionId methodId, MethodDefinitionId rootMethodId)
        {
            if (!_metadata.Methods.HasIlBody(methodId))
            {
                return;
            }

            var scratch = _scratch;
            var context = new GenericContext(
                _metadata.Methods.DeclaringType(methodId),
                methodId,
                methodId == rootMethodId ? MethodDefinitionId.None : rootMethodId
            );
            var start = scratch.OperandCount;
            var operands = scratch.Operands;
            var locals = scratch.Locals;
            locals.Clear();
            var end = _metadata.Methods.ReadBody(methodId, context, locals, ref operands, start);
            scratch.Operands = operands;
            scratch.OperandCount = end;
            foreach (var local in locals)
            {
                scratch.BodyTypes.Add(BodyTypeUse.Type(local));
            }

            // Types and fields first, then the called methods (which may recurse).
            for (var i = start; i < end; i++)
            {
                var operand = scratch.Operands[i];
                switch (operand.Kind)
                {
                    case BodyOperandKind.Type:
                        AddTypeOperand(operand.OpCode, operand.TypeReference);
                        break;
                    case BodyOperandKind.Field:
                        scratch.AccessedFields.Add(operand.FieldAccess);
                        break;
                }
            }

            for (var i = start; i < end; i++)
            {
                var operand = scratch.Operands[i];
                if (operand.Kind != BodyOperandKind.Method)
                {
                    continue;
                }

                var callTarget = operand.CallTarget;
                if (!scratch.VisitedMethods.Add(callTarget))
                {
                    continue;
                }

                var methodReference = _metadata.Methods.CallTargetMethod(callTarget);
                var argumentCount = _metadata.Methods.CallTargetArgumentCount(callTarget);
                for (var argument = 0; argument < argumentCount; argument++)
                {
                    scratch.BodyTypes.Add(
                        BodyTypeUse.GenericArgument(
                            _metadata.Methods.CallTargetArgument(callTarget, argument)
                        )
                    );
                }

                if (!_metadata.Methods.IsCompilerGenerated(methodReference))
                {
                    scratch.CalledMethods.Add(callTarget);
                    continue;
                }

                var calledMethodId = _metadata.Methods.Definition(methodReference);
                if (calledMethodId.IsNone || !_metadata.Methods.HasIlBody(calledMethodId))
                {
                    // Compiler-generated method without available body, skip.
                    continue;
                }

                if (_metadata.Methods.IsIterator(calledMethodId))
                {
                    calledMethodId = EnterStateMachine(
                        calledMethodId,
                        rootMethodId,
                        IteratorStateMachineFieldSuffixes
                    );
                }

                if (_metadata.Methods.IsAsync(calledMethodId))
                {
                    calledMethodId = EnterStateMachine(
                        calledMethodId,
                        rootMethodId,
                        AsyncStateMachineFieldSuffixes
                    );
                }

                ScanMethodBody(calledMethodId, rootMethodId);
            }

            scratch.OperandCount = start;
        }

        /// <summary>
        /// If the method has a state machine with a MoveNext method, records the types of
        /// the state machine's fields (the hoisted locals) as body types and returns the
        /// MoveNext method. Otherwise returns the method itself.
        /// </summary>
        private MethodDefinitionId EnterStateMachine(
            MethodDefinitionId methodId,
            MethodDefinitionId rootMethodId,
            string[] ignoredFieldSuffixes
        )
        {
            var stateMachineTypeId = _metadata.Methods.GetStateMachineType(methodId);
            if (stateMachineTypeId.IsNone)
            {
                return methodId;
            }

            var moveNextMethodId = _metadata.Methods.FindMoveNext(stateMachineTypeId);
            if (moveNextMethodId.IsNone)
            {
                return methodId;
            }

            _scratch.VisitedMethods.Add(_metadata.Methods.DefinitionCallTarget(moveNextMethodId));

            var context = new GenericContext(
                stateMachineTypeId,
                MethodDefinitionId.None,
                rootMethodId
            );
            foreach (var fieldId in _metadata.Types.GetFieldIds(stateMachineTypeId))
            {
                var isIgnored = false;
                foreach (var suffix in ignoredFieldSuffixes)
                {
                    if (_metadata.Fields.NameEndsWith(fieldId, suffix))
                    {
                        isIgnored = true;
                        break;
                    }
                }

                if (!isIgnored)
                {
                    _scratch.BodyTypes.Add(
                        BodyTypeUse.Type(_metadata.Fields.DecodeTypeReference(fieldId, context))
                    );
                }
            }

            return moveNextMethodId;
        }

        private void AddTypeOperand(ushort opCode, TypeReferenceId typeReference)
        {
            switch (opCode)
            {
                case IlScanner.Castclass:
                    _scratch.CastTypes.Add(typeReference);
                    break;
                case IlScanner.Ldtoken:
                    _scratch.MetaDataTypes.Add(typeReference);
                    break;
                case IlScanner.Isinst:
                    _scratch.TypeCheckTypes.Add(typeReference);
                    break;
                case IlScanner.Box:
                case IlScanner.Newarr:
                case IlScanner.Initobj:
                case IlScanner.Unbox:
                case IlScanner.UnboxAny:
                case IlScanner.LdelemAny:
                case IlScanner.Ldobj:
                case IlScanner.StelemAny:
                case IlScanner.Ldelema:
                case IlScanner.Stobj:
                    _scratch.BodyTypes.Add(BodyTypeUse.Type(typeReference));
                    break;
            }
        }
    }
}
