using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Base class for server-prerendered views compiled into a views assembly.
/// </summary>
public abstract class View : IPage
{
    /// <summary>
    /// Gets or sets the document title rendered into <c>&lt;title&gt;</c>.
    /// </summary>
    public virtual string? Title { get; set; }

    /// <summary>
    /// Gets or sets the CSS class list applied to the root element.
    /// </summary>
    public string? Class { get; set; }

    /// <summary>
    /// Gets or sets the explicit width in pixels applied to the root element.
    /// </summary>
    public double? Width { get; set; }

    /// <summary>
    /// Gets or sets the explicit height in pixels applied to the root element.
    /// </summary>
    public double? Height { get; set; }

    /// <summary>
    /// Gets or sets the CSS margin applied to the root element.
    /// </summary>
    public string? Margin { get; set; }

    /// <summary>
    /// Gets or sets whether the root element is enabled.
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// Gets or sets whether the root element is visible.
    /// </summary>
    public bool? IsVisible { get; set; }

    /// <inheritdoc />
    public abstract void Render(TextWriter writer);

    /// <inheritdoc />
    public abstract void WriteState(Utf8JsonWriter writer);

    /// <summary>
    /// Writes root HTML attributes (<c>class</c>, <c>aria-disabled</c>, <c>hidden</c>, and <c>style</c>).
    /// </summary>
    protected void WriteRootAttributes(TextWriter writer)
    {
        if (Class is not null)
        {
            ViewWriter.WriteAttribute(writer, "class", Class);
        }

        if (IsEnabled == false)
        {
            ViewWriter.WriteAttribute(writer, "aria-disabled", "true");
        }

        if (IsVisible == false)
        {
            ViewWriter.WriteAttribute(writer, "hidden", string.Empty);
        }

        if (Width is not null || Height is not null || Margin is not null)
        {
            writer.Write(" style=\"");
            if (Width is double w)
            {
                writer.Write("width:");
                writer.Write(w.ToString("R", CultureInfo.InvariantCulture));
                writer.Write("px;");
            }

            if (Height is double h)
            {
                writer.Write("height:");
                writer.Write(h.ToString("R", CultureInfo.InvariantCulture));
                writer.Write("px;");
            }

            if (Margin is not null)
            {
                writer.Write("margin:");
                writer.Write(WebUtility.HtmlEncode(Margin));
                writer.Write(';');
            }

            writer.Write('"');
        }
    }
}

/// <summary>
/// Provides HTML encoding and JSON state writing helpers for generated server views.
/// </summary>
public static class ViewWriter
{
    /// <summary>
    /// Writes an HTML-encoded attribute when <paramref name="value"/> is non-null.
    /// </summary>
    public static void WriteAttribute(TextWriter writer, string name, string? value)
    {
        if (value is null)
        {
            return;
        }

        writer.Write(' ');
        writer.Write(name);
        writer.Write("=\"");
        writer.Write(WebUtility.HtmlEncode(value));
        writer.Write('"');
    }

    /// <summary>
    /// Writes HTML-encoded text when <paramref name="value"/> is non-empty.
    /// </summary>
    public static void EncodeText(TextWriter writer, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            writer.Write(WebUtility.HtmlEncode(value));
        }
    }

    /// <summary>
    /// Writes a string JSON property on <paramref name="writer"/> without reflection.
    /// </summary>
    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, string? value)
    {
        writer.WriteString(name, value);
    }

    /// <summary>
    /// Writes a boolean JSON property on <paramref name="writer"/> without reflection.
    /// </summary>
    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, bool value)
    {
        writer.WriteBoolean(name, value);
    }

    /// <summary>
    /// Writes an integer JSON property on <paramref name="writer"/> without reflection.
    /// </summary>
    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, int value)
    {
        writer.WriteNumber(name, value);
    }

    /// <summary>
    /// Writes a 64-bit integer JSON property on <paramref name="writer"/> without reflection.
    /// </summary>
    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, long value)
    {
        writer.WriteNumber(name, value);
    }

    /// <summary>
    /// Writes a double-precision JSON property on <paramref name="writer"/> without reflection.
    /// </summary>
    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, double value)
    {
        writer.WriteNumber(name, value);
    }

    /// <summary>
    /// Writes a single-precision JSON property on <paramref name="writer"/> without reflection.
    /// </summary>
    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, float value)
    {
        writer.WriteNumber(name, value);
    }

    /// <summary>
    /// Writes a decimal JSON property on <paramref name="writer"/> without reflection.
    /// </summary>
    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, decimal value)
    {
        writer.WriteNumber(name, value);
    }

    /// <summary>
    /// Serializes <paramref name="value"/> as a JSON property on <paramref name="writer"/>.
    /// </summary>
    [RequiresUnreferencedCode("JSON serialization of arbitrary objects may require types that cannot be statically analyzed.")]
    [RequiresDynamicCode("JSON serialization of arbitrary objects may require runtime code generation.")]
    public static void WriteJsonProperty(Utf8JsonWriter writer, string name, object value)
    {
        string json = JsonSerializer.Serialize(value);
        writer.WritePropertyName(name);
        using JsonDocument doc = JsonDocument.Parse(json);
        doc.RootElement.WriteTo(writer);
    }
}
