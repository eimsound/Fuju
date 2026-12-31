# Controls

Fuju's controls are ordinary nodes built from the same pieces your own code uses: layout containers, text, styles
and behaviour modifiers such as `.Clickable`. Each one is created by a factory: the Fluent controls in
`Fuju.Fluent.FluentUI` (`Button(...)`, `Slider(...)`), those every design needs in `Fuju.UI` (`TextField(...)`,
`ListView(...)`, the menu entries). With implicit usings on, as in the templates, the `Fuju.Fluent` package imports `FluentUI` statically into every
file of an application, and a file that builds an interface adds `using static Fuju.UI;`. Each looks like its WinUI 3 counterpart (Fluent Design 2) on every system in light, dark and high
contrast, takes its sizes, colours and timings from WinUI's published sources, and reports itself to screen
readers. An application carries only the controls it uses. Read [State and structure](../state.md) first: a control
that holds a value binds to your state with a pair of lambdas, one that reads and one that writes.

The pages below show the controls in a few lines each. The gallery application at
[`samples/Gallery`](../../../samples/Gallery) shows the controls of these pages, and more, with their options and the
code for each.

| Page | Controls |
|---|---|
| [Basic controls](basic.md) | `Button`, `AccentButton`, `SubtleButton`, `HyperlinkButton`, `RepeatButton`, `ToggleButton`, `CheckBox` (two and three states), `RadioButton` and `RadioButtons`, `ToggleSwitch`, `Slider`, `NumberBox`, `CalendarView`, `CalendarDatePicker`, `DatePicker`, `TimePicker`, `PickerColumn`, `Field` (a title, a message and a description around any control), `ColorPicker`, `ProgressBar`, `ProgressRing`, `Separator`, `.ToolTip` |
| [Text input](text-input.md) | `TextField`, `TextArea`, `PasswordBox`, `.Suggestions`, and the document binding for large texts |
| [Containers](containers.md) | `ScrollView`, the lazy `List` as a control, `TabView` (fixed, keyed over a data source, and tab tear-out into windows), `SplitPanel`, `Expander`, `Collapsible`, `SettingsCard` and `SettingsExpander`, `SelectorBar`, `NavigationView`, `SelectionIndicator` and `FocusGroup` for a sidebar of your own, `SplitView`, `PagerControl`, `AnnotatedScrollBar`, `CommandBar`, `BreadcrumbBar` |
| [Popups, menus and dialogs](overlays.md) | `ShowPopup`, `.Flyout`, `ComboBox`, `EditableComboBox`, `.MenuFlyout` and `.ContextMenu` with their items, `.CommandBarFlyout` and `.CommandBarContextFlyout`, `Dialog.Show` with `ContentDialog`, `Toast`, `InfoBar` |
| [Tables and trees](data.md) | `TableView`, `GridView`, `ListView`, `TreeView`, `HierarchyList`, `SemanticZoom`, selection and keyboard navigation |

The other controls are described by their factories' API documentation: `AutoSuggestBox`,
`DropDownButton`, `SplitButton`,
`ToggleSplitButton`, `PipsPager`, `Segmented`, `InfoBadge`, `PersonPicture`, `Tag`
and `ToggleTag`, `TeachingTip`, and `TitleBar` with its [`CaptionButtons`](../windows.md#custom-title-bars).

## Labels, content and icons

A control that takes a `ContentSlot` for its label, header or description shows a text, a text that follows state, or
any content there; one that takes an `IconSlot` shows a path, an image or any content as its icon. A string, a
`VectorPath` and an `ImageSource` are given as they are, and a lambda through `Slot(...)`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Slots.cs#slots -->
```csharp
Slots.Tile("Inbox", Glyphs.Search),                               // a text and a path, as they are
Slots.Tile(Slot(() => $"Inbox ({Unread})")),                      // a text that follows state
Slots.Tile(Slot(() => Row(Text("Inbox"), Text(() => $"{Unread}")).Gap(4))), // any content
Slots.Tile(Slot(() => Text(() => $"{Unread}"), "Unread mail")),   // content with a name
Slots.Tile("Folders", Slot(() => IsOpen ? Glyphs.ChevronDown : Glyphs.ChevronEnd), () => IsOpen = !IsOpen),
Slots.Tile("Party", Slot(() => Text("🎉")))
```
<!-- endsnippet -->

- `Slot(() => "...")` is a text, set again whenever state it read changes, the language included.
- `Slot(() => node)` is content. The control calls it each time it shows the place (a menu each time it opens), and
  what it reads is not tracked: bind what changes inside it. It inherits the control's colours and text style.
- `Slot(() => node, name)` names the content for assistive technologies, type-ahead and the system's menus. Without a
  name it is read by the text inside it.
- `Slot(() => path)` is an icon whose path follows state. An image keeps its own colours; the rest take the text's.
  The system's own menus show no icons.

A control of your own takes slots the same way. `ToNode` creates what a `ContentSlot` shows and `Icon(slot)` what an
`IconSlot` shows, 16 by 16 unless sized:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Slots.cs#slot-control -->
```csharp
public static Node Tile(ContentSlot label, IconSlot? icon = null, Action? onClick = null)
{
    RowLayout row = Row().Gap(8).Padding(12, 8);
    if (icon is not null)
        row.Add(Icon(icon).Width(20).Height(20));
    row.Add(label.ToNode(static text => text.MaxLines(1))); // Only for a text; content is shown as it is.
    row.Clickable(onClick ?? (() => { }));
    return label.IsText ? row : row.AccessibleName(label);  // A text inside names the row by itself.
}
```
<!-- endsnippet -->

### One item's container

An item described by an object that implements `IItemEntry` takes `.ItemContainer(...)`, which reaches the node the
control makes for the item with any modifier: a context menu, a tooltip, a test identifier, drag and drop.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Slots.cs#slot-item-use -->
```csharp
Slots.Places(
    new Slots.Place("Home").ItemContainer(c => c.TestId("home").ToolTip("Your files")),
    new Slots.Place("Archive").ItemContainer(c => c.Enabled(() => Unread == 0)))
```
<!-- endsnippet -->

The function runs once for each container the control makes, after the control's own modifiers, and is not tracked; give
a modifier a function of its own for what follows state. Leave the click and the selection to the control. A control
passes each container it makes to `ApplyItemContainer`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsBasic/Slots.cs#slot-item -->
```csharp
public sealed class Place(ContentSlot label) : IItemEntry
{
    public ContentSlot Label { get; } = label;

    public Action<Node>? ConfigureContainer { get; set; }
}

public static Node Places(params Place[] places)
{
    ColumnLayout column = Column();
    foreach (Place place in places)
    {
        Node container = Tile(place.Label);
        place.ApplyItemContainer(container); // Last, so that the application has the final word.
        column.Add(container);
    }

    return column;
}
```
<!-- endsnippet -->

## Elsewhere in the guide

- [Localisation](../localisation.md) covers calendar and picker defaults and translating a control's labels.
- Labels, rich text, links and selectable text: [Text](../text.md).
- `Image` and `Icon`: [Images and icons](../images-and-icons.md).
- Layout containers (`Row`, `Column`, `Stack`, `Grid`, `Wrap`): [Layout](../layout.md).
- The drawn `MenuBar`, beside the system's menu bar: [Desktop integration](../desktop-integration.md#the-system-menu-bar).
- A control of your own: [Styling and themes](../styling.md#building-your-own-control) and
  [Accessibility](../accessibility.md).
