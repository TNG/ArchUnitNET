using ClassNamespace;

namespace LoaderNamespace.ResolvedReferences;

public class ResolvedReferenceExamples
{
    public static IEnumerable<string> CallGenericFrameworkMethod(IEnumerable<string> values)
    {
        return values.Where(value => value.Length > 0);
    }

    public static void CallMethodOfGenericType(List<int> values)
    {
        values.Add(1);
    }

    public static Func<object> UseGenericParameterInLambda<TItem>()
    {
        return () => new List<TItem>();
    }

    // UriBuilder is not used anywhere else in this assembly.
    public static int AccessFieldOfGenericType()
    {
        return GenericFieldHolder<UriBuilder>.Value;
    }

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

public class GenericFieldHolder<T>
{
    public static int Value;
}

public class GenericHolder<T>
{
    public void Get<TResult>() { }
}

// Both callers make the same calls in the same order, so that their method bodies use
// the same TypeSpec, MemberRef and MethodSpec rows.
public class FirstGenericCaller<T>
{
    public void Call()
    {
        new List<T>().Add(default!);
        var holder = new GenericHolder<T>();
        holder.Get<int>();
        holder.Get<string>();
    }
}

public class SecondGenericCaller<T>
{
    public void Call()
    {
        new List<T>().Add(default!);
        var holder = new GenericHolder<T>();
        holder.Get<int>();
        holder.Get<string>();
    }
}

#pragma warning disable CS0693 // The type parameters of the methods shadow the one of the type
public class ShadowedGenericParameterExample<T>
{
    private readonly List<T> _values = new List<T>();

    public Func<object> UseInLambda<T>()
    {
        // Captures a local and this, so that the lambda becomes a method of a generated
        // class with copies of both T.
        var values = new List<T>();
        return () =>
        {
            _values.Add(default!);
            return values;
        };
    }

    public Func<object> UseInLambdaCapturingOnlyThis<T>()
    {
        // Captures only this, so that the lambda becomes a generic method of this type
        // with its own copy of the method's T, instead of a method of a generated class.
        return () =>
        {
            _values.Add(default!);
            return new List<T>();
        };
    }

    public IEnumerable<object> UseInIterator<T>()
    {
        _values.Add(default!);
        yield return new List<T>();
    }
}
#pragma warning restore CS0693

public class GenericClassCallingItself<T>
{
    private T _value = default!;

    public void Caller()
    {
        Callee(_value);
    }

    public void Callee(T value) { }
}

public class GenericLocalFunctionExample
{
    public IEnumerable<T> Twice<T>(T value)
    {
        return Repeat(value);

        // Creating a T2[] refers to T2 itself in the method body, not only as a
        // generic argument.
        IEnumerable<T2> Repeat<T2>(T2 element) => new[] { element, element };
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
