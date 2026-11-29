# Templating in NativeUI

NativeUI supports two distinct templating mechanisms:

1. **Data Templates (`DataTemplate` / `DataTemplate<T>`)** — define how a data object or collection item is rendered into a `UIElement` tree.
2. **Control Templates (`Control`)** — define the internal named visual parts of a reusable control, styled with CSS `::part(...)` selectors.

---

## 1. Data Templates

A `DataTemplate` builds a `UIElement` subtree for a data item and assigns `root.DataContext = item` so `{Binding ...}` expressions resolve against the item.

### XAML

Use `<DataTemplate DataType="...">` inside any template property (such as `List.ItemTemplate`, `ContentControl.ContentTemplate`, or `TableColumn.CellTemplate`):

```xml
<List x:Name="UserList" SelectionMode="Single">
    <List.ItemTemplate>
        <DataTemplate DataType="models:SampleUser">
            <View Class="user-item">
                <Text Class="user-name" Value="{Binding Name}" />
                <Text Class="user-email" Value="{Binding Email}" />
            </View>
        </DataTemplate>
    </List.ItemTemplate>
</List>
```

### C#

Use `DataTemplate<T>` with a factory delegate:

```csharp
list.ItemTemplate = new DataTemplate<SampleUser>(user => new View
{
    Class = "user-item",
    Children =
    {
        new Text { Class = "user-name", Value = user.Name },
        new Text { Class = "user-email", Value = user.Email }
    }
});
```

For custom non-generic templates, subclass `DataTemplate` and override `DataType` and `Build(object? item)`.

### Built-in Template Properties

| Control | Property | Purpose |
| :--- | :--- | :--- |
| `ContentControl` | `ContentTemplate` | Presents `Content` when it is not already a `UIElement`. |
| `ContentControl` | `LoadingTemplate` | Fallback shown while async content is loading. |
| `ItemsControl` (`List`, `VirtualizedList`, `Select`, etc.) | `ItemTemplate` | Presents each item in `ItemsSource`. |
| `ItemsControl` | `LoadingTemplate` | Fallback shown while items are loading. |
| `NavigationView` | `ItemTemplate` | Presents navigation items. |
| `NavigationViewItem` | `ContentTemplate` | Presents the selected item's page content. |
| `TabControl` | `ContentTemplate` | Presents the selected tab's content. |
| `TabItem` | `HeaderTemplate` | Presents the tab header. |
| `AccordionItem` | `HeaderTemplate` | Presents the accordion item header. |
| `TableColumn` | `HeaderTemplate`, `CellTemplate` | Presents column headers and row cells. |
| `SplitView` | `PaneTemplate` | Presents the collapsible pane. |
| `Breadcrumb` | `SeparatorTemplate` | Presents separators between breadcrumb items. |

---

## 2. Control Templates (`Control`)

Controls that own an internal visual structure inherit from `Control` (`src/NativeUI.Controls/Control.cs`) instead of `View` directly:

- Override `BuildTemplate()` to construct the control's internal tree and add it to `Children`.
- Call `DefinePart(name, element)` to mark an element as a named template part (`TemplatedParent` and `PartName` are assigned automatically).
- Call `GetTemplateChild<TElement>(name)` to look up a named part from the control's code-behind.
- Do **not** mutate `Children` from outside the control; callers style parts via CSS `::part(...)`.

### Example

```csharp
using NativeUI.Controls;

public class StatusBadge : Control
{
    protected override void BuildTemplate()
    {
        View root = new()
        {
            Children =
            {
                DefinePart("indicator", new View()),
                DefinePart("label", new Text())
            }
        };

        Children.Add(root);
    }

    public string? Label
    {
        get => GetTemplateChild<Text>("label")?.Value;
        set
        {
            if (GetTemplateChild<Text>("label") is Text label)
            {
                label.Value = value;
            }
        }
    }
}
```

### Styling Template Parts with CSS

Style named parts with `::part(<name>)` selectors in your `.css` file or `StyleSheet`:

```css
StatusBadge::part(indicator) {
    width: 8px;
    height: 8px;
    border-radius: 4px;
    background-color: #16a34a;
}

StatusBadge::part(label) {
    font-weight: 600;
}
```

### Replacing a Template in a Subclass

Because `Control` behavior looks up parts by name via `GetTemplateChild<TElement>(name)`, a derived control can replace the visual structure by overriding `BuildTemplate()` and calling `DefinePart(...)` with the expected part names.

> [!NOTE]
> `Control()` invokes `BuildTemplate()` in the base constructor **before** any derived constructor body runs. Do not read fields or properties initialized by a derived constructor inside `BuildTemplate()`.
