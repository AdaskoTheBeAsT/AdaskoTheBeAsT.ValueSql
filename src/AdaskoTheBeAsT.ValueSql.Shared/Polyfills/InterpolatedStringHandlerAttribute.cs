namespace System.Runtime.CompilerServices;

// netstandard2.0 does not ship this attribute; the compiler recognizes it by its full name.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
internal sealed class InterpolatedStringHandlerAttribute : Attribute;
