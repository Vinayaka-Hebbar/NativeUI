using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Styling;

namespace NativeUI.Controls;

/// <summary>
/// Represents a composite view or container element that manages child <see cref="UIElement"/> instances,
/// their parent-child relationships, <c>DataContext</c> and style invalidation propagation, and disposal lifecycle.
/// </summary>
public class View : UIElement, IView, IScrollContainer
{
    /// <summary>
    /// Identifies the <see cref="StyleSheet"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<StyleSheet?> StyleSheetProperty =
        BindableProperty.Create<View, StyleSheet?>(
            nameof(StyleSheet),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.InvalidateStyle());

    /// <summary>
    /// Identifies the <see cref="ClipToBounds"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<bool> ClipToBoundsProperty =
        BindableProperty.Create<View, bool>(
            nameof(ClipToBounds),
            defaultValue: false,
            propertyChanged: static (owner, _, _) => owner.InvalidateVisual());

    private readonly UIElementCollection _children;
    private readonly HashSet<UIElement> _attachedChildren = new(ReferenceEqualityComparer.Instance);
    private ScrollMetrics _scroll;

    /// <summary>
    /// Initializes a new instance of the <see cref="View"/> class.
    /// </summary>
    public View()
    {
        _children = new UIElementCollection(this);
        _children.CollectionChanged += OnChildrenCollectionChanged;
    }

    /// <summary>
    /// Occurs after the user or <see cref="ScrollTo"/> changes the scroll offset. On Web, the browser raises this asynchronously.
    /// A scroll offset that layout limits after content shrinks does not raise it.
    /// </summary>
    public event EventHandler? ScrollChanged;

    /// <summary>
    /// Gets the distance scrolled from the left of the content.
    /// </summary>
    public double HorizontalOffset => ReadScrollMetrics().Offset.X;

    /// <summary>
    /// Gets the distance scrolled from the top of the content.
    /// </summary>
    public double VerticalOffset => ReadScrollMetrics().Offset.Y;

    /// <summary>
    /// Gets the width of the content, including padding, as of the last layout.
    /// </summary>
    public double ExtentWidth => ReadScrollMetrics().Extent.Width;

    /// <summary>
    /// Gets the height of the content, including padding, as of the last layout.
    /// </summary>
    public double ExtentHeight => ReadScrollMetrics().Extent.Height;

    /// <summary>
    /// Gets the visible width, including padding, as of the last layout.
    /// </summary>
    public double ViewportWidth => ReadScrollMetrics().Viewport.Width;

    /// <summary>
    /// Gets the visible height, including padding, as of the last layout.
    /// </summary>
    public double ViewportHeight => ReadScrollMetrics().Viewport.Height;

    /// <summary>
    /// Scrolls to the given offset, limited to the scrollable range. Scrolling requires a non-visible <c>overflow</c>
    /// and a height smaller than the content.
    /// </summary>
    public void ScrollTo(double x, double y)
    {
        if (PresentationSource.FromVisual(this)?.TryScrollTo(this, new Point(x, y)) == true)
        {
            return;
        }

        Point offset = LimitScrollOffset(new Point(x, y), _scroll);
        if (offset == _scroll.Offset)
        {
            return;
        }

        _scroll = _scroll with { Offset = offset };
        ScrollChanged?.Invoke(this, EventArgs.Empty);
        InvalidateArrange();
    }

    /// <summary>
    /// Applies a user scroll on the axes that <c>overflow</c> allows, and returns whether the offset changed.
    /// </summary>
    internal bool TryScrollBy(double deltaX, double deltaY)
    {
        ComputedStyle style = ComputedStyle;
        Point previous = _scroll.Offset;
        ScrollTo(
            style.IsUserScrollableX ? previous.X + deltaX : previous.X,
            style.IsUserScrollableY ? previous.Y + deltaY : previous.Y);
        return _scroll.Offset != previous;
    }

    /// <summary>
    /// Raises <see cref="ScrollChanged"/> after the platform scrolled this view.
    /// </summary>
    internal void NotifyPlatformScrolled()
    {
        ScrollChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    Point IScrollContainer.UpdateScrollMetrics(Size extent, Size viewport)
    {
        _scroll = new ScrollMetrics(_scroll.Offset, extent, viewport);
        _scroll = _scroll with { Offset = LimitScrollOffset(_scroll.Offset, _scroll) };
        return _scroll.Offset;
    }

    private ScrollMetrics ReadScrollMetrics()
    {
        if (PresentationSource.FromVisual(this)?.GetScrollMetrics(this) is ScrollMetrics metrics)
        {
            _scroll = metrics;
        }

        return _scroll;
    }

    /// <summary>
    /// Limits an offset to the scrollable range. Before the first layout the range is unknown, and layout limits the offset later.
    /// </summary>
    private static Point LimitScrollOffset(Point offset, ScrollMetrics metrics)
    {
        if (metrics.Viewport == default)
        {
            return new Point(Math.Max(0, offset.X), Math.Max(0, offset.Y));
        }

        return new Point(
            Math.Clamp(offset.X, 0, Math.Max(0, metrics.Extent.Width - metrics.Viewport.Width)),
            Math.Clamp(offset.Y, 0, Math.Max(0, metrics.Extent.Height - metrics.Viewport.Height)));
    }

    /// <summary>
    /// Gets or sets a value indicating whether child elements are clipped to this view's bounds.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool ClipToBounds
    {
        get => GetValue(ClipToBoundsProperty);
        set => SetValue(ClipToBoundsProperty, value);
    }

    bool ILayoutNode.ClipsToBounds => ClipToBounds;

    /// <summary>
    /// Gets or sets the scoped <see cref="Styling.StyleSheet"/> that styles this view and its descendants.
    /// Changes to the <see cref="StyleSheet"/> reference trigger style recomputation; changes to its rules
    /// after assignment take effect on the next explicit recomputation.
    /// </summary>
    public StyleSheet? StyleSheet
    {
        get => GetValue(StyleSheetProperty);
        set => SetValue(StyleSheetProperty, value);
    }

    /// <inheritdoc />
    public override string TagName => "view";

    /// <summary>
    /// Gets the child <see cref="UIElement"/> collection contained within this view.
    /// </summary>
    public IList<UIElement> Children => _children;

    /// <summary>
    /// Moves the child at <paramref name="oldIndex"/> to <paramref name="newIndex"/> without detaching it.
    /// </summary>
    internal void MoveChild(int oldIndex, int newIndex)
    {
        _children.Move(oldIndex, newIndex);
    }

    /// <inheritdoc />
    public override void InvalidateStyle()
    {
        base.InvalidateStyle();
        foreach (UIElement child in _children)
        {
            child.InvalidateStyle();
        }
    }

    /// <inheritdoc />
    internal override void OnInheritedStyleChanged()
    {
        foreach (UIElement child in _children)
        {
            child.InvalidateStyle();
        }
    }

    /// <inheritdoc />
    protected override IReadOnlyList<ILayoutNode> GetLayoutChildren()
    {
        return _children;
    }

    /// <inheritdoc />
    internal override void OnAncestorChanged()
    {
        base.OnAncestorChanged();
        foreach (UIElement child in Children)
        {
            if (ReferenceEquals(child.Parent, this))
            {
                child.OnAncestorChanged();
            }
        }
    }

    /// <inheritdoc />
    internal override void OnVisibilityChanged()
    {
        base.OnVisibilityChanged();
        foreach (UIElement child in Children)
        {
            if (ReferenceEquals(child.Parent, this))
            {
                child.OnVisibilityChanged();
            }
        }
    }

    /// <inheritdoc />
    internal override void AttachToVisualTree(UIElement root)
    {
        if (ReferenceEquals(VisualRoot, root))
        {
            return;
        }

        base.AttachToVisualTree(root);
        if (!ReferenceEquals(VisualRoot, root))
        {
            return;
        }

        foreach (UIElement child in Children.ToArray())
        {
            // A child hosted in its own window keeps its independent visual root.
            if (ReferenceEquals(child.Parent, this) && !ReferenceEquals(child.VisualRoot, child))
            {
                child.AttachToVisualTree(root);
            }
        }
    }

    /// <inheritdoc />
    internal override void DetachFromVisualTree(UIElement root, UIElement? parent)
    {
        if (!ReferenceEquals(VisualRoot, root))
        {
            return;
        }

        UIElement[] children = Children.ToArray();
        base.DetachFromVisualTree(root, parent);
        if (VisualRoot is not null)
        {
            return;
        }

        foreach (UIElement child in children)
        {
            if (ReferenceEquals(child.Parent, this))
            {
                child.DetachFromVisualTree(root, this);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnEffectiveEnabledChanged(bool isEnabled)
    {
        base.OnEffectiveEnabledChanged(isEnabled);
        foreach (UIElement child in Children)
        {
            child.UpdateEffectiveEnabledState();
        }
    }

    /// <inheritdoc />
    protected override void OnDataContextChanged(DataContextChangedEventArgs args)
    {
        base.OnDataContextChanged(args);
        foreach (UIElement child in _children)
        {
            child.SetInheritedDataContext(args.NewValue);
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Disposing an open dialog that this view hosts as its owner removes it from the collection.
            foreach (UIElement child in _children.ToArray())
            {
                child.Dispose();
            }
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Sets <see cref="ElementStates.FirstChild"/> and <see cref="ElementStates.LastChild"/> on each child and clears them on
    /// <paramref name="removedItems"/>. An attached child whose states change recomputes its style. A child that is not
    /// attached yet computes its style when it attaches.
    /// </summary>
    private void UpdateChildPositionStates(IList? removedItems)
    {
        if (removedItems is not null)
        {
            foreach (object item in removedItems)
            {
                if (item is UIElement removed && !_children.Contains(removed))
                {
                    removed.SetState(ElementStates.FirstChild | ElementStates.LastChild, false);
                }
            }
        }

        int lastIndex = _children.Count - 1;
        for (int i = 0; i <= lastIndex; i++)
        {
            UIElement child = _children[i];
            ElementStates previous = child.States;
            child.SetState(ElementStates.FirstChild, i == 0);
            child.SetState(ElementStates.LastChild, i == lastIndex);
            if (child.States != previous && ReferenceEquals(child.Parent, this))
            {
                child.InvalidateStyle();
            }
        }
    }

    private void OnChildrenCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateChildPositionStates(e.OldItems);
        if (e.Action == NotifyCollectionChangedAction.Move)
        {
            if (e.NewItems is not null)
            {
                foreach (UIElement child in e.NewItems)
                {
                    if (ReferenceEquals(child.Parent, this))
                    {
                        child.OnAncestorChanged();
                    }
                }
            }

            InvalidateMeasure();
            return;
        }

        // Reset notifications omit the old items, so retain the attached children for detachment.
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (UIElement child in _attachedChildren.ToArray())
            {
                if (_children.Contains(child))
                {
                    continue;
                }

                _attachedChildren.Remove(child);
                child.SetState(ElementStates.FirstChild | ElementStates.LastChild, false);
                if (ReferenceEquals(child.Parent, this))
                {
                    child.Parent = null;
                }
            }

            foreach (UIElement child in _children.ToArray())
            {
                _attachedChildren.Add(child);
                child.Parent = this;
            }

            InvalidateMeasure();
            return;
        }

        if (e.OldItems is not null)
        {
            foreach (object item in e.OldItems)
            {
                if (item is UIElement oldChild && ReferenceEquals(oldChild.Parent, this))
                {
                    _attachedChildren.Remove(oldChild);
                    oldChild.Parent = null;
                }
            }
        }

        if (e.NewItems is not null)
        {
            foreach (object item in e.NewItems)
            {
                if (item is UIElement newChild && _children.Contains(newChild))
                {
                    _attachedChildren.Add(newChild);
                    newChild.Parent = this;
                }
            }
        }

        InvalidateMeasure();
    }

    /// <summary>Validates a child before collection mutation, allowing semantic containers to constrain descendants.</summary>
    protected internal virtual void ValidateChild(UIElement child)
    {
        if (Parent is View parent)
        {
            parent.ValidateChild(child);
        }
    }

    private sealed class UIElementCollection(View owner) : ObservableCollection<UIElement>
    {
        protected override void InsertItem(int index, UIElement item)
        {
            Validate(item);
            base.InsertItem(index, item);
        }

        protected override void SetItem(int index, UIElement item)
        {
            if (ReferenceEquals(this[index], item))
            {
                return;
            }

            Validate(item);
            base.SetItem(index, item);
        }

        private void Validate(UIElement item)
        {
            ArgumentNullException.ThrowIfNull(item);
            owner.ValidateChild(item);
            if (item.Parent is not null || Contains(item))
            {
                throw new InvalidOperationException("The element already belongs to a parent collection.");
            }

            if (item.IsAncestorOf(owner))
            {
                throw new InvalidOperationException("An element cannot contain itself or one of its ancestors.");
            }
        }
    }

}
