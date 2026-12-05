using System.Reflection;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Loader.Metadata;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// Loads the contents of a type from the metadata: its members, its attributes and its
    /// direct dependencies. The dependencies that follow from these are added afterwards by
    /// <see cref="DerivedDependencies"/>.
    /// <para>
    /// The loaded types are processed one after the other, in any order: the
    /// <see cref="DomainResolver"/> creates every domain object at most once per id and
    /// registers it before resolving its parts, so references between types (and cycles)
    /// always end at the same objects, whichever type is loaded first. Creating a domain
    /// object never loads the contents of a type, and loading the contents of a type only
    /// reads and changes that type's own domain objects.
    /// </para>
    /// </summary>
    internal sealed class TypeLoader
    {
        private readonly MetadataStore _metadata;
        private readonly DomainResolver _domainResolver;
        private readonly AttributeLoader _attributes;
        private readonly MethodDependencyLoader _methodDependencies;

        public TypeLoader(
            MetadataStore metadata,
            DomainResolver domainResolver,
            AttributeLoader attributes
        )
        {
            _metadata = metadata;
            _domainResolver = domainResolver;
            _attributes = attributes;
            _methodDependencies = new MethodDependencyLoader(metadata, domainResolver);
        }

        /// <summary>Loads the type with the given type definition id.</summary>
        public void Load(ITypeInstance<IType> typeInstance, TypeDefinitionId typeId)
        {
            var type = typeInstance.Type;
            AddBaseClassDependency(type, typeId);
            AddInterfaceDependencies(type, typeId);
            var memberData = AddMembers(type, typeId);
            _attributes.Load(type, typeId, memberData);
            _methodDependencies.Load(memberData);
        }

        /// <summary>
        /// If the type has a base class, creates an <see cref="InheritsBaseClassDependency"/>
        /// and adds it to the type's dependency list. Skipped for interfaces and types
        /// whose base is not a <see cref="Class"/>.
        /// </summary>
        private void AddBaseClassDependency(IType type, TypeDefinitionId typeId)
        {
            if ((_metadata.Types.Flags(typeId) & TypeAttributes.Interface) != 0)
            {
                return;
            }

            var baseTypeReference = _metadata.Types.BaseTypeReference(typeId);
            if (baseTypeReference.IsNone)
            {
                return;
            }

            var baseType = _domainResolver.GetTypeInstance(baseTypeReference);
            if (!(baseType.Type is Class baseClass))
            {
                return;
            }

            var dependency = new InheritsBaseClassDependency(
                type,
                new TypeInstance<Class>(
                    baseClass,
                    baseType.GenericArguments,
                    baseType.ArrayDimensions
                )
            );
            type.Dependencies.Add(dependency);
        }

        /// <summary>
        /// Creates an <see cref="ImplementsInterfaceDependency"/> for each interface the type
        /// implements, including those inherited from its base types.
        /// </summary>
        private void AddInterfaceDependencies(IType type, TypeDefinitionId typeId)
        {
            // Interface dependencies: the type's own interfaces, then those of its base
            // types as far as they can be resolved.
            var currentTypeId = typeId;
            for (var depth = 0; !currentTypeId.IsNone && depth < 256; depth++)
            {
                foreach (
                    var interfaceReference in _metadata.Types.GetInterfaceReferences(currentTypeId)
                )
                {
                    type.Dependencies.Add(
                        new ImplementsInterfaceDependency(
                            type,
                            _domainResolver.GetTypeInstance(interfaceReference)
                        )
                    );
                }

                var baseTypeReference = _metadata.Types.BaseTypeReference(currentTypeId);
                currentTypeId = baseTypeReference.IsNone
                    ? TypeDefinitionId.None
                    : _metadata.Types.ResolveToDefinition(baseTypeReference);
            }
        }

        /// <summary>
        /// Adds the fields (without the backing fields of auto-properties), properties and
        /// methods of the type definition to the domain type. Compiler-generated members are
        /// not added, but they are part of the returned <see cref="MemberData"/>.
        /// </summary>
        private MemberData AddMembers(IType type, TypeDefinitionId typeId)
        {
            var memberData = new MemberData();
            foreach (var fieldId in _metadata.Types.GetFieldIds(typeId))
            {
                if (!_metadata.Fields.IsBackingField(fieldId))
                {
                    var fieldMember = _domainResolver.GetFieldMember(
                        _metadata.Fields.DefinitionReference(fieldId)
                    );
                    memberData.Fields.Add((fieldMember, fieldId));
                    AddMember(type, fieldMember);
                }
            }

            foreach (var propertyId in _metadata.Types.GetPropertyIds(typeId))
            {
                var propertyMember = _domainResolver.GetPropertyMember(propertyId);
                memberData.Properties.Add((propertyMember, propertyId));
                AddMember(type, propertyMember);
            }

            foreach (var methodId in _metadata.Types.GetMethodIds(typeId))
            {
                var methodMember = _domainResolver
                    .GetMethodMember(_metadata.Methods.DefinitionReference(methodId))
                    .Member;
                memberData.Methods.Add((methodMember, methodId));
                AddMember(type, methodMember);
            }

            return memberData;
        }

        private static void AddMember(IType type, IMember member)
        {
            if (!member.IsCompilerGenerated)
            {
                type.Members.Add(member);
            }
        }
    }
}
