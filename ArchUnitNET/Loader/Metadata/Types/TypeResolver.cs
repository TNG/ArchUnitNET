using System;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Modules;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Resolves type definitions, references and specifications to interned type references. A
    /// reference is resolved to the definition in the referenced module, following type
    /// forwarders, or to an unresolved type if the module or type is not available.
    /// </summary>
    internal sealed class TypeResolver
    {
        private readonly ModuleRegistry _modules;
        private readonly TypeReferenceTable _typeReferences;
        private readonly UnresolvedTypeTable _unresolvedTypes;

        public TypeResolver(
            ModuleRegistry modules,
            TypeReferenceTable typeReferences,
            UnresolvedTypeTable unresolvedTypes
        )
        {
            _modules = modules;
            _typeReferences = typeReferences;
            _unresolvedTypes = unresolvedTypes;
        }

        public int DefinitionReference(int typeId)
        {
            var typeReference = _typeReferences.InternDefinition(typeId);
            if (_typeReferences.LeafName(typeReference) == null)
            {
                var module = _modules.ModuleOfType(typeId);
                _typeReferences.SetLeafName(
                    typeReference,
                    module.GetTypeFullName(module.TypeRow(typeId))
                );
            }

            return typeReference;
        }

        /// <summary>
        /// The type a TypeDef, TypeRef or TypeSpec handle refers to.
        /// </summary>
        public int ResolveType(ModuleData module, EntityHandle handle, GenericContext context)
        {
            switch (handle.Kind)
            {
                case HandleKind.TypeDefinition:
                    return DefinitionReference(module.TypeId((TypeDefinitionHandle)handle));
                case HandleKind.TypeReference:
                    return ResolveEcmaTypeReference(module, MetadataTokens.GetRowNumber(handle));
                case HandleKind.TypeSpecification:
                    return ResolveTypeSpecification(
                        module,
                        MetadataTokens.GetRowNumber(handle),
                        context
                    );
                default:
                    throw new BadImageFormatException(
                        $"Unexpected type handle kind {handle.Kind} in {module.Path}."
                    );
            }
        }

        public int ResolveEcmaTypeReference(ModuleData module, int row)
        {
            var cached = module.EcmaTypeReferenceCache[row];
            if (cached != 0)
            {
                return cached - 1;
            }

            var typeReference = ComputeEcmaTypeReference(module, row);
            module.EcmaTypeReferenceCache[row] = typeReference + 1;
            return typeReference;
        }

        public int ResolveTypeSpecification(ModuleData module, int row, GenericContext context)
        {
            var lookup = new ContextualRowLookup(
                module,
                module.TypeSpecificationCache,
                TableIndex.TypeSpec,
                row,
                context
            );
            if (lookup.TryGetCached(out var typeReference))
            {
                return typeReference;
            }

            var specification = module.Reader.GetTypeSpecification(
                MetadataTokens.TypeSpecificationHandle(row)
            );
            return lookup.Store(specification.DecodeSignature(module.SignatureProvider, context));
        }

        public int PrimitiveTypeReference(ModuleData module, PrimitiveTypeCode typeCode)
        {
            var cached = module.PrimitiveTypeReferenceCache[(int)typeCode + 1];
            if (cached != 0)
            {
                return cached - 1;
            }

            var typeReference = ResolveCoreType(module, CoreLibrary.PrimitiveTypeName(typeCode));
            module.PrimitiveTypeReferenceCache[(int)typeCode + 1] = typeReference + 1;
            return typeReference;
        }

        /// <summary>
        /// A type in namespace System of the module's core library.
        /// </summary>
        public int ResolveCoreType(ModuleData module, string name)
        {
            var references = module.AssemblyReferences;
            AssemblyReferenceData coreLibrary = null;
            foreach (var reference in references)
            {
                if (CoreLibrary.IsCoreLibraryName(reference.Name))
                {
                    coreLibrary = reference;
                    break;
                }
            }

            if (coreLibrary == null)
            {
                if (CoreLibrary.IsCoreLibraryName(module.AssemblyName) && references.Length == 0)
                {
                    var row = module.FindTopLevelType("System", name);
                    if (row != 0)
                    {
                        return DefinitionReference(module.TypeBase + row - 1);
                    }
                }

                return _unresolvedTypes.Intern("mscorlib", "mscorlib", "System", name, -1);
            }

            return ResolveInAssembly(coreLibrary, "System", name);
        }

        public int ResolveNestedTypeByName(int declaringTypeReference, string name)
        {
            return ResolveNestedType(declaringTypeReference, "", name);
        }

        /// <summary>
        /// Finds a top-level type in the module, following type forwarders. Returns -1 if the
        /// module neither defines nor forwards the type.
        /// </summary>
        public int FindTypeInModule(ModuleData module, string @namespace, string name)
        {
            return FindTypeInModule(module, @namespace, name, 0);
        }

        /// <summary>
        /// Resolves the reference to a module and finds the type in it. Returns an unresolved
        /// type if the module or the type is not available.
        /// </summary>
        public int ResolveInAssembly(
            AssemblyReferenceData reference,
            string @namespace,
            string name
        )
        {
            var target = _modules.ResolveModule(reference);
            if (target != null)
            {
                var typeReference = FindTypeInModule(target, @namespace, name, 0);
                if (typeReference >= 0)
                {
                    return typeReference;
                }
            }

            return _unresolvedTypes.Intern(
                reference.Name,
                reference.FullName,
                @namespace,
                name,
                -1
            );
        }

        /// <summary>
        /// The type definition a type reference ultimately refers to (its innermost element type),
        /// or -1 if that is not a definition of a loaded module.
        /// </summary>
        public int ResolveToDefinition(int typeReference)
        {
            typeReference = _typeReferences.InnermostElement(typeReference);
            return _typeReferences.Kind(typeReference) == TypeReferenceKind.Definition
                ? _typeReferences.DefinitionId(typeReference)
                : -1;
        }

        /// <summary>The base type of a type definition, or -1.</summary>
        public int BaseTypeReference(int typeId)
        {
            var definition = _modules.GetTypeDefinition(typeId, out var module);
            var baseType = definition.BaseType;
            return baseType.IsNil
                ? -1
                : ResolveType(module, baseType, new GenericContext(typeId, -1));
        }

        /// <summary>
        /// Simple name of the innermost element type of a type reference.
        /// </summary>
        public string ElementName(int typeReference)
        {
            typeReference = _typeReferences.InnermostElement(typeReference);
            switch (_typeReferences.Kind(typeReference))
            {
                case TypeReferenceKind.Definition:
                    return _modules.TypeName(_typeReferences.DefinitionId(typeReference));
                case TypeReferenceKind.Unresolved:
                    return _unresolvedTypes[_typeReferences.UnresolvedTypeId(typeReference)].Name;
                case TypeReferenceKind.FunctionPointer:
                    return "method";
                default:
                    return _typeReferences.LeafName(typeReference);
            }
        }

        private int ComputeEcmaTypeReference(ModuleData module, int row)
        {
            var ecmaTypeReference = module.Reader.GetTypeReference(
                MetadataTokens.TypeReferenceHandle(row)
            );
            var @namespace = module.GetString(ecmaTypeReference.Namespace);
            var name = module.GetString(ecmaTypeReference.Name);
            var scope = ecmaTypeReference.ResolutionScope;
            switch (scope.Kind)
            {
                case HandleKind.TypeReference:
                {
                    var declaringTypeReference = ResolveEcmaTypeReference(
                        module,
                        MetadataTokens.GetRowNumber(scope)
                    );
                    return ResolveNestedType(declaringTypeReference, @namespace, name);
                }
                case HandleKind.AssemblyReference:
                {
                    var index = MetadataTokens.GetRowNumber(scope) - 1;
                    return ResolveInAssembly(module.AssemblyReferences[index], @namespace, name);
                }
                case HandleKind.ModuleReference:
                {
                    var moduleName = module.GetString(
                        module.Reader.GetModuleReference((ModuleReferenceHandle)scope).Name
                    );
                    return _unresolvedTypes.Intern(moduleName, moduleName, @namespace, name, -1);
                }
                default:
                {
                    // The type is defined in (or exported by) the referencing module itself.
                    var typeReference = FindTypeInModule(module, @namespace, name, 0);
                    return typeReference >= 0
                        ? typeReference
                        : _unresolvedTypes.Intern(
                            module.AssemblyName,
                            module.AssemblyFullName,
                            @namespace,
                            name,
                            -1
                        );
                }
            }
        }

        private int ResolveNestedType(int declaringTypeReference, string @namespace, string name)
        {
            if (_typeReferences.Kind(declaringTypeReference) == TypeReferenceKind.Definition)
            {
                var declaringTypeId = _typeReferences.DefinitionId(declaringTypeReference);
                var declaringModule = _modules.ModuleOfType(declaringTypeId);
                var nestedRow = declaringModule.FindNestedType(
                    declaringModule.TypeRow(declaringTypeId),
                    @namespace,
                    name
                );
                if (nestedRow != 0)
                {
                    return DefinitionReference(declaringModule.TypeBase + nestedRow - 1);
                }

                return _unresolvedTypes.Intern(
                    declaringModule.AssemblyName,
                    declaringModule.AssemblyFullName,
                    @namespace,
                    name,
                    declaringTypeReference
                );
            }

            var declaringType = _unresolvedTypes[
                _typeReferences.UnresolvedTypeId(declaringTypeReference)
            ];
            return _unresolvedTypes.Intern(
                declaringType.ScopeName,
                declaringType.ScopeFullName,
                @namespace,
                name,
                declaringTypeReference
            );
        }

        private int FindTypeInModule(ModuleData module, string @namespace, string name, int depth)
        {
            var row = module.FindTopLevelType(@namespace, name);
            if (row != 0)
            {
                return DefinitionReference(module.TypeBase + row - 1);
            }

            if (depth > 16 || !module.TryGetExportedType(@namespace, name, out var exportedType))
            {
                return -1;
            }

            if (exportedType.Implementation.Kind != HandleKind.AssemblyReference)
            {
                return -1;
            }

            var index = MetadataTokens.GetRowNumber(exportedType.Implementation) - 1;
            var target = _modules.ResolveModule(module.AssemblyReferences[index]);
            return target == null ? -1 : FindTypeInModule(target, @namespace, name, depth + 1);
        }
    }
}
