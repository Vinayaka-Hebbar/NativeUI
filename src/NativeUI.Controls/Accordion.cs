using NativeUI.Core;
using NativeUI.Layout;

namespace NativeUI.Controls;

/// <summary>
/// Presents a vertical stack of <see cref="AccordionItem"/> sections with single or multiple expansion modes
/// and keyboard navigation between item triggers.
/// </summary>
public class Accordion : ItemsControl
{
    /// <summary>
    /// Identifies the <see cref="ExpandMode"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<AccordionExpandMode> ExpandModeProperty =
        BindableProperty.Create<Accordion, AccordionExpandMode>(
            nameof(ExpandMode),
            defaultValue: AccordionExpandMode.Single,
            propertyChanged: static (owner, _, mode) => owner.OnExpandModeChanged(mode));

    /// <summary>
    /// Identifies the <see cref="IsCollapsible"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<bool> IsCollapsibleProperty =
        BindableProperty.Create<Accordion, bool>(
            nameof(IsCollapsible),
            defaultValue: true);

    static Accordion()
    {
        FocusableProperty.OverrideMetadata<Accordion>(false);
    }

    /// <summary>
    /// Initializes a new accordion and wires keyboard navigation.
    /// </summary>
    public Accordion()
    {
        KeyDown += OnAccordionKeyDown;
    }

    /// <inheritdoc />
    public override string TagName => "accordion";

    /// <inheritdoc />
    protected override void BuildTemplate()
    {
        Children.Add(DefinePart(ItemsPartName, new StackPanel { Orientation = Orientation.Vertical }));
    }

    /// <summary>
    /// Gets or sets whether one or multiple items can remain expanded at once.
    /// </summary>
    public AccordionExpandMode ExpandMode
    {
        get => GetValue(ExpandModeProperty);
        set => SetValue(ExpandModeProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the currently expanded item can be collapsed in <see cref="AccordionExpandMode.Single"/> mode.
    /// </summary>
    public bool IsCollapsible
    {
        get => GetValue(IsCollapsibleProperty);
        set => SetValue(IsCollapsibleProperty, value);
    }

    /// <inheritdoc />
    protected override void PrepareContainerForItemOverride(UIElement element, object? item)
    {
        base.PrepareContainerForItemOverride(element, item);
        if (element is AccordionItem accordionItem)
        {
            accordionItem.Owner = this;
            if (accordionItem.IsExpanded && ExpandMode == AccordionExpandMode.Single)
            {
                CollapseOthers(accordionItem);
            }
        }
    }

    /// <inheritdoc />
    protected override void ClearContainerForItemOverride(UIElement element, object? item)
    {
        if (element is AccordionItem accordionItem && ReferenceEquals(accordionItem.Owner, this))
        {
            accordionItem.Owner = null;
        }

        base.ClearContainerForItemOverride(element, item);
    }

    internal void RequestToggle(AccordionItem item)
    {
        if (!item.IsEffectivelyEnabled)
        {
            return;
        }

        if (item.IsExpanded)
        {
            if (!IsCollapsible && ExpandMode == AccordionExpandMode.Single)
            {
                return;
            }

            item.IsExpanded = false;
            return;
        }

        item.IsExpanded = true;
    }

    internal void NotifyItemExpandedChanged(AccordionItem item, bool isExpanded)
    {
        if (isExpanded && ExpandMode == AccordionExpandMode.Single)
        {
            CollapseOthers(item);
        }
    }

    private void OnExpandModeChanged(AccordionExpandMode mode)
    {
        if (mode != AccordionExpandMode.Single)
        {
            return;
        }

        AccordionItem? firstExpanded = null;
        for (int i = 0; i < ItemElements.Count; i++)
        {
            if (ItemElements[i] is AccordionItem item && item.IsExpanded)
            {
                if (firstExpanded is null)
                {
                    firstExpanded = item;
                }
                else
                {
                    item.IsExpanded = false;
                }
            }
        }
    }

    private void CollapseOthers(AccordionItem expandedItem)
    {
        for (int i = 0; i < ItemElements.Count; i++)
        {
            if (ItemElements[i] is AccordionItem item &&
                !ReferenceEquals(item, expandedItem) &&
                item.IsExpanded)
            {
                item.IsExpanded = false;
            }
        }
    }

    private void OnAccordionKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Handled || args.Source is not UIElement source)
        {
            return;
        }

        int currentIndex = FindFocusedTriggerIndex(source);
        if (currentIndex < 0)
        {
            return;
        }

        int targetIndex = args.Key switch
        {
            Key.ArrowDown => FindNextEnabledIndex(currentIndex, 1),
            Key.ArrowUp => FindNextEnabledIndex(currentIndex, -1),
            Key.Home => FindFirstEnabledIndex(),
            Key.End => FindLastEnabledIndex(),
            _ => -1
        };

        if (targetIndex >= 0 && ItemElements[targetIndex] is AccordionItem target)
        {
            target.FocusTrigger(FocusState.Keyboard);
            args.Handled = true;
        }
    }

    private int FindFocusedTriggerIndex(UIElement source)
    {
        for (int i = 0; i < ItemElements.Count; i++)
        {
            if (ItemElements[i] is AccordionItem item && ReferenceEquals(item.Trigger, source))
            {
                return i;
            }
        }

        return -1;
    }

    private int FindNextEnabledIndex(int startIndex, int delta)
    {
        int count = ItemElements.Count;
        for (int step = 1; step <= count; step++)
        {
            int index = (startIndex + (step * delta) % count + count) % count;
            if (ItemElements[index] is AccordionItem item && item.IsEffectivelyEnabled)
            {
                return index;
            }
        }

        return -1;
    }

    private int FindFirstEnabledIndex()
    {
        for (int i = 0; i < ItemElements.Count; i++)
        {
            if (ItemElements[i] is AccordionItem item && item.IsEffectivelyEnabled)
            {
                return i;
            }
        }

        return -1;
    }

    private int FindLastEnabledIndex()
    {
        for (int i = ItemElements.Count - 1; i >= 0; i--)
        {
            if (ItemElements[i] is AccordionItem item && item.IsEffectivelyEnabled)
            {
                return i;
            }
        }

        return -1;
    }
}
