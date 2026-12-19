namespace FilteredDirectoryUnavailableTypesAssembly;

[AttributeUsage(AttributeTargets.Assembly)]
public class AssemblyAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All)]
public class BaseAttribute : Attribute { }

public static class UnavailableFieldHolder
{
    public static int Value;
}

public enum UnavailableEnum
{
    First,
    Second,
}

[AttributeUsage(AttributeTargets.All)]
public class EnumArgumentAttribute : Attribute
{
    public EnumArgumentAttribute(UnavailableEnum value, string text) { }
}
