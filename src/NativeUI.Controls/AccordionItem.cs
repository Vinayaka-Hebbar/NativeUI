using System.Globalization;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;
using Path = NativeUI.Controls.Shapes.Path;

namespace NativeUI.Controls;

/// <summary>
/// Represents a collapsible section inside an <see cref="Accordion"/> with a <c>trigger</c> header and a
/// <c>content</c> region. Exposes <c>data-open</c> while expanded and <c>data-closed</c> while collapsed.
/// </summary>
public class AccordionItem : ContentControl
{
    /// <summary>
    /// Identifies the <see cref="Header"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<object?> HeaderProperty =
        BindableProperty.Create<AccordionItem, object?>(
            nameof(Header),
            propertyChanged: static (owner, previous, _) => owner.UpdateHeader(previous));

    /// <summary>
    /// Identifies the <see cref="HeaderTemplate"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DataTemplate?> HeaderTemplateProperty =
        BindableProperty.Create<AccordionItem, DataTemplate?>(
            nameof(HeaderTemplate),
            propertyChanged: static (owner, _, _) => owner.UpdateHeader(owner.Header));

    /// <summary>
    /// Identifies the <see cref="IsExpanded"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<bool> IsExpandedProperty =
        BindableProperty.Create<AccordionItem, bool>(
            nameof(IsExpanded),
            defaultValue: false,
            propertyChanged: static (owner, _, expanded) => owner.OnIsExpandedChanged(expanded));

    static AccordionItem()
    {
        FocusableProperty.OverrideMetadata<AccordionItem>(false);
    }

    /// <summary>
    /// Initializes a new accordion item and wires trigger activation.
    /// </summary>
    public AccordionItem()
    {
        if (Trigger is View trigger)
        {
            ClickGesture.Attach(trigger, OnTriggerClick);
        }

        UpdateExpandedPresentation(IsExpanded);
    }

    /// <inheritdoc />
    public override string TagName => "accordionitem";

    /// <summary>
    /// Gets or sets the header text, data, or element displayed in the <c>trigger</c> part.
    /// </summary>
    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    /// <summary>
    /// Gets or sets the template that presents <see cref="Header"/> data.
    /// </summary>
    public DataTemplate? HeaderTemplate
    {
        get => GetValue(HeaderTemplateProperty);
        set => SetValue(HeaderTemplateProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the item's <c>content</c> part is expanded.
    /// </summary>
    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    /// <summary>
    /// Occurs when <see cref="IsExpanded"/> becomes <see langword="true"/>.
    /// </summary>
    public event EventHandler? Expanded;

    /// <summary>
    /// Occurs when <see cref="IsExpanded"/> becomes <see langword="false"/>.
    /// </summary>
    public event EventHandler? Collapsed;

    internal Accordion? Owner { get; set; }

    internal View? Trigger => GetTemplateChild<View>("trigger");

    internal View? HeaderHost => GetTemplateChild<View>("header");

    internal Path? IconPart => GetTemplateChild<Path>("icon");

    internal View? ContentHost => GetTemplateChild<View>("content");

    /// <summary>
    /// Returns an empty value for <c>data-open</c> while expanded and for <c>data-closed</c> while collapsed.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    public override string? GetAttribute(string name)
    {
        if (string.Equals(name, "data-open", StringComparison.Ordinal))
        {
            return IsExpanded ? string.Empty : null;
        }

        if (string.Equals(name, "data-closed", StringComparison.Ordinal))
        {
            return IsExpanded ? null : string.Empty;
        }

        return base.GetAttribute(name);
    }

    /// <summary>
    /// Toggles the expanded state of this item through its owning <see cref="Accordion"/>, if any.
    /// </summary>
    public void Toggle()
    {
        if (!IsEffectivelyEnabled)
        {
            return;
        }

        if (Owner is not null)
        {
            Owner.RequestToggle(this);
        }
        else
        {
            IsExpanded = !IsExpanded;
        }
    }

    /// <inheritdoc />
    protected override void BuildTemplate()
    {
        Grid trigger = DefinePart("trigger", new Grid
        {
            Focusable = true,
            Columns = [GridLength.Star(), GridLength.Auto],
            Rows = [GridLength.Auto]
        });
        View header = DefinePart("header", new View());
        Grid.SetColumn(header, 0);
        Path icon = DefinePart("icon", new Path
        {
            Data = Icons.ChevronRight,
            Fill = SvgCurrentColorBrush.Instance,
            Stretch = Stretch.None,
            Width = 16,
            Height = 16
        });
        Grid.SetColumn(icon, 1);
        trigger.Children.Add(header);
        trigger.Children.Add(icon);

        View content = DefinePart("content", new View
        {
            IsVisible = false
        });
        Children.Add(trigger);
        Children.Add(content);
    }

    /// <inheritdoc />
    protected override View GetContentHost()
    {
        return ContentHost ?? base.GetContentHost();
    }

    internal void FocusTrigger(FocusState focusState = FocusState.Programmatic)
    {
        Trigger?.Focus(focusState);
    }

    private void OnTriggerClick()
    {
        if (!IsEffectivelyEnabled)
        {
            return;
        }

        FocusTrigger(FocusState.Pointer);
        Toggle();
    }

    private void OnIsExpandedChanged(bool expanded)
    {
        UpdateExpandedPresentation(expanded);
        Owner?.NotifyItemExpandedChanged(this, expanded);

        if (expanded)
        {
            Expanded?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            Collapsed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void UpdateExpandedPresentation(bool expanded)
    {
        SetState(ElementStates.Open, expanded);
        if (ContentHost is View content)
        {
            content.IsVisible = expanded;
        }

        if (IconPart is Path icon)
        {
            icon.Data = expanded ? Icons.ChevronDown : Icons.ChevronRight;
        }

        InvalidateStyle();
    }

    private void UpdateHeader(object? previousHeader)
    {
        View? host = HeaderHost;
        if (host is null)
        {
            return;
        }

        UIElement? previous = host.Children.FirstOrDefault();
        host.Children.Clear();
        if (previous is not null && !ReferenceEquals(previous, previousHeader))
        {
            previous.Dispose();
        }

        UIElement? header = Header switch
        {
            UIElement element => element,
            object data when HeaderTemplate is DataTemplate template => template.Build(data),
            object data => new Text
            {
                Value = Convert.ToString(data, CultureInfo.CurrentCulture) ?? string.Empty,
                IsTextSelectionEnabled = false
            },
            _ => null
        };

        if (header is not null)
        {
            host.Children.Add(header);
        }
    }
}
