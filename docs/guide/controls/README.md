# Controls

Fuju's controls are ordinary nodes built from the same pieces your own code uses: layout containers, text, styles
and behaviour modifiers such as `.Clickable`. Each one is created by a factory in `Fuju.UI` (`Button(...)`,
`Slider(...)`), looks like its WinUI 3 counterpart (Fluent Design 2) on every system in light, dark and high
contrast, takes its sizes, colours and timings from WinUI's published sources, and reports itself to screen
readers. An application carries only the controls it uses. Read [State and structure](../state.md) first: a control
that holds a value binds to your state with a pair of lambdas, one that reads and one that writes.

The pages below show each control in a few lines. The gallery application at
[`samples/Gallery`](../../../samples/Gallery) shows every control with all of its options and the code for each.

| Page | Controls |
|---|---|
| [Basic controls](basic.md) | `Button`, `AccentButton`, `SubtleButton`, `HyperlinkButton`, `RepeatButton`, `ToggleButton`, `CheckBox` (two and three states), `RadioButton` and `RadioButtons`, `ToggleSwitch`, `Slider`, `ProgressBar`, `ProgressRing`, `Separator`, `.ToolTip` |
| [Text input](text-input.md) | `TextField`, `TextArea`, `PasswordBox`, and the document binding for large texts |
| [Containers](containers.md) | `ScrollView`, the lazy `List` as a control, `TabView` (fixed, keyed over a data source, and tab tear-out into windows), `SplitPanel`, `Expander`, `SelectorBar`, `SplitView`, `PagerControl`, `AnnotatedScrollBar` |
| [Popups, menus and dialogs](overlays.md) | `ShowPopup`, `.Flyout`, `ComboBox`, `.MenuFlyout` and `.ContextMenu` with their items, `.CommandBarFlyout` and `.CommandBarContextFlyout`, `Dialog.Show` with `ContentDialog`, `Toast`, `InfoBar` |
| [Tables and trees](data.md) | `TableView`, `ListView`, `TreeView`, `HierarchyList`, `SemanticZoom`, selection and keyboard navigation |

Elsewhere in the guide:

- Labels, rich text, links and selectable text: [Text](../text.md).
- `Image` and `Icon`: [Images and icons](../images-and-icons.md).
- Layout containers (`Row`, `Column`, `Stack`, `Grid`, `Wrap`): [Layout](../layout.md).
- A control of your own: [Styling and themes](../styling.md#building-your-own-control) and
  [Accessibility](../accessibility.md).
