# `Fuju.Accessibility`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`AccessibleElement`](#accessibleelement) | One element of a window's semantic tree as assistive technologies see it, read at one moment: what `WindowHost.ReadAccessibility` returns, for tests of an application's accessibility (Fuju.Testing's `UITest.Accessibility`) and for adapters that do not use AccessKit. A snapshot: it does not change when the tree does. |
| [`ISemanticBehaviour`](#isemanticbehaviour) | What a behaviour that makes a node a control (`.Checkable`, `.Adjustable`, a control author's own) tells assistive technologies, and how it carries out their requests. A behaviour modifier stores its object in the node's interaction data; the semantic tree finds it there, so a new control needs no change to the tree. An application attaches one of its own with `.Semantics(behaviour)`. |
| [`LiveRegion`](#liveregion) | How changes of an element are announced while focus is elsewhere (ARIA's live regions). |
| [`PopupKind`](#popupkind) | What kind of popup an element opens (ARIA's `aria-haspopup`). |
| [`SemanticAction`](#semanticaction) | An operation an assistive technology can ask an element to perform (AccessKit's actions). The framework routes each to the code path the pointer and the keyboard use: `SemanticAction.Click` is a click, `SemanticAction.Focus` is `Node.Focus`, `SemanticAction.Increment` is the arrow key a slider takes. |
| [`SemanticActionRequest`](#semanticactionrequest) | An assistive technology's request: an action, the element it is for, and the action's data. |
| [`SemanticActions`](#semanticactions) | A set of `Accessibility.SemanticAction`s, one bit per action. |
| [`SemanticRole`](#semanticrole) | What an element of the semantic tree is to assistive technologies: the role a screen reader announces and the operations it offers. The set follows AccessKit's roles (and through them ARIA's), which each platform maps to its own (NSAccessibility roles on macOS, UI Automation control types on Windows, AT-SPI roles on Linux, ARIA roles on the web); the numbering is Fuju's own. |
| [`SemanticsBuilder`](#semanticsbuilder) | Describes one element of the semantic tree: what a behaviour (`ISemanticBehaviour.Describe`), a built-in node, or an application's `.Semantics(...)` callback says the element is. Each call sets one value and returns the builder. |

## AccessibleElement

`sealed class AccessibleElement`

One element of a window's semantic tree as assistive technologies see it, read at one moment: what `WindowHost.ReadAccessibility` returns, for tests of an application's accessibility (Fuju.Testing's `UITest.Accessibility`) and for adapters that do not use AccessKit. A snapshot: it does not change when the tree does.

**Constructors**

None that is public or protected.

**Properties**

- `AccessibleElement? Controls { get; }`: The element whose content or presence this one controls (`.Controls`): the open popup of a control that opens one, the scroll view a scroll bar scrolls, or `null`.
- `AccessibleElement? DescribedBy { get; }`: The element that describes this one (`.DescribedBy`), or `null`.
- `AccessibleElement? LabelledBy { get; }`: The element that names this one (`.LabelledBy`), or `null`.
- `AccessibleElement? Parent { get; }`: The element above, or `null` for the window.
- `IReadOnlyList<AccessibleElement> Children { get; }`: The elements below, in order.
- `LiveRegion Live { get; }`: Whether its changes are announced.
- `Node? Node { get; }`: The node the element stands for; `null` for the window and for elements the tree makes (text runs, announcements).
- `Rect Bounds { get; }`: Where it is, in logical pixels of the window's content, as painted.
- `SemanticActions Actions { get; }`: What assistive technologies can ask of it.
- `SemanticRole Role { get; }`: The role.
- `bool IsDisabled { get; }`: Whether it is disabled.
- `bool IsHidden { get; }`: Whether it is hidden from assistive technologies: an unnamed image or icon. (Nodes under `.AccessibilityHidden` are not in the tree at all.)
- `bool IsInvalid { get; }`: Whether its value is marked invalid (a text box with an error, `.Validation(Validation.Error(...))`).
- `bool IsMixed { get; }`: Whether it is checkable and mixed (indeterminate).
- `bool IsMultiselectable { get; }`: Whether a list box, grid or tree takes several selected items at once.
- `bool IsReadOnly { get; }`: Whether its value is read-only.
- `bool IsRequired { get; }`: Whether it must be filled in.
- `bool? Expanded { get; }`: Whether it is expanded; `null` if it does not expand.
- `bool? Selected { get; }`: Whether it is selected; `null` if it is not selectable.
- `bool? Toggled { get; }`: Whether it is checked; `null` if it is not checkable, or mixed (see `AccessibleElement.IsMixed`).
- `double Maximum { get; }`: The largest value of a range, or `Double.NaN`.
- `double Minimum { get; }`: The smallest value of a range, or `Double.NaN`.
- `double Number { get; }`: The numeric value of a range, or `Double.NaN`.
- `int ColumnCount { get; }`: A table's or grid's number of columns, or -1.
- `int ColumnIndex { get; }`: A cell's column (from 0), or -1.
- `int Level { get; }`: A heading's level or a tree item's depth (from 1), or 0.
- `int PositionInSet { get; }`: Its position in its set (from 1), or 0.
- `int RowCount { get; }`: A table's or grid's number of rows, the header row and the rows that are not elements included, or -1.
- `int RowIndex { get; }`: A row's or cell's row among all the rows of its table, grid or calendar (from 0, the header row's being 0 where there is one, whether or not the other rows are elements), or -1.
- `int SizeOfSet { get; }`: The size of its set, or 0.
- `string? Description { get; }`: The description: the text of the element named by `.DescribedBy` (see `AccessibleElement.DescribedBy`) when there is one, else the element's own (`.AccessibleDescription`).
- `string? Name { get; }`: The name an assistive technology reads, as AccessKit computes it for the systems: the text of the element named by `.LabelledBy` (see `AccessibleElement.LabelledBy`) when there is one, else the element's own name (the text of a button, check box or other control that takes its name from its content, or `.AccessibleName`). A label's own text is its `AccessibleElement.Value`.
- `string? Placeholder { get; }`: A field's hint.
- `string? RoleDescription { get; }`: The role's name in place of the platform's ("toggle switch").
- `string? StateDescription { get; }`: The state's description ("Paused").
- `string? TestId { get; }`: The node's test identifier (`.TestId`), which assistive technologies see as UI Automation's AutomationId and macOS's accessibility identifier.
- `string? Value { get; }`: The value as text (a label's text, a field's text).
- `ulong Id { get; }`: The element's identifier, as assistive technologies know it (AccessKit's node identifier).

**Methods**

- `IEnumerable<AccessibleElement> DescendantsAndSelf()`: Every element at or below this one, depth first.


## ISemanticBehaviour

`interface ISemanticBehaviour`

What a behaviour that makes a node a control (`.Checkable`, `.Adjustable`, a control author's own) tells assistive technologies, and how it carries out their requests. A behaviour modifier stores its object in the node's interaction data; the semantic tree finds it there, so a new control needs no change to the tree. An application attaches one of its own with `.Semantics(behaviour)`.

**Methods**

- `bool Perform(Node node, in SemanticActionRequest request)`: Carries out an assistive technology's request; whether it was handled.
- `void Describe(SemanticsBuilder semantics)`: Describes the node the behaviour is attached to.


## LiveRegion

`enum LiveRegion : byte`

How changes of an element are announced while focus is elsewhere (ARIA's live regions).

**Fields**

- `Assertive = 2`: Changes are announced at once, interrupting.
- `Off = 0`: Changes are not announced.
- `Polite = 1`: Changes are announced when the user is idle.


## PopupKind

`enum PopupKind : byte`

What kind of popup an element opens (ARIA's `aria-haspopup`).

**Fields**

- `Dialog = 4`: A dialog.
- `Grid = 3`: A grid.
- `ListBox = 1`: A list box.
- `Menu = 0`: A menu.
- `Tree = 2`: A tree.


## SemanticAction

`enum SemanticAction : byte`

An operation an assistive technology can ask an element to perform (AccessKit's actions). The framework routes each to the code path the pointer and the keyboard use: `SemanticAction.Click` is a click, `SemanticAction.Focus` is `Node.Focus`, `SemanticAction.Increment` is the arrow key a slider takes.

**Fields**

- `Blur = 2`: Take keyboard focus away from the element.
- `Click = 0`: Activate the element, as a click does (UI Automation's Invoke and Toggle, macOS's press).
- `Collapse = 3`: Collapse an expanded element.
- `CustomAction = 5`: Run one of the element's custom actions (`SemanticActionRequest.CustomAction`).
- `Decrement = 6`: Decrease the value by one step.
- `Expand = 4`: Expand a collapsed element.
- `Focus = 1`: Give the element keyboard focus.
- `HideTooltip = 8`: Hide the element's tooltip.
- `Increment = 7`: Increase the value by one step.
- `ReplaceSelectedText = 10`: Replace the selected text with `SemanticActionRequest.Text`, as typing does.
- `ScrollDown = 11`: Scroll the content down (towards the end) by a page.
- `ScrollIntoView = 15`: Scroll every scrolling ancestor so that the element is visible.
- `ScrollLeft = 12`: Scroll the content left by a page.
- `ScrollRight = 13`: Scroll the content right by a page.
- `ScrollToPoint = 16`: Scroll to put the element at `SemanticActionRequest.Point`, in window coordinates.
- `ScrollUp = 14`: Scroll the content up (towards the start) by a page.
- `SetScrollOffset = 17`: Set a scroll container's offset to `SemanticActionRequest.Point`.
- `SetTextSelection = 18`: Select a range of text: `SemanticActionRequest.SelectionAnchor` to `SemanticActionRequest.SelectionFocus`.
- `SetValue = 19`: Set the value: `SemanticActionRequest.Text` for a text field, `SemanticActionRequest.Number` for a range.
- `ShowContextMenu = 20`: Open the element's context menu.
- `ShowTooltip = 9`: Show the element's tooltip.


## SemanticActionRequest

`readonly struct SemanticActionRequest : IEquatable<SemanticActionRequest>`

An assistive technology's request: an action, the element it is for, and the action's data.

**Constructors**

- `SemanticActionRequest(SemanticAction action)`: Creates a request without data.

**Properties**

- `Point Point { get; init; }`: The point of `SemanticAction.ScrollToPoint` and `SemanticAction.SetScrollOffset`, in logical pixels.
- `SemanticAction Action { get; init; }`: What to do.
- `double Number { get; init; }`: The value of `SemanticAction.SetValue` for a range; `Double.NaN` in the requests the adapters make for other actions. A request made with the constructor alone has 0 here, so a request without a number sets it to `Double.NaN` (as Fuju.Testing's `PerformAccessibilityAction` does).
- `int CustomAction { get; init; }`: The index of the custom action, as added with `.AccessibleAction(...)`, for `SemanticAction.CustomAction`.
- `int SelectionAnchor { get; init; }`: Where `SemanticAction.SetTextSelection`'s selection starts (stays put when extended).
- `int SelectionFocus { get; init; }`: Where `SemanticAction.SetTextSelection`'s selection ends (where the caret goes).
- `string? Text { get; init; }`: The text of `SemanticAction.SetValue` or `SemanticAction.ReplaceSelectedText`; otherwise `null`.

**Methods**

- `bool Equals(SemanticActionRequest other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SemanticActionRequest left, SemanticActionRequest right)`: Whether two requests differ.
- `static bool operator ==(SemanticActionRequest left, SemanticActionRequest right)`: Whether two requests are equal.


## SemanticActions

`[Flags] enum SemanticActions : uint`

A set of `Accessibility.SemanticAction`s, one bit per action.

**Fields**

- `Blur = 4`: `SemanticAction.Blur`.
- `Click = 1`: `SemanticAction.Click`.
- `Collapse = 8`: `SemanticAction.Collapse`.
- `CustomAction = 32`: `SemanticAction.CustomAction`.
- `Decrement = 64`: `SemanticAction.Decrement`.
- `Expand = 16`: `SemanticAction.Expand`.
- `Focus = 2`: `SemanticAction.Focus`.
- `HideTooltip = 256`: `SemanticAction.HideTooltip`.
- `Increment = 128`: `SemanticAction.Increment`.
- `None = 0`: No action.
- `ReplaceSelectedText = 1024`: `SemanticAction.ReplaceSelectedText`.
- `ScrollDown = 2048`: `SemanticAction.ScrollDown`.
- `ScrollIntoView = 32768`: `SemanticAction.ScrollIntoView`.
- `ScrollLeft = 4096`: `SemanticAction.ScrollLeft`.
- `ScrollRight = 8192`: `SemanticAction.ScrollRight`.
- `ScrollToPoint = 65536`: `SemanticAction.ScrollToPoint`.
- `ScrollUp = 16384`: `SemanticAction.ScrollUp`.
- `SetScrollOffset = 131072`: `SemanticAction.SetScrollOffset`.
- `SetTextSelection = 262144`: `SemanticAction.SetTextSelection`.
- `SetValue = 524288`: `SemanticAction.SetValue`.
- `ShowContextMenu = 1048576`: `SemanticAction.ShowContextMenu`.
- `ShowTooltip = 512`: `SemanticAction.ShowTooltip`.


## SemanticRole

`enum SemanticRole : byte`

What an element of the semantic tree is to assistive technologies: the role a screen reader announces and the operations it offers. The set follows AccessKit's roles (and through them ARIA's), which each platform maps to its own (NSAccessibility roles on macOS, UI Automation control types on Windows, AT-SPI roles on Linux, ARIA roles on the web); the numbering is Fuju's own.

**Fields**

- `Alert = 52`: An urgent message (announced at once).
- `AlertDialog = 51`: A dialog that reports something urgent and wants a response.
- `Button = 8`: A button: a click (or Enter, Space, or an assistive technology's press) does something.
- `Canvas = 63`: A region drawn by the application that assistive technologies cannot see into.
- `Cell = 33`: A cell of a table.
- `CheckBox = 11`: A check box: on, off or mixed.
- `ColumnHeader = 35`: A header of a column.
- `ComboBox = 24`: A combo box: a button or field that opens a list of choices.
- `DefaultButton = 9`: The button that Enter presses in a dialog.
- `Dialog = 50`: A dialog.
- `DisclosureTriangle = 64`: A button that shows and hides other content (a disclosure triangle).
- `Document = 58`: A document: content to be read rather than operated.
- `EditableComboBox = 25`: A combo box whose text can be edited.
- `Form = 59`: A form: a set of fields that are submitted together.
- `GenericContainer = 1`: A container without meaning of its own that groups its children for assistive technologies (exposed only when it has a name or takes focus).
- `Grid = 31`: An interactive grid whose cells can be navigated.
- `GridCell = 34`: A cell of an interactive grid.
- `Group = 3`: A group of related controls with a name, such as a header and its settings.
- `Heading = 5`: A heading of a section; see `.Heading(level)`.
- `Image = 7`: An image with a meaning; images without a name are decoration and not exposed.
- `Label = 4`: Text that is not editable: the text a `Text` node shows.
- `Link = 10`: A hyperlink.
- `List = 26`: A list of items (a lazy `List`, or a `For` marked as a list).
- `ListBox = 28`: A list of options to choose from.
- `ListBoxOption = 29`: An option of a `SemanticRole.ListBox`.
- `ListItem = 27`: An item of a `SemanticRole.List`.
- `Main = 62`: The main content of a window.
- `Menu = 43`: A menu: a list of commands, usually in a popup.
- `MenuBar = 44`: A bar of menus.
- `MenuItem = 45`: A command of a menu.
- `MenuItemCheckBox = 46`: A command of a menu that is checked or not.
- `MenuItemRadio = 47`: A command of a menu that is one of a set of exclusive choices.
- `Meter = 18`: A scalar measurement in a known range, such as a disk usage gauge.
- `MultilineTextInput = 20`: A multi-line text field.
- `Navigation = 60`: A region with links for navigating.
- `None = 0`: No role of its own: the element is not exposed, and its content is exposed as its parent's.
- `NumberInput = 23`: A number field.
- `Pane = 57`: A pane: a part of a window with its own content.
- `Paragraph = 6`: A paragraph of text.
- `PasswordInput = 21`: A text field whose text is hidden.
- `ProgressIndicator = 17`: Progress of an operation; determinate when it has a value.
- `RadioButton = 13`: One of a set of mutually exclusive options.
- `RadioGroup = 14`: A group of radio buttons.
- `Region = 61`: A region of a page that is important enough to be listed (it should have a name).
- `Row = 32`: A row of a table, grid or tree grid.
- `RowHeader = 36`: A header of a row.
- `ScrollBar = 55`: A scroll bar.
- `ScrollView = 54`: A container that scrolls its content.
- `SearchInput = 22`: A text field for a search.
- `Slider = 15`: A value in a range that the user sets: a slider.
- `SpinButton = 16`: A value in a range that changes by steps: a number box with up and down buttons.
- `Splitter = 56`: A divider between parts of the interface, which may be dragged to resize them (UI Automation's separator, ARIA's separator).
- `Status = 53`: Advisory information about the state of something (announced politely).
- `Switch = 12`: A switch: on or off, as a toggle switch.
- `Tab = 41`: A tab in a `SemanticRole.TabList`.
- `TabList = 40`: A strip of tabs.
- `TabPanel = 42`: The content of the selected tab.
- `Table = 30`: A table of data: rows of cells under column headers.
- `TextInput = 19`: A single-line text field.
- `TextRun = 65`: A run of text inside a text field or selectable text, one per line; created by the framework for text navigation, not for `.Role(...)`.
- `Toolbar = 48`: A bar of controls.
- `Tooltip = 49`: A text that describes another element, shown while the pointer rests on it.
- `Tree = 37`: A tree of items that can be expanded and collapsed.
- `TreeGrid = 39`: A table whose rows form a tree.
- `TreeItem = 38`: An item of a `SemanticRole.Tree`.
- `Window = 2`: A window's or popup's root.


## SemanticsBuilder

`sealed class SemanticsBuilder`

Describes one element of the semantic tree: what a behaviour (`ISemanticBehaviour.Describe`), a built-in node, or an application's `.Semantics(...)` callback says the element is. Each call sets one value and returns the builder.

**Constructors**

None that is public or protected.

**Properties**

- `Node Node { get; }`: The node being described.
- `SemanticRole CurrentRole { get; }`: The role set so far.
- `string? CurrentName { get; }`: The name set so far, if any.

**Methods**

- `SemanticsBuilder Actions(SemanticActions actions)`: Adds actions the element supports; `ISemanticBehaviour.Perform` (or the built-in routing) carries them out.
- `SemanticsBuilder ActiveDescendant(Node? descendant)`: The descendant that is active while this element keeps focus (a list's current item, a menu's highlighted item).
- `SemanticsBuilder Busy(bool busy = true)`: Marks the element as busy: its content is being updated.
- `SemanticsBuilder Cell(int row, int column, int rowSpan = 1, int columnSpan = 1)`: Sets a cell's position in its table (from 0) and its span.
- `SemanticsBuilder Controls(Node? controlled)`: The element controls another (a tab its panel, a combo box its list).
- `SemanticsBuilder DescribedBy(Node? description)`: The element is described by another's text.
- `SemanticsBuilder Description(string? description)`: Sets the description: more about the element, read after its name and role.
- `SemanticsBuilder Details(Node? details)`: Another element gives details about this one.
- `SemanticsBuilder Disabled(bool disabled = true)`: Marks the element disabled: it is shown but does not react. The framework sets it for disabled nodes.
- `SemanticsBuilder ErrorMessage(Node? message)`: Another element shows the error of this one's value.
- `SemanticsBuilder Expanded(bool expanded)`: Sets whether the element is expanded (an expander, a tree item, a combo box).
- `SemanticsBuilder HasPopup(PopupKind kind)`: Says that the element opens a popup of a kind.
- `SemanticsBuilder Hidden(bool hidden = true)`: Flags the element as hidden: it stays in the semantic tree, and assistive technologies skip it and its content. To leave a node out of the tree altogether, as decoration is, use `.AccessibilityHidden()` instead.
- `SemanticsBuilder Invalid(bool invalid = true)`: Marks a field's value as invalid.
- `SemanticsBuilder KeyboardShortcut(string? shortcut)`: Sets the keyboard shortcut that activates the element, as text ("Ctrl+S").
- `SemanticsBuilder LabelledBy(Node? label)`: The element is named by another's text (a label next to a field). Its own name, if set, wins.
- `SemanticsBuilder Level(int level)`: Sets a heading's level (1 to 6), or a tree item's depth (1 for top-level items).
- `SemanticsBuilder LiveRegion(LiveRegion live, bool atomic = false)`: Makes changes of the element announced while focus is elsewhere.
- `SemanticsBuilder Modal(bool modal = true)`: Marks the element as modal: while it is shown, nothing outside it can be used (a dialog).
- `SemanticsBuilder Multiselectable(bool multiselectable = true)`: Marks a list or grid as allowing several selected items.
- `SemanticsBuilder Name(string? name)`: Sets the name: what a screen reader says the element is ("Save", "Volume"). Without one, buttons, check boxes, links, tabs and menu items take their text content.
- `SemanticsBuilder NoRange()`: Removes a numeric value set before (an indeterminate progress bar has none).
- `SemanticsBuilder NotToggled()`: Removes a checked state set before: for a control built on a toggling behaviour that is not a toggle (an expander's header).
- `SemanticsBuilder Orientation(Orientation orientation)`: Sets the axis of a slider, scroll bar, list, splitter or tool bar.
- `SemanticsBuilder Owns(Node? owned)`: The element owns another that is elsewhere in the tree (a menu button the menu in its popup).
- `SemanticsBuilder Placeholder(string? placeholder)`: Sets the hint a text field shows while it is empty.
- `SemanticsBuilder PopupFor(Node? owner)`: This element is the popup of another (a menu of the button that opened it).
- `SemanticsBuilder PositionInSet(int position, int size)`: Sets where the element is in its set (a list item's, a tab's, a radio button's), counting from 1, and how large the set is. For a virtualised list this is the item's index in the whole list, not among the items that exist.
- `SemanticsBuilder Range(double value, double minimum, double maximum, double step = double.NaN, double jump = double.NaN)`: Sets a numeric value in a range (a slider's, a progress bar's), with its limits and steps. Pass `Double.NaN` for anything that does not apply. A value that an assistive technology may change also needs the `SemanticActions.SetValue`, `SemanticActions.Increment` and `SemanticActions.Decrement` actions.
- `SemanticsBuilder ReadOnly(bool readOnly = true)`: Marks the element's value read-only.
- `SemanticsBuilder RemoveActions(SemanticActions actions)`: Removes actions set before.
- `SemanticsBuilder Required(bool required = true)`: Marks a field as one that must be filled in.
- `SemanticsBuilder Role(SemanticRole role)`: Sets the role.
- `SemanticsBuilder RoleDescription(string? description)`: Sets what a screen reader calls the role instead of its usual name ("toggle switch" for a button that toggles).
- `SemanticsBuilder RowIndex(int row)`: Sets a row's index in its table (from 0, among all rows of a virtualised table).
- `SemanticsBuilder Scroll(double x, double maxX, double y, double maxY)`: Sets a scroll container's offsets and their largest values, in logical pixels; `Double.NaN` for an axis that does not scroll.
- `SemanticsBuilder Selected(bool selected)`: Sets whether the element is selected (a radio button, a tab, a list option).
- `SemanticsBuilder StateDescription(string? description)`: Sets text that describes the element's state, read instead of the platform's wording for it.
- `SemanticsBuilder TableSize(int rows, int columns)`: Sets a table's or grid's size in rows and columns (all of them, for a virtualised one); -1 for unknown.
- `SemanticsBuilder TextDirection(bool rightToLeft)`: Sets the direction text in the element runs in.
- `SemanticsBuilder TextSelection(int anchor, int focus)`: Sets the selected range of the element's text, in UTF-16 offsets: the anchor stays when it is extended, the focus is where the caret is.
- `SemanticsBuilder Toggled(bool? state)`: Sets whether the element is checked: `true`, `false`, or `null` for mixed.
- `SemanticsBuilder Url(string? url)`: Sets the address a link goes to.
- `SemanticsBuilder Value(string? value)`: Sets the value as text: a text field's text, a label's text, or the text of a range's value ("50 %").
- `SemanticsBuilder Visited(bool visited = true)`: Marks a link as visited.
