using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// Resolves method references to the method definitions they denote and records them in
    /// the <see cref="MethodReferenceTable"/>. References that cannot be resolved keep the
    /// signature as written at the reference.
    /// </summary>
    internal sealed class MethodResolver
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeResolver _types;
        private readonly GenericParameterResolver _genericParameters;
        private readonly TupleTable _tuples;
        private readonly MethodReferenceTable _methods;
        private readonly Dictionary<long, int> _resolvedReferences = new Dictionary<long, int>();
        private readonly Dictionary<UnresolvedMemberKey, int> _unresolvedReferences =
            new Dictionary<UnresolvedMemberKey, int>();
        private readonly Dictionary<int, int> _definitionSignatures = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _definitionMatchSignatures =
            new Dictionary<int, int>();
        private int[] _buffer = new int[32];

        public MethodResolver(
            ModuleRegistry modules,
            TypeResolver types,
            GenericParameterResolver genericParameters,
            TupleTable tuples,
            MethodReferenceTable methods
        )
        {
            _modules = modules;
            _types = types;
            _genericParameters = genericParameters;
            _tuples = tuples;
            _methods = methods;
        }

        /// <summary>The reference that denotes a method definition on its own declaring type.</summary>
        public int DefinitionReference(int methodId)
        {
            var module = _modules.ModuleOfMethod(methodId);
            var row = module.MethodRow(methodId);
            var cached = module.MethodDefinitionCache[row];
            if (cached != 0)
            {
                return cached - 1;
            }

            var definition = module.Reader.GetMethodDefinition(module.MethodHandle(methodId));
            var methodReference = ResolvedReference(
                module.TypeId(definition.GetDeclaringType()),
                methodId
            );
            module.MethodDefinitionCache[row] = methodReference + 1;
            return methodReference;
        }

        /// <summary>
        /// Resolves a MemberRef to a method. <paramref name="declaringTypeId"/> is the type
        /// definition that declares the members of <paramref name="declaringTypeReference"/>, or -1.
        /// </summary>
        public int Resolve(
            ModuleData module,
            MemberReference reference,
            int declaringTypeReference,
            int declaringTypeId
        )
        {
            var name = module.GetString(reference.Name);
            var provider = module.SignatureProvider;
            if (declaringTypeId >= 0)
            {
                var matchSignature = MatchTuple(
                    reference.DecodeMethodSignature(provider, GenericContext.None)
                );
                var methodId = FindMethod(declaringTypeId, name, matchSignature);
                if (methodId >= 0)
                {
                    return ResolvedReference(declaringTypeId, methodId);
                }
            }

            // Not resolvable: keep the signature as written at the reference. Type parameters
            // refer to the declaring type if that is known; method parameters stay positional.
            var signature = SignatureTuple(
                reference.DecodeMethodSignature(provider, new GenericContext(declaringTypeId, -1)),
                -1
            );
            var key = new UnresolvedMemberKey(declaringTypeReference, signature, name);
            if (!_unresolvedReferences.TryGetValue(key, out var methodReference))
            {
                methodReference = _methods.Add(declaringTypeReference, -1, signature, name);
                _unresolvedReferences.Add(key, methodReference);
            }

            return methodReference;
        }

        /// <summary>
        /// The reference for a method definition as seen on the given type. That is the
        /// type declaring the method, or a type derived from it if the method was referenced
        /// through the derived type.
        /// </summary>
        private int ResolvedReference(int declaringTypeId, int methodId)
        {
            var key = ((long)declaringTypeId << 32) | (uint)methodId;
            if (_resolvedReferences.TryGetValue(key, out var methodReference))
            {
                return methodReference;
            }

            var definition = _modules.GetMethodDefinition(methodId, out var module);
            methodReference = _methods.Add(
                _types.DefinitionReference(declaringTypeId),
                methodId,
                DefinitionSignature(methodId),
                module.GetString(definition.Name)
            );
            _resolvedReferences.Add(key, methodReference);
            return methodReference;
        }

        /// <summary>
        /// Finds the method definition matching name and signature in the type or its base
        /// types.
        /// </summary>
        private int FindMethod(int typeId, string name, int matchSignature)
        {
            for (var depth = 0; typeId >= 0 && depth < 256; depth++)
            {
                var definition = _modules.GetTypeDefinition(typeId, out var module);
                var methods = definition.GetMethods();
                var comparer = module.Reader.StringComparer;
                foreach (var handle in methods)
                {
                    var method = module.Reader.GetMethodDefinition(handle);
                    if (!comparer.Equals(method.Name, name))
                    {
                        continue;
                    }

                    var methodId = module.MethodId(handle);
                    if (DefinitionMatchSignature(methodId) == matchSignature)
                    {
                        return methodId;
                    }
                }

                var baseTypeReference = _types.BaseTypeReference(typeId);
                if (baseTypeReference < 0)
                {
                    return -1;
                }

                typeId = _types.ResolveToDefinition(baseTypeReference);
            }

            return -1;
        }

        /// <summary>
        /// The signature of a method definition, with generic parameters bound to the
        /// definition and its declaring type.
        /// </summary>
        private int DefinitionSignature(int methodId)
        {
            if (_definitionSignatures.TryGetValue(methodId, out var signature))
            {
                return signature;
            }

            var definition = _modules.GetMethodDefinition(methodId, out var module);
            var declaringTypeId = module.TypeId(definition.GetDeclaringType());
            signature = SignatureTuple(
                definition.DecodeSignature(
                    module.SignatureProvider,
                    new GenericContext(declaringTypeId, methodId)
                ),
                methodId
            );
            _definitionSignatures.Add(methodId, signature);
            return signature;
        }

        private int DefinitionMatchSignature(int methodId)
        {
            if (_definitionMatchSignatures.TryGetValue(methodId, out var signature))
            {
                return signature;
            }

            var definition = _modules.GetMethodDefinition(methodId, out var module);
            signature = MatchTuple(
                definition.DecodeSignature(module.SignatureProvider, GenericContext.None)
            );
            _definitionMatchSignatures.Add(methodId, signature);
            return signature;
        }

        /// <summary>
        /// Interns a method signature in the layout of <see cref="MethodReferenceTable"/>.
        /// </summary>
        private int SignatureTuple(MethodSignature<int> signature, int ownerMethodId)
        {
            var parameters = signature.ParameterTypes;
            var arity = signature.GenericParameterCount;
            var length = MethodReferenceTable.SignatureParameters + parameters.Length + arity;
            var buffer = RentBuffer(length);
            buffer[MethodReferenceTable.SignatureArity] = arity;
            buffer[MethodReferenceTable.SignatureRequiredParameterCount] =
                signature.RequiredParameterCount < parameters.Length
                    ? signature.RequiredParameterCount
                    : -1;
            buffer[MethodReferenceTable.SignatureReturn] = signature.ReturnType;
            for (var i = 0; i < parameters.Length; i++)
            {
                buffer[MethodReferenceTable.SignatureParameters + i] = parameters[i];
            }

            for (var i = 0; i < arity; i++)
            {
                // MethodParameterReference does not touch the buffer.
                buffer[MethodReferenceTable.SignatureParameters + parameters.Length + i] =
                    _genericParameters.MethodParameterReference(ownerMethodId, i);
            }

            return _tuples.Intern(buffer, length);
        }

        /// <summary>
        /// Context-free form of a method signature, used to compare a reference with the
        /// candidate definitions: arity, vararg flag, return type and fixed parameters.
        /// </summary>
        private int MatchTuple(MethodSignature<int> signature)
        {
            var parameters = signature.ParameterTypes;
            var count = Math.Min(signature.RequiredParameterCount, parameters.Length);
            var length = 3 + count;
            var buffer = RentBuffer(length);
            buffer[0] = signature.GenericParameterCount;
            buffer[1] =
                signature.Header.CallingConvention == SignatureCallingConvention.VarArgs ? 1 : 0;
            buffer[2] = signature.ReturnType;
            for (var i = 0; i < count; i++)
            {
                buffer[3 + i] = parameters[i];
            }

            return _tuples.Intern(buffer, length);
        }

        private int[] RentBuffer(int length)
        {
            if (_buffer.Length < length)
            {
                _buffer = new int[Math.Max(_buffer.Length * 2, length)];
            }

            return _buffer;
        }
    }
}
