using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.Web;

/// <summary>Applies immutable vector snapshots to native SVG nodes without replacing unchanged descendants.</summary>
[SupportedOSPlatform("browser")]
internal static partial class SvgDomBuilder
{
    /// <summary>Creates DOM elements directly from a typed SVG definition.</summary>
    public static JSObject Build(SvgNode node, string prefix)
    {
        if (node.Kind == SvgNodeKind.TextRun)
        {
            return ImageInterop.CreateTextNode(node.Text);
        }

        JSObject element = ImageInterop.CreateSvgElement(Tag(node));
        try
        {
            BuildContent(element, node, prefix, false);
            return element;
        }
        catch
        {
            element.Dispose();
            throw;
        }
    }

    /// <summary>Applies definition changes to an existing control root and its positional children.</summary>
    public static void Update(JSObject element, SvgNode? previous, SvgNode current, string prefix) => UpdateCore(element, previous, current, prefix, true);

    private static void BuildContent(JSObject element, SvgNode node, string prefix, bool isControlRoot)
    {
        ApplyAttributes(element, null, node, prefix, isControlRoot);
        if (node.Text.Length > 0)
        {
            using JSObject text = ImageInterop.CreateTextNode(node.Text);
            DomInterop.AppendChild(element, text);
        }
        foreach (SvgNode child in node.Children)
        {
            using JSObject childElement = Build(child, prefix);
            DomInterop.AppendChild(element, childElement);
        }
    }

    private static void UpdateCore(JSObject element, SvgNode? previous, SvgNode current, string prefix, bool isControlRoot)
    {
        if (previous == current)
        {
            return;
        }
        if (current.Kind == SvgNodeKind.TextRun)
        {
            UpdateTextRun(element, previous, current);
            return;
        }
        if (previous is null)
        {
            BuildContent(element, current, prefix, isControlRoot);
            return;
        }
        ApplyAttributes(element, previous, current, prefix, isControlRoot);
        UpdateText(element, previous, current);
        if (previous.Children == current.Children)
        {
            return;
        }
        int offset = current.Text.Length == 0 ? 0 : 1;
        UpdateChildrenByPosition(element, previous, current, prefix, offset);
    }

    private static void UpdateTextRun(JSObject element, SvgNode? previous, SvgNode current)
    {
        if (previous?.Text == current.Text)
        {
            return;
        }

        DomInterop.SetTextContent(element, current.Text);
    }

    private static void UpdateText(JSObject element, SvgNode previous, SvgNode current)
    {
        if (previous.Text == current.Text)
        {
            return;
        }
        if (previous.Text.Length > 0)
        {
            using JSObject existing = ImageInterop.GetChildNode(element, 0);
            if (current.Text.Length == 0)
            {
                DomInterop.RemoveChild(element, existing);
            }
            else
            {
                DomInterop.SetTextContent(existing, current.Text);
            }
            return;
        }
        using JSObject text = ImageInterop.CreateTextNode(current.Text);
        if (previous.Children.IsEmpty)
        {
            DomInterop.AppendChild(element, text);
        }
        else
        {
            using JSObject first = ImageInterop.GetChildNode(element, 0);
            DomInterop.InsertBefore(element, text, first);
        }
    }

    private static void UpdateChildrenByPosition(JSObject element, SvgNode previous, SvgNode current, string prefix, int offset)
    {
        for (int index = 0; index < current.Children.Length; index++)
        {
            SvgNode child = current.Children[index];
            if (index >= previous.Children.Length)
            {
                using JSObject added = Build(child, prefix);
                DomInterop.AppendChild(element, added);
            }
            else if (previous.Children[index] != child)
            {
                UpdateChild(element, previous.Children[index], child, prefix, index + offset);
            }
        }
        for (int index = previous.Children.Length - 1; index >= current.Children.Length; index--)
        {
            using JSObject removed = ImageInterop.GetChildNode(element, index + offset);
            DomInterop.RemoveChild(element, removed);
        }
    }

    private static void UpdateChild(JSObject parent, SvgNode previous, SvgNode current, string prefix, int index)
    {
        using JSObject existing = ImageInterop.GetChildNode(parent, index);
        if (previous.Kind == current.Kind)
        {
            UpdateCore(existing, previous, current, prefix, false);
        }
        else
        {
            using JSObject replacement = Build(current, prefix);
            DomInterop.InsertBefore(parent, replacement, existing);
            DomInterop.RemoveChild(parent, existing);
        }
    }

    private static void ApplyAttributes(JSObject element, SvgNode? previous, SvgNode current, string prefix, bool isControlRoot)
    {
        VisitAttributeChanges(previous, current, prefix, isControlRoot, (name, value) =>
        {
            if (value is null)
            {
                DomInterop.RemoveAttribute(element, name);
            }
            else
            {
                DomInterop.SetAttribute(element, name, value);
            }
        });
    }
}
