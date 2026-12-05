using System.Collections.Generic;
using System.Linq;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Domain.Extensions;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// The dependencies that follow from the direct dependencies of a loaded type, computed
    /// from the domain model alone after all types have been loaded (see
    /// <see cref="TypeLoader"/>): generic parameter constraints, field types, generic
    /// arguments, the member dependencies rolled up to the type, and the backwards
    /// dependencies of the targets.
    /// </summary>
    internal static class DerivedDependencies
    {
        /// <summary>
        /// Adds the derived dependencies of a loaded type and registers the type with its
        /// namespace. The steps build on each other: the generic arguments are collected
        /// from all dependencies before them, and the backwards dependencies from all
        /// dependencies of the type.
        /// </summary>
        internal static void Add(IType type)
        {
            AddGenericParameterDependencies(type);
            AddFieldTypeDependencies(type);
            AddGenericArgumentDependencies(type);
            AddMemberDependencies(type);
            AddBackwardsDependencies(type);
            type.Namespace.AddType(type);
        }

        /// <summary>
        /// Creates type-constraint dependencies for both type-level and member-level generic
        /// parameters. Their declarers are assigned when the declaring type or method is
        /// created (see <see cref="DomainResolver"/>).
        /// </summary>
        private static void AddGenericParameterDependencies(IType type)
        {
            // Type-level generic parameters
            foreach (var genericParameter in type.GenericParameters)
            {
                foreach (var typeInstanceConstraint in genericParameter.TypeInstanceConstraints)
                {
                    var dependency = new TypeGenericParameterTypeConstraintDependency(
                        genericParameter,
                        typeInstanceConstraint
                    );
                    genericParameter.Dependencies.Add(dependency);
                }
            }

            // Member-level generic parameters
            foreach (var member in type.Members)
            {
                foreach (var genericParameter in member.GenericParameters)
                {
                    foreach (var typeInstanceConstraint in genericParameter.TypeInstanceConstraints)
                    {
                        var dependency = new MemberGenericParameterTypeConstraintDependency(
                            genericParameter,
                            typeInstanceConstraint
                        );
                        genericParameter.Dependencies.Add(dependency);
                    }
                }
            }
        }

        /// <summary>
        /// Creates a <see cref="FieldTypeDependency"/> for each field member of the type.
        /// </summary>
        private static void AddFieldTypeDependencies(IType type)
        {
            type.GetFieldMembers()
                .ForEach(field =>
                {
                    var dependency = new FieldTypeDependency(field);
                    if (!field.MemberDependencies.Contains(dependency))
                    {
                        field.MemberDependencies.Add(dependency);
                    }
                });

            // Properties need no work here: PropertyMember.MemberDependencies is computed on
            // every access and always contains the member's own PropertyTypeDependency.
        }

        /// <summary>
        /// Propagates generic-parameter dependencies to the owning type and member,
        /// then recursively discovers nested generic-argument dependencies in all
        /// existing type and member dependencies.
        /// </summary>
        private static void AddGenericArgumentDependencies(IType type)
        {
            // Type-level generic argument dependencies
            foreach (var parameter in type.GenericParameters)
            {
                type.Dependencies.AddRange(parameter.Dependencies);
            }

            // Member-level generic argument dependencies
            foreach (var member in type.Members)
            {
                foreach (var parameter in member.GenericParameters)
                {
                    member.MemberDependencies.AddRange(
                        parameter.Dependencies.Cast<IMemberTypeDependency>()
                    );
                }
            }

            // Recursive generic arguments in type dependencies
            var typeDependencies = new List<GenericArgumentTypeDependency>();
            foreach (var dependency in type.Dependencies)
            {
                FindGenericArgumentsInTypeDependenciesRecursive(
                    type,
                    dependency.TargetGenericArguments,
                    typeDependencies
                );
            }

            type.Dependencies.AddRange(typeDependencies);

            // Recursive generic arguments in member dependencies
            foreach (var member in type.Members)
            {
                var memberDependencies = new List<GenericArgumentMemberDependency>();
                // MemberDependencies instead of Dependencies (= the same list cast to
                // ITypeDependency and copied on every access).
                foreach (var dependency in member.MemberDependencies)
                {
                    FindGenericArgumentsInMemberDependenciesRecursive(
                        member,
                        dependency.TargetGenericArguments,
                        memberDependencies
                    );
                }

                member.MemberDependencies.AddRange(memberDependencies);
            }
        }

        private static void FindGenericArgumentsInTypeDependenciesRecursive(
            IType type,
            IEnumerable<GenericArgument> targetGenericArguments,
            ICollection<GenericArgumentTypeDependency> createdDependencies
        )
        {
            foreach (var genericArgument in targetGenericArguments)
            {
                if (genericArgument.Type.IsGenericParameter)
                {
                    continue;
                }

                createdDependencies.Add(new GenericArgumentTypeDependency(type, genericArgument));
                FindGenericArgumentsInTypeDependenciesRecursive(
                    type,
                    genericArgument.GenericArguments,
                    createdDependencies
                );
            }
        }

        private static void FindGenericArgumentsInMemberDependenciesRecursive(
            IMember member,
            IEnumerable<GenericArgument> targetGenericArguments,
            ICollection<GenericArgumentMemberDependency> createdDependencies
        )
        {
            foreach (var genericArgument in targetGenericArguments)
            {
                if (genericArgument.Type.IsGenericParameter)
                {
                    continue;
                }

                createdDependencies.Add(
                    new GenericArgumentMemberDependency(member, genericArgument)
                );
                FindGenericArgumentsInMemberDependenciesRecursive(
                    member,
                    genericArgument.GenericArguments,
                    createdDependencies
                );
            }
        }

        /// <summary>
        /// Adds all dependencies of the type's members to the type itself.
        /// </summary>
        private static void AddMemberDependencies(IType type)
        {
            // Member dependencies rolled up to type level
            // (MemberDependencies instead of Dependencies avoids a cast-and-copy per member.)
            foreach (var member in type.Members)
            {
                foreach (var dependency in member.MemberDependencies)
                {
                    type.Dependencies.Add(dependency);
                }
            }
        }

        /// <summary>
        /// Registers each of the type's dependencies as a backwards dependency on the
        /// target type, and each member-member dependency as a backwards dependency on
        /// the target member.
        /// </summary>
        private static void AddBackwardsDependencies(IType type)
        {
            foreach (var dependency in type.Dependencies)
            {
                dependency.Target.BackwardsDependencies.Add(dependency);
            }

            foreach (var member in type.Members)
            {
                foreach (var dependency in member.MemberDependencies)
                {
                    if (dependency is IMemberMemberDependency memberDependency)
                    {
                        memberDependency.TargetMember.MemberBackwardsDependencies.Add(
                            memberDependency
                        );
                    }
                }
            }
        }
    }
}
