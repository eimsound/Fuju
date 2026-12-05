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

**Properties**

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
- `bool IsReadOnly { get; }`: Whether its value is read-only.
- `bool IsRequired { get; }`: Whether it must be filled in.
- `bool? Expanded { get; }`: Whether it is expanded; `null` if it does not expand.
- `bool? Selected { get; }`: Whether it is selected; `null` if it is not selectable.
- `bool? Toggled { get; }`: Whether it is checked; `null` if it is not checkable, or mixed (see `AccessibleElement.IsMixed`).
- `double Maximum { get; }`: The largest value of a range, or `Double.NaN`.
- `double Minimum { get; }`: The smallest value of a range, or `Double.NaN`.
- `double Number { get; }`: The numeric value of a range, or `Double.NaN`.
- `int Level { get; }`: A heading's level or a tree item's depth (from 1), or 0.
- `int PositionInSet { get; }`: Its position in its set (from 1), or 0.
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

- `bool Perform(Node node, ref SemanticActionRequest request)`: Carries out an assistive technology's request; whether it was handled.
- `void Describe(SemanticsBuilder semantics)`: Describes the node the behaviour is attached to.


## LiveRegion

`enum LiveRegion`

How changes of an element are announced while focus is elsewhere (ARIA's live regions).

**Fields**

- `Assertive`: Changes are announced at once, interrupting.
- `Off`: Changes are not announced.
- `Polite`: Changes are announced when the user is idle.


## PopupKind

`enum PopupKind`

What kind of popup an element opens (ARIA's `aria-haspopup`).

**Fields**

- `Dialog`: A dialog.
- `Grid`: A grid.
- `ListBox`: A list box.
- `Menu`: A menu.
- `Tree`: A tree.


## SemanticAction

`enum SemanticAction`

An operation an assistive technology can ask an element to perform (AccessKit's actions). The framework routes each to the code path the pointer and the keyboard use: `SemanticAction.Click` is a click, `SemanticAction.Focus` is `Node.Focus`, `SemanticAction.Increment` is the arrow key a slider takes.

**Fields**

- `Blur`: Take keyboard focus away from the element.
- `Click`: Activate the element, as a click does (UI Automation's Invoke and Toggle, macOS's press).
- `Collapse`: Collapse an expanded element.
- `CustomAction`: Run one of the element's custom actions (`SemanticActionRequest.CustomAction`).
- `Decrement`: Decrease the value by one step.
- `Expand`: Expand a collapsed element.
- `Focus`: Give the element keyboard focus.
- `HideTooltip`: Hide the element's tooltip.
- `Increment`: Increase the value by one step.
- `ReplaceSelectedText`: Replace the selected text with `SemanticActionRequest.Text`, as typing does.
- `ScrollDown`: Scroll the content down (towards the end) by a page.
- `ScrollIntoView`: Scroll every scrolling ancestor so that the element is visible.
- `ScrollLeft`: Scroll the content left by a page.
- `ScrollRight`: Scroll the content right by a page.
- `ScrollToPoint`: Scroll to put the element at `SemanticActionRequest.Point`, in window coordinates.
- `ScrollUp`: Scroll the content up (towards the start) by a page.
- `SetScrollOffset`: Set a scroll container's offset to `SemanticActionRequest.Point`.
- `SetTextSelection`: Select a range of text: `SemanticActionRequest.SelectionAnchor` to `SemanticActionRequest.SelectionFocus`.
- `SetValue`: Set the value: `SemanticActionRequest.Text` for a text field, `SemanticActionRequest.Number` for a range.
- `ShowContextMenu`: Open the element's context menu.
- `ShowTooltip`: Show the element's tooltip.


## SemanticActionRequest

`readonly struct SemanticActionRequest : IEquatable<SemanticActionRequest>`

An assistive technology's request: an action, the element it is for, and the action's data.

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

`enum SemanticActions`

A set of `Accessibility.SemanticAction`s, one bit per action.

**Fields**

- `Blur`: `SemanticAction.Blur`.
- `Click`: `SemanticAction.Click`.
- `Collapse`: `SemanticAction.Collapse`.
- `CustomAction`: `SemanticAction.CustomAction`.
- `Decrement`: `SemanticAction.Decrement`.
- `Expand`: `SemanticAction.Expand`.
- `Focus`: `SemanticAction.Focus`.
- `HideTooltip`: `SemanticAction.HideTooltip`.
- `Increment`: `SemanticAction.Increment`.
- `None`: No action.
- `ReplaceSelectedText`: `SemanticAction.ReplaceSelectedText`.
- `ScrollDown`: `SemanticAction.ScrollDown`.
- `ScrollIntoView`: `SemanticAction.ScrollIntoView`.
- `ScrollLeft`: `SemanticAction.ScrollLeft`.
- `ScrollRight`: `SemanticAction.ScrollRight`.
- `ScrollToPoint`: `SemanticAction.ScrollToPoint`.
- `ScrollUp`: `SemanticAction.ScrollUp`.
- `SetScrollOffset`: `SemanticAction.SetScrollOffset`.
- `SetTextSelection`: `SemanticAction.SetTextSelection`.
- `SetValue`: `SemanticAction.SetValue`.
- `ShowContextMenu`: `SemanticAction.ShowContextMenu`.
- `ShowTooltip`: `SemanticAction.ShowTooltip`.


## SemanticRole

`enum SemanticRole`

What an element of the semantic tree is to assistive technologies: the role a screen reader announces and the operations it offers. The set follows AccessKit's roles (and through them ARIA's), which each platform maps to its own (NSAccessibility roles on macOS, UI Automation control types on Windows, AT-SPI roles on Linux, ARIA roles on the web); the numbering is Fuju's own.

**Fields**

- `Alert`: An urgent message (announced at once).
- `AlertDialog`: A dialog that reports something urgent and wants a response.
- `Button`: A button: a click (or Enter, Space, or an assistive technology's press) does something.
- `Canvas`: A region drawn by the application that assistive technologies cannot see into.
- `Cell`: A cell of a table.
- `CheckBox`: A check box: on, off or mixed.
- `ColumnHeader`: A header of a column.
- `ComboBox`: A combo box: a button or field that opens a list of choices.
- `DefaultButton`: The button that Enter presses in a dialog.
- `Dialog`: A dialog.
- `DisclosureTriangle`: A button that shows and hides other content (a disclosure triangle).
- `Document`: A document: content to be read rather than operated.
- `EditableComboBox`: A combo box whose text can be edited.
- `Form`: A form: a set of fields that are submitted together.
- `GenericContainer`: A container without meaning of its own that groups its children for assistive technologies (exposed only when it has a name or takes focus).
- `Grid`: An interactive grid whose cells can be navigated.
- `GridCell`: A cell of an interactive grid.
- `Group`: A group of related controls with a name, such as a header and its settings.
- `Heading`: A heading of a section; see `.Heading(level)`.
- `Image`: An image with a meaning; images without a name are decoration and not exposed.
- `Label`: Text that is not editable: the text a `Text` node shows.
- `Link`: A hyperlink.
- `List`: A list of items (a lazy `List`, or a `For` marked as a list).
- `ListBox`: A list of options to choose from.
- `ListBoxOption`: An option of a `SemanticRole.ListBox`.
- `ListItem`: An item of a `SemanticRole.List`.
- `Main`: The main content of a window.
- `Menu`: A menu: a list of commands, usually in a popup.
- `MenuBar`: A bar of menus.
- `MenuItem`: A command of a menu.
- `MenuItemCheckBox`: A command of a menu that is checked or not.
- `MenuItemRadio`: A command of a menu that is one of a set of exclusive choices.
- `Meter`: A scalar measurement in a known range, such as a disk usage gauge.
- `MultilineTextInput`: A multi-line text field.
- `Navigation`: A region with links for navigating.
- `None`: No role of its own: the element is not exposed, and its content is exposed as its parent's.
- `NumberInput`: A number field.
- `Pane`: A pane: a part of a window with its own content.
- `Paragraph`: A paragraph of text.
- `PasswordInput`: A text field whose text is hidden.
- `ProgressIndicator`: Progress of an operation; determinate when it has a value.
- `RadioButton`: One of a set of mutually exclusive options.
- `RadioGroup`: A group of radio buttons.
- `Region`: A region of a page that is important enough to be listed (it should have a name).
- `Row`: A row of a table, grid or tree grid.
- `RowHeader`: A header of a row.
- `ScrollBar`: A scroll bar.
- `ScrollView`: A container that scrolls its content.
- `SearchInput`: A text field for a search.
- `Slider`: A value in a range that the user sets: a slider.
- `SpinButton`: A value in a range that changes by steps: a number box with up and down buttons.
- `Splitter`: A divider between parts of the interface, which may be dragged to resize them (UI Automation's separator, ARIA's separator).
- `Status`: Advisory information about the state of something (announced politely).
- `Switch`: A switch: on or off, as a toggle switch.
- `Tab`: A tab in a `SemanticRole.TabList`.
- `TabList`: A strip of tabs.
- `TabPanel`: The content of the selected tab.
- `Table`: A table of data: rows of cells under column headers.
- `TextInput`: A single-line text field.
- `TextRun`: A run of text inside a text field or selectable text, one per line; created by the framework for text navigation, not for `.Role(...)`.
- `Toolbar`: A bar of controls.
- `Tooltip`: A text that describes another element, shown while the pointer rests on it.
- `Tree`: A tree of items that can be expanded and collapsed.
- `TreeGrid`: A table whose rows form a tree.
- `TreeItem`: An item of a `SemanticRole.Tree`.
- `Window`: A window's or popup's root.


## SemanticsBuilder

`sealed class SemanticsBuilder`

Describes one element of the semantic tree: what a behaviour (`ISemanticBehaviour.Describe`), a built-in node, or an application's `.Semantics(...)` callback says the element is. Each call sets one value and returns the builder.

**Properties**

- `Node Node { get; }`: The node being described.
- `SemanticRole CurrentRole { get; }`: The role set so far.
- `string? CurrentName { get; }`: The name set so far, if any.

**Methods**

- `SemanticsBuilder Actions(SemanticActions actions)`: Adds actions the element supports; `ISemanticBehaviour.Perform` (or the built-in routing) carries them out.
- `SemanticsBuilder ActiveDescendant(Node? descendant)`: The descendant that is active while this element keeps focus (a list's current item, a menu's highlighted item).
- `SemanticsBuilder Busy(bool busy)`: Marks the element as busy: its content is being updated.
- `SemanticsBuilder Cell(int row, int column, int rowSpan, int columnSpan)`: Sets a cell's position in its table (from 0) and its span.
- `SemanticsBuilder Controls(Node? controlled)`: The element controls another (a tab its panel, a combo box its list).
- `SemanticsBuilder DescribedBy(Node? description)`: The element is described by another's text.
- `SemanticsBuilder Description(string? description)`: Sets the description: more about the element, read after its name and role.
- `SemanticsBuilder Details(Node? details)`: Another element gives details about this one.
- `SemanticsBuilder Disabled(bool disabled)`: Marks the element disabled: it is shown but does not react. The framework sets it for disabled nodes.
- `SemanticsBuilder ErrorMessage(Node? message)`: Another element shows the error of this one's value.
- `SemanticsBuilder Expanded(bool expanded)`: Sets whether the element is expanded (an expander, a tree item, a combo box).
- `SemanticsBuilder HasPopup(PopupKind kind)`: Says that the element opens a popup of a kind.
- `SemanticsBuilder Hidden(bool hidden)`: Flags the element as hidden: it stays in the semantic tree, and assistive technologies skip it and its content. To leave a node out of the tree altogether, as decoration is, use `.AccessibilityHidden()` instead.
- `SemanticsBuilder Invalid(bool invalid)`: Marks a field's value as invalid.
- `SemanticsBuilder KeyboardShortcut(string? shortcut)`: Sets the keyboard shortcut that activates the element, as text ("Ctrl+S").
- `SemanticsBuilder LabelledBy(Node? label)`: The element is named by another's text (a label next to a field). Its own name, if set, wins.
- `SemanticsBuilder Level(int level)`: Sets a heading's level (1 to 6), or a tree item's depth (1 for top-level items).
- `SemanticsBuilder LiveRegion(LiveRegion live, bool atomic)`: Makes changes of the element announced while focus is elsewhere.
- `SemanticsBuilder Modal(bool modal)`: Marks the element as modal: while it is shown, nothing outside it can be used (a dialog).
- `SemanticsBuilder Multiselectable(bool multiselectable)`: Marks a list or grid as allowing several selected items.
- `SemanticsBuilder Name(string? name)`: Sets the name: what a screen reader says the element is ("Save", "Volume"). Without one, buttons, check boxes, links, tabs and menu items take their text content.
- `SemanticsBuilder NoRange()`: Removes a numeric value set before (an indeterminate progress bar has none).
- `SemanticsBuilder NotToggled()`: Removes a checked state set before: for a control built on a toggling behaviour that is not a toggle (an expander's header).
- `SemanticsBuilder Orientation(Orientation orientation)`: Sets the axis of a slider, scroll bar, list, splitter or tool bar.
- `SemanticsBuilder Owns(Node? owned)`: The element owns another that is elsewhere in the tree (a menu button the menu in its popup).
- `SemanticsBuilder Placeholder(string? placeholder)`: Sets the hint a text field shows while it is empty.
- `SemanticsBuilder PopupFor(Node? owner)`: This element is the popup of another (a menu of the button that opened it).
- `SemanticsBuilder PositionInSet(int position, int size)`: Sets where the element is in its set (a list item's, a tab's, a radio button's), counting from 1, and how large the set is. For a virtualised list this is the item's index in the whole list, not among the items that exist.
- `SemanticsBuilder Range(double value, double minimum, double maximum, double step, double jump)`: Sets a numeric value in a range (a slider's, a progress bar's), with its limits and steps. Pass `Double.NaN` for anything that does not apply. A value that an assistive technology may change also needs the `SemanticActions.SetValue`, `SemanticActions.Increment` and `SemanticActions.Decrement` actions.
- `SemanticsBuilder ReadOnly(bool readOnly)`: Marks the element's value read-only.
- `SemanticsBuilder RemoveActions(SemanticActions actions)`: Removes actions set before.
- `SemanticsBuilder Required(bool required)`: Marks a field as one that must be filled in.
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
- `SemanticsBuilder Visited(bool visited)`: Marks a link as visited.
