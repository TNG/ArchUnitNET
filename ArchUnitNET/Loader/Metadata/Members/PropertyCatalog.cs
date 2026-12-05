using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Il;
using ArchUnitNET.Loader.Metadata.Modules;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata.Members
{
    /// <summary>
    /// Everything the loader asks about properties. Properties are identified by
    /// <see cref="PropertyDefinitionId"/>. They are not referenced from IL code, so unlike
    /// methods and fields they have no reference ids.
    /// </summary>
    internal sealed class PropertyCatalog
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeReferenceTable _typeReferences;
        private readonly TypeResolver _typeResolver;
        private readonly MethodCatalog _methods;
        private IlTokenOperand[] _tokens = new IlTokenOperand[256];

        public PropertyCatalog(
            ModuleRegistry modules,
            TypeReferenceTable typeReferences,
            TypeResolver typeResolver,
            MethodCatalog methods
        )
        {
            _modules = modules;
            _typeReferences = typeReferences;
            _typeResolver = typeResolver;
            _methods = methods;
        }

        /// <summary>The type definition that declares the property.</summary>
        public TypeDefinitionId DeclaringType(PropertyDefinitionId propertyId)
        {
            var module = _modules.ModuleOfProperty(propertyId.Value);
            if (module.PropertyDeclaringTypes == null)
            {
                var declaringTypes = new int[module.PropertyCount + 1];
                foreach (var typeHandle in module.Reader.TypeDefinitions)
                {
                    var typeId = module.TypeId(typeHandle);
                    foreach (
                        var handle in module.Reader.GetTypeDefinition(typeHandle).GetProperties()
                    )
                    {
                        declaringTypes[MetadataTokens.GetRowNumber(handle)] = typeId;
                    }
                }

                module.PropertyDeclaringTypes = declaringTypes;
            }

            return new TypeDefinitionId(
                module.PropertyDeclaringTypes[module.PropertyRow(propertyId.Value)]
            );
        }

        public string Name(PropertyDefinitionId propertyId)
        {
            var definition = GetDefinition(propertyId, out var module);
            return module.GetString(definition.Name);
        }

        /// <summary>
        /// PropertyType DeclaringType::Name(ParameterTypes); <paramref name="typeReference"/> is the
        /// property type.
        /// </summary>
        public string GetFullName(
            PropertyDefinitionId propertyId,
            out TypeReferenceId typeReference
        )
        {
            var definition = GetDefinition(propertyId, out var module);
            var declaringTypeId = DeclaringType(propertyId).Value;
            var signature = definition.DecodeSignature(
                module.SignatureProvider,
                new GenericContext(declaringTypeId, -1)
            );
            typeReference = new TypeReferenceId(signature.ReturnType);

            var builder = NameBuilder.Acquire();
            _typeReferences.AppendFullName(builder, signature.ReturnType);
            builder.Append(' ');
            _typeReferences.AppendFullName(
                builder,
                _typeResolver.DefinitionReference(declaringTypeId)
            );
            builder.Append("::");
            builder.Append(module.GetString(definition.Name));
            builder.Append('(');
            var parameterTypeReferences = signature.ParameterTypes;
            for (var i = 0; i < parameterTypeReferences.Length; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                _typeReferences.AppendFullName(builder, parameterTypeReferences[i]);
            }

            builder.Append(')');
            return NameBuilder.Release(builder);
        }

        /// <summary>The method definition of the getter, or none.</summary>
        public MethodDefinitionId Getter(PropertyDefinitionId propertyId)
        {
            var getter = GetDefinition(propertyId, out var module).GetAccessors().Getter;
            return getter.IsNil
                ? MethodDefinitionId.None
                : new MethodDefinitionId(module.MethodId(getter));
        }

        /// <summary>The method definition of the setter, or none.</summary>
        public MethodDefinitionId Setter(PropertyDefinitionId propertyId)
        {
            var setter = GetDefinition(propertyId, out var module).GetAccessors().Setter;
            return setter.IsNil
                ? MethodDefinitionId.None
                : new MethodDefinitionId(module.MethodId(setter));
        }

        /// <summary>
        /// A property is considered compiler generated if its name or the name of the type
        /// that declares it starts with '&lt;' or '!'.
        /// </summary>
        public bool IsCompilerGenerated(PropertyDefinitionId propertyId)
        {
            var definition = GetDefinition(propertyId, out var module);
            var declaringType = module.Reader.GetTypeDefinition(
                module.TypeHandle(DeclaringType(propertyId).Value)
            );
            return CompilerGeneratedNames.IsCompilerGeneratedName(module, declaringType.Name)
                || CompilerGeneratedNames.IsCompilerGeneratedName(module, definition.Name);
        }

        private PropertyDefinition GetDefinition(
            PropertyDefinitionId propertyId,
            out ModuleData module
        ) => _modules.GetPropertyDefinition(propertyId.Value, out module);

        /// <summary>A property is static if one of its accessors is.</summary>
        public bool IsStatic(PropertyDefinitionId propertyId)
        {
            return IsStaticMethod(Getter(propertyId)) || IsStaticMethod(Setter(propertyId));
        }

        /// <summary>
        /// An init-only setter is marked by the required modifier IsExternalInit on its
        /// return type.
        /// </summary>
        public bool HasInitSetter(PropertyDefinitionId propertyId)
        {
            var setter = Setter(propertyId);
            if (setter.IsNone)
            {
                return false;
            }

            var returnTypeReference = _methods
                .ReturnTypeReference(_methods.DefinitionReference(setter))
                .Value;
            return _typeReferences.Kind(returnTypeReference) == TypeReferenceKind.RequiredModifier
                && _typeReferences.FullName(_typeReferences.ModifierType(returnTypeReference))
                    == "System.Runtime.CompilerServices.IsExternalInit";
        }

        /// <summary>
        /// A property is an auto-property unless one of its accessors has a body that does not
        /// touch a compiler-generated backing field.
        /// </summary>
        public bool IsAutoProperty(PropertyDefinitionId propertyId)
        {
            return AccessesBackingField(Getter(propertyId))
                && AccessesBackingField(Setter(propertyId));
        }

        private bool IsStaticMethod(MethodDefinitionId methodId)
        {
            return !methodId.IsNone && (_methods.Flags(methodId) & MethodAttributes.Static) != 0;
        }

        /// <summary>
        /// False if the accessor has a body without access to a backing field. Accessors that
        /// are missing, have no body or are not used as accessors count as accessing one.
        /// </summary>
        private bool AccessesBackingField(MethodDefinitionId methodId)
        {
            if (
                methodId.IsNone
                || _methods.IsCompilerGenerated(_methods.DefinitionReference(methodId))
                || !IsAccessorForm(_methods.GetForm(methodId))
            )
            {
                return true;
            }

            var definition = _modules.GetMethodDefinition(methodId.Value, out var module);
            if (!MethodBodyReader.HasIlBody(definition))
            {
                return true;
            }

            var reader = module.Reader;
            var tokens = _tokens;
            var count = IlScanner.Scan(
                module.GetMethodBody(definition.RelativeVirtualAddress).GetILReader(),
                ref tokens,
                0
            );
            _tokens = tokens;
            for (var i = 0; i < count; i++)
            {
                var token = tokens[i].Token;
                if (token >> 24 != (int)TableIndex.Field)
                {
                    continue;
                }

                var field = reader.GetFieldDefinition(
                    MetadataTokens.FieldDefinitionHandle(token & 0xFFFFFF)
                );
                if (CompilerGeneratedNames.IsBackingFieldName(module, field.Name))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAccessorForm(MethodDefinitionForm form)
        {
            return form == MethodDefinitionForm.Getter || form == MethodDefinitionForm.Setter;
        }
    }
}
