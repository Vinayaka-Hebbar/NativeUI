using System.Diagnostics;
using System.Collections.Immutable;
using NativeUI.Controls;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Graphics;

/// <summary>
/// Traverses a <see cref="UIElement"/> hierarchy, computes its layout via <see cref="LayoutEngine"/>,
/// and issues drawing commands (including text selection highlights and shaped text layouts) to a <see cref="DrawingContext"/>.
/// </summary>
public sealed class VisualTreeRenderer : IDisposable
{
    private static readonly Color s_lightSelectionColor = Color.FromRgbBytes(37, 99, 235, 76);
    private const double ScrollIndicatorThickness = 6;
    private const double ThinScrollIndicatorThickness = 4;
    private const double ScrollIndicatorInset = 2;
    private const double ScrollIndicatorMinimumLength = 24;
    private const double ScrollIndicatorOpacity = 0.35;

    private static readonly Color s_darkSelectionColor = Color.FromRgbBytes(96, 165, 250, 96);

    private readonly LayoutEngine _layoutEngine;
    private readonly ITextMeasurer _overlayTextMeasurer;
    private bool _disposed;
    private readonly DrawingResourceCache _resources = new();
    private readonly HashSet<Image> _images = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="VisualTreeRenderer"/> class.
    /// </summary>
    /// <param name="textMeasurer">The <see cref="ITextMeasurer"/> used to shape and measure text runs during layout.</param>
    public VisualTreeRenderer(ITextMeasurer textMeasurer)
    {
        ArgumentNullException.ThrowIfNull(textMeasurer);
        _overlayTextMeasurer = textMeasurer;
        _layoutEngine = new LayoutEngine(textMeasurer);
    }

    internal LayoutEngine LayoutEngine => _layoutEngine;

    /// <summary>
    /// Gets the overlays drawn after the visual tree, in order.
    /// </summary>
    public IList<IRenderOverlay> Overlays { get; } = [];

    /// <summary>
    /// Gets the open portals drawn in the last pass, in drawing order. A portal that
    /// <see cref="IWindowHostedElement.HasOwnWindow"/> is not among them.
    /// </summary>
    public IReadOnlyList<Portal> Portals { get; private set; } = [];

    /// <summary>
    /// Computes layout for <paramref name="root"/> within <paramref name="logicalViewport"/> and draws the visual tree
    /// into <paramref name="context"/> at the specified DPI <paramref name="scaleFactor"/>.
    /// </summary>
    public void Render(
        DrawingContext context,
        UIElement root,
        Size logicalViewport,
        float scaleFactor = 1.0f,
        Color? background = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        RenderPass pass = ComputeLayout(root, logicalViewport, context.ImageDecoder);
        Draw(context, pass, scaleFactor, background);
    }

    /// <summary>
    /// Computes root and portal geometry and publishes size changes without issuing drawing commands.
    /// </summary>
    /// <param name="root">The tree to lay out.</param>
    /// <param name="logicalViewport">The available size in logical pixels.</param>
    /// <param name="imageDecoder">The decoder used to attach image sources before measurement.</param>
    /// <returns>
    /// The completed pass metadata, borrowing retained text resources until a subsequent successful layout or disposal.
    /// </returns>
    public RenderPass ComputeLayout(UIElement root, Size logicalViewport, IImageDecoder? imageDecoder = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(root);

        HashSet<Image> currentImages = [];
        AttachImages(root, imageDecoder, currentImages);
        foreach (Image previous in _images.Where(image => !currentImages.Contains(image)))
        {
            previous.Detach();
        }

        _images.Clear();
        _images.UnionWith(currentImages);
        long layoutStart = Stopwatch.GetTimestamp();
        _layoutEngine.ComputeLayout(root, logicalViewport);
        IReadOnlyList<Portal> portals = LayoutPortals(root, logicalViewport).AsReadOnly();
        Portals = portals;
        _currentRoot = root;

        if (PresentationSource.FromVisual(root) is null)
        {
            NotifySizeChanged(root);
            foreach (Portal portal in portals)
            {
                NotifySizeChanged(portal);
            }
        }

        return new RenderPass(root, logicalViewport, Stopwatch.GetElapsedTime(layoutStart), _overlayTextMeasurer)
        {
            Portals = portals
        };
    }

    /// <summary>
    /// Draws completed root and portal geometry without computing layout or publishing size changes.
    /// </summary>
    /// <param name="context">The drawing target.</param>
    /// <param name="pass">A completed pass whose borrowed resources remain valid.</param>
    /// <param name="scaleFactor">The logical-to-device pixel scale.</param>
    /// <param name="background">The surface clear color, or null to use the completed root style.</param>
    public void Draw(DrawingContext context, RenderPass pass, float scaleFactor = 1.0f, Color? background = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(pass.Root);

        UIElement root = pass.Root;
        _currentRoot = root;
        Portals = pass.Portals;
        _pixelScale = scaleFactor > 0 ? scaleFactor : 1;
        context.UseResources(_resources);
        _resources.BeginPass();
        try
        {
            context.Save();
            try
            {
                context.Scale(scaleFactor, scaleFactor);
                context.Clear(background ?? root.ComputedStyle.BackgroundColor ?? Colors.Transparent);
                DrawElementRecursive(context, root);
                foreach (Portal portal in pass.Portals)
                {
                    DrawElementRecursive(context, portal);
                }

                foreach (IRenderOverlay overlay in Overlays)
                {
                    overlay.Draw(context, pass);
                }
            }
            finally
            {
                context.Restore();
            }
        }
        finally
        {
            _resources.EndPass();
        }
    }

    /// <summary>
    /// Releases the retained layout of the last rendered tree.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _currentRoot?.ReleaseLayout();
        foreach (Portal portal in Portals)
        {
            portal.ReleaseLayout();
        }

        foreach (Image image in _images) image.Detach();
        _images.Clear();
        _resources.Dispose();
    }

    /// <summary>
    /// Lays out each open portal at the origin to learn its size, then moves it to its position against its anchor.
    /// </summary>
    private List<Portal> LayoutPortals(UIElement root, Size viewport)
    {
        List<Portal> portals = [];
        CollectOpenPortals(root, portals);
        OverlayManager? overlayManager = OverlayManager.FindFor(root);
        overlayManager?.OrderForLayout(portals);

        List<ILayoutNode> precedingTrees = [root];
        Rect area = new(0, 0, viewport.Width, viewport.Height);
        foreach (Portal portal in portals)
        {
            bool isElementAnchored = portal.Anchor is not null && portal.AnchorPoint is null;
            if (isElementAnchored)
            {
                _layoutEngine.ComputeLayout(portal, viewport, precedingTrees);
            }
            else
            {
                _layoutEngine.ComputeLayout(portal, viewport);
            }

            LayoutState? portalState = ((ILayoutNode)portal).LayoutState;
            Rect? anchor = portal.Anchor is UIElement element && ((ILayoutNode)element).LayoutState is LayoutState anchorState
                ? anchorState.BorderBox
                : null;
            PortalSide side = portal.Side;
            if (portalState is not null)
            {
                Rect borderBox = portalState.BorderBox;
                if (!isElementAnchored)
                {
                    Point position = PortalPlacement.Compute(portal, anchor, borderBox.Size, area, area, out side);
                    LayoutEngine.Translate(portal, position.X - borderBox.X, position.Y - borderBox.Y, moveBounds: true);
                    borderBox = portalState.BorderBox;
                }
                else if (anchor is Rect placedAnchor)
                {
                    side = borderBox.Bottom <= placedAnchor.Y ? PortalSide.Top
                        : borderBox.Y >= placedAnchor.Bottom ? PortalSide.Bottom
                        : borderBox.Right <= placedAnchor.X ? PortalSide.Left : PortalSide.Right;
                }

                if (anchor is Rect anchorBounds)
                {
                    PositionPortalArrow(portal, side, borderBox, anchorBounds);
                }
            }

            precedingTrees.Add(portal);
        }

        overlayManager?.OrderOverlays(portals);
        return portals;
    }

    private static void PositionPortalArrow(Portal portal, PortalSide side, Rect portalBorderBox, Rect anchorBounds)
    {
        (UIElement? arrow, double arrowPadding) = portal.TemplatedParent switch
        {
            Popover popover => (popover.ArrowPart, popover.ArrowPadding),
            Tooltip tooltip => (tooltip.ArrowPart, tooltip.ArrowPadding),
            _ => (null, 0.0)
        };

        if (arrow is null || ((ILayoutNode)arrow).LayoutState is not LayoutState arrowState)
        {
            return;
        }

        Rect arrowBox = arrowState.BorderBox;
        Point offset = PortalPlacement.ComputeArrowPosition(
            side,
            portalBorderBox,
            anchorBounds,
            arrowBox.Size,
            arrowPadding);
        double targetX = portalBorderBox.X + offset.X;
        double targetY = portalBorderBox.Y + offset.Y;
        LayoutEngine.Translate(arrow, targetX - arrowBox.X, targetY - arrowBox.Y, moveBounds: true);
    }

    private static void CollectOpenPortals(UIElement element, List<Portal> portals)
    {
        if (element is not View { IsVisible: true } view)
        {
            return;
        }

        foreach (UIElement child in view.Children)
        {
            if (child is Portal portal)
            {
                if (portal.IsVisible && portal is not IWindowHostedElement { HasOwnWindow: true })
                {
                    portals.Add(portal);
                    CollectOpenPortals(portal, portals);
                }
            }
            else
            {
                CollectOpenPortals(child, portals);
            }
        }
    }

    private UIElement? _currentRoot;
    private Rect? _portalPaddingBox;
    // TODO: Use the actual pixel scale of the drawing context instead of a fixed value. This is needed for snapping to device pixels.
    private double _pixelScale = 1;

    private void DrawElementRecursive(DrawingContext context, UIElement element)
    {
        if (!element.IsVisible || ((ILayoutNode)element).LayoutState is not LayoutState state)
        {
            return;
        }

        if (element is IWindowHostedElement { HasOwnWindow: true } && !ReferenceEquals(element, _currentRoot))
        {
            return;
        }

        element.MarkRendered();

        ComputedStyle style = element.ComputedStyle;
        bool clipArrowInterior = element is { PartName: "arrow", Parent: Portal } && _portalPaddingBox is not null;
        if (style.Transform is not { IsIdentity: false } && !clipArrowInterior)
        {
            DrawElementContents(context, element, state);
            return;
        }

        context.Save();
        try
        {
            if (clipArrowInterior && _portalPaddingBox is Rect portalPaddingBox)
            {
                context.ClipRegion([portalPaddingBox], ClipMode.Exclude);
            }

            if (style.Transform is { IsIdentity: false } activeTransform)
            {
                Rect bounds = state.BorderBox;
                Point translation = activeTransform.GetTranslation(bounds.Size);
                double centerX = bounds.X + (bounds.Width / 2.0);
                double centerY = bounds.Y + (bounds.Height / 2.0);
                context.Translate(centerX + translation.X, centerY + translation.Y);
                if (activeTransform.Rotation != 0)
                {
                    context.Rotate((float)activeTransform.Rotation);
                }

                context.Scale((float)activeTransform.ScaleX, (float)activeTransform.ScaleY);
                context.Translate(-centerX, -centerY);
            }

            DrawElementContents(context, element, state);
        }
        finally
        {
            context.Restore();
        }
    }

    private void DrawElementContents(DrawingContext context, UIElement element, LayoutState state)
    {
        ComputedStyle style = element.ComputedStyle;
        Rect borderBox = state.BorderBox;
        Rect contentBox = state.ContentBox;
        IReadOnlyList<ILayoutNode> children = LayoutEngine.OrderForPainting(((ILayoutNode)element).LayoutChildren);

        // Outer shadows lie outside the border box, which bounds the opacity layer.
        DrawBoxShadows(context, style, borderBox, isInset: false, style.Opacity);

        bool pushedLayer = style.Opacity < 1.0 && children.Count > 0;
        if (pushedLayer)
        {
            context.SaveLayer(GetLayerBounds(element, state), style.Opacity);
        }

        try
        {
            double drawOpacity = pushedLayer ? 1.0 : style.Opacity;

            if (style.BackgroundColor is Color bgColor && bgColor.Alpha > 0)
            {
                Paint bgPaint = new(bgColor, drawOpacity);
                Rect background = SnapToPixels(borderBox);
                CornerRadius backgroundRadius = style.BorderRadius.Resolve(borderBox.Size);
                if (!backgroundRadius.IsZero)
                {
                    context.DrawRoundedRectangle(background, backgroundRadius, bgPaint);
                }
                else
                {
                    context.DrawRectangle(background, bgPaint);
                }
            }

            DrawBoxShadows(context, style, borderBox, isInset: true, drawOpacity);

            // An element that clips its children draws its border after them. The clip edge and the border's inner edge
            // share an anti-aliased pixel, which the border then covers.
            bool drawsBorderLast = children.Count > 0 && ShouldClipChildren(element, style);
            if (!drawsBorderLast)
            {
                DrawBorder(context, style, borderBox, drawOpacity);
            }

            if (element is Image image)
            {
                DrawImageControl(context, image, contentBox, drawOpacity);
            }
            else if (element is Controls.Shapes.Shape path)
            {
                DrawPathControl(context, path, contentBox, style, drawOpacity);
            }
            else if (element is Svg svg)
            {
                DrawSvgControl(context, svg, contentBox, svg.Stretch, drawOpacity);
            }
            else if (element is Text textControl && !string.IsNullOrEmpty(textControl.TextContent) && state.TextLayout is ITextLayout textLayout)
            {
                textControl.UpdateTextLayout(textLayout, contentBox);
                DrawSelectableText(
                    context,
                    contentBox,
                    textControl,
                    textLayout,
                    new Paint(style.TextColor ?? Colors.Black, drawOpacity));
                textControl.DrawInlineDecorations(context, textLayout,
                    new Point(contentBox.X, contentBox.Y), drawOpacity);
            }
            else if (element is Button button && !string.IsNullOrEmpty(button.Text) && button.Children.Count == 0 && state.TextLayout is ITextLayout buttonLayout)
            {
                double offsetX = contentBox.X + (contentBox.Width - buttonLayout.Size.Width) / 2.0;
                double offsetY = contentBox.Y + (contentBox.Height - buttonLayout.Size.Height) / 2.0;
                Point origin = new(Math.Max(contentBox.X, offsetX), Math.Max(contentBox.Y, offsetY));
                Paint textPaint = new(style.TextColor ?? Colors.Black, drawOpacity);
                context.DrawTextLayout(buttonLayout, origin, textPaint);
            }
            else if (element is CanvasView canvasView && contentBox.Width > 0 && contentBox.Height > 0)
            {
                Rect localBounds = new(0, 0, contentBox.Width, contentBox.Height);
                context.Save();
                try
                {
                    context.Translate(contentBox.X, contentBox.Y);
                    context.ClipRect(localBounds);
                    canvasView.RenderCanvas(context, localBounds);
                }
                finally
                {
                    context.Restore();
                }
            }

            if (children.Count > 0)
            {
                Rect? previousPortalPaddingBox = _portalPaddingBox;
                if (element is Portal)
                {
                    _portalPaddingBox = style.BorderWidth > 0 ? GetPaddingBox(style, borderBox) : null;
                }

                try
                {
                    bool clipChildren = ShouldClipChildren(element, style);
                    if (clipChildren)
                    {
                        context.Save();
                        try
                        {
                            ClipToPaddingBox(context, style, borderBox);

                            for (int i = 0; i < children.Count; i++)
                            {
                                if (children[i] is UIElement child)
                                {
                                    DrawElementRecursive(context, child);
                                }
                            }
                        }
                        finally
                        {
                            context.Restore();
                        }
                    }
                    else
                    {
                        for (int i = 0; i < children.Count; i++)
                        {
                            if (children[i] is UIElement child)
                            {
                                DrawElementRecursive(context, child);
                            }
                        }
                    }
                }
                finally
                {
                    _portalPaddingBox = previousPortalPaddingBox;
                }
            }

            if (drawsBorderLast)
            {
                DrawBorder(context, style, borderBox, drawOpacity);
            }

            DrawScrollIndicators(context, element, style, borderBox, drawOpacity);
        }
        finally
        {
            if (pushedLayer)
            {
                context.Restore();
            }
        }
    }

    private void ClipToPaddingBox(DrawingContext context, ComputedStyle style, Rect borderBox)
    {
        Rect paddingBox = GetPaddingBox(style, borderBox);
        CornerRadius radius = style.BorderRadius.Resolve(borderBox.Size).Deflate(Math.Max(0, style.BorderWidth));
        if (!radius.IsZero)
        {
            context.ClipRoundedRectangle(paddingBox, radius);
        }
        else
        {
            context.ClipRect(paddingBox);
        }
    }

    private void DrawBorder(DrawingContext context, ComputedStyle style, Rect borderBox, double opacity)
    {
        if (style.BorderWidth <= 0)
        {
            return;
        }

        Rect outer = SnapToPixels(borderBox);
        Rect inner = GetPaddingBox(style, borderBox);
        double width = Math.Max(1 / _pixelScale, inner.Y - outer.Y);
        double inset = width / 2.0;
        Rect outline = outer.Deflate(new Thickness(inset));
        Paint paint = new(style.BorderColor ?? style.TextColor ?? Colors.Black, opacity);
        context.StrokeRoundedRectangle(outline, style.BorderRadius.Resolve(borderBox.Size).Deflate(inset), width, paint);
    }

    private void DrawBoxShadows(DrawingContext context, ComputedStyle style, Rect borderBox, bool isInset, double opacity)
    {
        if (style.BoxShadows.IsDefaultOrEmpty)
        {
            return;
        }

        Rect rect = isInset ? GetPaddingBox(style, borderBox) : SnapToPixels(borderBox);
        CornerRadius borderRadius = style.BorderRadius.Resolve(borderBox.Size);
        CornerRadius radius = isInset ? borderRadius.Deflate(Math.Max(0, style.BorderWidth)) : borderRadius;
        for (int i = style.BoxShadows.Length - 1; i >= 0; i--)
        {
            BoxShadow shadow = style.BoxShadows[i];
            if (shadow.IsInset == isInset)
            {
                context.DrawBoxShadow(rect, radius, shadow with { Color = shadow.Color ?? style.TextColor }, opacity);
            }
        }
    }

    private Rect GetLayerBounds(UIElement element, LayoutState state)
    {
        ComputedStyle style = element.ComputedStyle;
        Rect bounds = GetDrawingBounds(style, state.BorderBox);
        if (ShouldClipChildren(element, style))
        {
            return bounds;
        }

        IReadOnlyList<ILayoutNode> children = ((ILayoutNode)element).LayoutChildren;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is not UIElement { IsVisible: true } child ||
                ((ILayoutNode)child).LayoutState is not LayoutState childState)
            {
                continue;
            }

            if (child is IWindowHostedElement { HasOwnWindow: true } && !ReferenceEquals(child, _currentRoot))
            {
                continue;
            }

            Rect childBounds = GetLayerBounds(child, childState);
            if (child.ComputedStyle.Transform is { IsIdentity: false } transform)
            {
                childBounds = transform.TransformBounds(childBounds, childState.BorderBox);
            }

            bounds = bounds.Union(childBounds);
        }

        return bounds;
    }

    private static Rect GetDrawingBounds(ComputedStyle style, Rect borderBox)
    {
        Rect bounds = borderBox;
        ImmutableArray<BoxShadow> shadows = style.BoxShadows;
        if (shadows.IsDefaultOrEmpty)
        {
            return bounds;
        }

        foreach (BoxShadow shadow in shadows)
        {
            if (shadow.IsInset)
            {
                continue;
            }

            double extent = shadow.SpreadRadius + (Math.Max(0, shadow.BlurRadius) * 2.0);
            Rect shadowBounds = borderBox.Offset(shadow.OffsetX, shadow.OffsetY).Inflate(new Thickness(extent));
            bounds = bounds.Union(shadowBounds);
        }

        return bounds;
    }

    private Rect GetPaddingBox(ComputedStyle style, Rect borderBox)
    {
        return SnapToPixels(borderBox.Deflate(new Thickness(Math.Max(0, style.BorderWidth))));
    }

    /// <summary>
    /// Rounds each edge of <paramref name="rect"/> to the nearest device pixel. Two boxes that share an edge in layout then
    /// share it on screen, without an anti-aliased pixel that shows what lies beneath both.
    /// </summary>
    private Rect SnapToPixels(Rect rect)
    {
        double left = Math.Round(rect.X * _pixelScale) / _pixelScale;
        double top = Math.Round(rect.Y * _pixelScale) / _pixelScale;
        double right = Math.Round(rect.Right * _pixelScale) / _pixelScale;
        double bottom = Math.Round(rect.Bottom * _pixelScale) / _pixelScale;
        return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    private static void AttachImages(UIElement element, IImageDecoder? decoder, HashSet<Image> images)
    {
        if (!element.IsVisible)
        {
            return;
        }

        if (element is Image image && decoder is not null)
        {
            images.Add(image);
            if (ReferenceEquals(image.Dispatcher, ImmediateDispatcher.Instance)) image.Dispatcher = Application.Current.Dispatcher;
            image.Attach(decoder);
        }
        if (element is View view)
        {
            foreach (UIElement child in view.Children) AttachImages(child, decoder, images);
        }
    }

    private static void DrawImageControl(DrawingContext context, Image image, Rect bounds, double opacity)
    {
        context.Save();
        try
        {
            context.ClipRect(bounds);
            if (image.VectorImage is Svg svg) DrawSvgControl(context, svg, bounds, image.Stretch, opacity);
            else if (image.DecodedImage is IDecodedImage decoded)
            {
                Rect target = StretchLayout.Fit(decoded.Size, bounds, image.Stretch);
                if (target.Width > 0 && target.Height > 0) context.DrawImage(decoded, target, opacity);
            }
        }
        finally { context.Restore(); }
    }

    private static void DrawPathControl(DrawingContext context, Controls.Shapes.Shape path, Rect bounds, ComputedStyle style, double opacity)
    {
        PathGeometry geometry = path.GetGeometry(bounds.Size);
        Rect source = path.GetGeometryBounds(bounds.Size);
        Rect target = StretchLayout.Fit(source.Size, bounds, path.Stretch);
        if (source.Width <= 0 || source.Height <= 0 || target.Width <= 0 || target.Height <= 0) return;
        context.Save();
        try
        {
            context.ClipRect(bounds);
            context.Translate(target.X, target.Y);
            context.Scale((float)(target.Width / source.Width), (float)(target.Height / source.Height));
            context.Translate(-source.X, -source.Y);
            context.DrawGeometry(geometry, ResolveCurrentColor(path.Fill, style), ResolveCurrentColor(path.Stroke, style), path.StrokeThickness, opacity);
        }
        finally { context.Restore(); }
    }

    /// <summary>
    /// Resolves <see cref="SvgCurrentColorBrush"/> to the element's computed text color, as <c>currentColor</c> does in the browser.
    /// </summary>
    private static Brush? ResolveCurrentColor(Brush? brush, ComputedStyle style)
    {
        return brush is SvgCurrentColorBrush ? new SolidColorBrush(style.TextColor ?? Colors.Black) : brush;
    }

    private static void DrawSvgControl(DrawingContext context, Svg svg, Rect bounds, Stretch stretch, double opacity)
    {
        Rect source = svg.GetViewBox(bounds.Size);
        Rect target = StretchLayout.Fit(source.Size, bounds, stretch);
        if (source.Width <= 0 || source.Height <= 0 || target.Width <= 0 || target.Height <= 0) return;
        context.Save();
        try
        {
            context.ClipRect(bounds);
            context.Translate(target.X, target.Y);
            context.Scale((float)(target.Width / source.Width), (float)(target.Height / source.Height));
            context.Translate(-source.X, -source.Y);
            if (svg.Definition is SvgNode definition) context.DrawSvg(definition, source, opacity);
        }
        finally { context.Restore(); }
    }

    private static bool ShouldClipChildren(UIElement element, ComputedStyle style)
    {
        return style.ClipsOverflow || element is View { ClipToBounds: true };
    }

    private static void DrawScrollIndicators(DrawingContext context, UIElement element, ComputedStyle style, Rect borderBox, double opacity)
    {
        foreach (ScrollbarGeometry scrollbar in GetScrollbars(element, style, borderBox))
        {
            DrawScrollIndicator(context, style, scrollbar.Track, scrollbar.Thumb, opacity);
        }
    }

    /// <summary>
    /// Returns the overlay scrollbars of <paramref name="element"/>.
    /// </summary>
    public static IReadOnlyList<ScrollbarGeometry> GetScrollbars(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (((ILayoutNode)element).LayoutState is not LayoutState state)
        {
            return [];
        }

        return GetScrollbars(element, element.ComputedStyle, state.BorderBox);
    }

    private static IReadOnlyList<ScrollbarGeometry> GetScrollbars(UIElement element, ComputedStyle style, Rect bounds)
    {
        if (element is not View view || !style.ClipsOverflow || style.ScrollbarWidth == ScrollbarWidth.None)
        {
            return [];
        }

        List<ScrollbarGeometry> scrollbars = [];
        double thickness = style.ScrollbarWidth == ScrollbarWidth.Thin ? ThinScrollIndicatorThickness : ScrollIndicatorThickness;

        if (style.IsUserScrollableY && view.ExtentHeight > view.ViewportHeight)
        {
            double trackX = bounds.X + bounds.Width - thickness - (2 * ScrollIndicatorInset);
            double length = GetScrollIndicatorLength(view.ViewportHeight, view.ExtentHeight);
            double travel = view.VerticalOffset / (view.ExtentHeight - view.ViewportHeight) * (view.ViewportHeight - length);
            scrollbars.Add(new ScrollbarGeometry(
                view,
                Orientation.Vertical,
                new Rect(trackX, bounds.Y, thickness + (2 * ScrollIndicatorInset), bounds.Height),
                new Rect(trackX + ScrollIndicatorInset, bounds.Y + travel, thickness, length)));
        }

        if (style.IsUserScrollableX && view.ExtentWidth > view.ViewportWidth)
        {
            double trackY = bounds.Y + bounds.Height - thickness - (2 * ScrollIndicatorInset);
            double length = GetScrollIndicatorLength(view.ViewportWidth, view.ExtentWidth);
            double travel = view.HorizontalOffset / (view.ExtentWidth - view.ViewportWidth) * (view.ViewportWidth - length);
            scrollbars.Add(new ScrollbarGeometry(
                view,
                Orientation.Horizontal,
                new Rect(bounds.X, trackY, bounds.Width, thickness + (2 * ScrollIndicatorInset)),
                new Rect(bounds.X + travel, trackY + ScrollIndicatorInset, length, thickness)));
        }

        return scrollbars;
    }

    /// <summary>
    /// Returns the topmost scrollbar whose track contains <paramref name="point"/>, or <see langword="null"/> when there is none.
    /// </summary>
    public static ScrollbarGeometry? HitTestScrollbar(UIElement element, Point point)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (!element.IsVisible || ((ILayoutNode)element).LayoutState is not LayoutState state)
        {
            return null;
        }

        ComputedStyle style = element.ComputedStyle;
        IReadOnlyList<ScrollbarGeometry> scrollbars = GetScrollbars(element, style, state.BorderBox);
        for (int i = scrollbars.Count - 1; i >= 0; i--)
        {
            if (scrollbars[i].Track.Contains(point))
            {
                return scrollbars[i];
            }
        }

        if (ShouldClipChildren(element, style) && !state.BorderBox.Contains(point))
        {
            return null;
        }

        IReadOnlyList<ILayoutNode> children = LayoutEngine.OrderForPainting(((ILayoutNode)element).LayoutChildren);
        for (int i = children.Count - 1; i >= 0; i--)
        {
            if (children[i] is UIElement child && HitTestScrollbar(child, point) is ScrollbarGeometry hit)
            {
                return hit;
            }
        }

        return null;
    }

    /// <summary>
    /// Draws one scrollbar. As in CSS, the track color applies only together with a thumb color.
    /// </summary>
    private static void DrawScrollIndicator(DrawingContext context, ComputedStyle style, Rect track, Rect thumb, double opacity)
    {
        Paint thumbPaint;
        if (style.ScrollbarThumbColor is Color thumbColor)
        {
            thumbPaint = new Paint(thumbColor, opacity);
            if (style.ScrollbarTrackColor is Color trackColor && trackColor.Alpha > 0)
            {
                context.DrawRectangle(track, new Paint(trackColor, opacity));
            }
        }
        else
        {
            Color defaultColor = Application.Current.CurrentTheme == Theme.Dark ? Colors.White : Colors.Black;
            thumbPaint = new Paint(defaultColor, opacity * ScrollIndicatorOpacity);
        }

        context.DrawRoundedRectangle(thumb, Math.Min(thumb.Width, thumb.Height) / 2, thumbPaint);
    }

    private static double GetScrollIndicatorLength(double viewport, double extent)
    {
        return Math.Min(viewport, Math.Max(ScrollIndicatorMinimumLength, viewport * viewport / extent));
    }

    /// <summary>
    /// Paints the selection background and shaped glyphs. The same layout is drawn in both colors under complementary
    /// clips, so selection never reshapes text or moves glyphs.
    /// </summary>
    private static void DrawSelectableText(
        DrawingContext context,
        Rect contentBox,
        Text textControl,
        ITextLayout textLayout,
        Paint textPaint)
    {
        Point origin = new(contentBox.X, contentBox.Y);
        Rect[] region = GetSelectionRegion(contentBox, textControl, textLayout);
        if (region.Length == 0)
        {
            context.DrawTextLayout(textLayout, origin, textPaint);
            return;
        }

        SelectionStyle selectionStyle = textControl.SelectionStyle;
        Color selectionBackground = selectionStyle.BackgroundColor
            ?? (Application.Current.CurrentTheme == Theme.Dark ? s_darkSelectionColor : s_lightSelectionColor);
        Paint selBgPaint = new(selectionBackground, textPaint.Opacity);

        context.Save();
        try
        {
            context.ClipRegion(region, ClipMode.Intersect);
            context.DrawRectangle(GetBounds(region), selBgPaint);
        }
        finally
        {
            context.Restore();
        }

        if (selectionStyle.TextColor is not Color selectedTextColor || selectedTextColor == textPaint.Color)
        {
            context.DrawTextLayout(textLayout, origin, textPaint);
            return;
        }

        context.Save();
        try
        {
            context.ClipRegion(region, ClipMode.Exclude);
            context.DrawTextLayout(textLayout, origin, textPaint);
        }
        finally
        {
            context.Restore();
        }

        context.Save();
        try
        {
            context.ClipRegion(region, ClipMode.Intersect);
            context.DrawTextLayout(textLayout, origin, selectedTextColor, textPaint.Opacity);
        }
        finally
        {
            context.Restore();
        }
    }

    private static Rect[] GetSelectionRegion(Rect contentBox, Text textControl, ITextLayout textLayout)
    {
        if (!textControl.IsTextSelectionEnabled || !textControl.HasSelection)
        {
            return [];
        }

        ImmutableArray<Rect> localRects = textLayout.HitTestTextRange(
            textControl.SelectionStart,
            textControl.SelectionLength);
        List<Rect> region = new(localRects.Length);
        for (int i = 0; i < localRects.Length; i++)
        {
            Rect local = localRects[i];
            Rect globalRect = new(contentBox.X + local.X, contentBox.Y + local.Y, local.Width, local.Height);
            Rect clipped = globalRect.Intersect(contentBox);
            if (clipped.Width > 0 && clipped.Height > 0)
            {
                region.Add(clipped);
            }
        }

        return region.ToArray();
    }

    private static Rect GetBounds(Rect[] region)
    {
        double left = region.Min(static rect => rect.X);
        double top = region.Min(static rect => rect.Y);
        double right = region.Max(static rect => rect.Right);
        double bottom = region.Max(static rect => rect.Bottom);
        return new Rect(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// Traverses the laid-out tree and raises <see cref="UIElement.SizeChanged"/> on elements whose rendered dimensions changed.
    /// </summary>
    public static void NotifyLayoutSizeChanged(UIElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        NotifySizeChanged(root);
    }

    private static void NotifySizeChanged(UIElement element)
    {
        if (((ILayoutNode)element).LayoutState is LayoutState state)
        {
            element.UpdateRenderedBounds(state.Bounds);
        }

        IReadOnlyList<ILayoutNode> children = ((ILayoutNode)element).LayoutChildren;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is UIElement child)
            {
                NotifySizeChanged(child);
            }
        }
    }
}
