using ClassNamespace;

namespace LoaderNamespace.ResolvedReferences;

public class ResolvedReferenceExamples
{
    public static ArrayElement UseMultiDimensionalArray()
    {
        var array = new ArrayElement[2, 3];
        return array[0, 1];
    }
}

public class ArrayElement
{
    public ArrayElement(int first, int second) { }

    public ArrayElement Get(int first, int second)
    {
        return this;
    }
}

[AttributeUsage(AttributeTargets.Class)]
public class TypeArgumentAttribute : Attribute
{
    public TypeArgumentAttribute(Type first, Type second, Type third, Type fourth, Type fifth) { }
}

[TypeArgument(
    typeof(Dictionary<string, List<int>>[]),
    typeof(Nested),
    typeof(int[,]),
    typeof(RegularClass),
    typeof(List<>)
)]
public class TypeArgumentExamples
{
    public class Nested { }
}
