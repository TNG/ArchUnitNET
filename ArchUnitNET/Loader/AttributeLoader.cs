using System;
using System.Collections.Generic;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Attributes;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Types;
using JetBrains.Annotations;
using Assembly = ArchUnitNET.Domain.Assembly;
using Attribute = ArchUnitNET.Domain.Attribute;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// Creates the attribute instances of loaded types, their members, generic parameters
    /// and assemblies, together with the dependencies on the attribute types and on types
    /// passed as typeof(...) arguments.
    /// </summary>
    internal sealed class AttributeLoader
    {
        private readonly MetadataStore _metadata;
        private readonly DomainResolver _domainResolver;

        // Reused buffers. Creating domain objects never loads attributes, so they are not
        // used re-entrantly.
        private readonly List<int> _attributeIds = new List<int>();
        private readonly List<AttributeArgumentData> _arguments = new List<AttributeArgumentData>();

        public AttributeLoader(MetadataStore metadata, DomainResolver domainResolver)
        {
            _metadata = metadata;
            _domainResolver = domainResolver;
        }

        /// <summary>
        /// Creates attribute instances from the custom attributes on the type, its generic
        /// parameters, and its members, then adds corresponding attribute-type dependencies.
        /// </summary>
        internal void Load(IType type, TypeDefinitionId typeId, MemberData memberData)
        {
            var attributes = _metadata.Attributes;
            var ids = _attributeIds;

            ids.Clear();
            attributes.OfType(typeId, ids);
            var typeAttributeInstances = CreateAttributes(ids);
            AddAttributeArgumentReferenceDependencies(type, typeAttributeInstances);
            type.AttributeInstances.AddRange(typeAttributeInstances);
            foreach (var attributeInstance in typeAttributeInstances)
            {
                type.Dependencies.Add(new AttributeTypeDependency(type, attributeInstance));
            }

            // Generic parameters of the type
            for (var i = 0; i < type.GenericParameters.Count; i++)
            {
                ids.Clear();
                attributes.OfTypeGenericParameter(typeId, i, ids);
                if (ids.Count == 0)
                {
                    continue;
                }

                var attributeInstances = CreateAttributes(ids);
                type.AttributeInstances.AddRange(attributeInstances);
                type.GenericParameters[i].AttributeInstances.AddRange(attributeInstances);
                foreach (var attributeInstance in attributeInstances)
                {
                    type.Dependencies.Add(new AttributeTypeDependency(type, attributeInstance));
                }
            }

            // Members
            foreach (var (fieldMember, fieldId) in memberData.Fields)
            {
                if (fieldMember.IsCompilerGenerated)
                {
                    continue;
                }

                ids.Clear();
                attributes.OfField(fieldId, ids);
                if (ids.Count != 0)
                {
                    CollectMemberAttributesAndDependencies(
                        type,
                        fieldMember,
                        CreateAttributes(ids),
                        fieldMember.MemberDependencies
                    );
                }
            }

            foreach (var (propertyMember, propertyId) in memberData.Properties)
            {
                if (propertyMember.IsCompilerGenerated)
                {
                    continue;
                }

                ids.Clear();
                attributes.OfProperty(propertyId, ids);
                if (ids.Count != 0)
                {
                    CollectMemberAttributesAndDependencies(
                        type,
                        propertyMember,
                        CreateAttributes(ids),
                        propertyMember.AttributeDependencies
                    );
                }
            }

            foreach (var (methodMember, methodId) in memberData.Methods)
            {
                if (methodMember.IsCompilerGenerated)
                {
                    continue;
                }

                SetUpAttributesForMethod(type, methodMember, methodId);
            }
        }

        private void SetUpAttributesForMethod(
            IType type,
            MethodMember methodMember,
            MethodDefinitionId methodId
        )
        {
            var attributes = _metadata.Attributes;
            var ids = _attributeIds;

            // Attributes of the method, its parameters and its return value.
            ids.Clear();
            attributes.OfMethod(methodId, ids);
            var attributeInstances = ids.Count != 0 ? CreateAttributes(ids) : null;

            for (var i = 0; i < methodMember.GenericParameters.Count; i++)
            {
                ids.Clear();
                attributes.OfMethodGenericParameter(methodId, i, ids);
                if (ids.Count == 0)
                {
                    continue;
                }

                var genericParameterAttributeInstances = CreateAttributes(ids);
                AddAttributeArgumentReferenceDependencies(
                    methodMember.DeclaringType,
                    genericParameterAttributeInstances
                );
                methodMember.AttributeInstances.AddRange(genericParameterAttributeInstances);
                methodMember
                    .GenericParameters[i]
                    .AttributeInstances.AddRange(genericParameterAttributeInstances);
                foreach (var attributeInstance in genericParameterAttributeInstances)
                {
                    methodMember.MemberDependencies.Add(
                        new AttributeMemberDependency(methodMember, attributeInstance)
                    );
                }
            }

            if (attributeInstances != null && attributeInstances.Count > 0)
            {
                CollectMemberAttributesAndDependencies(
                    type,
                    methodMember,
                    attributeInstances,
                    methodMember.MemberDependencies
                );
            }
        }

        private static void CollectMemberAttributesAndDependencies(
            IType type,
            IMember member,
            List<AttributeInstance> memberAttributeInstances,
            List<IMemberTypeDependency> attributeDependencies
        )
        {
            AddAttributeArgumentReferenceDependencies(type, memberAttributeInstances);
            member.AttributeInstances.AddRange(memberAttributeInstances);
            foreach (var attributeInstance in memberAttributeInstances)
            {
                attributeDependencies.Add(new AttributeMemberDependency(member, attributeInstance));
            }
        }

        /// <summary>
        /// A typeof(...) constructor argument of an attribute makes the attributed type
        /// depend on the referenced type.
        /// </summary>
        private static void AddAttributeArgumentReferenceDependencies(
            IType type,
            List<AttributeInstance> attributeInstances
        )
        {
            foreach (var attributeInstance in attributeInstances)
            {
                foreach (var argument in attributeInstance.AttributeArguments)
                {
                    if (
                        !(argument is AttributeNamedArgument)
                        && argument.Value is ITypeInstance<IType> argumentType
                        && !argumentType.Type.IsCompilerGenerated
                    )
                    {
                        type.Dependencies.Add(new TypeReferenceDependency(type, argumentType));
                    }
                }
            }
        }

        /// <summary>
        /// Creates attribute instances from the assembly-level custom attributes of the
        /// given module and adds them to the domain <see cref="Assembly"/>.
        /// </summary>
        internal void LoadAssemblyAttributes(Assembly assembly, int moduleId)
        {
            var ids = _attributeIds;
            ids.Clear();
            _metadata.Attributes.OfAssembly(moduleId, ids);
            assembly.AttributeInstances.AddRange(CreateAttributes(ids));
        }

        [NotNull]
        private List<AttributeInstance> CreateAttributes(List<int> attributeIds)
        {
            var result = new List<AttributeInstance>(attributeIds.Count);
            foreach (var attributeId in attributeIds)
            {
                result.Add(CreateAttribute(attributeId));
            }

            return result;
        }

        [NotNull]
        private AttributeInstance CreateAttribute(int attributeId)
        {
            var attributeType = _domainResolver.GetTypeInstance(
                _metadata.Attributes.TypeReference(attributeId)
            );
            var attribute = attributeType.Type as Attribute;
            if (
                attribute == null
                && (attributeType.Type is UnavailableType || attributeType.Type is Class)
            )
            {
                attribute = new Attribute(attributeType.Type, null, null);
            }
            if (attribute == null)
            {
                throw new ArgumentException(
                    $"Attribute type {attributeType.Type.FullName} is not an attribute."
                );
            }

            // If the arguments cannot be decoded (e.g. an argument is an enum from an
            // assembly that is not available), the attribute is kept without its arguments.
            var attributeArguments = new List<AttributeArgument>();
            var arguments = _arguments;
            arguments.Clear();
            if (_metadata.Attributes.TryDecodeArguments(attributeId, arguments))
            {
                foreach (var argument in arguments)
                {
                    var value = ConvertAttributeValue(argument.Value);
                    var argumentType = _domainResolver.GetTypeInstance(argument.TypeReference);
                    attributeArguments.Add(
                        argument.Name == null
                            ? new AttributeArgument(value, argumentType)
                            : new AttributeNamedArgument(argument.Name, value, argumentType)
                    );
                }
            }

            return new AttributeInstance(attribute, attributeArguments);
        }

        /// <summary>
        /// Attribute values are exposed as boxed primitives and strings; typeof(...) values
        /// as type instances; arrays as object[].
        /// </summary>
        private object ConvertAttributeValue(object value)
        {
            switch (value)
            {
                case AttributeTypeValue type:
                    return _domainResolver.GetTypeInstance(type.TypeReference);
                case object[] array:
                    for (var i = 0; i < array.Length; i++)
                    {
                        array[i] = ConvertAttributeValue(array[i]);
                    }

                    return array;
                default:
                    return value;
            }
        }
    }
}
