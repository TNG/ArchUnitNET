using System.Collections.Generic;
using ArchUnitNET.Loader.Metadata.Il;
using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader
{
    /// <summary>
    /// Reusable buffers for collecting the dependencies of one method body (including the
    /// bodies of the compiler-generated methods it calls). Everything is collected as ids;
    /// domain objects are only created for the de-duplicated result.
    /// </summary>
    internal sealed class MethodBodyScratch
    {
        private const int MaxRetainedSetSize = 64;

        /// <summary>Call targets whose bodies have been visited or recorded already.</summary>
        internal HashSet<CallTargetId> VisitedMethods { get; private set; } =
            new HashSet<CallTargetId>();

        // De-duplication sets for the list currently being turned into dependencies.
        internal HashSet<TypeReferenceId> SeenTypes { get; } = new HashSet<TypeReferenceId>();
        internal HashSet<TypeReferenceId> SeenGenericArguments { get; } =
            new HashSet<TypeReferenceId>();
        internal HashSet<CallTargetId> SeenCallTargets { get; } = new HashSet<CallTargetId>();
        internal HashSet<FieldAccessId> SeenFieldAccesses { get; } = new HashSet<FieldAccessId>();

        /// <summary>The types of the local variables of the body read last.</summary>
        internal readonly List<TypeReferenceId> Locals = new List<TypeReferenceId>();

        /// <summary>The types used in the body, in the order they are found.</summary>
        internal readonly List<BodyTypeUse> BodyTypes = new List<BodyTypeUse>();
        internal readonly List<TypeReferenceId> CastTypes = new List<TypeReferenceId>();
        internal readonly List<TypeReferenceId> TypeCheckTypes = new List<TypeReferenceId>();
        internal readonly List<TypeReferenceId> MetaDataTypes = new List<TypeReferenceId>();

        internal readonly List<FieldAccessId> AccessedFields = new List<FieldAccessId>();

        internal readonly List<CallTargetId> CalledMethods = new List<CallTargetId>();

        /// <summary>
        /// Operands of the bodies currently being scanned, used as a stack: a nested scan
        /// appends its operands behind those of the calling scan.
        /// </summary>
        internal BodyOperand[] Operands = new BodyOperand[256];
        internal int OperandCount;

        internal void Reset()
        {
            if (VisitedMethods.Count > MaxRetainedSetSize)
            {
                // Clearing a HashSet costs time proportional to its capacity.
                VisitedMethods = new HashSet<CallTargetId>();
            }
            else
            {
                VisitedMethods.Clear();
            }

            BodyTypes.Clear();
            CastTypes.Clear();
            TypeCheckTypes.Clear();
            MetaDataTypes.Clear();
            AccessedFields.Clear();
            CalledMethods.Clear();
            OperandCount = 0;
        }
    }
}
