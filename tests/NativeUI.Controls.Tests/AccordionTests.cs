using NativeUI.Controls.MacOS;
using NativeUI.Core;
using NativeUI.Tests;

namespace NativeUI.Controls.Tests;

internal static class AccordionTests
{
    public static void VerifyExpandModesAndCollapsible()
    {
        using Accordion accordion = new();
        AccordionItem first = new() { Header = "First", Content = new Text { Value = "One" } };
        AccordionItem second = new() { Header = "Second", Content = new Text { Value = "Two" } };
        accordion.Items.Add(first);
        accordion.Items.Add(second);

        Assert.False(first.IsExpanded);
        Assert.False(second.IsExpanded);
        Assert.Equal(string.Empty, first.GetAttribute("data-closed") ?? string.Empty);
        Assert.True(first.GetAttribute("data-open") is null);
        Assert.False(first.ContentHost!.IsVisible);

        int expandedCount = 0;
        int collapsedCount = 0;
        first.Expanded += (_, _) => expandedCount++;
        first.Collapsed += (_, _) => collapsedCount++;

        first.Toggle();
        Assert.True(first.IsExpanded);
        Assert.Equal(1, expandedCount);
        Assert.Equal(string.Empty, first.GetAttribute("data-open") ?? string.Empty);
        Assert.True(first.GetAttribute("data-closed") is null);
        Assert.True(first.ContentHost.IsVisible);

        second.Toggle();
        Assert.False(first.IsExpanded);
        Assert.True(second.IsExpanded);
        Assert.Equal(1, collapsedCount);

        accordion.IsCollapsible = false;
        second.Toggle();
        Assert.True(second.IsExpanded);

        accordion.ExpandMode = AccordionExpandMode.Multiple;
        first.Toggle();
        Assert.True(first.IsExpanded);
        Assert.True(second.IsExpanded);

        accordion.ExpandMode = AccordionExpandMode.Single;
        Assert.True(first.IsExpanded);
        Assert.False(second.IsExpanded);
    }

    public static void VerifyKeyboardNavigation()
    {
        using Accordion accordion = new();
        AccordionItem first = new() { Header = "First" };
        AccordionItem disabled = new() { Header = "Disabled", IsEnabled = false };
        AccordionItem last = new() { Header = "Last" };
        accordion.Items.Add(first);
        accordion.Items.Add(disabled);
        accordion.Items.Add(last);

        using Window window = new() { Content = accordion };
        Assert.True(first.Trigger!.Focus(FocusState.Keyboard));

        first.Trigger.RaiseEvent(UIElement.KeyDownEvent, new KeyEventArgs(Key.ArrowDown));
        Assert.True(last.Trigger!.IsFocused);

        last.Trigger.RaiseEvent(UIElement.KeyDownEvent, new KeyEventArgs(Key.Enter));
        Assert.True(last.IsExpanded);

        last.Trigger.RaiseEvent(UIElement.KeyDownEvent, new KeyEventArgs(Key.Home));
        Assert.True(first.Trigger.IsFocused);

        first.Trigger.RaiseEvent(UIElement.KeyDownEvent, new KeyEventArgs(Key.Space));
        first.Trigger.RaiseEvent(UIElement.KeyUpEvent, new KeyEventArgs(Key.Space));
        Assert.True(first.IsExpanded);
        Assert.False(last.IsExpanded);

        first.Trigger.RaiseEvent(UIElement.KeyDownEvent, new KeyEventArgs(Key.End));
        Assert.True(last.Trigger.IsFocused);
    }
}
