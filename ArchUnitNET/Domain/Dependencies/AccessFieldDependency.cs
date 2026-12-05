using System.Collections.Generic;
using System.Linq;

namespace ArchUnitNET.Domain.Dependencies
{
    public class AccessFieldDependency : IMemberMemberDependency
    {
        // ReSharper disable once SuggestBaseTypeForParameter
        public AccessFieldDependency(IMember originMember, FieldMember accessedField)
            : this(originMember, accessedField, Enumerable.Empty<GenericArgument>()) { }

        /// <param name="originMember">The member that accesses the field.</param>
        /// <param name="accessedField">The accessed field.</param>
        /// <param name="declaringTypeGenericArguments">
        /// The generic arguments of the type the field is accessed on, e.g. <c>int</c> for an
        /// access to <c>Holder&lt;int&gt;.Field</c>.
        /// </param>
        public AccessFieldDependency(
            IMember originMember,
            FieldMember accessedField,
            IEnumerable<GenericArgument> declaringTypeGenericArguments
        )
        {
            OriginMember = originMember;
            TargetMember = accessedField;
            TargetGenericArguments = declaringTypeGenericArguments;
        }

        public IMember OriginMember { get; }
        public IMember TargetMember { get; }

        public IEnumerable<GenericArgument> TargetGenericArguments { get; }
        public IEnumerable<GenericArgument> TargetMemberGenericArguments =>
            Enumerable.Empty<GenericArgument>();

        public IType Origin => OriginMember.DeclaringType;
        public IType Target => TargetMember.DeclaringType;

        public bool TargetIsArray => false;
        public IEnumerable<int> TargetArrayDimensions => Enumerable.Empty<int>();

        public override bool Equals(object obj)
        {
            if (ReferenceEquals(null, obj))
            {
                return false;
            }

            if (ReferenceEquals(this, obj))
            {
                return true;
            }

            return obj.GetType() == GetType() && Equals((AccessFieldDependency)obj);
        }

        private bool Equals(AccessFieldDependency other)
        {
            return Equals(TargetMember, other.TargetMember)
                && Equals(OriginMember, other.OriginMember)
                && TargetGenericArguments.SequenceEqual(other.TargetGenericArguments);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((TargetMember != null ? TargetMember.GetHashCode() : 0) * 397)
                    ^ (OriginMember != null ? OriginMember.GetHashCode() : 0);
            }
        }
    }
}
