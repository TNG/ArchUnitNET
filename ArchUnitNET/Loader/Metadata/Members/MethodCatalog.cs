using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Attributes;
using ArchUnitNET.Loader.Metadata.Il;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// Everything the loader asks about methods. Methods are identified in three ways:
    /// <list type="bullet">
    /// <item><see cref="MethodDefinitionId"/>: a method defined in a loaded module,</item>
    /// <item><see cref="MethodReferenceId"/>: a method as it is referenced on a type, which is
    /// resolved to its definition if that is available,</item>
    /// <item><see cref="CallTargetId"/>: a method reference together with the type it is
    /// called on and the generic arguments passed to the method.</item>
    /// </list>
    /// </summary>
    internal sealed class MethodCatalog
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeResolver _typeResolver;
        private readonly MethodReferenceTable _methodReferences;
        private readonly CallTargetTable _callTargets;
        private readonly MethodResolver _methodResolver;
        private readonly HandleResolver _handles;
        private readonly MethodBodyReader _bodies;

        public MethodCatalog(
            ModuleRegistry modules,
            TypeResolver typeResolver,
            MethodReferenceTable methodReferences,
            CallTargetTable callTargets,
            MethodResolver methodResolver,
            HandleResolver handles,
            MethodBodyReader bodies
        )
        {
            _modules = modules;
            _typeResolver = typeResolver;
            _methodReferences = methodReferences;
            _callTargets = callTargets;
            _methodResolver = methodResolver;
            _handles = handles;
            _bodies = bodies;
        }

        // ── Method references ───────────────────────────────────────────────

        /// <summary>The reference that denotes a method definition on its own declaring type.</summary>
        public MethodReferenceId DefinitionReference(MethodDefinitionId methodId) =>
            new MethodReferenceId(_methodResolver.DefinitionReference(methodId.Value));

        /// <summary>The type the method is referenced on.</summary>
        public TypeReferenceId DeclaringTypeReference(MethodReferenceId methodReference) =>
            new TypeReferenceId(_methodReferences.DeclaringTypeReference(methodReference.Value));

        /// <summary>The method definition the reference resolves to, or none.</summary>
        public MethodDefinitionId Definition(MethodReferenceId methodReference) =>
            new MethodDefinitionId(_methodReferences.Definition(methodReference.Value));

        /// <summary>Simple name, e.g. <c>Add</c>.</summary>
        public string Name(MethodReferenceId methodReference) =>
            _methodReferences.Name(methodReference.Value);

        /// <summary>ReturnType DeclaringType::Name(ParameterTypes)&lt;T&gt;...</summary>
        public string GetFullName(MethodReferenceId methodReference) =>
            _methodReferences.GetMethodFullName(methodReference.Value);

        /// <summary>
        /// ReturnType DeclaringType::Name(ParameterTypes)&lt;T&gt;..., and the member name
        /// Name(ParameterTypes).
        /// </summary>
        public string GetFullName(MethodReferenceId methodReference, out string memberName) =>
            _methodReferences.GetMethodFullName(methodReference.Value, out memberName);

        public TypeReferenceId ReturnTypeReference(MethodReferenceId methodReference) =>
            new TypeReferenceId(_methodReferences.ReturnTypeReference(methodReference.Value));

        public int ParameterCount(MethodReferenceId methodReference) =>
            _methodReferences.ParameterCount(methodReference.Value);

        public TypeReferenceId ParameterTypeReference(
            MethodReferenceId methodReference,
            int index
        ) =>
            new TypeReferenceId(
                _methodReferences.ParameterTypeReference(methodReference.Value, index)
            );

        public int GenericArity(MethodReferenceId methodReference) =>
            _methodReferences.GenericArity(methodReference.Value);

        public TypeReferenceId GenericParameterReference(
            MethodReferenceId methodReference,
            int index
        ) =>
            new TypeReferenceId(
                _methodReferences.GenericParameterReference(methodReference.Value, index)
            );

        /// <summary>
        /// A method is considered compiler generated if its name or the name of the type that
        /// declares it starts with '&lt;' or '!'.
        /// </summary>
        public bool IsCompilerGenerated(MethodReferenceId methodReferenceId)
        {
            var methodReference = methodReferenceId.Value;
            var methodId = _methodReferences.Definition(methodReference);
            if (methodId >= 0)
            {
                var module = _modules.ModuleOfMethod(methodId);
                return CompilerGeneratedNames.IsCompilerGeneratedMethod(
                    module,
                    module.MethodHandle(methodId)
                );
            }

            return CompilerGeneratedNames.IsCompilerGeneratedName(
                    _methodReferences.Name(methodReference)
                )
                || CompilerGeneratedNames.IsCompilerGeneratedName(
                    _typeResolver.ElementName(
                        _methodReferences.DeclaringTypeReference(methodReference)
                    )
                );
        }

        // ── Call targets ────────────────────────────────────────────────────

        /// <summary>The call target for a direct use of a method definition.</summary>
        public CallTargetId DefinitionCallTarget(MethodDefinitionId methodId) =>
            new CallTargetId(_handles.MethodDefinitionTarget(methodId.Value));

        /// <summary>The method reference a call target refers to.</summary>
        public MethodReferenceId CallTargetMethod(CallTargetId callTarget) =>
            new MethodReferenceId(_callTargets.Method(callTarget.Value));

        /// <summary>
        /// The type the method is called on, including its generic arguments.
        /// </summary>
        public TypeReferenceId CallTargetDeclaringTypeReference(CallTargetId callTarget) =>
            new TypeReferenceId(_callTargets.DeclaringTypeReference(callTarget.Value));

        /// <summary>Number of generic arguments passed to the method itself.</summary>
        public int CallTargetArgumentCount(CallTargetId callTarget) =>
            _callTargets.ArgumentCount(callTarget.Value);

        public TypeReferenceId CallTargetArgument(CallTargetId callTarget, int index) =>
            new TypeReferenceId(_callTargets.Argument(callTarget.Value, index));

        public MethodAttributes Flags(MethodDefinitionId methodId) =>
            GetDefinition(methodId.Value, out _).Attributes;

        /// <summary>The type definition that declares the method.</summary>
        public TypeDefinitionId DeclaringType(MethodDefinitionId methodId)
        {
            var definition = GetDefinition(methodId.Value, out var module);
            return new TypeDefinitionId(module.TypeId(definition.GetDeclaringType()));
        }

        /// <summary>
        /// Whether the method has a body of IL code. Methods of mixed-mode assemblies can have
        /// a body of native code, which must not be read as IL.
        /// </summary>
        public bool HasIlBody(MethodDefinitionId methodId) =>
            MethodBodyReader.HasIlBody(GetDefinition(methodId.Value, out _));

        /// <summary>
        /// Reads the local variable types and the type, field and method operands of the
        /// method's IL body (see <see cref="MethodBodyReader.Read"/>).
        /// </summary>
        public int ReadBody(
            MethodDefinitionId methodId,
            GenericContext context,
            List<TypeReferenceId> localTypeReferences,
            ref BodyOperand[] operands,
            int start
        ) => _bodies.Read(methodId.Value, context, localTypeReferences, ref operands, start);

        public MethodDefinitionForm GetForm(MethodDefinitionId methodId)
        {
            var module = _modules.ModuleOfMethod(methodId.Value);
            var row = module.MethodRow(methodId.Value);
            var form = (MethodDefinitionForm)module.MethodForms[row];
            if (form != MethodDefinitionForm.Unknown)
            {
                return form;
            }

            var reader = module.Reader;
            var definition = reader.GetMethodDefinition(MetadataTokens.MethodDefinitionHandle(row));
            const MethodAttributes special =
                MethodAttributes.SpecialName | MethodAttributes.RTSpecialName;
            if (
                (definition.Attributes & special) == special
                && (
                    reader.StringComparer.Equals(definition.Name, ".ctor")
                    || reader.StringComparer.Equals(definition.Name, ".cctor")
                )
            )
            {
                module.MethodForms[row] = (byte)MethodDefinitionForm.Constructor;
                return MethodDefinitionForm.Constructor;
            }

            // Getter and setter are recorded on the properties of the declaring type, so
            // classify all methods of that type at once.
            var declaringType = definition.GetDeclaringType();
            var typeRow = MetadataTokens.GetRowNumber(declaringType);
            if (!module.TypeSemanticsLoaded[typeRow])
            {
                module.TypeSemanticsLoaded[typeRow] = true;
                foreach (var handle in reader.GetTypeDefinition(declaringType).GetProperties())
                {
                    var accessors = reader.GetPropertyDefinition(handle).GetAccessors();
                    if (!accessors.Getter.IsNil)
                    {
                        MarkAccessor(module, accessors.Getter, MethodDefinitionForm.Getter);
                    }

                    if (!accessors.Setter.IsNil)
                    {
                        MarkAccessor(module, accessors.Setter, MethodDefinitionForm.Setter);
                    }
                }
            }

            form = (MethodDefinitionForm)module.MethodForms[row];
            if (form == MethodDefinitionForm.Unknown)
            {
                form = MethodDefinitionForm.Normal;
                module.MethodForms[row] = (byte)form;
            }

            return form;
        }

        private static void MarkAccessor(
            ModuleData module,
            MethodDefinitionHandle accessor,
            MethodDefinitionForm form
        )
        {
            var row = MetadataTokens.GetRowNumber(accessor);
            var existing = (MethodDefinitionForm)module.MethodForms[row];
            if (existing == MethodDefinitionForm.Unknown || existing == MethodDefinitionForm.Normal)
            {
                module.MethodForms[row] = (byte)form;
            }
        }

        public bool IsIterator(MethodDefinitionId methodId)
        {
            return HasMethodAttribute(methodId.Value, "IteratorStateMachineAttribute");
        }

        public bool IsAsync(MethodDefinitionId methodId)
        {
            return HasMethodAttribute(methodId.Value, "AsyncStateMachineAttribute");
        }

        private bool HasMethodAttribute(int methodId, string name)
        {
            var definition = GetDefinition(methodId, out var module);
            var attributes = definition.GetCustomAttributes();
            return attributes.Count != 0
                && AttributeMatcher.HasAttribute(
                    module,
                    attributes,
                    AttributeMatcher.CompilerServices,
                    name
                );
        }

        /// <summary>
        /// The compiler-generated state machine type of an async or iterator method, or none.
        /// </summary>
        public TypeDefinitionId GetStateMachineType(MethodDefinitionId methodId) =>
            new TypeDefinitionId(FindStateMachineType(methodId.Value));

        private int FindStateMachineType(int methodId)
        {
            var definition = GetDefinition(methodId, out var module);
            foreach (var handle in definition.GetCustomAttributes())
            {
                var attribute = module.Reader.GetCustomAttribute(handle);
                if (
                    !AttributeMatcher.IsAttributeOfType(
                        module,
                        attribute,
                        AttributeMatcher.CompilerServices,
                        "AsyncStateMachineAttribute"
                    )
                    && !AttributeMatcher.IsAttributeOfType(
                        module,
                        attribute,
                        AttributeMatcher.CompilerServices,
                        "IteratorStateMachineAttribute"
                    )
                )
                {
                    continue;
                }

                // The single constructor argument is the state machine type, stored as a
                // serialized type name after the two-byte prolog.
                var value = module.Reader.GetBlobReader(attribute.Value);
                if (value.Length < 3 || value.ReadUInt16() != 1)
                {
                    return -1;
                }

                var typeName = value.ReadSerializedString();
                if (string.IsNullOrEmpty(typeName))
                {
                    return -1;
                }

                return _typeResolver.ResolveToDefinition(
                    module.AttributeTypeProvider.GetTypeFromSerializedName(typeName)
                );
            }

            return -1;
        }

        // ── Method definitions ──────────────────────────────────────────────

        private MethodDefinition GetDefinition(int methodId, out ModuleData module) =>
            _modules.GetMethodDefinition(methodId, out module);

        /// <summary>The first method named MoveNext of the type, or none.</summary>
        public MethodDefinitionId FindMoveNext(TypeDefinitionId typeId)
        {
            var definition = _modules.GetTypeDefinition(typeId.Value, out var module);
            var comparer = module.Reader.StringComparer;
            foreach (var handle in definition.GetMethods())
            {
                if (comparer.Equals(module.Reader.GetMethodDefinition(handle).Name, "MoveNext"))
                {
                    return new MethodDefinitionId(module.MethodId(handle));
                }
            }

            return MethodDefinitionId.None;
        }
    }
}
