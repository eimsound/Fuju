# Accessibility

This page explains what screen readers and other assistive technologies see of a Fuju application, how keyboard
users move through it, and how to describe a control you draw yourself. Read [Controls](controls/README.md) and
[Styling and themes](styling.md) first; testing it uses [Fuju.Testing](testing.md).

## What every application gets

An assistive technology (a screen reader such as VoiceOver or Narrator, voice control, switch access) does not see
pixels. It reads a tree of elements, each with a **role** (button, check box, slider), a **name** ("Save"), **states**
(checked, expanded, disabled) and a **value**, and it asks elements to perform **actions** (click, increment, focus,
scroll). Fuju keeps that tree for every window, derived from the nodes, and hands it to the system: through
[AccessKit](https://github.com/AccessKit/accesskit), the library that translates it into each system's own interface,
everywhere but in the browser, where Fuju mirrors it into the page itself.

| System | Interface | Default |
|---|---|---|
| macOS | the NSAccessibility protocol of the window's view | On. |
| Windows | UI Automation (answering `WM_GETOBJECT`) | On. |
| Linux | AT-SPI over D-Bus | On (`FUJU_LINUX_ACCESSIBILITY=0` turns it off). AccessKit's adapter is created only when AT-SPI reports an assistive technology on (`org.a11y.Status.IsEnabled`), so an ordinary session pays no thread or bus connection for it. |
| Web | A visually hidden copy of the tree in the page's DOM, with the HTML elements and ARIA roles and states the browser exposes to assistive technologies; the browser's focus follows the focused element | On. |
| Android | TalkBack and the other accessibility services, through an `AccessibilityNodeProvider` on the window's view | On. |
| iOS | VoiceOver, through the accessibility elements of the window's view. VoiceOver moves no keyboard focus, so no element offers a focus action there | On. |

The built-in controls describe themselves; an application that uses them writes little for accessibility. Here only
`.Heading` is:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#built-in -->
```csharp
// Only .Heading is about accessibility: the controls describe themselves.
protected override Node Build() =>
    Column(
        Text("Settings").Heading(1),
        CheckBox("Notifications", () => Notifications, v => Notifications = v),
        Button("Save", () => Saves++)
    ).Gap(8);
```
<!-- endsnippet -->

A screen reader finds here a heading "Settings" of level 1, a check box "Notifications" that is not checked, and a
button "Save"; pressing the button through the screen reader runs the same click handler as the mouse. In detail:

- **Roles** come from what a node is: a `Button` or anything `.Clickable` is a button, `.Checkable` a check box,
  `.Adjustable` (and `Slider`) a slider, `.Selectable` a radio button, `Text` a label, a scroll container a scroll
  view, a lazy `List` a list, a text field a text input. Plain layout containers (`Row`, `Column`, `Stack`) are not
  elements: what is inside them belongs to the nearest element above.
- **Collections** say whether they select. A `ListView` or `GridView` that selects is a list box whose items are
  options, selected or not (and the list box takes several when its selection mode does); one with
  `SelectionMode.None` is a list of items that have no selected state. A `TableView` is a grid: a row of column
  headers, then rows of cells, where a selected row's cells are selected too, which is where Narrator reads it. A
  `TreeView` is a tree of items with their level, expanded state and selection. A `NavigationView`'s pane is a list
  box of its pages, or a tree when some have children, and at the top a row of tabs. A `PagerControl`'s numbered
  buttons are a radio group whose checked button is the current page, at its place among all the pages. A
  `CalendarView` is a grid: a header row of the days of the week, then a row per week of day cells, selected or not.
  A grid view's tiles, a navigation view's items (and its footer's), a pager's pages and a calendar's cells are each
  one `Tab` stop, with the arrow keys moving between them, as their roles promise (and from a navigation view's last
  item on to its footer's).

- **Names** of buttons, check boxes, radio buttons, links, tabs, menu items, list options, headings and table cells
  come from the text inside them, which is then not read a second time; a switch's comes from its header or
  `.AccessibleName`. Tree items, list items and column headers are named by their text the same way.
- A text field that is part of a control (a number box's) and has no name of its own is named
  as the control is, by its `.AccessibleName` or `.LabelledBy`: the field takes the focus and the typing, and the
  name goes on the control's node.
- **States** follow the controls' state as it changes: checked, selected, expanded, disabled, read-only. A disabled
  control is reported disabled and performs no action.
- **Actions** take the same code paths as the pointer and the keyboard: a click is the click handler, increment is the
  arrow key a slider takes, focus is `Node.Focus()`, scrolling scrolls the nearest scroll container.
- Lists, tables and trees report each item's position in the whole data source (item 40 of 2,000), even for a
  virtualised list that has made only the items on screen.
- Text fields expose their text, the caret and the selection, with the line, character and word positions screen
  readers use to move through text.
- Text in a selection area (or `.Selectable()` text) exposes its lines and its own part of the selection, and a
  selection area has a "Copy" action.
- The content of menus, flyouts and other popups is part of the window's tree, at the control that opened them.
  While it is open, a combo box, a date or time picker, an auto-suggest box, a `.Flyout` target, a `.MenuFlyout`
  target (a drop-down button, a split button's menu part, a menu bar's item) and a submenu item name their popup as
  the element they control.
  A button with `.MenuFlyout` is a menu button, collapsed or expanded. A menu's header is not an element of its
  own: the entries it names are a group of the menu named by its text, as ARIA's menus have them. A node with `.ContextMenu` keeps its own role
  and states and offers a "show context menu" action, which opens the menu below it as the menu key does; the
  systems' adapters do not list that action, so a screen reader user opens the menu with the menu key or
  `Shift`+`F10`.
- An annotated scroll bar made for a scroll view or a list view names that view as the element it controls.
- A tooltip is its node's description while it shows, unless it says what the node's name says: an icon button named
  "Back" with the tooltip "Back" is read "Back, button", not "Back, button, Back".
- The node a `ToggleSwitch` returns is the switch, header included: named by its header, or, without one, by
  `.AccessibleName` on it, and its `.TestId` is the switch's. Its "On" and "Off" text is its state description, not
  part of its name; the systems' adapters do not pass a state description on, so a screen reader says the switch's
  own on or off (or checked) state, not custom `onContent` and `offContent` text.

What does not reach every screen reader is listed under [Known issues](#known-issues) below.

The tree is built only when an assistive technology first asks for it (or a test reads it); until then it costs a null
check per change. On the web it is built when the window opens, as the page's mirror needs it. Once built, it follows the same invalidation as layout and painting, and only changed elements are
sent to the system.

### Known issues

Fuju reaches the screen readers of Windows, macOS, Linux, Android and iOS through AccessKit's released adapters
(the version is pinned in `native/fetch.sh`). Some of what an application describes does not get through them yet: a
screen reader there does not say it. Every control stays usable, since the role, the name, the value, the states
(toggled, selected, expanded, disabled), focus, live regions and text reach every system; what is missing is extra
information some users rely on. The web page's mirror and Fuju.Testing get all of it. The numbers are AccessKit's
issues (`https://github.com/AccessKit/accesskit/issues/<number>`); when a released AccessKit fixes one, Fuju moves
to that version, with no change to an application.

| What | Not heard on | Upstream issue |
|---|---|---|
| The description, and with it the text of a described-by relation, an error message, the state description, the current item and the sort direction | Android (its adapter reads no description) | — |
| The role description (`.RoleDescription`, a toggle switch's "toggle switch") | Android, iOS | — |
| The invalid state as a state (Fuju says "Invalid entry", or the error message, in the description instead) | every system | #858 |
| The current item as a state (Fuju says "Current page" and the like in the description instead) | macOS, Linux, iOS (Windows receives it); Android | #865 |
| The sort direction as a state (Fuju says "Sorted ascending" in the description instead) | macOS, Linux, iOS (Windows receives it); Android | — |
| The label and description relations themselves (their text arrives, the link to the element does not) | Windows, Linux | #882 |
| The language of text (`.Language`, `Window.Language`) | Android; macOS and Linux outside text read line by line (a text field's, an editor's, selectable text's) | — |
| Details, flows to | every system | — |
| Controls | Android, iOS | — |
| Custom actions (`.AccessibleAction`) | every system | #846 |
| Moving through a table or grid by row and column, and its counts and a cell's position | every system | #10, #29, #31, #871 |
| Heading and tree levels | macOS, Linux, Android, iOS | — |
| The position and size of a set ("3 of 5") | macOS, Android, iOS | — |
| The keyboard shortcut (`.KeyboardShortcut`, a menu item's accelerator); the web page says it (`aria-keyshortcuts`) | every system | #867 |
| Annotations on an editor's text: no adapter reads the four AccessKit has a flag for (spelling and grammar errors, search matches, suggestions), and AccessKit has no place for a diagnostic or for an annotation's note. On the web page they are a list beside the field | every system | #847 (spelling and grammar errors); none for the others |
| A check box's or switch's change of state, announced as it happens | Android | #861 |
| The "show context menu" action: open a context menu with the menu key or `Shift`+`F10` | every system | — |

And two that are not missing information but get it slightly wrong:

- On macOS a scroll view has no role VoiceOver names, and a table's or calendar's rows and cells carry no selected
  state (VoiceOver finds the selection in a list box, not in a grid).
- On Windows every grid cell offers selection to Narrator, even in a table that selects nothing.

So that every user can use a control: offer a custom action another way too (a keyboard shortcut, a context menu, a
button); make a table make sense read row by row; and on Android put what matters in the name or the value, not the
description. The architecture's [What reaches each system](../architecture/accessibility.md#what-reaches-each-system)
gives the whole table and the sources.

### Knowing that something reads the window

`AppWindow.HasAssistiveTechnology` says whether an assistive technology reads the window. It is tracked: a binding that
reads it runs again when it changes. Use it for what the tree cannot do by itself, such as leaving controls on screen
that otherwise show only while the pointer is over a drawing:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/AssistiveTechnology.cs#component -->
```csharp
public sealed partial class Drawing : Component
{
    [State] public partial bool PointerOver { get; set; }

    protected override Node Build() =>
        Column(
            Column().Grow(), // The drawing.
            Show(() => PointerOver || AppWindow.Current.HasAssistiveTechnology,
                () => Row(Button("Undo", () => { }), Button("Export", () => { })).Gap(8).TestId("tools"))
        ).OnHoverChanged(over => PointerOver = over);
}
```
<!-- endsnippet -->

| System | Becomes `true` | Goes back to `false` |
|---|---|---|
| macOS, Windows, Android, iOS | When an assistive technology first asks the window for its elements. | When the window closes; macOS and Windows do not say that it has gone. |
| Linux | The same, while AT-SPI reports an assistive technology on. | When AT-SPI reports it off. |
| Web | Never: a browser does not tell a page, by design. | It is always `false`. |

It says that something reads the window, not what: test tools and password managers use the same interfaces. It is always
`false` with `FujuAccessibility` set to `false`. Because it cannot be known everywhere, the interface must work for a
screen reader without it; here the tools would better be reachable with the keyboard too.

In a test, `ui.HasAssistiveTechnology = true` attaches one and `false` takes it away. Reading `ui.Accessibility` does not
count as one.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/AssistiveTechnology.cs#test -->
```csharp
[TestClass]
public sealed class DrawingTests
{
    [TestMethod]
    public void TheToolsStayForAScreenReader()
    {
        using var ui = UITest.Mount(() => new Drawing());
        ui.Expect("tools").IsAbsent();

        ui.HasAssistiveTechnology = true;
        ui.Expect("tools").IsVisible();
    }
}
```
<!-- endsnippet -->

### Turning it off

Accessibility is part of every application by default. An application that must not be accessible (a kiosk, a game) can leave it out:

```xml
<PropertyGroup>
  <FujuAccessibility>false</FujuAccessibility>
</PropertyGroup>
```

Then the semantic tree, AccessKit and the adapters are not in the binary at all, the accessibility modifiers below do
nothing, and assistive technologies see an empty window.

## Keyboard access and focus

`Tab` and `Shift+Tab` move focus between the controls that take it; `Space` toggles a focused check box and `Space`
or `Enter` presses a focused button; the arrow keys step a slider (and anything `.Adjustable`). Each control's page in
[Controls](controls/README.md) lists its keys. Focus moves
in tree order by default, which is the reading order of the layout; in a right-to-left layout the same order
runs from right to left on screen.

`.FocusOrder(n)` reorders the `Tab` stops inside their focus scope: stops are sorted by this number (0 by default),
and stops with the same number keep their tree order.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Keyboard.cs#focus-order -->
```csharp
// Tab visits Save before Cancel, though Cancel comes first in the row.
public static Node Buttons() =>
    Row(
        Button("Cancel", () => { }).FocusOrder(2),
        Button("Save", () => { }).FocusOrder(1)
    ).Gap(8);
```
<!-- endsnippet -->

`.FocusScope()` groups the controls inside a node: `Tab` visits all of them before moving on, and their focus orders
are compared only with each other. `.FocusScope(contain: true)` keeps `Tab` inside once focus is there, wrapping at
the ends, and limits window-wide keyboard shortcuts to those inside, as a modal dialog needs. `ContentDialog` does
this already.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Keyboard.cs#focus-scope -->
```csharp
// While focus is inside, Tab goes round the dialog's fields and never leaves it.
public static Node Dialog() =>
    Column(
        TextField().TestId("name"),
        Button("OK", () => { })
    ).FocusScope(contain: true);
```
<!-- endsnippet -->

Other focus modifiers: `.Focusable(false)` takes a node out of focus altogether; `.TabStop(false)` keeps it focusable
by click and by its control's arrow keys but skips it on `Tab` (a radio group makes only its selected button a stop
this way); `.OnFocusChanged(...)` is called when the node gains or loses focus.

**Focus from code.** `node.Focus()` gives focus as the program: it is shown as keyboard focus if the keyboard was used
last, and scrolled into view. `node.Focus(origin, preventScroll)` says where it comes from, as the core's own focus
does, which decides both:

| Origin | Shown as keyboard focus | Scrolled into view |
|---|---|---|
| `FocusOrigin.Program` | if the keyboard was used last | unless `preventScroll` |
| `FocusOrigin.Pointer` | never | never |
| `FocusOrigin.Keyboard` | always | unless `preventScroll` |

A control that takes focus as it is pressed gives `Pointer`, so the page does not move under the pointer and a click
does not become a drag. One that moves focus among its parts with the arrow keys gives `Keyboard`. Focus given back
where the user already is, such as an editor's when a find bar over it closes, passes `preventScroll: true`, as the
web's `focus({ preventScroll: true })` does.

**Focus visible.** The built-in controls draw Fluent's focus visual, a two-colour ring, when focus arrived by
keyboard, and not when the control was clicked. A control of your own gets it with a `FocusVisible` state style:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Keyboard.cs#focus-visible -->
```csharp
// A control of your own: a focus visual when focus arrived by keyboard, not when it was clicked.
public static Node Tile(string title) =>
    Stack(Text(title))
        .Padding(12)
        .Clickable(() => { })
        .FocusVisible(s => s.FocusVisual());
```
<!-- endsnippet -->

## Describing your own control

A control drawn from scratch, out of icons, shapes and layout, is described with modifiers. Start from a behaviour
modifier, which gives the role, the states and the actions (`.Clickable`, `.Checkable`, `.Selectable`,
`.Adjustable`), and add a name if the control has no text:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#own-control -->
```csharp
// A control drawn from scratch: clickable makes it a button; it still needs a name, because it has no text.
protected override Node Build() =>
    Stack(Icon(() => Playing ? FluentIcons.Pause20Filled : FluentIcons.Play20Filled).Width(20).Height(20))
        .Padding(6)
        .Clickable(() => Playing = !Playing)
        .AccessibleName(() => Playing ? "Pause" : "Play");
```
<!-- endsnippet -->

The icon inside is not read; the button's name is "Play" or "Pause", following the state: `.AccessibleName`,
`.AccessibleDescription` and `.AccessibilityHidden` also take a tracked function.

### Role, name, description

| Modifier | Says |
|---|---|
| `.AccessibleName(name)` | the name a screen reader says, instead of the text inside. A node with a name and no other role becomes a group. |
| `.AccessibleDescription(text)` | more about the node, read after its name and role ("Ctrl+S"). |
| `.LabelledBy(label)` | the node is named by another node's text: a field by the label beside it. `.AccessibleName` wins over it. |
| `.DescribedBy(node)` | the node is described by another node's text: a hint under a field. |
| `.Role(role)` | what the node is, overriding what its behaviour or type would make it (`SemanticRole` has about 70 roles: `Toolbar`, `Tab`, `Dialog`, `Status` ...). |
| `.Heading(level)` | a heading from 1 to 6; screen reader users jump between headings. |
| `.AccessibilityHidden()` | hides the node and everything in it: for decoration, or for content that is said another way. It is still drawn and still reacts. |
| `.LiveRegion()` | changes of the node's text are read even while the user is elsewhere (a status line, a count of results). `LiveRegion.Assertive` interrupts; keep it for what is urgent. |
| `.Controls(node)` | a relation: a tab controls its panel. `.Controls`, `.LabelledBy` and `.DescribedBy` take several nodes, in order. What a node contains, and the popup it opens, need no relation: they are where they are built. |
| `.Details(node)`, `.ErrorMessage(node)`, `.FlowsTo(node)` | where more about the node is, the message that says why its value is invalid (read while it is), and what to read next when that is not what follows in the tree. |
| `.AccessibleCurrent(current)` | the item a set of links or tabs is at: the page, step, location, date or time (`SemanticCurrent`), as a breadcrumb's last link is the current page. |
| `.Role(SemanticRole.Navigation)` and the other landmarks | a part of the window a screen reader jumps to: `Banner`, `Main`, `Navigation`, `Complementary`, `ContentInfo`, `Search`, `Form`, `Region`. Two landmarks of one kind need different names. |

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#label -->
```csharp
public static Node EmailField()
{
    TextNode label = Text("Email");
    return Column(label, TextField().LabelledBy(label)).Gap(4);
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#role -->
```csharp
public static Node Toolbar() =>
    Row(Button("Bold", () => { }), Button("Italic", () => { }))
        .Role(SemanticRole.Toolbar)
        .AccessibleName("Formatting");
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#hidden -->
```csharp
// The tick is decoration: without AccessibilityHidden it would be a label of its own, read before "Saved".
public static Node SavedNotice() =>
    Row(Text("\u2713").AccessibilityHidden(), Text("Saved")).Gap(4);
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#live -->
```csharp
public static Node Status(Func<string> status) => Text(status).LiveRegion();
```
<!-- endsnippet -->

To say something that is not the text of a node ("Saved"), `AppWindow.Announce(message)` hands it to the screen
reader without moving focus: `Button("Save", () => AppWindow.Current.Announce("Saved"))`. `AppWindow.Current` is
the window of whatever code is running, a click handler's included (see
[Reaching the window](windows.md#reaching-the-window-appwindow)). For text that is on screen anyway, a live region
is the simpler way.

A message that goes away by itself (a snack bar, a toast) should stay as long as the user asks the system for:
`AppWindow.RecommendedTimeout(TimeSpan.FromSeconds(4), TimeoutContent.Text | TimeoutContent.Controls)` returns the
user's accessibility timeout where it is longer than the time given. Android 10 and later answer by what the message
shows ("Time to take action" for one with controls); Windows gives "Dismiss notifications after"; on the other systems
it returns the time given.

### Values and states

`.Semantics(s => ...)` describes what the other modifiers do not cover. It runs after the node's behaviour has
described it, overrides what it sets, and runs again when state it read changes. `CurrentRole`, `CurrentName`
and `CurrentValue` give you what has been set so far. To add units to a field, use its `CurrentValue` when
present. It already includes display formatting and the names of inline objects. A password has no value to read.
Here a row of star icons is, to a screen reader, a slider from 0 to 5 that says "3 of 5 stars":

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#semantics -->
```csharp
// Five stars drawn as icons; to a screen reader, one slider from 0 to 5.
protected override Node Build() =>
    Row(Stars1To5())
        .Adjustable(() => Stars, v => Stars = (int)v, minimum: 0, maximum: 5, smallChange: 1)
        .AccessibleName("Rating")
        .Semantics(s => s.Value($"{Stars} of 5 stars"));
```
<!-- endsnippet -->

The builder `s` sets a value text (`Value`), a numeric range (`Range`), checked, selected and expanded states,
read-only, required and invalid, a position in a set (`PositionInSet(3, 10)`), a role description, a keyboard
shortcut and more; its XML documentation lists them. A describer must only read state, never write it.

`.Semantics(s => ...)` describes; it does not act. An action that an assistive technology asks for is carried out by
the node's behaviour, so a control whose value can change should use the behaviour modifier that changes it
(`.Adjustable` above handles increment, decrement and set value) rather than only announce actions with
`s.Actions(...)`.

### A behaviour of your own

When no behaviour modifier fits, attach an object of your own that implements `ISemanticBehaviour` with
`.Semantics(behaviour)`. Its `Describe` runs where a built-in behaviour's would, after the node's type and before the
other accessibility modifiers (so `.AccessibleName` still wins), and is tracked like a binding. Its `Perform` is asked
first for every request an assistive technology makes; return `false` for those it leaves to the node (a click goes to
the click handler, focus to the node).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Behaviour.cs#behaviour -->
```csharp
// A dial drawn on a canvas. To a screen reader it is a slider: the behaviour object describes it and carries out
// increment and decrement, through the same state the pointer changes.
public sealed partial class Dial : Component, ISemanticBehaviour
{
    [State] public partial int Level { get; set; } = 5;

    protected override Node Build() =>
        Canvas(c => c.FillCircle(new Point(c.Size.Width / 2, c.Size.Height / 2), 4 + Level * 2, c.Resolve(FluentColors.AccentFillColorDefault)))
            .Width(48).Height(48)
            .OnPointerPressed(e => Level = Math.Min(10, Level + 1))
            .Semantics(this)
            .AccessibleName("Volume");

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
        semantics.Role(SemanticRole.Slider).Range(Level, 0, 10, 1).Actions(SemanticActions.Increment | SemanticActions.Decrement);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.Increment:
                Level = Math.Min(10, Level + 1);
                return true;
            case SemanticAction.Decrement:
                Level = Math.Max(0, Level - 1);
                return true;
            default:
                return false; // Everything else goes to the node's own handling.
        }
    }
}
```
<!-- endsnippet -->

A node has one such object; attaching another replaces it. It is separate from the control behaviour a built-in
modifier attaches and from what tooltips and menus add, which all describe the node too: the control's behaviour
first, then the tooltip, flyout or menu in the order attached, then yours, each overriding a value the ones before
set.

### Actions

`.AccessibleAction(name, action)` offers an action under a name besides the click: what a context menu or a swipe
would do for a pointer user. Screen readers list such actions on the element.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#action -->
```csharp
// A row that opens on click, and offers "Delete" to a screen reader as a pointer user's context menu would.
protected override Node Build() =>
    Row(Text("Lunch on Friday?"))
        .Clickable(() => { })
        .AccessibleAction("Delete", () => Deleted = true);
```
<!-- endsnippet -->

### Images and icons

An image or an icon is decoration until you name it: an unnamed `Image` or `Icon` is left out of the semantic tree,
as a node under `.AccessibilityHidden()` is. Name it when it carries meaning that no text around it gives:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#images -->
```csharp
public static Node Header() =>
    Row(
        Image("logo.png").Width(32).AccessibleName("Contoso"), // says something: named
        Image("divider.png").Width(200)                         // decoration: no name, not in the tree
    );
```
<!-- endsnippet -->

An icon inside a button is read as the button's name, so name the button, not the icon. The names of the Fluent icons
("Dismiss", "Arrow Left") describe the drawing, not what it means where you use it, so Fuju does not use them as
names.

### Things a control draws itself

A control that draws many things on one canvas, or text of its own, describes each of them so that a screen reader
can reach it. It does not need a node for each.

- **Items.** A chart's points, a map's markers or a diagram's shapes are items: an object deriving from
  `SemanticItems`, attached with `.SemanticItems(items)`. It lists the items by keys of its choosing, describes each
  with the same `SemanticsBuilder` a node uses, says where each is in the control's coordinates, and carries out
  actions on them. `FocusedItem` names the item the arrow keys are on. Items follow the control through scrolling and
  transforms, and a control with thousands of things lists those near the view, or groups the rest (a thousand points
  as ten ranges).
- **Text.** An editor, a terminal or a document viewer that lays out and draws its own text exposes it with a
  `SemanticText`, attached with `.SemanticText(text)` or returned from a node type's `SemanticText`. It gives the
  text as a `TextSource`, where each line is, and where each character is across its line. Fuju finds the characters
  and words, sends the lines, and keeps the caret's line exposed. A large document exposes the lines near its view
  (`ExposedParagraphs`), and calls `Invalidate` when it scrolls or edits without a layout. Give the node the role
  `MultilineTextInput` for an editor, or `Document` for text to read. One that lays its text out with a `TextLayout`
  derives from `TextLayoutSemanticText` and gives the layout only. What a checker or a search found on the text is
  given as annotations (`GetAnnotations`): a range, a kind and a note. Until a screen reader hears them (see
  [Known issues](#known-issues)), say a diagnostic in an announcement as well.

Both cost nothing while no assistive technology is attached. [The semantic model](../architecture/accessibility.md)
says what each system makes of them.

## Test identifiers are automation identifiers

`.TestId(id)` identifies a node for `Fuju.Testing` (`ui.FindByTestId("send")`). The same identifier is given to the
system as the element's automation identifier: UI Automation's `AutomationId` on Windows and
`accessibilityIdentifier` on macOS, which is how the systems' UI automation tools (and test tools built on them) find
an element. Screen readers do not read it. A control that is no element itself (a number box, an auto-suggest box, an
expander, a settings expander, a tab view, a split button) gives its identifier to the element that stands for it
(`Node.SemanticStandIn`: a number box's field, an expander's header, a tab view's tab list), so the identifier set on
the control is on the element that carries the control's state; once such a control is an element itself (given a
name or a role), the identifier is on its own element.

On Linux, AccessKit's adapter gives it as the AT-SPI accessible id; on the web, the page's mirror carries it as the
element's `data-testid` attribute.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/Describing.cs#test-id -->
```csharp
// Found by tests and by the system's UI automation tools (not read by screen readers).
public static Node Send() => Button("Send", () => { }).TestId("send");
```
<!-- endsnippet -->

## Testing accessibility

`Fuju.Testing` reads the semantic tree without a screen reader attached. `ui.Accessibility` is the window's tree as a
snapshot of `AccessibleElement`s (role, name, value, states, actions, bounds, children, the relations
`LabelledBy`, `DescribedBy` and `Controls`, the position in a set, `IsMultiselectable`, and a table's or grid's
`RowCount`, `ColumnCount`, `RowIndex` and `ColumnIndex`);
`ui.FindAccessible(role, name)` finds the one element with a role and name; `ui.AccessibleElementOf(node)` finds a
node's element, or for a control that is no element itself the element of its stand-in;
`ui.PerformAccessibilityAction(element, action)` asks an element to act, as a screen reader would, and runs until
idle; `ui.PerformAccessibilityAction(element, "Delete")` performs a custom action by its name. `element.Related(relation)`
gives the targets of any relation, `CustomActions`, `Current` and `Sort` the rest, and a control's items and text lines
are elements like any other. Tests of an application's behaviour read the same tree through expectations
(`ui.Expect("notifications").IsChecked()`, `ui.Audit()`), which work alike for every control; see
[Testing](testing.md#expectations). The tree itself is for what only it shows: relations, actions, positions in a set.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Accessibility/AccessibilityTests.cs#test -->
```csharp
[TestClass]
public sealed class SettingsAccessibilityTests
{
    [TestMethod]
    public void AScreenReaderCanFindAndUseTheControls()
    {
        using var ui = UITest.Mount(() => new Settings());

        AccessibleElement notifications = ui.FindAccessible(SemanticRole.CheckBox, "Notifications");
        Assert.AreEqual(false, notifications.Toggled);

        ui.PerformAccessibilityAction(notifications, SemanticAction.Click);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.CheckBox, "Notifications").Toggled);
        Assert.IsTrue(ui.Find<Settings>().Notifications);
    }
}
```
<!-- endsnippet -->

Five things to know when writing such tests:

- A label's text is its `Value`, not its `Name`; `FindAccessible(SemanticRole.Label, "Email")` finds nothing.
- A field named with `.LabelledBy(label)` has the label's text as its `Name`, as the systems resolve the relation
  (`FindAccessible(SemanticRole.TextInput, "Email")` finds it), and `LabelledBy` is the label's element;
  `.DescribedBy` fills `Description` and `DescribedBy` the same way.
- Unnamed images and icons, nodes under `.AccessibilityHidden()`, hidden nodes and nodes leaving with an exit
  animation are all left out of the snapshot: `AccessibleElementOf` returns `null` for them. `IsHidden` is set only on
  an element a describer flagged with `s.Hidden()`, which keeps it in the tree for assistive technologies to skip.
- Look a control up by the role it has, which is not always the one its look suggests: an item of a `ListView` or
  `GridView` that selects is a `ListBoxOption` (a `ListItem` when it selects nothing), a `NavigationView` item is a
  `ListBoxOption`, a `TreeItem` or, at the top, a `Tab`, a table's or calendar's cell is a `GridCell`, a pager's page
  is a `RadioButton` named by its number, a checkable command in a command bar flyout's menu is a
  `MenuItemCheckBox`, and a `ToggleSwitch` is a `Switch` named by its header or `.AccessibleName`, whatever its "On"
  or "Off" text says.
- `ui.Announcements` lists every message the application announced, in order, with its urgency
  (`new Announcement("Zoom 5", LiveRegion.Polite)`). The tree holds only the latest, as a `Status` element named by
  it whose `Live` is the urgency, and only once the test has read the tree: as with a screen reader, what is said
  before anyone listens is not kept. An element a control marks live (`.LiveRegion(...)`) shows its politeness in
  `Live` too.

A test proves that the tree says what you meant. It does not prove what a screen reader makes of it: listen to your
application with VoiceOver and Narrator.

## High contrast and reduced motion

Fuju reads two of the user's accessibility settings from the system and follows changes to them while it runs:

| System | High contrast | Reduced motion |
|---|---|---|
| macOS | Increase contrast | Reduce motion |
| Windows | a contrast theme (`SPI_GETHIGHCONTRAST`) | Animation effects off (`SPI_GETCLIENTAREAANIMATION`) |
| Linux | the desktop portal's `contrast` setting | GNOME's `enable-animations` off, or KDE's animation speed at 0 |
| Web | the page's `prefers-contrast: more` or `forced-colors: active` | `prefers-reduced-motion: reduce` |
| Android | not read | "Remove animations" (an animator duration scale of 0), read again when the configuration changes |
| iOS | Increase Contrast | Reduce Motion |

With high contrast on, the default theme switches to its high-contrast colours (on Windows, the colours of the
contrast theme; on the web under forced colours, the browser's system colours), and controls drawn with theme tokens follow without code of their own. See
[Styling and themes](styling.md).

With reduced motion, animations jump to their end, and animated images show their first frame. See
[Animation](animation.md).

Next: [Testing](testing.md), [Controls](controls/README.md).
