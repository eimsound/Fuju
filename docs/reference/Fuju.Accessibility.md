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
| [`SemanticCurrent`](#semanticcurrent) | What kind of current item an element is among related ones (ARIA's `aria-current`). |
| [`SemanticCustomAction`](#semanticcustomaction) | A custom action of an element: its identifier, which the request carries back, and the name an assistive technology offers. |
| [`SemanticItems`](#semanticitems) | Elements of the semantic tree that are not nodes: the parts a node draws itself and that a user explores one by one, such as a chart's data points and series, a map's markers, a diagram's shapes. The node lists them by key, describes each as a node is described, says where each is, and carries out what assistive technologies ask of them; the semantic tree makes an element for each, below the node's element and after its nodes' elements. |
| [`SemanticRelation`](#semanticrelation) | How one element relates to others (ARIA's relationship attributes); see `SemanticsBuilder.Relation`. |
| [`SemanticRole`](#semanticrole) | What an element of the semantic tree is to assistive technologies: the role a screen reader announces and the operations it offers. The set holds WAI-ARIA 1.2's roles, the graphics roles of the WAI-ARIA Graphics Module, and the few that systems have beyond them (a title bar, a terminal, video and audio), which each platform maps to its own (UI Automation control types on Windows, NSAccessibility roles and subroles on macOS, AT-SPI roles on Linux, Android's class names, UIKit's traits on iOS, ARIA roles on the web); the numbering is Fuju's own. The mapping table is in the architecture document (`docs/architecture/accessibility.md`). |
| [`SemanticText`](#semantictext) | Text a node draws itself, exposed line by line: what a screen reader reads by character, word and line, where it shows each character, and where the selection is. A code editor, a terminal or a rich text editor written outside the core gives its text through it, as the core's text boxes give theirs. |
| [`SemanticsBuilder`](#semanticsbuilder) | Describes one element of the semantic tree: what a behaviour (`ISemanticBehaviour.Describe`), a built-in node, or an application's `.Semantics(...)` callback says the element is. Each call sets one value and returns the builder. |
| [`SortDirection`](#sortdirection) | How a column or row is sorted (ARIA's `aria-sort`). |
| [`TextAnnotation`](#textannotation) | Something said about a range of the text a node exposes through `Accessibility.SemanticText`: a spelling or grammar error, a search match, a suggestion, or a diagnostic with its message. An editor gives the annotations of each exposed paragraph (`SemanticText.GetAnnotations`). |
| [`TextAnnotationKind`](#textannotationkind) | What a `Accessibility.TextAnnotation` says about its range of text. |
| [`TextLayoutSemanticText`](#textlayoutsemantictext) | The `Accessibility.SemanticText` of text laid out by a `Typography.TextLayout`: its lines, their bounds and the place of each character, read from the layout. An editor that lays its text out with a `Typography.TextLayout` derives from it and says which layout and where it is drawn; the core's text boxes and selectable text do. |
| [`TimeoutContent`](#timeoutcontent) | What a message that goes away by itself shows, for `AppWindow.RecommendedTimeout`: a user who needs longer to read or to act asks the system for it, and a message with controls may need longer than one of text. |

## AccessibleElement

`sealed class AccessibleElement`

One element of a window's semantic tree as assistive technologies see it, read at one moment: what `WindowHost.ReadAccessibility` returns, for tests of an application's accessibility (Fuju.Testing's `UITest.Accessibility`) and for adapters that do not use AccessKit. A snapshot: it does not change when the tree does.

**Constructors**

None that is public or protected.

**Properties**

- `AccessibleElement? Controls { get; }`: The first element whose content or presence this one controls (`.Controls`): the open popup of a control that opens one, the scroll view a scroll bar scrolls, or `null`.
- `AccessibleElement? DescribedBy { get; }`: The first element that describes this one (`.DescribedBy`), or `null`.
- `AccessibleElement? LabelledBy { get; }`: The first element that names this one (`.LabelledBy`), or `null`; all of them are `AccessibleElement.Related`'s.
- `AccessibleElement? Parent { get; }`: The element above, or `null` for the window.
- `IReadOnlyList<AccessibleElement> Children { get; }`: The elements below, in order.
- `IReadOnlyList<SemanticCustomAction> CustomActions { get; }`: The actions offered under a name besides the standard ones (`SemanticActions.CustomAction`), in order.
- `IReadOnlyList<TextAnnotation> TextAnnotations { get; }`: The annotations on the element's text (`SemanticText.GetAnnotations`): of a text run, those over it; of an element with text runs, those of its exposed lines, each once, in the order of the lines.
- `LiveRegion Live { get; }`: Whether its changes are announced.
- `Node? ItemOwner { get; }`: For one of a node's `Accessibility.SemanticItems`: the node; otherwise `null`.
- `Node? Node { get; }`: The node the element stands for; `null` for the window, for a node's items (see `AccessibleElement.ItemOwner`) and for elements the tree makes (text runs, announcements).
- `Orientation? Orientation { get; }`: The axis of a slider, scroll bar, list, splitter or tool bar, or `null`.
- `PopupKind? HasPopup { get; }`: The kind of popup it opens, or `null`.
- `Rect Bounds { get; }`: Where it is, in logical pixels of the window's content, as painted.
- `SemanticActions Actions { get; }`: What assistive technologies can ask of it.
- `SemanticCurrent? Current { get; }`: The kind of current item it is among related ones, or `null`.
- `SemanticRole Role { get; }`: The role.
- `SortDirection? Sort { get; }`: How a column or row header's column or row is sorted, or `null`.
- `bool IsBusy { get; }`: Whether it is being updated (`SemanticsBuilder.Busy`).
- `bool IsDisabled { get; }`: Whether it is disabled.
- `bool IsHidden { get; }`: Whether it is hidden from assistive technologies: an unnamed image or icon. (Nodes under `.AccessibilityHidden` are not in the tree at all.)
- `bool IsInvalid { get; }`: Whether its value is marked invalid (a text box with an error, `.Validation(Validation.Error(...))`).
- `bool IsLiveAtomic { get; }`: Whether a live region is read whole on a change, not only what changed.
- `bool IsMixed { get; }`: Whether it is checkable and mixed (indeterminate).
- `bool IsModal { get; }`: Whether nothing outside it can be used while it shows (a dialog).
- `bool IsMultiselectable { get; }`: Whether a list box, grid or tree takes several selected items at once.
- `bool IsReadOnly { get; }`: Whether its value is read-only.
- `bool IsRequired { get; }`: Whether it must be filled in.
- `bool IsVisited { get; }`: Whether a link was visited.
- `bool? Expanded { get; }`: Whether it is expanded; `null` if it does not expand.
- `bool? Selected { get; }`: Whether it is selected; `null` if it is not selectable.
- `bool? Toggled { get; }`: Whether it is checked; `null` if it is not checkable, or mixed (see `AccessibleElement.IsMixed`).
- `double Jump { get; }`: A range's large step (a page key's), or `Double.NaN`.
- `double Maximum { get; }`: The largest value of a range, or `Double.NaN`.
- `double Minimum { get; }`: The smallest value of a range, or `Double.NaN`.
- `double Number { get; }`: The numeric value of a range, or `Double.NaN`.
- `double ScrollX { get; }`: A scroll container's horizontal offset in logical pixels, or `Double.NaN` where it does not scroll across.
- `double ScrollXMax { get; }`: The largest `AccessibleElement.ScrollX`, or `Double.NaN`.
- `double ScrollY { get; }`: A scroll container's vertical offset in logical pixels, or `Double.NaN` where it does not scroll down.
- `double ScrollYMax { get; }`: The largest `AccessibleElement.ScrollY`, or `Double.NaN`.
- `double Step { get; }`: A range's small step (an arrow key's), or `Double.NaN`.
- `int ColumnCount { get; }`: A table's or grid's number of columns, or -1.
- `int ColumnIndex { get; }`: A cell's column (from 0), or -1.
- `int ColumnSpan { get; }`: How many columns a cell spans, or 0.
- `int Level { get; }`: A heading's level or a tree item's depth (from 1), or 0.
- `int PositionInSet { get; }`: Its position in its set (from 1), or 0.
- `int RowCount { get; }`: A table's or grid's number of rows, the header row and the rows that are not elements included, or -1.
- `int RowIndex { get; }`: A row's or cell's row among all the rows of its table, grid or calendar (from 0, the header row's being 0 where there is one, whether or not the other rows are elements), or -1.
- `int RowSpan { get; }`: How many rows a cell spans, or 0.
- `int SelectionAnchor { get; }`: Where the selection of its text starts (UTF-16 offset), or -1 without text.
- `int SelectionFocus { get; }`: Where the selection of its text ends and the caret is (UTF-16 offset), or -1 without text.
- `int SizeOfSet { get; }`: The size of its set, or 0.
- `int TextStart { get; }`: For a text run: the index in the whole text of its first character; otherwise -1.
- `string? Description { get; }`: The description: the text of the element named by `.DescribedBy` (see `AccessibleElement.DescribedBy`) when there is one, else the element's own (`.AccessibleDescription`).
- `string? KeyboardShortcut { get; }`: The keyboard shortcut that activates it, as text, or `null`.
- `string? Language { get; }`: The language a screen reader speaks the element in, as a BCP 47 tag: the one its text is drawn in (`.Language(...)`, `Window.Language`), or `null` when none is stated and it is the user's own.
- `string? Name { get; }`: The name an assistive technology reads, as AccessKit computes it for the systems: the text of the element named by `.LabelledBy` (see `AccessibleElement.LabelledBy`) when there is one, else the element's own name (the text of a button, check box or other control that takes its name from its content, or `.AccessibleName`). A label's own text is its `AccessibleElement.Value`.
- `string? Placeholder { get; }`: A field's hint.
- `string? RoleDescription { get; }`: The role's name in place of the platform's ("toggle switch").
- `string? StateDescription { get; }`: The state's description ("Paused").
- `string? TestId { get; }`: The node's test identifier (`.TestId`), which assistive technologies see as UI Automation's AutomationId and macOS's accessibility identifier.
- `string? Url { get; }`: The address a link goes to, or `null`.
- `string? Value { get; }`: The value as text (a label's text, a field's text).
- `ulong Id { get; }`: The element's identifier, as assistive technologies know it (AccessKit's node identifier).
- `ulong ItemKey { get; }`: For one of a node's `Accessibility.SemanticItems`: its key; otherwise 0.

**Methods**

- `IEnumerable<AccessibleElement> DescendantsAndSelf()`: Every element at or below this one, depth first.
- `IReadOnlyList<AccessibleElement> Related(SemanticRelation relation)`: The elements this one relates to by a relation, in order: for a target node that is no element, the first element inside it; targets that are not in the tree are left out.
- `string AnnotatedText(TextAnnotation annotation)`: The text an annotation is on, as far as the element's exposed lines hold it: a text run's own part of it, or that of every text run of the element.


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
- `int CustomAction { get; init; }`: For `SemanticAction.CustomAction`: the identifier of the action, as the element offered it (`SemanticsBuilder.CustomAction`); those added with `.AccessibleAction(...)` have negative ones.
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


## SemanticCurrent

`enum SemanticCurrent : byte`

What kind of current item an element is among related ones (ARIA's `aria-current`).

**Fields**

- `Date = 4`: Today, in a calendar.
- `Item = 0`: The current item of a set, without a more precise kind.
- `Location = 3`: The place in a structure, as a flow chart's current node.
- `Page = 1`: The page shown: a navigation view's selected page, a breadcrumb's last link.
- `Step = 2`: The step a process is at, as a wizard's.
- `Time = 5`: The current time, in a schedule.


## SemanticCustomAction

`readonly struct SemanticCustomAction : IEquatable<SemanticCustomAction>`

A custom action of an element: its identifier, which the request carries back, and the name an assistive technology offers.

**Constructors**

- `SemanticCustomAction(int id, string name)`: Creates a custom action.

**Properties**

- `int Id { get; }`: The identifier: from 0 for the actions a control offers (`SemanticsBuilder.CustomAction`), below 0 for the application's own (`.AccessibleAction`).
- `string Name { get; }`: What an assistive technology calls the action ("Delete").

**Methods**

- `bool Equals(SemanticCustomAction other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `override string ToString()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SemanticCustomAction left, SemanticCustomAction right)`: Whether two actions differ.
- `static bool operator ==(SemanticCustomAction left, SemanticCustomAction right)`: Whether two actions are equal.


## SemanticItems

`abstract class SemanticItems`

Elements of the semantic tree that are not nodes: the parts a node draws itself and that a user explores one by one, such as a chart's data points and series, a map's markers, a diagram's shapes. The node lists them by key, describes each as a node is described, says where each is, and carries out what assistive technologies ask of them; the semantic tree makes an element for each, below the node's element and after its nodes' elements.

**Constructors**

- `protected SemanticItems()`

**Properties**

- `protected Node? Owner { get; }`: The node the items belong to, once the semantic tree asked for them.
- `virtual ulong FocusedItem { get; }`: The item that has the focus for assistive technologies while the node has the keyboard focus, or 0 for the node itself.

**Methods**

- `protected abstract Rect GetBounds(ulong key)`: Where one item is, in the node's own coordinates (its top-left corner at 0, 0), as last laid out and drawn.
- `protected abstract void Describe(ulong key, SemanticsBuilder semantics)`: Describes one item: its role, name, value and the rest, as a node is described.
- `protected abstract void GetChildren(ulong parent, List<ulong> keys)`: Lists the keys of the items directly under `parent`, in reading order: under the node itself for 0, under an item for its key (a series' points under the series).
- `protected virtual bool Perform(ulong key, in SemanticActionRequest request)`: Carries out an assistive technology's request for an item, as the pointer and the keyboard do; whether it was handled. The default handles nothing; an unhandled `SemanticAction.Focus` focuses the node and an unhandled `SemanticAction.ScrollIntoView` brings the node into view.
- `void Invalidate()`: Tells the semantic tree that the items changed in a way it cannot see: items added, removed or moved, a value they read that is not tracked state, or `SemanticItems.FocusedItem`. Does nothing while no assistive technology is attached.


## SemanticRelation

`enum SemanticRelation : byte`

How one element relates to others (ARIA's relationship attributes); see `SemanticsBuilder.Relation`.

**Fields**

- `ActiveDescendant = 6`: The descendant that is active while this element keeps focus; one target (`aria-activedescendant`).
- `Controls = 2`: The elements whose content or presence this one controls: a tab its panel, a combo box its list (`aria-controls`).
- `DescribedBy = 1`: The elements whose text describes this one, joined in order (`aria-describedby`).
- `Details = 3`: Elements that give more about this one: a footnote, a longer explanation (`aria-details`).
- `ErrorMessage = 4`: The element that says what is wrong with this one's value; one target (`aria-errormessage`).
- `FlowsTo = 5`: The elements to read after this one, where reading order is not the tree's (`aria-flowto`).
- `LabelledBy = 0`: The elements whose text names this one, joined in order (`aria-labelledby`).


## SemanticRole

`enum SemanticRole : byte`

What an element of the semantic tree is to assistive technologies: the role a screen reader announces and the operations it offers. The set holds WAI-ARIA 1.2's roles, the graphics roles of the WAI-ARIA Graphics Module, and the few that systems have beyond them (a title bar, a terminal, video and audio), which each platform maps to its own (UI Automation control types on Windows, NSAccessibility roles and subroles on macOS, AT-SPI roles on Linux, Android's class names, UIKit's traits on iOS, ARIA roles on the web); the numbering is Fuju's own. The mapping table is in the architecture document (`docs/architecture/accessibility.md`).

**Fields**

- `Alert = 52`: An urgent message (announced at once).
- `AlertDialog = 51`: A dialog that reports something urgent and wants a response.
- `Application = 95`: A region that handles its own keys, which screen readers pass to it instead of using them to read (ARIA's `application`).
- `Article = 70`: A self-contained composition: a message, a post, a card that stands on its own.
- `Audio = 99`: Sound without pictures, with its controls.
- `Banner = 66`: The window's header: its name, logo or search, at the top of every screen (ARIA's `banner`).
- `Blockquote = 74`: A quotation from another source.
- `Button = 8`: A button: a click (or Enter, Space, or an assistive technology's press) does something.
- `Canvas = 63`: A region drawn by the application that assistive technologies cannot see into.
- `Caption = 73`: The caption of a `SemanticRole.Figure` or a `SemanticRole.Table`.
- `Cell = 33`: A cell of a table.
- `CheckBox = 11`: A check box: on, off or mixed.
- `Code = 75`: Computer code within text.
- `ColumnHeader = 35`: A header of a column.
- `ComboBox = 24`: A combo box: a button or field that opens a list of choices.
- `Comment = 82`: A comment on content, as a review leaves beside a document (ARIA's `comment`).
- `Complementary = 68`: A part that supports the main content but is meaningful apart from it, such as a side panel (ARIA's `complementary`).
- `ContentInfo = 67`: The window's footer: information about the content, such as copyrights and links (ARIA's `contentinfo`).
- `DefaultButton = 9`: The button that Enter presses in a dialog.
- `Definition = 85`: The definition of a `SemanticRole.Term`.
- `Deletion = 79`: Text that was removed, in a document that shows its changes (ARIA's `deletion`).
- `Dialog = 50`: A dialog.
- `DisclosureTriangle = 64`: A button that shows and hides other content (a disclosure triangle).
- `Document = 58`: A document: content to be read rather than operated.
- `EditableComboBox = 25`: A combo box whose text can be edited.
- `Emphasis = 76`: Text that is stressed (ARIA's `emphasis`).
- `Feed = 71`: A scrolling list of articles that loads more as it is read (ARIA's `feed`).
- `Figure = 72`: Content that is referred to as a unit: an illustration, a chart with its caption, a code listing.
- `Form = 59`: A form: a set of fields that are submitted together.
- `GenericContainer = 1`: A container without meaning of its own that groups its children for assistive technologies (exposed only when it has a name or takes focus).
- `GraphicsDocument = 92`: A graphic whose parts have meanings of their own and can be explored one by one: a chart, a map, a diagram (ARIA's `graphics-document`). Give it a `SemanticsBuilder.RoleDescription` ("bar chart", "map") so that screen readers say what kind of graphic it is.
- `GraphicsObject = 93`: A part of a `SemanticRole.GraphicsDocument` made of other parts: a chart's series, a map's layer (ARIA's `graphics-object`).
- `GraphicsSymbol = 94`: One mark of a `SemanticRole.GraphicsDocument` with a meaning of its own: a data point, a marker on a map (ARIA's `graphics-symbol`).
- `Grid = 31`: An interactive grid whose cells can be navigated.
- `GridCell = 34`: A cell of an interactive grid.
- `Group = 3`: A group of related controls with a name, such as a header and its settings.
- `Heading = 5`: A heading of a section; see `.Heading(level)`.
- `Image = 7`: An image with a meaning; images without a name are decoration and not exposed.
- `Insertion = 80`: Text that was added, in a document that shows its changes (ARIA's `insertion`).
- `Label = 4`: Text that is not editable: the text a `Text` node shows.
- `Link = 10`: A hyperlink.
- `List = 26`: A list of items (a lazy `List`, or a `For` marked as a list).
- `ListBox = 28`: A list of options to choose from.
- `ListBoxOption = 29`: An option of a `SemanticRole.ListBox`.
- `ListItem = 27`: An item of a `SemanticRole.List`.
- `Log = 89`: A log: new entries are added in order and announced politely, as a chat's messages or a build's output.
- `Main = 62`: The main content of a window.
- `Mark = 78`: Text marked as relevant, as a search highlights its matches (ARIA's `mark`).
- `Marquee = 91`: Information that changes on its own and is not important, as a ticker's; its changes are not announced.
- `Math = 87`: A mathematical expression.
- `Menu = 43`: A menu: a list of commands, usually in a popup.
- `MenuBar = 44`: A bar of menus.
- `MenuItem = 45`: A command of a menu.
- `MenuItemCheckBox = 46`: A command of a menu that is checked or not.
- `MenuItemRadio = 47`: A command of a menu that is one of a set of exclusive choices.
- `Meter = 18`: A scalar measurement in a known range, such as a disk usage gauge.
- `MultilineTextInput = 20`: A multi-line text field.
- `Navigation = 60`: A region with links for navigating.
- `None = 0`: No role of its own: the element is not exposed, and its content is exposed as its parent's.
- `Note = 83`: A note that adds to the main content: a tip, a remark.
- `NumberInput = 23`: A number field.
- `Pane = 57`: A pane: a part of a window with its own content.
- `Paragraph = 6`: A paragraph of text.
- `PasswordInput = 21`: A text field whose text is hidden.
- `ProgressIndicator = 17`: Progress of an operation; determinate when it has a value.
- `RadioButton = 13`: One of a set of mutually exclusive options.
- `RadioGroup = 14`: A group of radio buttons.
- `Region = 61`: A region of a page that is important enough to be listed (it should have a name).
- `Row = 32`: A row of a table, grid or tree grid.
- `RowGroup = 88`: A group of rows of a table or grid: its header, its body or its footer (ARIA's `rowgroup`).
- `RowHeader = 36`: A header of a row.
- `ScrollBar = 55`: A scroll bar.
- `ScrollView = 54`: A container that scrolls its content.
- `Search = 69`: The region that holds a search: its field and its options (ARIA's `search` landmark; a search field itself is `SemanticRole.SearchInput`).
- `SearchInput = 22`: A text field for a search.
- `Slider = 15`: A value in a range that the user sets: a slider.
- `SpinButton = 16`: A value in a range that changes by steps: a number box with up and down buttons.
- `Splitter = 56`: A divider between parts of the interface, which may be dragged to resize them (UI Automation's separator, ARIA's separator).
- `Status = 53`: Advisory information about the state of something (announced politely).
- `Strong = 77`: Text that is important (ARIA's `strong`).
- `Suggestion = 81`: A proposed change: an `SemanticRole.Insertion` and a `SemanticRole.Deletion` together (ARIA's `suggestion`).
- `Switch = 12`: A switch: on or off, as a toggle switch.
- `Tab = 41`: A tab in a `SemanticRole.TabList`.
- `TabList = 40`: A strip of tabs.
- `TabPanel = 42`: The content of the selected tab.
- `Table = 30`: A table of data: rows of cells under column headers.
- `Term = 84`: A word or phrase that a `SemanticRole.Definition` explains.
- `Terminal = 96`: A terminal: text a program writes and keys it reads.
- `TextInput = 19`: A single-line text field.
- `TextRun = 65`: A run of text inside a text field or selectable text, one per line; created by the framework for text navigation, not for `.Role(...)`.
- `Time = 86`: A date or a time.
- `Timer = 90`: A clock or a countdown whose changes are not announced.
- `TitleBar = 97`: A window's title bar, drawn by the application (UI Automation's title bar).
- `Toolbar = 48`: A bar of controls.
- `Tooltip = 49`: A text that describes another element, shown while the pointer rests on it.
- `Tree = 37`: A tree of items that can be expanded and collapsed.
- `TreeGrid = 39`: A table whose rows form a tree.
- `TreeItem = 38`: An item of a `SemanticRole.Tree`.
- `Video = 98`: Moving pictures: a video, a camera's preview.
- `Window = 2`: A window's or popup's root.


## SemanticText

`abstract class SemanticText`

Text a node draws itself, exposed line by line: what a screen reader reads by character, word and line, where it shows each character, and where the selection is. A code editor, a terminal or a rich text editor written outside the core gives its text through it, as the core's text boxes give theirs.

**Constructors**

- `protected SemanticText()`

**Properties**

- `abstract TextSource? Source { get; }`: The text, or `null` while there is none to expose (before the first layout).
- `protected Node? Owner { get; }`: The node the text belongs to, once the semantic tree read it.
- `protected virtual (int First, int Last) ExposedParagraphs { get; }`: The paragraphs whose lines are exposed, from `First` up to but not including `Last`: all by default; a large document gives those in and near the view. The paragraphs holding the selection's ends are exposed as well.

**Methods**

- `protected abstract (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end)`: Where one character of a line is across the line, in the node's own coordinates: the left edge of the box it takes and its width (0 for one that takes no room).
- `protected abstract Rect LineBounds(int paragraph, int line)`: Where a line is, in the node's own coordinates (its top-left corner at 0, 0), as last laid out and drawn.
- `protected virtual bool IsRightToLeft(int paragraph)`: Whether a paragraph reads right to left.
- `protected virtual int GetAnnotations(int paragraph, Span<TextAnnotation> annotations)`: The annotations on a paragraph's text: spelling and grammar errors, search matches, suggestions, diagnostics. None by default.
- `protected virtual int LineCount(int paragraph)`: The number of lines a paragraph is shown as: 1 unless it wraps.
- `protected virtual int LineStart(int paragraph, int line)`: Where a line starts, as an index in its paragraph's text: 0 for the first line.
- `protected virtual string? ObjectText(int index)`: The alternative text a screen reader reads for an inline object. Its entire name occupies one position in the document. The default leaves the original character in the line.
- `void Invalidate()`: Tells the semantic tree that the lines changed in a way it cannot see: the text, the view, the annotations, or where lines are drawn, without a layout of the node. Does nothing while no assistive technology is attached.


## SemanticsBuilder

`sealed class SemanticsBuilder`

Describes one element of the semantic tree: what a behaviour (`ISemanticBehaviour.Describe`), a built-in node, or an application's `.Semantics(...)` callback says the element is. Each call sets one value and returns the builder.

**Constructors**

None that is public or protected.

**Properties**

- `Node Node { get; }`: The node being described.
- `SemanticRole CurrentRole { get; }`: The role set so far.
- `string? CurrentName { get; }`: The name set so far, if any.
- `string? CurrentValue { get; }`: The text value set so far, if any. A field decorator can add units to the value the editor exposes.

**Methods**

- `SemanticsBuilder Actions(SemanticActions actions)`: Adds actions the element supports; `ISemanticBehaviour.Perform` (or the built-in routing) carries them out.
- `SemanticsBuilder ActiveDescendant(Node? descendant)`: The descendant that is active while this element keeps focus (a list's current item, a menu's highlighted item).
- `SemanticsBuilder Busy(bool busy = true)`: Marks the element as busy: its content is being updated.
- `SemanticsBuilder Cell(int row, int column, int rowSpan = 1, int columnSpan = 1)`: Sets a cell's position in its table (from 0) and its span.
- `SemanticsBuilder Controls(Node? controlled)`: The element controls another (a tab its panel, a combo box its list).
- `SemanticsBuilder Current(SemanticCurrent? current)`: Says that the element is the current one among related elements, and of which kind (a breadcrumb's last page, a calendar's today); `null` takes it back. A selected item is selected, not current.
- `SemanticsBuilder CustomAction(int id, string name)`: Offers an action under a name besides the element's standard ones ("Delete", "Archive", "Reply"): what a swipe, a context menu or a button that shows on hover does for a pointer user. The identifier, 0 or more, comes back in `SemanticActionRequest.CustomAction` to the `ISemanticBehaviour.Perform` (or `Node.PerformSemanticAction`) of the describer that offered it; an action offered again with the same identifier replaces the earlier one. Actions are described like any value, so a control offers those its state allows.
- `SemanticsBuilder DefaultName(string? name)`: Sets the name the element has when nothing else names it: a control's own name for itself, which gives way to a name and to a label (`SemanticsBuilder.LabelledBy`) alike, the application's included, whichever is set first.
- `SemanticsBuilder DescribedBy(Node? description)`: The element is described by another's text.
- `SemanticsBuilder Description(string? description)`: Sets the description: more about the element, read after its name and role.
- `SemanticsBuilder Details(Node? details)`: Another element gives details about this one.
- `SemanticsBuilder Disabled(bool disabled = true)`: Marks the element disabled: it is shown but does not react. The framework sets it for disabled nodes.
- `SemanticsBuilder ErrorMessage(Node? message)`: Another element shows the error of this one's value.
- `SemanticsBuilder Expanded(bool expanded)`: Sets whether the element is expanded (an expander, a tree item, a combo box).
- `SemanticsBuilder FlowsTo(Node? next)`: Reading goes on at another element after this one, where reading order is not the tree's.
- `SemanticsBuilder HasPopup(PopupKind kind)`: Says that the element opens a popup of a kind.
- `SemanticsBuilder Hidden(bool hidden = true)`: Flags the element as hidden: it stays in the semantic tree, and assistive technologies skip it and its content. To leave a node out of the tree altogether, as decoration is, use `.AccessibilityHidden()` instead.
- `SemanticsBuilder Invalid(bool invalid = true)`: Marks a field's value as invalid.
- `SemanticsBuilder KeyboardShortcut(string? shortcut)`: Sets the keyboard shortcut that activates the element, as text ("Ctrl+S").
- `SemanticsBuilder LabelledBy(Node? label)`: The element is named by another's text (a label next to a field). Its own name, if set, wins.
- `SemanticsBuilder Language(string? language)`: Sets the language of the element's name, value and description, as a BCP 47 tag: for an item (`Accessibility.SemanticItems`) or a control whose text is in another language than `.Language(...)` states for its node, which is the default.
- `SemanticsBuilder Level(int level)`: Sets a heading's level (1 to 6), or a tree item's depth (1 for top-level items).
- `SemanticsBuilder LiveRegion(LiveRegion live, bool atomic = false)`: Makes changes of the element announced while focus is elsewhere.
- `SemanticsBuilder Modal(bool modal = true)`: Marks the element as modal: while it is shown, nothing outside it can be used (a dialog).
- `SemanticsBuilder Multiselectable(bool multiselectable = true)`: Marks a list or grid as allowing several selected items.
- `SemanticsBuilder Name(string? name)`: Sets the name: what a screen reader says the element is ("Save", "Volume"). Without one, buttons, check boxes, links, tabs and menu items take their text content.
- `SemanticsBuilder NoRange()`: Removes a numeric value set before (an indeterminate progress bar has none).
- `SemanticsBuilder NotToggled()`: Removes a checked state set before: for a control built on a toggling behaviour that is not a toggle (an expander's header).
- `SemanticsBuilder Orientation(Orientation orientation)`: Sets the axis of a slider, scroll bar, list, splitter or tool bar.
- `SemanticsBuilder Placeholder(string? placeholder)`: Sets the hint a text field shows while it is empty.
- `SemanticsBuilder PositionInSet(int position, int size)`: Sets where the element is in its set (a list item's, a tab's, a radio button's), counting from 1, and how large the set is. For a virtualised list this is the item's index in the whole list, not among the items that exist.
- `SemanticsBuilder Range(double value, double minimum, double maximum, double step = double.NaN, double jump = double.NaN)`: Sets a numeric value in a range (a slider's, a progress bar's), with its limits and steps. Pass `Double.NaN` for anything that does not apply. A value that an assistive technology may change also needs the `SemanticActions.SetValue`, `SemanticActions.Increment` and `SemanticActions.Decrement` actions.
- `SemanticsBuilder ReadOnly(bool readOnly = true)`: Marks the element's value read-only.
- `SemanticsBuilder Relation(SemanticRelation relation, params scoped ReadOnlySpan<Node> targets)`: Relates the element to others, replacing what an earlier describer set for the same relation; no targets remove it. A target that is not an element is related through the first element inside it. `SemanticRelation.ErrorMessage` and `SemanticRelation.ActiveDescendant` take one target.
- `SemanticsBuilder RemoveActions(SemanticActions actions)`: Removes actions set before.
- `SemanticsBuilder RemoveCustomAction(int id)`: Removes a custom action offered before.
- `SemanticsBuilder Required(bool required = true)`: Marks a field as one that must be filled in.
- `SemanticsBuilder Role(SemanticRole role)`: Sets the role.
- `SemanticsBuilder RoleDescription(string? description)`: Sets what a screen reader calls the role instead of its usual name ("toggle switch" for a button that toggles).
- `SemanticsBuilder RowIndex(int row)`: Sets a row's index in its table (from 0, among all rows of a virtualised table).
- `SemanticsBuilder Scroll(double x, double maxX, double y, double maxY)`: Sets a scroll container's offsets and their largest values, in logical pixels; `Double.NaN` for an axis that does not scroll.
- `SemanticsBuilder Selected(bool selected)`: Sets whether the element is selected (a radio button, a tab, a list option).
- `SemanticsBuilder Sort(SortDirection? direction)`: Says how a column header's or row header's column or row is sorted; `null` takes it back.
- `SemanticsBuilder StateDescription(string? description)`: Sets text that describes the element's state, read instead of the platform's wording for it.
- `SemanticsBuilder TableSize(int rows, int columns)`: Sets a table's or grid's size in rows and columns (all of them, for a virtualised one); -1 for unknown.
- `SemanticsBuilder TextDirection(bool rightToLeft)`: Sets the direction text in the element runs in.
- `SemanticsBuilder TextSelection(int anchor, int focus)`: Sets the selected range of the element's text, in UTF-16 offsets: the anchor stays when it is extended, the focus is where the caret is.
- `SemanticsBuilder Toggled(bool? state)`: Sets whether the element is checked: `true`, `false`, or `null` for mixed.
- `SemanticsBuilder Url(string? url)`: Sets the address a link goes to.
- `SemanticsBuilder Value(string? value)`: Sets the value as text: a text field's text, a label's text, or the text of a range's value ("50 %").
- `SemanticsBuilder Visited(bool visited = true)`: Marks a link as visited.


## SortDirection

`enum SortDirection : byte`

How a column or row is sorted (ARIA's `aria-sort`).

**Fields**

- `Ascending = 0`: From the smallest to the largest.
- `Descending = 1`: From the largest to the smallest.
- `Other = 2`: In an order that is neither.


## TextAnnotation

`readonly struct TextAnnotation : IEquatable<TextAnnotation>`

Something said about a range of the text a node exposes through `Accessibility.SemanticText`: a spelling or grammar error, a search match, a suggestion, or a diagnostic with its message. An editor gives the annotations of each exposed paragraph (`SemanticText.GetAnnotations`).

**Constructors**

- `TextAnnotation(int start, int end, TextAnnotationKind kind, string? note = null)`: Creates an annotation.

**Properties**

- `TextAnnotationKind Kind { get; }`: What the annotation says about the range.
- `int End { get; }`: The index after the range's last character.
- `int Start { get; }`: The index of the range's first character in the whole text.
- `string? Note { get; }`: What is said in words (a diagnostic's message, a suggested replacement), or `null`.

**Methods**

- `bool Equals(TextAnnotation other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextAnnotation left, TextAnnotation right)`: Whether two annotations differ.
- `static bool operator ==(TextAnnotation left, TextAnnotation right)`: Whether two annotations are the same.


## TextAnnotationKind

`enum TextAnnotationKind : byte`

What a `Accessibility.TextAnnotation` says about its range of text.

**Fields**

- `Error = 4`: A problem that stops the text from being valid: a compiler's or a validator's error.
- `GrammarError = 1`: A grammar error.
- `Information = 6`: A remark about the text: a hint, a message.
- `SearchMatch = 2`: A match of the search in progress (a find bar's).
- `SpellingError = 0`: A word the spelling checker does not know.
- `Suggestion = 3`: A change that is proposed and not yet made (a completion shown in place, a reviewer's suggestion).
- `Warning = 5`: A problem that does not: a warning.


## TextLayoutSemanticText

`abstract class TextLayoutSemanticText : SemanticText`

The `Accessibility.SemanticText` of text laid out by a `Typography.TextLayout`: its lines, their bounds and the place of each character, read from the layout. An editor that lays its text out with a `Typography.TextLayout` derives from it and says which layout and where it is drawn; the core's text boxes and selectable text do.

**Constructors**

- `protected TextLayoutSemanticText()`

**Properties**

- `protected abstract TextLayout? Layout { get; }`: The laid-out text, or `null` before the first layout.
- `protected override (int First, int Last) ExposedParagraphs { get; }`: (Inherited documentation.)
- `protected virtual Point Origin { get; }`: Where the layout's origin is in the node's own coordinates: the node's padding, less how far the node has scrolled its text. The node's top-left corner by default.
- `sealed override TextSource? Source { get; }`: (Inherited documentation.)

**Methods**

- `protected sealed override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end)`: (Inherited documentation.)
- `protected sealed override Rect LineBounds(int paragraph, int line)`: (Inherited documentation.)
- `protected sealed override bool IsRightToLeft(int paragraph)`: (Inherited documentation.)
- `protected sealed override int LineCount(int paragraph)`: (Inherited documentation.)
- `protected sealed override int LineStart(int paragraph, int line)`: (Inherited documentation.)


## TimeoutContent

`[Flags] enum TimeoutContent : byte`

What a message that goes away by itself shows, for `AppWindow.RecommendedTimeout`: a user who needs longer to read or to act asks the system for it, and a message with controls may need longer than one of text.

**Fields**

- `Controls = 4`: Controls to act on, such as a snack bar's action.
- `Icons = 1`: Icons or images.
- `None = 0`: Nothing in particular.
- `Text = 2`: Text to read.
