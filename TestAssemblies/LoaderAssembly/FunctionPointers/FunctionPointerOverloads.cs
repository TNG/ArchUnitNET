namespace LoaderNamespace.FunctionPointers;

// Overloads that differ only in the calling convention of the function pointer. Calls from
// another assembly refer to them by signature, so the calling convention must be part of
// the signature they are matched by. Not called here: calls within the assembly refer to
// the definition directly.
public static unsafe class FunctionPointerOverloads
{
    public static void Take(delegate* <void> function) { }

    public static void Take(delegate* unmanaged<void> function) { }
}
