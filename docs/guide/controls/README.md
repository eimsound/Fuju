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
| [Basic controls](basic.md) | `Button`, `AccentButton`, `SubtleButton`, `HyperlinkButton`, `RepeatButton`, `ToggleButton`, `CheckBox` (two and three states), `RadioButton` and `RadioButtons`, `ToggleSwitch`, `Slider`, `ProgressBar`, `ProgressRing`, `Separator`, `.ToolTip` |
| [Text input](text-input.md) | `TextField`, `TextArea`, `PasswordBox`, and the document binding for large texts |
| [Containers](containers.md) | `ScrollView`, the lazy `List` as a control, `TabView` (fixed, keyed over a data source, and tab tear-out into windows), `SplitPanel`, `Expander`, `SelectorBar`, `SplitView`, `PagerControl`, `AnnotatedScrollBar` |
| [Popups, menus and dialogs](overlays.md) | `ShowPopup`, `.Flyout`, `ComboBox`, `.MenuFlyout` and `.ContextMenu` with their items, `.CommandBarFlyout` and `.CommandBarContextFlyout`, `Dialog.Show` with `ContentDialog`, `Toast`, `InfoBar` |
| [Tables and trees](data.md) | `TableView`, `ListView`, `TreeView`, `HierarchyList`, `SemanticZoom`, selection and keyboard navigation |

The other controls are described by their factories' API documentation: `GridView`, `NumberBox`, `AutoSuggestBox`,
`CalendarView`, `CalendarDatePicker`, `DatePicker`, `TimePicker`, `ColorPicker`, `DropDownButton`, `SplitButton`,
`ToggleSplitButton`, `CommandBar` (with `AppBarButton`, `AppBarToggleButton` and `AppBarSeparator`), `BreadcrumbBar`,
`NavigationView`, `PipsPager`, `Segmented`, `SettingsCard`, `SettingsExpander`, `InfoBadge`, `PersonPicture`, `Tag`
and `ToggleTag`, `TeachingTip` and `TitleBar`.

Elsewhere in the guide:

- [Localisation](../localisation.md) covers calendar and picker defaults and translating a control's labels.
- Labels, rich text, links and selectable text: [Text](../text.md).
- `Image` and `Icon`: [Images and icons](../images-and-icons.md).
- Layout containers (`Row`, `Column`, `Stack`, `Grid`, `Wrap`): [Layout](../layout.md).
- The drawn `MenuBar`, beside the system's menu bar: [Desktop integration](../desktop-integration.md#the-system-menu-bar).
- A control of your own: [Styling and themes](../styling.md#building-your-own-control) and
  [Accessibility](../accessibility.md).
