namespace System.Runtime.CompilerServices;

// netstandard2.0 does not ship this attribute; the compiler recognizes it by its full name.
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
internal sealed class InterpolatedStringHandlerArgumentAttribute(string argument) : Attribute
{
    // The compiler matches this property by name when it reads the attribute.
    public string[] Arguments { get; } = [argument];
}
