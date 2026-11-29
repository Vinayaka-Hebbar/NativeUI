namespace NativeUI.Styling;

/// <summary>
/// Marks a parameterless <see langword="static"/> method returning <c>Style</c> for compile-time
/// stylesheet generation, paired with a matching <c>static partial void Apply&lt;MethodName&gt;(UIElement)</c> method.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class CompileStyleAttribute : Attribute
{
}
