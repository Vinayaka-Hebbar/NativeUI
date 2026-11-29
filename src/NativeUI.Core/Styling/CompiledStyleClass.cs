namespace NativeUI.Styling;

/// <summary>
/// Represents a <see cref="StyleClass"/> that carries one or more compile-time generated style classes.
/// </summary>
public sealed class CompiledStyleClass : StyleClass
{
    private readonly string[] _compiledNames;

    private CompiledStyleClass(string[] names, string[] compiledNames)
        : base(names)
    {
        _compiledNames = compiledNames;
    }

    /// <summary>
    /// Gets the class names attached by <c>[CompileStyle]</c> generated methods.
    /// </summary>
    public IReadOnlyList<string> CompiledNames => _compiledNames;

    /// <summary>
    /// Returns a <see cref="CompiledStyleClass"/> containing <paramref name="existing"/> classes plus
    /// <paramref name="compiledClassName"/>.
    /// </summary>
    public static CompiledStyleClass Add(StyleClass? existing, string compiledClassName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(compiledClassName);

        string[] currentNames = existing?.NamesArray ?? [];
        string[] nextNames = currentNames;
        if (Array.IndexOf(currentNames, compiledClassName) < 0)
        {
            nextNames = new string[currentNames.Length + 1];
            Array.Copy(currentNames, nextNames, currentNames.Length);
            nextNames[^1] = compiledClassName;
        }

        string[] currentCompiled = existing is CompiledStyleClass prev ? prev._compiledNames : [];
        string[] nextCompiled = currentCompiled;
        if (Array.IndexOf(currentCompiled, compiledClassName) < 0)
        {
            nextCompiled = new string[currentCompiled.Length + 1];
            Array.Copy(currentCompiled, nextCompiled, currentCompiled.Length);
            nextCompiled[^1] = compiledClassName;
        }

        return new CompiledStyleClass(nextNames, nextCompiled);
    }
}
