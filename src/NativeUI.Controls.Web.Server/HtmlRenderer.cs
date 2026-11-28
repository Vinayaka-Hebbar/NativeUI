using System.Buffers;
using System.Globalization;
using System.Net;
using System.Text;
using NativeUI.Core;
using NativeUI.Css;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Renders a <see cref="UIElement"/> tree to static HTML and compiled CSS without WebAssembly or browser interop.
/// </summary>
public static class HtmlRenderer
{
    /// <summary>
    /// Renders <paramref name="root"/> as an HTML fragment.
    /// </summary>
    public static string Render(UIElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        Render(root, writer);
        return writer.ToString();
    }

    /// <summary>
    /// Writes <paramref name="root"/> as an HTML fragment to <paramref name="writer"/>.
    /// </summary>
    public static void Render(UIElement root, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(writer);
        RenderElement(root, writer);
    }

    /// <summary>
    /// Writes <paramref name="root"/> as UTF-8 HTML into <paramref name="output"/>.
    /// </summary>
    public static void Render(UIElement root, IBufferWriter<byte> output)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(output);
        using BufferTextWriter writer = new(output);
        RenderElement(root, writer);
    }

    /// <summary>
    /// Writes a full HTML5 document rendering <paramref name="root"/> using <paramref name="options"/>.
    /// </summary>
    public static void RenderDocument(UIElement root, IBufferWriter<byte> output, HtmlDocumentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(output);
        using BufferTextWriter writer = new(output);
        RenderDocument(root, writer, options);
    }

    /// <summary>
    /// Writes a full HTML5 document rendering <paramref name="root"/> using <paramref name="options"/>.
    /// </summary>
    public static void RenderDocument(UIElement root, TextWriter writer, HtmlDocumentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(writer);

        string? title = options?.Title;
        string styleSheetHref = string.IsNullOrWhiteSpace(options?.StyleSheetHref)
            ? "/_nativeui/styles.css"
            : options.StyleSheetHref;

        writer.Write("<!DOCTYPE html><html><head><meta charset=\"utf-8\" />");
        if (!string.IsNullOrEmpty(title))
        {
            writer.Write("<title>");
            writer.Write(WebUtility.HtmlEncode(title));
            writer.Write("</title>");
        }

        writer.Write("<link rel=\"stylesheet\" href=\"");
        writer.Write(WebUtility.HtmlEncode(styleSheetHref));
        writer.Write("\" /></head><body><native-ui");
        if (options?.Theme is Theme theme)
        {
            writer.Write(" data-theme=\"");
            writer.Write(theme == Theme.Dark ? "dark" : "light");
            writer.Write('"');
        }

        writer.Write('>');
        RenderElement(root, writer);
        writer.Write("</native-ui></body></html>");
    }

    /// <summary>
    /// Returns the compiled base and application stylesheets as a single CSS string.
    /// </summary>
    public static string RenderStyleSheet()
    {
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        RenderStyleSheet(writer);
        return writer.ToString();
    }

    /// <summary>
    /// Writes the compiled base and application stylesheets as UTF-8 into <paramref name="output"/>.
    /// </summary>
    public static void RenderStyleSheet(IBufferWriter<byte> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        using BufferTextWriter writer = new(output);
        RenderStyleSheet(writer);
    }

    /// <summary>
    /// Writes the compiled base and application stylesheets to <paramref name="writer"/>.
    /// </summary>
    public static void RenderStyleSheet(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.Write(BaseCssStyleSheet.CreateBaseStyleSheet().RawCss);
        foreach (CssStyleSheet sheet in CssStyleRegistry.GetAll())
        {
            if (!string.IsNullOrEmpty(sheet.RawCss))
            {
                writer.Write('\n');
                writer.Write(sheet.RawCss);
            }
        }
    }

    private static void RenderElement(UIElement element, TextWriter writer)
    {
        if (!element.IsVisible)
        {
            return;
        }

        if (element is CanvasView canvasView)
        {
            RenderCanvas(canvasView, writer);
            return;
        }

        if (element is Shapes.Shape or Svg)
        {
            RenderVector(element, writer);
            return;
        }

        string tagName = HtmlTagMapping.GetTag(element);
        writer.Write('<');
        writer.Write(tagName);
        HtmlStartTagWriter target = new(writer);
        HtmlAttributeMapping.WriteElement(element, target);
        target.FlushStyles();

        if (IsVoidTag(tagName))
        {
            writer.Write(" />");
            return;
        }

        writer.Write('>');

        if (element is Text text)
        {
            if (!string.IsNullOrEmpty(text.Value))
            {
                writer.Write(WebUtility.HtmlEncode(text.Value));
            }
        }
        else if (element is Button button && button.Children.Count == 0 && !string.IsNullOrEmpty(button.Text))
        {
            writer.Write(WebUtility.HtmlEncode(button.Text));
        }
        else if (element is View view)
        {
            for (int i = 0; i < view.Children.Count; i++)
            {
                RenderElement(view.Children[i], writer);
            }
        }

        writer.Write("</");
        writer.Write(tagName);
        writer.Write('>');
    }

    private static void RenderCanvas(CanvasView canvasView, TextWriter writer)
    {
        double width = canvasView.Style?.Width is { IsPixels: true } w ? w.Value : 0;
        double height = canvasView.Style?.Height is { IsPixels: true } h ? h.Value : 0;
        if (width <= 0 || height <= 0)
        {
            writer.Write("<canvas");
            HtmlStartTagWriter target = new(writer);
            HtmlAttributeMapping.WriteCommon(canvasView, target);
            target.FlushStyles();
            writer.Write("></canvas>");
            return;
        }

        using SvgDrawingContext context = new(writer, new Size(width, height));
        canvasView.RenderCanvas(context, new Rect(0, 0, width, height));
        context.Finish();
    }

    private static void RenderVector(UIElement element, TextWriter writer)
    {
        SvgNode definition;
        Size natural;
        Stretch stretch;
        if (element is Shapes.Shape shape)
        {
            natural = shape.GetIntrinsicSize();
            double width = shape.Style?.Width is { IsPixels: true } w ? w.Value : natural.Width;
            double height = shape.Style?.Height is { IsPixels: true } h ? h.Value : natural.Height;
            definition = SvgDomBuilder.CreateShapeDefinition(shape, new Size(width, height));
            stretch = shape.Stretch;
        }
        else if (element is Svg svg)
        {
            natural = svg.GetIntrinsicSize();
            definition = SvgDomBuilder.Definition(svg);
            stretch = svg.Stretch;
        }
        else
        {
            return;
        }

        SvgLength? svgWidth = element.Style?.Width is null or { IsAuto: true } ? new SvgLength(natural.Width) : definition.Width;
        SvgLength? svgHeight = element.Style?.Height is null or { IsAuto: true } ? new SvgLength(natural.Height) : definition.Height;
        SvgAspectRatio? aspect = stretch switch
        {
            Stretch.Fill => new SvgAspectRatio(SvgAlignment.None, Stretch.Fill),
            Stretch.UniformToFill => new SvgAspectRatio(SvgAlignment.XMidYMid, Stretch.UniformToFill),
            _ => null
        };
        definition = definition with { Width = svgWidth, Height = svgHeight, AspectRatio = aspect };

        writer.Write("<svg");
        HtmlStartTagWriter target = new(writer);
        HtmlAttributeMapping.WriteElement(element, target);
        SvgDomBuilder.VisitAttributeChanges(null, definition, string.Empty, true, target.SetAttribute);
        target.FlushStyles();
        writer.Write('>');
        for (int i = 0; i < definition.Children.Length; i++)
        {
            RenderSvgNode(definition.Children[i], writer);
        }

        writer.Write("</svg>");
    }

    private static void RenderSvgNode(SvgNode node, TextWriter writer)
    {
        if (node.Kind == SvgNodeKind.TextRun)
        {
            writer.Write(WebUtility.HtmlEncode(node.Text));
            return;
        }

        string tag = SvgDomBuilder.Tag(node);
        writer.Write('<');
        writer.Write(tag);
        HtmlStartTagWriter target = new(writer);
        SvgDomBuilder.VisitAttributeChanges(null, node, string.Empty, false, target.SetAttribute);
        writer.Write('>');
        if (node.Text.Length > 0)
        {
            writer.Write(WebUtility.HtmlEncode(node.Text));
        }

        for (int i = 0; i < node.Children.Length; i++)
        {
            RenderSvgNode(node.Children[i], writer);
        }

        writer.Write("</");
        writer.Write(tag);
        writer.Write('>');
    }

    private static bool IsVoidTag(string tagName)
    {
        return tagName is "input" or "img" or "hr";
    }

    private sealed class HtmlStartTagWriter(TextWriter writer) : IHtmlWriter
    {
        private StringBuilder? _styles;

        public void SetAttribute(string name, string? value)
        {
            if (value is null)
            {
                return;
            }

            writer.Write(' ');
            writer.Write(name);
            if (value.Length > 0 || name == "alt")
            {
                writer.Write("=\"");
                writer.Write(WebUtility.HtmlEncode(value));
                writer.Write('"');
            }
        }

        public void SetStyleProperty(string propertyName, string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            _styles ??= new StringBuilder();
            _styles.Append(propertyName);
            _styles.Append(':');
            _styles.Append(value);
            _styles.Append(';');
        }

        public void FlushStyles()
        {
            if (_styles is { Length: > 0 })
            {
                SetAttribute("style", _styles.ToString());
            }
        }
    }
}
