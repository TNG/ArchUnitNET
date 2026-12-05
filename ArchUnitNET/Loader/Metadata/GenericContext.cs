using ArchUnitNET.Loader.Metadata.Members;
using ArchUnitNET.Loader.Metadata.Types;

namespace ArchUnitNET.Loader.Metadata
{
    /// <summary>
    /// The generic context a signature is read in: the type and method definition whose
    /// generic parameters positional references (!0, !!0) refer to. -1 means unknown.
    /// </summary>
    internal readonly struct GenericContext
    {
        public static readonly GenericContext None = new GenericContext(-1, -1);

        public GenericContext(int type, int method, int root = -1)
        {
            Type = type;
            Method = method;
            Root = root;
        }

        public GenericContext(TypeDefinitionId type, MethodDefinitionId method)
            : this(type.Value, method.Value) { }

        public GenericContext(
            TypeDefinitionId type,
            MethodDefinitionId method,
            MethodDefinitionId root
        )
            : this(type.Value, method.Value, root.Value) { }

        /// <summary>
        /// Id of the type definition whose generic parameters type parameter references
        /// (!0, !1, ...) resolve to, or -1. This is the type that declares the signature
        /// being read, which may be compiler-generated (e.g. a closure class).
        /// </summary>
        public int Type { get; }

        /// <summary>
        /// Id of the method definition whose generic parameters method parameter references
        /// (!!0, !!1, ...) resolve to, or -1 when the signature is not read inside a method
        /// (e.g. a field or base type). Like <see cref="Type"/>, this may be compiler-generated.
        /// </summary>
        public int Method { get; }

        /// <summary>
        /// The user-written method on whose behalf compiler-generated code (a lambda, local
        /// function or state machine) is read, or -1. While <see cref="Type"/> and
        /// <see cref="Method"/> say where !0 and !!0 are looked up, <see cref="Root"/> says
        /// where the result is reported: the generic parameters found in the generated code
        /// are mapped back to the parameters of this method and its declaring type. It is -1
        /// when the code being read is itself user-written.
        /// </summary>
        public int Root { get; }
    }
}
