# Containers

Containers are controls that hold other nodes: scrolling areas, tabs, a split panel with a draggable divider, and an
expander that shows and hides content. This page shows one short example of each and says what each does with its
content. Read [Layout](../layout.md) first: it explains how sizes are given and why a scrolling container needs a
bounded size. Every control with all of its options is shown in the [gallery](../../../samples/Gallery).

## Scrolling

`ScrollView(content)` shows its content through a clipped viewport and scrolls it with the wheel, the trackpad, the
keyboard and its scroll bars. It scrolls only where its own size is limited, so give it `.Grow()` in a column or a fixed
size. The second argument chooses the axes: `ScrollAxes.Vertical` (the default), `Horizontal` or `Both`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Scrolling.cs#scroll -->
```csharp
public sealed class LongPage : Component
{
    protected override Node Build()
    {
        Node end = Text("The end").TestId("end");
        ScrollViewNode scroll = ScrollView(Column(Text("The start"), Spacer().Height(2000), end)).Grow();
        return Column(
            Row(
                Button("Go to the end", () => Scroller.BringIntoView(end)),
                Button("Back to the top", () => scroll.ScrollTo(0, 0, animate: true))
            ).Gap(8),
            scroll
        ).Gap(8).Padding(16);
    }
}
```
<!-- endsnippet -->

To move it from code, keep the `ScrollViewNode` that `ScrollView` returns:

- `ScrollTo(x, y)` and `ScrollBy(dx, dy)` jump; with `animate: true` they glide, over 5 ms per pixel of distance, at
  least 50 ms and at most one second (WinUI's `ScrollPresenter` default). Under reduced motion they jump. Before the
  first layout they set where the content first shows.
- `ScrollIntoView(descendant, alignment)` scrolls this container so that a node inside it is visible.
  `Scroller.BringIntoView(node)` does that for every scrolling container around the node, innermost first, which is what
  you want when the node may be nested in several. `ScrollAlignment.Nearest` (the default) scrolls as little as
  possible; `Start`, `Center` and `End` place the node.
- `ScrollOffset`, `ViewportSize`, `ContentSize` and `MaxScrollOffset` are tracked, so a label can show the position.

`.ScrollOffset(value, onChanged)` binds the offset to state both ways. The first value is where the container opens, a
changed value scrolls it there at once, and every scroll reports the new offset. A value outside the content is
clamped, and the clamped one reported. Without `onChanged` the value only scrolls the container.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Scrolling.cs#scroll-offset -->
```csharp
public sealed partial class Article(Signal<Point> place) : Component
{
    // Opens where the reader left it: the signal lives longer than the page.
    protected override Node Build() =>
        ScrollView(Column(Text("The start"), Spacer().Height(2000), Text("The end")))
            .ScrollOffset(() => place.Value, at => place.Value = at);
}
```
<!-- endsnippet -->

The keyboard works while focus is in the container: the arrows scroll 40 px, `Page Up` and `Page Down` seven eighths of
the viewport, `Home` and `End` to the ends. A wheel notch glides; a trackpad scrolls at once, with the system's momentum.
When a container reaches its edge, the next wheel notch scrolls the container around it.

A container that scrolls along one axis takes that part of a slanting wheel or trackpad movement. Inside a container that
scrolls along the other axis and overflows there, it leaves each event whose angle is nearer that axis (vertical at
exactly 45 degrees) to it whole: a mostly vertical movement over a horizontal carousel scrolls the page around it, and the
small sideways part moves nothing. A container of both axes takes both parts. A trackpad gesture stays with the container
its first movement scrolled until its momentum ends.

### Scrolled only by the program

`.UserScrollEnabled(false)` makes a container one that only code and focus move: a step-by-step form, slides that
change on a timer, a strip kept in step with another. The wheel, the trackpad, a finger or a pen, the scrolling keys
and assistive technologies' scroll actions no longer move it, and it hides its scroll bars. `ScrollTo`, `ScrollBy`,
`ScrollIntoView`, a list's `ScrollToIndex` and focus moving onto a node inside it still scroll it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Scrolling.cs#program-only -->
```csharp
public sealed class Steps : Component
{
    private int _shown;

    protected override Node Build()
    {
        Node[] steps = [Text("Your name").Width(300), Text("Your address").Width(300), Text("Done").Width(300)];
        ScrollViewNode strip = ScrollView(Row(steps), ScrollAxes.Horizontal).UserScrollEnabled(false).Width(300);
        return Column(
            strip,
            Button("Next", () => strip.ScrollIntoView(steps[_shown = Math.Min(_shown + 1, steps.Length - 1)], ScrollAlignment.Start)));
    }
}
```
<!-- endsnippet -->

What the container no longer takes goes on, as if it were not there: a wheel turn over it, or a page key while focus is
in it, scrolls the container around it that scrolls along that axis, and what a container inside it hands on (a wheel
turn at its edge, a pan it chains with `.ChainPan()`) goes past it to that one. Containers inside it still scroll. `.UserScrollEnabled(() => !editing)` follows your state;
turning it off ends a pan, a fling or a wheel's glide in progress, and leaves an animated scroll from code to finish.
A scroll view's zoom (`ZoomMode`) is set apart from it.

### Nested touch scrolling

A finger or pen pans the innermost scrolling container that can move along the drag's axis. Which one is settled as the
drag starts, and that container keeps the drag and its fling to the end: at its edge it bounces, stretches or stops, as
the system has it, and the page around it keeps still. A drag that starts at a list's edge is the page's. A touch
becomes a pan once it has moved as far as the system says a tap may (`ViewConfiguration`'s touch slop on Android, the
desktop's drag threshold on Linux), 8 pixels where the system does not say; `SystemAppearance.TouchSlop` is that distance.

`.ChainPan()` on a container passes the rest on to the one around it instead. If a list has 20 pixels left to
scroll and the finger moves 50, the surrounding page scrolls the other 30 in the same move. Reversing
direction gives the list first use of the movement again. A fling crosses the same boundary. The page passes it on
further only with `.ChainPan()` of its own.

To share the gesture with another control, derive from `Fuju.Input.NestedScrollConnection` and attach it with
`.NestedScroll(connection)` to the scroller or a node around it. Return the part you used on each axis, in
logical pixels, positive to the right and down even in right-to-left layout. Return `default` to observe.

- `OnPreScroll` runs from the outside in. A header can collapse before the list moves.
- `OnPostScroll` runs from the inside out. A pull-to-refresh control can take the distance left at the top
  of a list. Check for `NestedScrollSource.Drag` to ignore a fling and a wheel. On a reversal, give back the pull in
  `OnPreScroll` before letting the list move.
- `OnPreFling` gets the release velocity in logical pixels per second, including zero for a slow release.
  `OnPostFling` gets any speed left at an edge or zero at rest. They follow the same order as the two scroll
  passes. On interruption, `OnCancel` lets the control clear a pull without committing it. Both return at once: a
  half-collapsed app bar settles in `OnPostFling` with the speed left at the list's edge, runs its own animation and
  returns what it took.

On the same node, the first connection attached is the outermost. A connection also chains the containers below and
around it that scroll along the pan's axis, without `.ChainPan()`: the part it is offered is what none of them could use.

A mouse wheel and a trackpad reach the connections too, with `NestedScrollSource.Wheel`, in `OnPostScroll` only: the
content moves first, and the connections on the container and its ancestors, up to the next container scrolling on the
same axis, get what it moved and what it left, in the direction a finger would have moved it. A trackpad delta that
passes the top of a list scrolls the list to the top and hands the rest to an app bar around it in the same event; a
wheel notch's glide offers what it has left when it reaches the edge. A lazy list hands on only what it knows it
cannot scroll: while items before the edge have never been laid out, the step that reaches it is the list's whole. At
the edge itself the whole delta is offered, and an event a connection uses any of goes no further, as one the list
moves by does; one they leave goes on to the container around. The keyboard, scroll bars and calls to `ScrollTo` or
`ScrollBy` stay outside nested scrolling.

### Scroll bars

Scroll bars follow the user's "always show scroll bars" setting, which each system reports
(`SystemAppearance.ScrollBars`, of type `ScrollBarMode`):

| System | Where the user sets it | What Fuju does |
|---|---|---|
| Windows | Settings, Accessibility, Visual effects, "Always show scrollbars" | Off: thin bars over the content that fade out two seconds after scrolling and widen under the pointer. On: full bars over the content, always shown. |
| macOS | System Settings, Appearance, "Show scroll bars" | AppKit resolves the three choices into an overlay or a legacy scroller style. Overlay: bars that fade out. Legacy: full bars beside the content, which take space from the viewport. "Automatically based on mouse or trackpad" changes with the devices connected, and the bars follow. |
| Linux | GNOME Settings, Accessibility, "Always Show Scroll Bars" (read through the desktop portal) | Off: bars that fade out. On: full bars beside the content. Desktops that expose no such setting get bars that fade out. |
| Web, Android, iOS | No setting is read | Bars over the content that fade out. |

An application can override the system for all its windows with `AppTheme.ScrollBars = ScrollBarMode.AlwaysShown` (or
`AlwaysBeside`, or `null` to follow the system again). `.ScrollBars(false)` hides one container's bars; it still
scrolls. `ScrollBarAxes` on the container hides the bar of one axis only.

### The lazy list

`List(source, key, template)` is the scrolling container for long sequences: it creates nodes only for the items in or
near the viewport. It has everything above, plus `ScrollToIndex(index)`, `ScrollToItem(key)`, `IndexOf(key)` and the
tracked `FirstVisibleIndex` and `LastVisibleIndex`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Scrolling.cs#list -->
```csharp
public sealed class Contacts(List<string> names) : Component
{
    protected override Node Build()
    {
        ListNode<string, string> list = List(() => names, name => name, name => Text(name).Padding(8)).Grow();
        return Column(Button("Jump to Zoe", () => list.ScrollToItem("Zoe")), list);
    }
}
```
<!-- endsnippet -->

`ScrollToIndex` and `ScrollToItem` put the item at the start of the viewport, or where a `ScrollAlignment` says. A
position after the alignment, from 0 (the item's start) to 1 (its end), brings a place inside the item into view
instead, which an item longer than the viewport needs: `list.ScrollToItem(key, ScrollAlignment.Center, 0.3f)` puts the
point 30% into the item at the centre. The position runs along the list from the item's start edge, which is the right
one for a horizontal list in right-to-left layout. The item need not have been created: the first frame that shows it
has the place where it was asked for, or as near as the ends of the list allow. If the item changes size after that,
its start stays where it is, not the place.

`.ScrollOffset(value, onChanged)` binds the offset both ways here too, on a hierarchy list, `ListView`, `TreeView`,
`TableView` (both axes), `GridView`, a scroller of your own and, for the text inside its box, `TextArea` and `TextField`
(where the system's own field edits the text, it scrolls it and the binding does nothing):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Scrolling.cs#list-offset -->
```csharp
public sealed partial class Inbox(List<string> subjects, Signal<Point> place) : Component
{
    protected override Node Build() =>
        List(() => subjects, subject => subject, subject => Text(subject).Padding(8))
            .ScrollOffset(() => place.Value, at => place.Value = at);
}
```
<!-- endsnippet -->

A list whose items size themselves counts the ones it has not measured at their average, so its offset is an estimate.
It opens at the first value by the size of the items it finds there: exactly where it was left when they are of one
size, near it when they are not. `.ItemExtent(...)` makes offsets exact. To open at an item whatever changed around it,
keep its key and call `ScrollToItem`.

How it sizes, creates and destroys items is explained in [Layout](../layout.md#the-lazy-list). Inside a selection
area, a selection runs through its items and copies the ones out of view too; see
[Selecting through a lazy list](../text.md#selecting-through-a-lazy-list).

## TabView

`TabView(...)` is a strip of tab headers above the selected tab's content, as in WinUI. Every tab gets the same width,
between 100 and 240 px; when they do not fit, the strip scrolls and shows scroll buttons at its ends. The selected tab
is kept in view.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Settings.cs#tabs -->
```csharp
public sealed class Settings : Component
{
    protected override Node Build() =>
        TabView(
            TabViewItem("General", () => new ClickCounter()),
            TabViewItem("Advanced", () => Text("Advanced settings")));
}

public sealed partial class ClickCounter : Component
{
    [State] public partial int Clicks { get; set; }

    protected override Node Build() =>
        Column(Text(() => $"Clicked {Clicks} times"), Button("Click", () => Clicks++)).Gap(8).Padding(16);
}
```
<!-- endsnippet -->

**Only the selected tab's content exists.** When another tab is selected, the previous tab's whole subtree is
destroyed, with its components and their state; selecting the tab again builds it anew. In the example, clicking
"General" after "Advanced" shows "Clicked 0 times" again. State that must survive a tab switch belongs above the
`TabView`, in the component that builds them.

`TabView(tabs)` keeps its own selection, starting at the first tab; `TabView(() => index, i => index = i, tabs)` binds it to
your state. The strip is one `Tab` stop: the left and right arrows move between headers (mirrored in right-to-left
layout), `Enter` or `Space` selects, `Control`+`Tab` and `Control`+`Shift`+`Tab` select the next and previous tab from
anywhere inside the tabs, and `Control`+`F4` asks to close the selected one, as the middle mouse button does the tab
under it.

`TabViewItem(header, content, onClose)` with an `onClose` shows a close button. As in WinUI, closing does not remove the tab: it
calls you, and you remove the tab from what you build the tabs from. The form above takes a fixed list, so for tabs
that come and go use the keyed form below.

The header is a [content slot](README.md#labels-content-and-icons) and `icon` an icon slot, so a header can hold
anything, a mark for unsaved changes for example. `.ItemContainer(...)` on a tab reaches its header with any modifier: a
context menu, a tooltip, `.Enabled(() => ...)`. The keyboard passes over disabled tabs. As in WinUI, a header that is a
text is also the tab's tooltip; `.ToolTip(...)` on the header replaces it.

These work on both forms:

- `.StripHeader(content)` and `.StripFooter(content)` put content before the tabs and after them. The tabs share the
  width that is left. A footer with `.Grow()` takes all the room behind the tabs, down to its minimum width.
- `.OnAddTab(add)` shows an add button after the last tab, and `.AddButtonVisible(() => ...)` hides it for a while.
- `.TabWidthMode(TabViewWidthMode.SizeToContent)` makes each tab as wide as its header;
  `TabViewWidthMode.Compact` also shows only the icon of the tabs that are not selected.
- `.CloseButtonMode(TabViewCloseButtonMode.OnPointerOver)` shows close buttons only on the selected tab and the one
  under the pointer.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Settings.cs#tab-strip -->
```csharp
public sealed partial class Reports : Component
{
    [State] public partial int Selected { get; set; }
    [State] public partial int Refreshes { get; set; }

    protected override Node Build() =>
        TabView(() => Selected, i => Selected = i,
                TabViewItem("Sales", () => Text("Sales figures"), icon: Glyphs.Search),
                TabViewItem(Slot(() => Row(Text("Stock"), Text("●")).Gap(6), "Stock, modified"), () => Text("Stock levels"))
                    .ItemContainer(c => c.ToolTip("Not saved yet")))
            .TabWidthMode(TabViewWidthMode.SizeToContent)
            .StripHeader(Text("Reports").Padding(12, 0))
            .StripFooter(Row(Button("Refresh", () => Refreshes++)).Justify(Justify.End).Padding(8, 0).Grow());
}
```
<!-- endsnippet -->

### Tabs over your own list

`TabView(items, key, tab, selected, select, move, add)` makes one tab per item of a tracked sequence, matched by key, as
`For` does: when you add, remove or reorder items, the strip follows and the tabs that remain keep their headers.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Documents.cs#keyed-tabs -->
```csharp
public sealed class Document(int id, string name)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
}

public sealed partial class Documents : Component
{
    private int _nextId = 3;

    public StateList<Document> Open { get; } = [new(1, "Notes"), new(2, "Plans")];

    [State] public partial int SelectedId { get; set; }

    public Documents() => SelectedId = 1;

    protected override Node Build() =>
        TabView(() => Open, d => d.Id,
            d => TabViewItem(d.Name, () => Text($"Editing {d.Name}"), onClose: () => Open.Remove(d)),
            () => SelectedId, id => SelectedId = id,
            move: (d, index) => Open.Move(Open.IndexOf(d), index),
            add: () =>
            {
                var d = new Document(_nextId++, "Untitled");
                Open.Add(d);
                SelectedId = d.Id;
            });
}
```
<!-- endsnippet -->

- **Closing.** The close button (or `Control`+`F4`) calls the tab's `onClose`; you remove the item. If it was the
  selected tab, the tab now at its index (or the new last one) is selected, as WinUI does.
- **Reordering.** With `move`, a header dragged along the strip follows the pointer at 80 % opacity once it has moved
  twice the system's drag threshold, the other tabs shift aside to open the place it would drop at, and on release
  `move(item, index)` gives the index it was dropped at. Held beyond an end of a strip that overflows, it scrolls the
  strip. `Alt`+`Shift` with the left or right arrow moves the focused tab one place, through the same `move`.
- **Adding.** With `add`, an add button follows the last tab; it calls `add`, and you add an item and usually select it.
- **Content.** As in the fixed form, a tab's content is created when it is selected and destroyed when another is.
- The `tab` function runs once per key and again, tracked, when what it read changes or another item arrives with the
  same key, so a header follows its item's name, and a tab gets or loses its close button with its `onClose`.
  Header content given by a function is built again then.
- **Every header.** `.ItemContainer((item, header) => ...)` on the tab view reaches the header of each item, those added
  later included.
- **Tearing out.** Chain `.TearOutToWindow(removeFromSource, ...)` to detach a tab dragged vertically outside the
  strip into a new top-level window opened with `WindowHost.OpenWindow`, or `.OnTabTearOut(...)` to be called with
  the dropped tab and do it yourself. Where the application can open no other window (`WindowHost.CanOpenWindows` is
  false: an iPhone, an Android phone showing one application), `.TearOutToWindow` tears no tab out.
- **Following a drag.** `.OnTabDragStarting(e => ...)` is called before a tab is dragged and can cancel it;
  `.OnTabDragCompleted(e => ...)` is called after, with what became of the tab.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Documents.cs#keyed-tabs-tear-out -->
```csharp
public sealed partial class DetachableDocuments : Component
{
    public StateList<Document> Open { get; } = [new(1, "Notes"), new(2, "Plans"), new(3, "Budget")];

    [State] public partial int SelectedId { get; set; }

    public DetachableDocuments() => SelectedId = 1;

    protected override Node Build() =>
        TabView(() => Open, d => d.Id,
                d => TabViewItem(d.Name, () => Text($"Editing {d.Name}").Padding(12)),
                () => SelectedId, id => SelectedId = id,
                move: (d, index) => Open.Move(Open.IndexOf(d), index))
            .TearOutToWindow(d => Open.Remove(d), defaultWindowSize: new Size(420, 280));
}
```
<!-- endsnippet -->

**Moving tabs between strips.** `.OnTabStripDrop(drop, canDrop)` lets a strip take tabs dragged from other strips with
the same item type, in the same window or another of the application's. While a tab is held over it, the tabs make room;
`drop` then inserts `e.Item` at `e.Index`. The strip the tab comes from removes it with the `removeFromSource` of its
`.TearOutToWindow`, or in its `.OnTabDragCompleted` when the result is `TabDragResult.DroppedOnStrip`; a strip with
neither keeps its tabs. On Wayland, which does not tell an application where its windows are, only strips in the same
window take a tab.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Documents.cs#keyed-tabs-between-strips -->
```csharp
public sealed class TwoStrips : Component
{
    public StateList<Document> Left { get; } = [new(1, "Notes"), new(2, "Plans")];
    public StateList<Document> Right { get; } = [new(3, "Budget")];

    protected override Node Build() =>
        Row(new Strip(Left).Grow(), new Strip(Right).Grow());
}

public sealed partial class Strip : Component
{
    private readonly StateList<Document> _open;

    [State] public partial int SelectedId { get; set; }

    public Strip(StateList<Document> open)
    {
        _open = open;
        SelectedId = open[0].Id;
    }

    protected override Node Build() =>
        TabView(() => _open, d => d.Id,
                d => TabViewItem(d.Name, () => Text($"Editing {d.Name}")),
                () => SelectedId, id => SelectedId = id,
                move: (d, index) => _open.Move(_open.IndexOf(d), index))
            .TearOutToWindow(d => _open.Remove(d))
            .OnTabStripDrop(e =>
            {
                _open.Insert(e.Index, e.Item);
                SelectedId = e.Item.Id;
            });
}
```
<!-- endsnippet -->

## Split panel

`SplitPanel(start, end)` puts two panes side by side (or one above the other with `Orientation.Vertical`) with a
divider between them that the pointer drags and the keyboard moves. The start pane has its own size; the end pane takes
the rest.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#split -->
```csharp
public sealed partial class Browser : Component
{
    [State] public partial float SidebarWidth { get; set; }

    public Browser() => SidebarWidth = 200;

    protected override Node Build() =>
        SplitPanel(
            Text("Folders"),
            Text("Files"),
            startMinimum: 120, endMinimum: 200,
            position: () => SidebarWidth, setPosition: w => SidebarWidth = w);
}
```
<!-- endsnippet -->

Without `position` the panel keeps the size itself, starting at half. `startMinimum` and `endMinimum` are the smallest
each pane gets; when the panel is smaller than both, the start pane gives way first. The divider is a 1 px line with a
9 px area around it that shows the resize cursor. It takes focus: the arrows along its axis move it 8 px, and `Home`
and `End` move it to the limits. The start pane is on the left, or on the right in right-to-left layout. WinUI has no
split panel, so the look is Fluent's divider stroke. `startMinimum` and `endMinimum` can also be functions, for panes whose
content changes.

`SplitGrip(size, resize)` is that divider on its own, for a layout of another shape. It changes one size, which you keep,
within an optional `minimum` and `maximum`; with `resizesEnd` the size is that of the pane after it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#split-grip -->
```csharp
public sealed partial class Workbench : Component
{
    [State] public partial float ToolsWidth { get; set; }

    public Workbench() => ToolsWidth = 160;

    protected override Node Build() =>
        Row(
            Text("Canvas").Grow(),
            SplitGrip(() => ToolsWidth, w => ToolsWidth = w, minimum: () => 100, maximum: () => 300, resizesEnd: true)
                .AccessibleName("Tools width").TestId("grip"),
            Stack(Text("Tools")).Width(() => ToolsWidth)
        ).AlignItems(Align.Stretch);
}
```
<!-- endsnippet -->

## Expander

`Expander(header, content)` is a header that shows and hides content below it: WinUI's `Expander`, opening downwards.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#expander -->
```csharp
public sealed partial class Options : Component
{
    [State] public partial bool Verbose { get; set; }

    protected override Node Build() =>
        Expander("Advanced options", () => CheckBox("Verbose logging", () => Verbose, v => Verbose = v));
}
```
<!-- endsnippet -->

The content is created the first time the expander opens and, unlike a tab's, is **kept** while it is collapsed. A
click on the header, `Space` or `Enter` toggles it. Pass `isExpanded` and `setExpanded` to keep the state yourself;
otherwise the expander keeps it, collapsed at first. Opening slides the content down from behind the header over
333 ms; closing slides it back over 167 ms and then takes it out of the layout (WinUI's `Expander_themeresources.xaml`).
It does not open upwards.

The header is a text or any content (see [Labels, content and icons](README.md#labels-content-and-icons)):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#expander-header -->
```csharp
public sealed partial class Downloads : Component
{
    [State] public partial int Waiting { get; set; }

    protected override Node Build() =>
        Expander(
            Slot(() => Row(Icon(Glyphs.Search), Text("Downloads").Grow(), Text(() => $"{Waiting} waiting")).Gap(12)),
            () => Button("Add", () => Waiting++));
}
```
<!-- endsnippet -->

Content has the width before the chevron and takes the header's colours. A control in it, such as a switch, takes its
own clicks, which do not toggle the expander. The header is named by the text inside it, unless the slot gives a name.

### Collapsible

`Collapsible(isExpanded, content)` is the expander's sliding area alone, for a header of your own: a sidebar group, a
question and its answer, a form's advanced options.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#collapsible -->
```csharp
public sealed partial class Question : Component
{
    [State] public partial bool Open { get; set; }

    protected override Node Build() =>
        Column(
            Text("Can I change my plan later?")
                .Clickable(() => Open = !Open)
                .Semantics(s => s.Role(SemanticRole.Button).Expanded(Open)),
            Collapsible(() => Open, () => Text("Yes, at any time."),
                ExpanderStyles.ExpandMotion, ExpanderStyles.CollapseMotion));
}
```
<!-- endsnippet -->

The content is created the first time it expands and is kept while collapsed, when it is out of the layout, takes no
focus and is not exposed to assistive technologies. What is below moves along with it, and a change on the way turns
back from where it is. The last two arguments are the motions, tokens of the theme: `ExpanderStyles` has the expander's;
without them it takes `ThemeMotion.Enter` and `ThemeMotion.Exit`. It takes no input itself: the header toggles the state
and says whether it is expanded.

## SettingsCard and SettingsExpander

`SettingsCard(header, description, icon, content)` is a row of a settings page, with the control it is about at its end;
with `onClick` the whole card is a button. `SettingsExpander` is a card that expands to more rows: the WinUI Community
Toolkit's controls of those names.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#settings -->
```csharp
public sealed partial class NetworkSettings : Component
{
    [State] public partial bool Wifi { get; set; }

    public StateList<string> Servers { get; } = new(["one.example.com", "two.example.com"]);

    protected override Node Build() =>
        Column(
            SettingsCard("Wi-Fi", Slot(() => Wifi ? "Connected" : "Off"), content: ToggleSwitch(() => Wifi, v => Wifi = v).AccessibleName("Wi-Fi")),
            SettingsExpander("DNS servers", () => Servers, server => server,
                server => SettingsCard(server, content: Button("Remove", () => Servers.Remove(server))),
                headerContent: Button("Add", () => Servers.Add("new.example.com"))))
            .Gap(4);
}
```
<!-- endsnippet -->

Header and description take [a text or any content](README.md#labels-content-and-icons), a text with a link for
example, and the icon a path, an image or any content in a 20 px square. A description whose text is empty is not shown.

The rows are fixed (`SettingsExpander(header, () => [row, row])`) or come from a source with a key and a template, as
`For`'s do: when it changes, the rows that stay keep their state and the focus, and the expander stays expanded. A
`SettingsCard` as a row has no border and corners of its own, and its text and control line up with the header's. A
1 px line separates two rows that show.

## SelectorBar

`SelectorBar(selectedIndex, select, items...)` renders a compact horizontal strip of items with a sliding bottom accent
indicator pill (`SelectorBarItem(text, icon, isEnabled)`). Unlike `TabView`, it exposes a single `Tab` stop and moves
between items with the arrow keys, `Home` and `End` (or `Control` + arrow to move focus before selecting). Items that do
not fit scroll sideways, and the selected one is brought into view. A negative index selects none. `Segmented` takes its
items the same way.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#selector-bar -->
```csharp
public sealed partial class MediaLibrary : Component
{
    [State] public partial int View { get; set; }

    protected override Node Build() =>
        Column(
            SelectorBar(() => View, i => View = i,
                SelectorBarItem("All"),
                SelectorBarItem("Recent"),
                SelectorBarItem("Shared")),
            Text(() => View switch { 0 => "Showing all files", 1 => "Showing recent files", _ => "Showing shared files" }))
            .Gap(12);
}
```
<!-- endsnippet -->

A label and an icon are [slots](README.md#labels-content-and-icons); an icon alone is
`SelectorBarItem(Slot(() => Icon(path), "Name"))`. Over a list of the application's own, give the key and what describes
an item. Items follow the list, and a value replaced under its key keeps its button, focus and selection. A key no item
has selects none:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#selector-bar-keyed -->
```csharp
public sealed partial class Channels : Component
{
    [State] public partial string? Current { get; set; }

    public StateList<Channel> Items { get; } = [new("general", "General"), new("random", "Random")];

    protected override Node Build() =>
        SelectorBar(() => Items, c => c.Id, c => SelectorBarItem(c.Name).ItemContainer(tab => tab.TestId(c.Id)),
            () => Current, id => Current = id);
}

public sealed record Channel(string Id, string Name);
```
<!-- endsnippet -->

## NavigationView

`NavigationView(selectedKey, select, items, content)` is an application's shell: a pane of items at the side, or a bar of
tabs at the top, beside the page of the selected one. `paneMode` is `Auto` (an open pane from 1008 px, a strip of icons
from 640 px, below that a pane that opens over the page), `Left`, `LeftCompact` or `Top`. Items may have others under
them, and there are headers, separators, a footer, a settings item, a back button and a search box
([`NavigationView`](../../reference/Fuju.Fluent.md)).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Navigation.cs#navigation-view -->
```csharp
public sealed partial class MailApp : Component
{
    [State] public partial string Page { get; set; } = "inbox";
    [State] public partial int Unread { get; set; } = 3;

    protected override Node Build() =>
        NavigationView(() => Page, page => Page = page,
            [
                NavigationViewItem("inbox", "Inbox", Glyphs.Clock, Slot(() => Text(() => $"{Unread}"))),
                NavigationViewItem("folders", "Folders", Glyphs.Navigation, children:
                [
                    NavigationViewItem("drafts", "Drafts"),
                    NavigationViewItem("sent", "Sent"),
                ]),
            ],
            () => Text(() => $"The page {Page}"),
            showSettings: true);
}
```
<!-- endsnippet -->

An item's label, icon and badge and a header's title are [slots](README.md#labels-content-and-icons), and an entry takes
`.ItemContainer(...)` for its row: a test id, a context menu, a tooltip.

**Over the application's own items**, give what each one's key is and what describes it. The key is also what is
selected, of whatever type. `children` gives the items under one, and `footerItems` those at the bottom:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Navigation.cs#navigation-view-source -->
```csharp
public sealed partial class Library : Component
{
    [State] public partial string? Page { get; set; } = "all";

    public StateList<Playlist> Playlists { get; } =
        [new("all", "All songs"), new("mine", "My lists", [new("run", "Running"), new("work", "Working")])];

    protected override Node Build() =>
        NavigationView(() => Page, page => Page = page,
            () => Playlists,
            list => list.Id,
            list => NavigationViewItem(list.Name, Glyphs.Clock)
                .ItemContainer(row => row.TestId(list.Id).ContextMenu(MenuFlyoutItem("Remove", () => Playlists.Remove(list)))),
            () => Text(() => $"The list {Page}"),
            children: list => list.Lists);
}

public sealed record Playlist(string Id, string Name, Playlist[]? Lists = null);
```
<!-- endsnippet -->

- The pane follows the items. One that stays, by its key, keeps its row, the focus and whether it is open, also when its
  value is replaced; when the focused one goes, focus moves to the one in its place. Keys are unique in the whole view.
- `hasChildren` says whether an item opens without reading what is under it: `children` is then called only as it opens.
  A selected item under one that never opened is not known then: `.ItemPath<string>(key => ...)` says which items it is
  under, the outermost first, and the closest one shown is marked for it.
- What the item function reads is tracked for each row. It is also called for items out of view (to find one by typing,
  say), so it should only describe the item.

**A row of the application's own** replaces the icon, label and badge with any content. The view keeps the background,
the selection indicator, the indentation, the chevron and the keyboard, and the label stays the item's name:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Navigation.cs#navigation-view-row -->
```csharp
public sealed partial class Team : Component
{
    [State] public partial string? Current { get; set; } = "kim";

    public StateList<Member> Members { get; } = [new("kim", "Kim", "Away"), new("noa", "Noa", "Online")];

    protected override Node Build() =>
        NavigationView(() => Current, id => Current = id,
            () => Members,
            m => m.Id,
            m => NavigationViewItem(m.Name).RowContent(() => Row(
                PersonPicture(m.Name, size: 16),
                Column(Text(m.Name), Text(m.Status).TextStyle(FluentTextStyles.Caption))).Gap(12).Padding(0, 6).AlignItems(Align.Center)),
            () => Text(() => $"Messages with {Current}"));
}

public sealed record Member(string Id, string Name, string Status);
```
<!-- endsnippet -->

The content is laid out for the open pane and does not change while the pane moves. A strip of icons shows the item's
icon instead or, without one, the content's first 16 px, so put a picture there.

- **Long lists.** The pane makes rows only for the items near view, so thousands of them cost as much as a screenful.
  The arrows, `Home`, `End` and typing the start of a label reach them all. `BringItemIntoView(key)` scrolls to one,
  opening the items it is under, and `SetItemExpanded(key, expanded)` opens or closes one.
  The item selected at the start is in view without either; one the application selects later stays where it is.
- **The pane** is a [`SplitView`](#splitview)'s: it opens and closes in the same times, `.OpenPaneLength(...)` sets its
  width, `.PaneResizable(...)` lets the user, and `.DimContentInOverlay()` dims the page while the pane lies open over
  it. `.PaneOpen(isOpen, setOpen)` keeps whether it is open, beside the page, in a setting. `DisplayMode` says what `Auto`
  made of the width.
- **At the top**, items that do not fit are in the menu of a "More" button. The selected one stays in the bar.

## A sidebar or a strip of your own

Where a [`NavigationView`](#navigationview) does not fit, its parts are there to use.

`SelectionIndicator(content)` puts a bar on the selected item of any content and slides it to the next one selected, as
`NavigationView` does. The items are the `.Selectable(...)` nodes in it, in a `Column`, a `For`, a `ScrollView`, a lazy
`List` or several of them. Pass `Orientation.Horizontal` for a row, whose bar is at the bottom, and a function returning
the node when it is not the selected one that shows the bar.

A `FocusGroup` makes the items one `Tab` stop and moves among them with the arrows, `Home` and `End`, in the order they
have in the tree:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#selection-indicator -->
```csharp
public sealed partial class Sidebar : Component
{
    private readonly FocusGroup _folders = new() { Orientation = Orientation.Vertical, SelectsOnMove = true };

    [State] public partial string Current { get; set; }

    public StateList<string> Folders { get; } = ["Inbox", "Drafts", "Sent"];

    public Sidebar() => Current = "Inbox";

    protected override Node Build() =>
        SelectionIndicator(ScrollView(Column(For(() => Folders, f => f, Folder)).AlignItems(Align.Stretch))
            .Focusable(false)); // Tab goes to the folders, not to the scrolling container first.

    private Node Folder(string name) =>
        _folders.Add(Row(Text(name)).Padding(12, 8).Selectable(() => Current == name, () => Current = name));
}
```
<!-- endsnippet -->

- The bar follows its item as the content scrolls or changes, and is clipped to the scrolling container. Selecting an
  item in another container carries the bar across. It appears in place, without a slide, after nothing was selected or
  when a row of a lazy list is scrolled to, and jumps under reduced motion.
- Its look and motion are the design's (`Design.SelectionIndicator`); pass a `SelectionIndicatorPresenter` of your own to
  change them in one place.
- A group leaves arrows pressed with `Alt` or `Command` alone, and with `IgnoresShift` those pressed with `Shift` too.
  With `Control` a group that `SelectsOnMove` moves without selecting, and another does nothing.
- `Tab` enters the group at the selected item. With no notion of a selected item (a toolbar), it enters where focus was
  last. `SelectsOnMove` selects as the arrows move, `Wraps` joins the ends, and `Add(node, section: 1)` makes a second
  `Tab` stop that the arrows still reach.

## SplitView

`SplitView(isPaneOpen, setPaneOpen, pane, content)` places a collapsible pane beside or over its main content.
`DisplayMode` selects `Overlay`, `Inline`, `CompactOverlay` or `CompactInline`, and `PanePlacement` anchors the pane at
the `Start` or `End` edge (mirrored automatically in right-to-left layouts). Overlay modes close on `Escape` and on a
click outside the pane (`DimContentInOverlay` adds a smoke scrim, which fades with the pane).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#split-view -->
```csharp
public sealed partial class DrawerLayout : Component
{
    [State] public partial bool PaneOpen { get; set; }

    protected override Node Build() =>
        SplitView(
            () => PaneOpen,
            v => PaneOpen = v,
            Column(Text("Navigation pane"), Button("Close", () => PaneOpen = false)).Gap(8).Padding(12),
            Column(Button("Menu", () => PaneOpen = !PaneOpen), Text("Main workspace")).Gap(8).Padding(12),
            displayMode: SplitViewDisplayMode.Inline,
            openPaneLength: 220);
}
```
<!-- endsnippet -->

`.PaneResizable(minimumLength, maximumLength)` lets the user drag the open pane's inner edge, or move it with the
keyboard: a `SplitGrip` (`PaneResizeGrip`) at whichever edge the pane has. `OpenPaneLength` is the width it writes, or
the application keeps it with `.OpenPaneLength(length, setLength)`. Content in the pane follows its opening and closing
through `PaneOpenProgress` (0 to 1) and `PaneLength` (the width shown now), both tracked; give the pane as a function to
build it from the split view it goes in:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#split-view-resizable -->
```csharp
public sealed partial class Mailbox : Component
{
    [State] public partial bool PaneOpen { get; set; } = true;
    [State] public partial float PaneWidth { get; set; } = 240;

    protected override Node Build() =>
        SplitView(
                () => PaneOpen,
                v => PaneOpen = v,
                view => Row(Icon(Glyphs.Clock), Text("Recent").Opacity(() => view.PaneOpenProgress)).Gap(12).Padding(16, 12),
                Button("Folders", () => PaneOpen = !PaneOpen),
                displayMode: SplitViewDisplayMode.CompactInline)
            .OpenPaneLength(() => PaneWidth, w => PaneWidth = w)
            .PaneResizable(180, 400)
            .PaneAccessibleName("Folders");
}
```
<!-- endsnippet -->

- The pane opens and closes as WinUI's does: over the content in 350 and 120 ms, beside it in 200 and 100 ms, and in
  `CompactInline` in 200 ms both ways (`SplitViewStyles.OverlayOpenMotion`, `OverlayCloseMotion`, `InlineOpenMotion`
  and `InlineCloseMotion`, which a theme can override). It jumps under reduced motion.
- A change of the display mode applies at once, also when the pane opens or closes with it, so a layout that turns from
  `CompactInline` to `Overlay` in a narrow window does not slide.
- `InlinePaneStyle` and `OverlayPaneStyle` replace the pane's look beside and over the content.

## PagerControl

`PagerControl(numberOfPages, selectedPageIndex, selectPage)` displays first, previous, next and last navigation buttons
around a page selector. `DisplayMode` defaults to `Auto` (`ComboBox` up to 10 pages, `NumberBox` above that) and also
supports a sliding `ButtonPanel` of numbered buttons, among which the left and right arrows move focus and `Space` or
`Enter` goes to the page. `Page Up` and `Page Down` turn one page from anywhere in the control. Button visibilities can be set to `Visible`, `HiddenOnEdge` or
`Hidden`. A page count of `-1` means the total is not known yet (a cursor-based source): Next stays enabled, the Last
button and the "of N" label are left out, and `Auto` shows the number box. `.ButtonPanelAlwaysShowFirstLastPageIndex(false)`
keeps only the pages around the current one in a long button panel. The labels beside the selector, `prefixText` and
`suffixText`, are [content slots](README.md#labels-content-and-icons).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#pager-control -->
```csharp
public sealed partial class SearchResults : Component
{
    [State] public partial int PageIndex { get; set; }

    protected override Node Build() =>
        Column(
            PagerControl(12, () => PageIndex, i => PageIndex = i,
                displayMode: PagerControlDisplayMode.ButtonPanel),
            Text(() => $"Page {PageIndex + 1} of 12"))
            .Gap(12);
}
```
<!-- endsnippet -->

## PipsPager

`PipsPager(numberOfPages, selectedPageIndex, selectPage)` is a row of dots, one per page, of which a sliding window
shows at most `.MaxVisiblePips` (5) at once, between previous and next buttons that show while the pointer is over the
pager. `.Orientation`, `.PreviousButtonVisibility` and `.NextButtonVisibility` can change while it runs, and
`.WrapMode(PipsPagerWrapMode.Wrap)` makes the buttons go round. A page count of `-1` means the total is not known yet.
The arrow keys move focus among the dots shown and `Space` or `Enter` goes to the page; `Home` and `End` go to the first
and the last page.
`.NormalPipStyle`, `.SelectedPipStyle`, `.NormalPipSize` and `.SelectedPipSize` change how the pips of one pager look.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#pips-pager -->
```csharp
public sealed partial class PhotoPager : Component
{
    [State] public partial int Photo { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Photo {Photo + 1}"),
            PipsPager(12, () => Photo, i => Photo = i)
                .SelectedPipSize(new Size(16, 6))
                .WrapMode(PipsPagerWrapMode.Wrap))
            .Gap(12);
}
```
<!-- endsnippet -->

## AnnotatedScrollBar

`AnnotatedScrollBar(scroller, labels)` (or `AnnotatedScrollBar(listView, labels)`) pairs a scrubbable vertical track with
clickable section labels (`AnnotatedScrollBarLabel`) and a floating detail callout. The callout follows a drag of the
thumb or track, and shows where a press would go while the pointer is over the track. `.DetailLabel(...)` customizes or
suppresses its text and `.DetailTemplate(...)` puts content of the application's own in it. A label is a
[content slot](README.md#labels-content-and-icons), so it can be an icon or two lines as well as a text, and takes
`.ItemContainer(...)`. Dense labels collapse automatically without overlap, and the layout mirrors
in right-to-left containers.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#annotated-scroll-bar -->
```csharp
public sealed class AnnotatedDirectory : Component
{
    private static readonly AnnotatedScrollBarLabel[] Labels =
    [
        new("A", 0f),
        new("M", 400f),
        new("Z", 800f),
    ];

    protected override Node Build()
    {
        ScrollViewNode scroller = ScrollView(
                Column(
                        Text("Section A").Height(400),
                        Text("Section M").Height(400),
                        Text("Section Z").Height(400))
                    .Width(240))
            .ScrollBars(false)
            .Grow();

        AnnotatedScrollBarNode bar = AnnotatedScrollBar(scroller, () => Labels)
            .DetailTemplate(detail => Column(
                Text(() => $"Section {detail.Label?.Content}"),
                Text(() => $"{detail.ScrollOffset:F0} px")));

        return Row(scroller, bar)
            .AlignItems(Align.Stretch)
            .Height(200);
    }
}
```
<!-- endsnippet -->

## CommandBar

`CommandBar(primary, secondary, content, labelPosition)` is a toolbar whose primary commands move into its "More" menu
when they do not fit; the secondary commands are always there. Entries are `AppBarButton`, `AppBarToggleButton`,
`AppBarSeparator` and `AppBarElement`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#command-bar -->
```csharp
public sealed partial class LibraryToolbar : Component
{
    [State] public partial int Selected { get; set; }
    [State] public partial bool ByName { get; set; }

    private readonly AppBarButtonEntry _add;
    private readonly AppBarButtonEntry _delete;
    private readonly AppBarButtonEntry _sort;

    public LibraryToolbar()
    {
        _add = AppBarButton("Add", () => { }, Glyphs.Checkmark).ItemContainer(button => button.ToolTip("Add books from a folder"));
        _delete = AppBarButton(Slot(() => $"Delete {Selected}"), () => Selected = 0).Visible(() => Selected > 0);
        _sort = AppBarButton("Sort", () => [MenuFlyoutItem("By name", () => ByName = true), MenuFlyoutItem("By date", () => ByName = false)])
            .OverflowOrder(1);
    }

    protected override Node Build() =>
        CommandBar(
            [
                _add, _delete, AppBarSeparator(), _sort,
                AppBarElement(() => Text(() => $"{Selected} selected")),
            ],
            [AppBarButton("Select all", () => Selected = 12).WithShortcut(new KeyChord('a', KeyModifiers.Primary))]);
}
```
<!-- endsnippet -->

- A label takes a text, a text that follows state or any content, and an icon a path, an image or any content; see
  [Labels, content and icons](README.md#labels-content-and-icons). The "More" menu shows the same label
  and icon. Give content a name, which typing finds in the menu.
- `.ItemContainer(...)` on an entry reaches its button on the bar and its row in the "More" menu, or the node around an
  `AppBarElement`'s content.
- `.WithShortcut(new KeyChord('s', KeyModifiers.Primary))` gives a command a chord that runs it from anywhere in the window
  while it is shown and enabled, also from the "More" menu. The menu row shows the chord, and the button's tooltip shows it
  after the label: "Save (Ctrl+S)". `.WithAccelerator("Ctrl+S")` shows a text of your own instead and registers nothing. A
  tooltip given through `.ItemContainer(...)` replaces the button's.
- `AppBarButton(label, () => entries)` opens a menu, which becomes a submenu while the button is overflowed.
- `AppBarElement(content, overflow)` holds content of your own, such as a drop-down or a search box; `overflow` makes the
  menu entries that stand for it. Without them it is the last to leave the bar, and the menu shows nothing for it.
- `.Visible(() => ...)` shows and hides one entry. `.OverflowOrder(n)` makes entries leave first, from the lowest order;
  the others leave from the end. `.DynamicOverflow(false)` on the bar keeps every command on it.
- Both lists may be functions, `CommandBar(() => commands, () => more)`, followed as state changes. An entry that stays in
  the list keeps its button and focus, so make the entries once and choose among them.
- The left and right arrows move among the buttons and stop at the ends; `Tab` visits each.

`CommandBarFlyout` takes the same entries and the same functions; see
[popups, menus and dialogs](overlays.md#commandbarflyout). For a row of your own that overflows, see
[`OverflowRow`](../layout.md#hiding-what-does-not-fit).

## BreadcrumbBar

`BreadcrumbBar(items, label, onItemClicked)` shows the way to the current item, the last one. When the trail does not fit,
its first items collapse into the menu of an ellipsis button; the current item always stays. An item that stays in its
place when the trail changes keeps its button and focus. `label` may be left out over strings; it returns a text or
[any content](README.md#labels-content-and-icons), which the ellipsis menu shows too. `.ItemContainer((item, node) => ...)`
changes the button of each item, its row in the ellipsis menu and the box of the current one. The left and right arrows move
among the items and stop at the ends; `Tab` visits each. To assistive technologies the bar is a navigation region named
"Breadcrumb", in the user's language; `.AccessibleName(...)` or `.LabelledBy(...)` gives it another name.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsContainers/Panels.cs#breadcrumb-bar -->
```csharp
public sealed class PathBar : Component
{
    public StateList<string> Path { get; } = ["Home", "Documents", "Reports"];

    protected override Node Build() =>
        BreadcrumbBar(
                () => Path,
                name => name == "Home" ? Slot(() => Row(Icon(Glyphs.Clock), Text(name)).Gap(4), name) : name, // Content, or a text.
                (_, index) => Path.RemoveRange(index + 1, Path.Count - index - 1))
            .ItemContainer((name, item) => item.ToolTip($"Go to {name}"));
}
```
<!-- endsnippet -->

Next: [popups, menus and dialogs](overlays.md), [tables and trees](data.md).
