namespace NativeUI.Controls;

/// <summary>
/// Defines a control that accepts user-editable text input.
/// </summary>
public interface ITextInput
{
    /// <summary>
    /// Gets or sets the current text value.
    /// </summary>
    string Value { get; set; }

    /// <summary>
    /// Gets or sets the hint text displayed when <see cref="Value"/> is empty.
    /// </summary>
    string? Placeholder { get; set; }

    /// <summary>
    /// Gets or sets whether the user can edit <see cref="Value"/>.
    /// </summary>
    bool IsReadOnly { get; set; }
}
