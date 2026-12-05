using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Attributes
{
    /// <summary>
    /// Everything the loader asks about custom attributes. Custom attributes are identified by
    /// attribute ids (attributeId), one for each custom attribute row of a loaded module.
    /// <para>
    /// The attributes of types and members leave out those the compiler emits for its own
    /// purposes: EmbeddedAttribute, NullableAttribute and NullableContextAttribute.
    /// </para>
    /// </summary>
    internal sealed class AttributeCatalog
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeResolver _typeResolver;

        public AttributeCatalog(ModuleRegistry modules, TypeResolver typeResolver)
        {
            _modules = modules;
            _typeResolver = typeResolver;
        }

        /// <summary>Adds the attributes of the type definition to <paramref name="into"/>.</summary>
        public void OfType(TypeDefinitionId typeId, List<int> into)
        {
            var definition = _modules.GetTypeDefinition(typeId.Value, out var module);
            Add(module, definition.GetCustomAttributes(), true, into);
        }

        /// <summary>
        /// Adds the attributes of the type definition's generic parameter at the index to
        /// <paramref name="into"/>.
        /// </summary>
        public void OfTypeGenericParameter(TypeDefinitionId typeId, int index, List<int> into)
        {
            var definition = _modules.GetTypeDefinition(typeId.Value, out var module);
            AddGenericParameter(module, definition.GetGenericParameters(), index, into);
        }

        /// <summary>
        /// Adds the attributes of the method definition, of its parameters and of its return
        /// value, in that order, to <paramref name="into"/>.
        /// </summary>
        public void OfMethod(MethodDefinitionId methodId, List<int> into)
        {
            var definition = _modules.GetMethodDefinition(methodId.Value, out var module);
            Add(module, definition.GetCustomAttributes(), true, into);

            CustomAttributeHandleCollection returnValueAttributes = default;
            var hasReturnValueAttributes = false;
            foreach (var handle in definition.GetParameters())
            {
                var parameter = module.Reader.GetParameter(handle);
                var attributes = parameter.GetCustomAttributes();
                if (attributes.Count == 0)
                {
                    continue;
                }

                if (parameter.SequenceNumber == 0)
                {
                    returnValueAttributes = attributes;
                    hasReturnValueAttributes = true;
                    continue;
                }

                Add(module, attributes, true, into);
            }

            if (hasReturnValueAttributes)
            {
                Add(module, returnValueAttributes, true, into);
            }
        }

        /// <summary>
        /// Adds the attributes of the method definition's generic parameter at the index to
        /// <paramref name="into"/>.
        /// </summary>
        public void OfMethodGenericParameter(MethodDefinitionId methodId, int index, List<int> into)
        {
            var definition = _modules.GetMethodDefinition(methodId.Value, out var module);
            AddGenericParameter(module, definition.GetGenericParameters(), index, into);
        }

        /// <summary>Adds the attributes of the field definition to <paramref name="into"/>.</summary>
        public void OfField(FieldDefinitionId fieldId, List<int> into)
        {
            var definition = _modules.GetFieldDefinition(fieldId.Value, out var module);
            Add(module, definition.GetCustomAttributes(), true, into);
        }

        /// <summary>Adds the attributes of the property definition to <paramref name="into"/>.</summary>
        public void OfProperty(PropertyDefinitionId propertyId, List<int> into)
        {
            var definition = _modules.GetPropertyDefinition(propertyId.Value, out var module);
            Add(module, definition.GetCustomAttributes(), true, into);
        }

        /// <summary>
        /// Adds all attributes of the module's assembly, including those the compiler emits,
        /// to <paramref name="into"/>.
        /// </summary>
        public void OfAssembly(int moduleId, List<int> into)
        {
            var module = _modules.Module(moduleId);
            Add(module, module.Reader.GetAssemblyDefinition().GetCustomAttributes(), false, into);
        }

        /// <summary>The attribute's type.</summary>
        public TypeReferenceId TypeReference(int attributeId) =>
            new TypeReferenceId(ResolveTypeReference(attributeId));

        private int ResolveTypeReference(int attributeId)
        {
            var attribute = GetAttribute(attributeId, out var module);
            var reader = module.Reader;
            var constructor = attribute.Constructor;
            if (constructor.Kind == HandleKind.MemberReference)
            {
                return _typeResolver.ResolveType(
                    module,
                    reader.GetMemberReference((MemberReferenceHandle)constructor).Parent,
                    GenericContext.None
                );
            }

            return _typeResolver.DefinitionReference(
                module.TypeId(
                    reader
                        .GetMethodDefinition((MethodDefinitionHandle)constructor)
                        .GetDeclaringType()
                )
            );
        }

        /// <summary>
        /// Adds the arguments of the attribute to <paramref name="into"/>: the constructor
        /// arguments, then the named arguments that set fields, then those that set
        /// properties. Returns false and adds nothing if the arguments cannot be decoded,
        /// e.g. because one is an enum of an assembly that is not available.
        /// </summary>
        public bool TryDecodeArguments(int attributeId, List<AttributeArgumentData> into)
        {
            var attribute = GetAttribute(attributeId, out var module);
            CustomAttributeValue<int> value;
            try
            {
                value = attribute.DecodeValue(module.AttributeTypeProvider);
            }
            catch (UnknownEnumTypeException)
            {
                return false;
            }
            catch (BadImageFormatException)
            {
                return false;
            }

            var provider = module.AttributeTypeProvider;
            foreach (var argument in value.FixedArguments)
            {
                into.Add(
                    new AttributeArgumentData(
                        null,
                        new TypeReferenceId(argument.Type),
                        ConvertValue(provider, argument.Type, argument.Value)
                    )
                );
            }

            AddNamedArguments(provider, value, CustomAttributeNamedArgumentKind.Field, into);
            AddNamedArguments(provider, value, CustomAttributeNamedArgumentKind.Property, into);
            return true;
        }

        private static void AddNamedArguments(
            AttributeTypeProvider provider,
            CustomAttributeValue<int> value,
            CustomAttributeNamedArgumentKind kind,
            List<AttributeArgumentData> into
        )
        {
            foreach (var argument in value.NamedArguments)
            {
                if (argument.Kind == kind)
                {
                    into.Add(
                        new AttributeArgumentData(
                            argument.Name,
                            new TypeReferenceId(argument.Type),
                            ConvertValue(provider, argument.Type, argument.Value)
                        )
                    );
                }
            }
        }

        private static object ConvertValue(
            AttributeTypeProvider provider,
            int typeReference,
            object value
        )
        {
            if (value == null)
            {
                return null;
            }

            if (value is ImmutableArray<CustomAttributeTypedArgument<int>> elements)
            {
                if (elements.IsDefault)
                {
                    return null;
                }

                var array = new object[elements.Length];
                for (var i = 0; i < array.Length; i++)
                {
                    array[i] = ConvertValue(provider, elements[i].Type, elements[i].Value);
                }

                return array;
            }

            if (value is int referencedTypeReference && provider.IsSystemType(typeReference))
            {
                return referencedTypeReference < 0
                    ? null
                    : (object)new AttributeTypeValue(new TypeReferenceId(referencedTypeReference));
            }

            return value;
        }

        private CustomAttribute GetAttribute(int attributeId, out ModuleData module)
        {
            module = _modules.ModuleOfAttribute(attributeId);
            return module.Reader.GetCustomAttribute(module.AttributeHandle(attributeId));
        }

        private static void AddGenericParameter(
            ModuleData module,
            GenericParameterHandleCollection genericParameters,
            int index,
            List<int> into
        )
        {
            if (index < genericParameters.Count)
            {
                var attributes = module
                    .Reader.GetGenericParameter(genericParameters[index])
                    .GetCustomAttributes();
                Add(module, attributes, true, into);
            }
        }

        private static void Add(
            ModuleData module,
            CustomAttributeHandleCollection handles,
            bool skipCompilerAttributes,
            List<int> into
        )
        {
            foreach (var handle in handles)
            {
                if (
                    skipCompilerAttributes
                    && IsCompilerAttribute(module, module.Reader.GetCustomAttribute(handle))
                )
                {
                    continue;
                }

                into.Add(module.AttributeId(handle));
            }
        }

        private static bool IsCompilerAttribute(ModuleData module, CustomAttribute attribute)
        {
            return AttributeMatcher.IsAttributeOfType(
                    module,
                    attribute,
                    "Microsoft.CodeAnalysis",
                    "EmbeddedAttribute"
                )
                || AttributeMatcher.IsAttributeOfType(
                    module,
                    attribute,
                    AttributeMatcher.CompilerServices,
                    "NullableAttribute"
                )
                || AttributeMatcher.IsAttributeOfType(
                    module,
                    attribute,
                    AttributeMatcher.CompilerServices,
                    "NullableContextAttribute"
                );
        }
    }
}
