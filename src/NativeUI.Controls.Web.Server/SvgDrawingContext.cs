using System.Globalization;
using System.Net;
using System.Text;
using NativeUI.Graphics;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Translates <see cref="DrawingContext"/> commands into inline SVG elements for zero-WASM static SSR.
/// </summary>
internal sealed class SvgDrawingContext : DrawingContext
{
    private readonly TextWriter _writer;
    private readonly Stack<string> _closeTags = new();
    private int _nextId;

    public SvgDrawingContext(TextWriter writer, Size size)
    {
        _writer = writer;
        _writer.Write("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"");
        _writer.Write(FormatNumber(size.Width));
        _writer.Write("\" height=\"");
        _writer.Write(FormatNumber(size.Height));
        _writer.Write("\" viewBox=\"0 0 ");
        _writer.Write(FormatNumber(size.Width));
        _writer.Write(' ');
        _writer.Write(FormatNumber(size.Height));
        _writer.Write("\">");
    }

    public void Finish()
    {
        while (_closeTags.Count > 0)
        {
            _writer.Write(_closeTags.Pop());
        }

        _writer.Write("</svg>");
    }

    public override void Save()
    {
        _writer.Write("<g>");
        _closeTags.Push("</g>");
    }

    public override void SaveLayer(Rect bounds, double opacity)
    {
        _writer.Write("<g opacity=\"");
        _writer.Write(FormatNumber(Math.Clamp(opacity, 0, 1)));
        _writer.Write("\">");
        _closeTags.Push("</g>");
    }

    public override void Restore()
    {
        if (_closeTags.Count > 0)
        {
            _writer.Write(_closeTags.Pop());
        }
    }

    public override void Translate(double dx, double dy)
    {
        _writer.Write("<g transform=\"translate(");
        _writer.Write(FormatNumber(dx));
        _writer.Write(' ');
        _writer.Write(FormatNumber(dy));
        _writer.Write(")\">");
        _closeTags.Push("</g>");
    }

    public override void Scale(float scaleX, float scaleY)
    {
        _writer.Write("<g transform=\"scale(");
        _writer.Write(FormatNumber(scaleX));
        _writer.Write(' ');
        _writer.Write(FormatNumber(scaleY));
        _writer.Write(")\">");
        _closeTags.Push("</g>");
    }

    public override void Rotate(float degrees)
    {
        _writer.Write("<g transform=\"rotate(");
        _writer.Write(FormatNumber(degrees));
        _writer.Write(")\">");
        _closeTags.Push("</g>");
    }

    public override void Clear(Color color)
    {
        _writer.Write("<rect width=\"100%\" height=\"100%\" fill=\"");
        _writer.Write(FormatColor(color));
        _writer.Write("\" />");
    }

    public override void ClipRect(Rect rect)
    {
        string id = $"c{++_nextId}";
        _writer.Write("<defs><clipPath id=\"");
        _writer.Write(id);
        _writer.Write("\"><rect x=\"");
        _writer.Write(FormatNumber(rect.X));
        _writer.Write("\" y=\"");
        _writer.Write(FormatNumber(rect.Y));
        _writer.Write("\" width=\"");
        _writer.Write(FormatNumber(rect.Width));
        _writer.Write("\" height=\"");
        _writer.Write(FormatNumber(rect.Height));
        _writer.Write("\" /></clipPath></defs><g clip-path=\"url(#");
        _writer.Write(id);
        _writer.Write(")\">");
        _closeTags.Push("</g>");
    }

    public override void ClipRoundedRectangle(Rect rect, double radius)
    {
        string id = $"c{++_nextId}";
        _writer.Write("<defs><clipPath id=\"");
        _writer.Write(id);
        _writer.Write("\"><rect x=\"");
        _writer.Write(FormatNumber(rect.X));
        _writer.Write("\" y=\"");
        _writer.Write(FormatNumber(rect.Y));
        _writer.Write("\" width=\"");
        _writer.Write(FormatNumber(rect.Width));
        _writer.Write("\" height=\"");
        _writer.Write(FormatNumber(rect.Height));
        _writer.Write("\" rx=\"");
        _writer.Write(FormatNumber(radius));
        _writer.Write("\" ry=\"");
        _writer.Write(FormatNumber(radius));
        _writer.Write("\" /></clipPath></defs><g clip-path=\"url(#");
        _writer.Write(id);
        _writer.Write(")\">");
        _closeTags.Push("</g>");
    }

    public override void ClipRegion(IReadOnlyList<Rect> region, ClipMode mode)
    {
        if (mode != ClipMode.Intersect || region.Count == 0)
        {
            _writer.Write("<g>");
            _closeTags.Push("</g>");
            return;
        }

        string id = $"c{++_nextId}";
        _writer.Write("<defs><clipPath id=\"");
        _writer.Write(id);
        _writer.Write("\">");
        for (int i = 0; i < region.Count; i++)
        {
            Rect r = region[i];
            _writer.Write("<rect x=\"");
            _writer.Write(FormatNumber(r.X));
            _writer.Write("\" y=\"");
            _writer.Write(FormatNumber(r.Y));
            _writer.Write("\" width=\"");
            _writer.Write(FormatNumber(r.Width));
            _writer.Write("\" height=\"");
            _writer.Write(FormatNumber(r.Height));
            _writer.Write("\" />");
        }

        _writer.Write("</clipPath></defs><g clip-path=\"url(#");
        _writer.Write(id);
        _writer.Write(")\">");
        _closeTags.Push("</g>");
    }

    public override void DrawRectangle(Rect rect, Paint paint)
    {
        DrawRoundedRectangle(rect, 0, paint);
    }

    public override void DrawRoundedRectangle(Rect rect, double radius, Paint paint)
    {
        _writer.Write("<rect x=\"");
        _writer.Write(FormatNumber(rect.X));
        _writer.Write("\" y=\"");
        _writer.Write(FormatNumber(rect.Y));
        _writer.Write("\" width=\"");
        _writer.Write(FormatNumber(Math.Max(0, rect.Width)));
        _writer.Write("\" height=\"");
        _writer.Write(FormatNumber(Math.Max(0, rect.Height)));
        _writer.Write('"');
        if (radius > 0)
        {
            _writer.Write(" rx=\"");
            _writer.Write(FormatNumber(radius));
            _writer.Write("\" ry=\"");
            _writer.Write(FormatNumber(radius));
            _writer.Write('"');
        }

        _writer.Write(" fill=\"");
        _writer.Write(FormatColor(paint.Color));
        _writer.Write('"');
        WriteOpacity(paint.Opacity);
        _writer.Write(" />");
    }

    public override void StrokeRoundedRectangle(Rect rect, double radius, double strokeWidth, Paint paint)
    {
        _writer.Write("<rect x=\"");
        _writer.Write(FormatNumber(rect.X));
        _writer.Write("\" y=\"");
        _writer.Write(FormatNumber(rect.Y));
        _writer.Write("\" width=\"");
        _writer.Write(FormatNumber(Math.Max(0, rect.Width)));
        _writer.Write("\" height=\"");
        _writer.Write(FormatNumber(Math.Max(0, rect.Height)));
        _writer.Write('"');
        if (radius > 0)
        {
            _writer.Write(" rx=\"");
            _writer.Write(FormatNumber(radius));
            _writer.Write("\" ry=\"");
            _writer.Write(FormatNumber(radius));
            _writer.Write('"');
        }

        _writer.Write(" fill=\"none\" stroke=\"");
        _writer.Write(FormatColor(paint.Color));
        _writer.Write("\" stroke-width=\"");
        _writer.Write(FormatNumber(strokeWidth));
        _writer.Write('"');
        WriteOpacity(paint.Opacity);
        _writer.Write(" />");
    }

    public override void FillPolygon(IReadOnlyList<Point> points, Paint paint)
    {
        if (points.Count < 3)
        {
            return;
        }

        _writer.Write("<polygon points=\"");
        for (int i = 0; i < points.Count; i++)
        {
            if (i > 0)
            {
                _writer.Write(' ');
            }

            _writer.Write(FormatNumber(points[i].X));
            _writer.Write(',');
            _writer.Write(FormatNumber(points[i].Y));
        }

        _writer.Write("\" fill=\"");
        _writer.Write(FormatColor(paint.Color));
        _writer.Write('"');
        WriteOpacity(paint.Opacity);
        _writer.Write(" />");
    }

    public override void FillLinearGradient(Rect rect, Point start, Point end, IReadOnlyList<GradientStop> stops)
    {
        string id = $"g{++_nextId}";
        _writer.Write("<defs><linearGradient id=\"");
        _writer.Write(id);
        _writer.Write("\" gradientUnits=\"userSpaceOnUse\" x1=\"");
        _writer.Write(FormatNumber(start.X));
        _writer.Write("\" y1=\"");
        _writer.Write(FormatNumber(start.Y));
        _writer.Write("\" x2=\"");
        _writer.Write(FormatNumber(end.X));
        _writer.Write("\" y2=\"");
        _writer.Write(FormatNumber(end.Y));
        _writer.Write("\">");
        for (int i = 0; i < stops.Count; i++)
        {
            GradientStop stop = stops[i];
            _writer.Write("<stop offset=\"");
            _writer.Write(FormatNumber(stop.Offset * 100));
            _writer.Write("%\" stop-color=\"");
            _writer.Write(FormatColor(stop.Color));
            _writer.Write("\" />");
        }

        _writer.Write("</linearGradient></defs><rect x=\"");
        _writer.Write(FormatNumber(rect.X));
        _writer.Write("\" y=\"");
        _writer.Write(FormatNumber(rect.Y));
        _writer.Write("\" width=\"");
        _writer.Write(FormatNumber(Math.Max(0, rect.Width)));
        _writer.Write("\" height=\"");
        _writer.Write(FormatNumber(Math.Max(0, rect.Height)));
        _writer.Write("\" fill=\"url(#");
        _writer.Write(id);
        _writer.Write(")\" />");
    }

    public override void DrawTextLayout(ITextLayout layout, Point origin, Paint paint)
    {
        if (string.IsNullOrEmpty(layout.Text))
        {
            return;
        }

        double baseline = layout.Lines.Length > 0 ? layout.Lines[0].BaselineY : 0;
        _writer.Write("<text x=\"");
        _writer.Write(FormatNumber(origin.X));
        _writer.Write("\" y=\"");
        _writer.Write(FormatNumber(origin.Y + baseline));
        _writer.Write("\" fill=\"");
        _writer.Write(FormatColor(paint.Color));
        _writer.Write('"');
        WriteOpacity(paint.Opacity);
        _writer.Write('>');
        _writer.Write(WebUtility.HtmlEncode(layout.Text));
        _writer.Write("</text>");
    }

    private void WriteOpacity(double opacity)
    {
        if (opacity < 1)
        {
            _writer.Write(" opacity=\"");
            _writer.Write(FormatNumber(Math.Clamp(opacity, 0, 1)));
            _writer.Write('"');
        }
    }

    private static string FormatNumber(double value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string FormatColor(Color color)
    {
        (byte r, byte g, byte b, byte a) = color.ToSrgbBytes();
        if (a == 255)
        {
            return $"#{r:x2}{g:x2}{b:x2}";
        }

        double alpha = a / 255.0;
        return string.Create(CultureInfo.InvariantCulture, $"rgba({r},{g},{b},{alpha:0.###})");
    }
}
