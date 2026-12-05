using System.Collections.Generic;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader.Metadata.Members;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// Pairs the members created for a type with their definition ids.
    /// </summary>
    internal sealed class MemberData
    {
        public readonly List<(MethodMember Member, MethodDefinitionId MethodId)> Methods =
            new List<(MethodMember Member, MethodDefinitionId MethodId)>();

        public readonly List<(FieldMember Member, FieldDefinitionId FieldId)> Fields =
            new List<(FieldMember Member, FieldDefinitionId FieldId)>();

        public readonly List<(PropertyMember Member, PropertyDefinitionId PropertyId)> Properties =
            new List<(PropertyMember Member, PropertyDefinitionId PropertyId)>();
    }
}
