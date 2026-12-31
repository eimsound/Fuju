# Layout

This page explains how Fuju sizes and places nodes: the containers (`Row`, `Column`, `Stack`, `Grid`, `Wrap`, `Viewbox`, `RelativePanel`, `Absolute`),
the modifiers a child uses to say what it needs, scrolling and the lazy `List`, right-to-left layout, and how to
write a container of your own. It assumes you know what a node and a modifier are and how `Build()` and tracked
lambdas work ([The mental model](mental-model.md), [State and structure](state.md)).

## How layout works

Every node gets its size from its parent in one pass down and back up the tree:

1. The parent passes the child *constraints*: a smallest and a largest width, and a smallest and a largest height
   (`Constraints`). A largest size may be infinite, meaning that axis is *unbounded*: a column, for example, does
   not limit how tall its children may be.
2. The child chooses a size within those constraints, after doing the same with its own children, and reports it.
3. The parent places the child.

Containers decide the rules. A child expresses what it wants with modifiers (`.Width(...)`, `.Grow()`,
`.AlignSelf(...)`, `.Cell(...)`), and the container reads them. All sizes are in *logical pixels*: the unit is
the same on every display, and the window multiplies it by the display's scale (2 on a typical Mac) when it draws.

**Layout lands on whole device pixels.** Every node's size, and its position inside its parent, is a whole number of
the display's pixels: at scale 2 a multiple of half a logical pixel, at 1.25 a multiple of 0.8. Fuju rounds as it lays
out: sizes, padding and gaps to the nearest device pixel, the size content asks for (a text's width) up, positions to the
nearest, and the space a row or grid shares out so that the parts still add up to it. Each line of text is a whole
number of device pixels above and below its baseline. So a control looks the same wherever it is on the page, a label
sits the same distance from the box beside it in every row, and things that touch in layout touch on screen. When the
window moves to a display of another scale, everything is laid out again. A node's transform (`.Translate(...)`,
`.Scale(...)`, `.Rotate(...)`, `.Transform(...)`) and what a node draws itself are not layout, and are drawn where they
fall (see [Styling](styling.md)).

Layout runs only when something that affects it changes (a text, a size modifier, a child added or removed), and
only for the part of the tree that the change affects. Colour and other paint changes never lay anything out.

## Rows, columns and stacks

`Row` places its children one after another from the *start edge* (the left, or the right in right-to-left
layout; see [below](#right-to-left-layout)). `Column` places them from the top. `Stack` places them on top of one
another, later children in front. `.Gap(...)` sets the space between children and `.Padding(...)` the space
between the container's edges and its content.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Basics.cs#toolbar -->
```csharp
public static Node Toolbar(Action save) =>
    Row(
        Text("Untitled document"),
        Spacer(),
        Button("Save", save).TestId("save")
    ).Gap(8).Padding(start: 12, top: 8, end: 12, bottom: 8).AlignItems(Align.Center);
```
<!-- endsnippet -->

`Spacer()` is an empty node that takes the free space of its row or column, which pushes the button to the end.
Padding is written in direction-relative terms: `start` and `end`, never left and right. The forms are
`.Padding(all)`, `.Padding(horizontal, vertical)`, `.Padding(start:, top:, end:, bottom:)` with named arguments,
and `.Padding(Insets)`. `Insets` is the type that holds four such amounts.

### Alignment across the axis

`.AlignItems(...)` on a row or column says how children are placed across its axis: `Align.Start` (the default),
`Center`, `End`, `Stretch`, which makes each child as wide as a column (or as tall as a row) when that size is
bounded, or `Baseline` (below). A child overrides it for itself with `.AlignSelf(...)`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Basics.cs#form -->
```csharp
public static Node Form() =>
    Column(
        Text("Sign in").FontSize(20),
        Stack().Height(32).TestId("field"),
        Button("Continue", () => { }).AlignSelf(Align.End).TestId("continue")
    ).Gap(12).Padding(16).AlignItems(Align.Stretch);
```
<!-- endsnippet -->

In a `Stack`, `.AlignItems(...)` and `.AlignSelf(...)` apply on both axes; `.AlignSelf(horizontal, vertical)`
sets them separately. Here the dot sits in the top end corner of the avatar:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Basics.cs#stack -->
```csharp
public static Node Badge() =>
    Stack(
        Stack().Width(40).Height(40).TestId("avatar"),
        Stack().Width(10).Height(10).AlignSelf(Align.End, Align.Start).TestId("dot")
    );
```
<!-- endsnippet -->

#### Aligning by the first line of text

`Align.Baseline` lines a row's children up by their first line of text, as a form row or an icon beside a label wants
them:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Basics.cs#baseline -->
```csharp
public static Node NameRow() =>
    Row(
        Icon(Glyphs.Search).Width(16).Height(16).TestId("icon"),
        Text("Name").TestId("label"),
        TextField("Ada").TestId("field"),
        Button("Save", () => { }).TestId("save")
    ).Gap(8).AlignItems(Align.Baseline);
```
<!-- endsnippet -->

- **Texts share a baseline**: the label's, the field's text and the button's label sit on one line, whatever their
  sizes and paddings.
- **A child without text** (an icon, a box) has its centre on the middle of that line's letters (halfway between half
  the capital height and half the x-height), where mixed-case text looks centred; the letters of the child with the
  tallest ones decide.
- **A node passes on the first line of its first visible child that has one**, from where that child is placed, so a
  button, or a stack with padding around a label, aligns by its label, and a text field by the line of its text.
  A scrolling container has none: its content moves.
- **The children form one group.** The row is as tall as the group needs above the shared baseline and below it, or
  as its tallest other child. These children are never stretched. A label that wraps grows downwards while what is
  beside it stays with its first line.
- **A row taller than the group centres it as a whole**: a fixed or minimum height, a tight height from the parent or
  a taller child aligned otherwise leaves free space, and half of it, rounded to the device pixel once, goes above the
  group, so the distances inside it do not change. A row of an icon and one line of text in a 36-pixel item therefore
  looks as `Align.Center` makes it, with the icon on the letters instead of the middle of the line box; write
  `Baseline` wherever you would write `Center` beside text. A row exactly as tall as the group has it at the top.
- **Without any text** among them, the children are centred on each other: a lone 32-pixel box gives a row 32 pixels
  high with the box at its top.

A group that must stay at the top beside something taller, as a title and its icon beside a close button in the
corner, is a row of its own placed with `.AlignSelf(Align.Start)`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Basics.cs#header -->
```csharp
public static Node Header(Action close) =>
    Row(
        Row(Icon(Glyphs.InfoBadge).Width(16).Height(16).TestId("header-icon"), Text("Saved").TestId("header-title"))
            .Gap(12).AlignItems(Align.Baseline).AlignSelf(Align.Start).Grow(),
        Stack(Icon(Glyphs.Close)).AlignItems(Align.Center).Width(32).Height(32).Clickable(close).TestId("close")
    ).AlignItems(Align.Baseline);
```
<!-- endsnippet -->

`Align.LastBaseline` places a child by its last line of text instead, for something beside the end of a longer text. The
child joins the same group, so a total aligned by its first line can sit on the last line of the text before it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Basics.cs#last-baseline -->
```csharp
public static Node OrderRow() =>
    Row(
        Text("Two tickets\nand a programme").AlignSelf(Align.LastBaseline).TestId("order"),
        Text("48.00").FontSize(20).TestId("total")
    ).Gap(12).AlignItems(Align.Baseline);
```
<!-- endsnippet -->

`node.FirstLine` says where a node's first line is, from its top (`TextLine.None` for a node without text), and `node.LastLine` its last; a
container you write reads it as `children[i].FirstLine` after measuring the child. A line of a horizontal
[wrap](#wrapping) and a row of a [grid](#grids) align by baseline the same way; across a column, and in a stack, a
vertical wrap, horizontally in a grid, a list, a viewbox or a relative panel, `Baseline` is `Start` and `LastBaseline`
is `End`.

### Distributing space along the axis

`.Justify(...)` says where a row's or column's children go when there is space left over: packed at the `Start`
(the default), `Center` or `End`, or with the space divided between them (`SpaceBetween`).

A row is only as wide as its children unless something makes it wider: a growing child, a fixed width, or its
parent stretching it. A row with `SpaceBetween` therefore needs one of those to spread its children, here
`.AlignSelf(Align.Stretch)` in the column:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Basics.cs#justify -->
```csharp
public static Node Pager() =>
    Column(
        Text("Results"),
        Row(
            Button("Previous", () => { }).TestId("previous"),
            Text("Page 2 of 7"),
            Button("Next", () => { }).TestId("next")
        ).Justify(Justify.SpaceBetween).AlignItems(Align.Center).AlignSelf(Align.Stretch)
    );
```
<!-- endsnippet -->

### Growing

`.Grow(factor)` makes a child take a share of the space its row or column has left after the other children and
the gaps, in proportion to the factors. A growing child makes its container fill its axis, as long as that axis is
bounded. Here the list gets one third of what the 48-pixel rail leaves, and the detail two thirds:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Basics.cs#grow -->
```csharp
public static Node Split() =>
    Row(
        Stack().Grow(1).TestId("list"),
        Stack().Grow(2).TestId("detail"),
        Stack().Width(48).TestId("rail")
    );
```
<!-- endsnippet -->

A growing child's minimum and maximum are honoured: a child whose share would break one is held at it, and the
rest is shared between the others. A child with one size along the axis (a fixed `.Height(...)` in a column)
cannot grow and does not make its container fill the axis: a column with `.MaxHeight(...)` whose only spacers are
`Spacer().Height(1)` rules is as tall as its content. Along an unbounded axis there is nothing to share, and
growing children are measured like the others. `Spacer()` is a node with a grow factor of one.

## Sizing

`.Width(...)` and `.Height(...)` fix a size; `.MinWidth`, `.MaxWidth`, `.MinHeight` and `.MaxHeight` limit it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Sizing.cs#sizes -->
```csharp
public static Node Sidebar() =>
    Row(
        Column(Text("Folders")).Width(240).MinWidth(180).TestId("sidebar"),
        Column(Text("Messages")).Grow().MaxWidth(720).TestId("content")
    );
```
<!-- endsnippet -->

The rule that decides between them: **the parent's constraints always win.** A node's own limits are applied
inside the range its parent allows, then its fixed size, then its aspect ratio; none of them can make a node larger
than its parent allows or smaller than its parent requires. A minimum or maximum wins over a fixed size. Here the
inner node asks for 300 pixels and gets 100, because its column is 100 wide:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Sizing.cs#parent-wins -->
```csharp
public static Node Narrow() =>
    Column(
        Stack().Width(300).Height(20).TestId("wide")
    ).Width(100);
```
<!-- endsnippet -->

`.AspectRatio(width / height)` keeps a shape: the node takes the largest width it may and the height the ratio
gives, corrected to fit its limits. It is ignored where both axes are unbounded, and where the constraints allow
only one size. This video area is 320 by 180:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Sizing.cs#aspect -->
```csharp
public static Node Video() =>
    Column(
        Stack().AspectRatio(16f / 9).TestId("video")
    ).Width(320);
```
<!-- endsnippet -->

### Borders take no layout space

A border is drawn inside a node's bounds and does not change its size or move its content. To keep content clear
of a border, give the node padding at least as wide as the border:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Sizing.cs#border -->
```csharp
public static Node Bordered() =>
    Stack(Text("OK")).Padding(8).Border(4, Color.Hex(0x0078D4)).TestId("bordered");
```
<!-- endsnippet -->

This node is as large as its text plus 8 pixels of padding on each side; the 4-pixel border covers the outer half
of the padding. WinUI counts a control's border as layout space; Fuju does not, so the built-in controls add the
border width to their padding instead (`ButtonStyles` is an example).

## Grids

`Grid` places children in cells of columns and rows. Its tracks (columns and rows) are written as a typed list,
with `using static Fuju.UI;`:

| Track | Meaning |
|---|---|
| `Auto` | As wide as the widest child in it. |
| `Star` | One share of the width the other tracks leave. |
| `2 * Star` | Two shares. |
| `120` | A fixed 120 logical pixels. |
| `Star.AtLeast(100)`, `Auto.AtMost(240)` | Any of them with a minimum or maximum. |

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Grids.cs#tracks -->
```csharp
public static Node Columns() =>
    Grid(columns: [Auto, Star, 2 * Star, 120],
        Text("Name").TestId("auto"),
        Stack().TestId("star"),
        Stack().TestId("two-stars"),
        Stack().TestId("fixed")
    ).Width(600);
```
<!-- endsnippet -->

Children without a cell fill the cells in order, row by row. `.Cell(column, row)` puts a child in a particular
cell, counting from zero, and `.Span(columns:, rows:)` makes it cover several. Rows you do not declare are added
as `Auto` rows as children need them. `.Gap(...)` sets the space between columns and between rows, and
`.AlignItems(horizontal, vertical)` how children sit in their cells; the default stretches them.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Grids.cs#cells -->
```csharp
public static Node Settings() =>
    Grid(columns: [Auto, Star],
        Text("Settings").FontSize(20).Cell(0, 0).Span(columns: 2).TestId("title"),
        Text("Name").Cell(0, 1),
        Stack().Height(32).Cell(1, 1).TestId("name-field"),
        Text("E-mail address").Cell(0, 2),
        Stack().Height(32).Cell(1, 2).TestId("mail-field")
    ).Gap(columns: 12, rows: 8).AlignItems(Align.Start, Align.Center);
```
<!-- endsnippet -->

Columns count from the start edge, so the first column is on the right in right-to-left layout.

A stretched child fills its cell on both axes, as in CSS Grid and WinUI. The children's own sizes decide how large an
`Auto` track is; the smaller ones are then stretched to it, so cards in one row are equally tall. A child with a
`.Width(...)`, `.Height(...)` or `.AspectRatio(...)` of its own keeps its size in an `Auto` track, and
`.AlignSelf(Align.Start)` lets any child keep its own. The order in which a grid resolves its tracks is described on
`GridLayout` (`src/Fuju/Layout/GridLayout.cs`).

Vertically, `Align.Baseline` lines up each row's children by their first line of text, as a
[row](#aligning-by-the-first-line-of-text) does: a form whose labels and fields have different font sizes has each
label on its field's text.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Grids.cs#form -->
```csharp
public static Node Profile() =>
    Grid(columns: [Auto, Star],
        Text("Name").FontSize(12).TestId("name-label"),
        TextField("Ada").FontSize(16).TestId("name"),
        Text("E-mail address").FontSize(12).TestId("mail-label"),
        TextField("ada@example.com").FontSize(16).TestId("mail")
    ).Gap(columns: 12, rows: 8).AlignItems(Align.Stretch, Align.Baseline);
```
<!-- endsnippet -->

- **The children whose cells start in a row form its group**; a child spanning several rows joins the group of its
  first row, as in CSS Grid.
- **An `Auto` row is at least as tall as its group** (the members that end in it, each from its place in the group);
  a member spanning several rows spreads what it needs over them like any spanning child.
- **A row taller than its group** (a fixed or `Star` row, or a taller child aligned otherwise) centres the group as a
  whole, but never so far that a member spanning further rows passes the end of its area.
- A member that also spans a `Star` row in a grid of bounded height is measured after the `Auto` rows are sized, as
  any such child is, so no `Auto` row grows for it. Horizontally, `Baseline` is `Start`.

## Wrapping

`Wrap` places its children one after another and starts a new line when the next one does not fit.
`.Gap(items:, lines:)` sets the space between children and between lines, `.Justify(...)` distributes each
line's free space, and `.Orientation(Orientation.Vertical)` flows from top to bottom instead.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Grids.cs#wrap -->
```csharp
public static Node Tags(string[] tags) =>
    Wrap(
        For(() => tags, tag => tag, tag => Stack(Text(tag)).Padding(8, 2))
    ).Gap(items: 8, lines: 4).Width(200);
```
<!-- endsnippet -->

A wrapping container needs a bounded width to wrap at; with an unbounded one everything stays on one line.

Within a line, growing and stretching follow CSS's `flex-wrap`:

- **`.Grow(factor)`** gives a child a share of the space its line has left, on top of the child's own size (in a `Row`
  the share is the whole size). The children's own sizes decide where lines break, a `.MaxWidth(...)` limits the
  growth, and the last line grows too. A growing child makes the container fill its width.
- **`.AlignItems(Align.Stretch)`**, or `.AlignSelf(Align.Stretch)` on a child, makes children as tall as their line,
  unless they have a height or an aspect ratio of their own. Lines themselves are not stretched: they follow each
  other from the top.

In a horizontal flow, `Align.Baseline` aligns the children of each line as a
[row](#aligning-by-the-first-line-of-text) does: the line is at least as tall as the group, and a line made taller by
another child centres it.

### Hiding what does not fit

`OverflowRow` keeps its items on one line and hides those that do not fit behind a button, as a toolbar does. It takes
a tracked source, a key and a template as `For` does, and a function that makes the button from the row:
`GetOverflowedItems()` gives the hidden items for its menu, and `OverflowedCount` is tracked.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Grids.cs#overflow-row -->
```csharp
public static Node Filters(string[] tags, Action<string> open) =>
    OverflowRow(() => tags, tag => tag, tag => Stack(Text(tag)).Padding(8, 2),
        row => Text(() => $"+{row.OverflowedCount}").MenuFlyout(
            () => [.. row.GetOverflowedItems().Select(tag => MenuFlyoutItem(tag, () => open(tag)))])
    ).Gap(8);
```
<!-- endsnippet -->

Items leave from the end, or from the start with `OverflowEdge.Start`, as in a breadcrumb trail. `overflowOrder` sends
chosen items first, `isSeparator` marks items that are shown only while they separate others, `leading` puts a node
before the items that never leaves, and `.KeepLastItem(true)` keeps the last remaining item, narrower if it must be. A
hidden item keeps its node and state.

## Scaling with Viewbox

`Viewbox(child)` measures its single child at its natural size and scales it uniformly to fit (or fill, with
`.Stretch(Stretch.UniformToFill)`) the space it is given, keeping its aspect ratio. `.StretchDirection(...)`
limits scaling to `UpOnly`, `DownOnly`, or `Both`, and `.AlignItems(...)` aligns the scaled child when slack
remains. Pointer hit testing and accessibility coordinates reflect the scale. The child is laid out on whole device
pixels in its own coordinates, as if it were not scaled; the scale is applied when it is drawn.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Grids.cs#viewbox -->
```csharp
public static Node ScaledBadge() =>
    Viewbox(
        Stack(Text("Hi")).Width(80).Height(40).TestId("inner")
    ).Stretch(Stretch.Uniform).Width(160).Height(120).TestId("viewbox");
```
<!-- endsnippet -->

## Relative placement

`RelativePanel` places and sizes each child relative to the panel's edges (`.AlignStartWithPanel()`,
`.AlignEndWithPanel()`, `.AlignTopWithPanel()`, `.AlignBottomWithPanel()`, `.AlignHorizontalCenterWithPanel()`,
`.AlignVerticalCenterWithPanel()`) or to sibling nodes (`.StartOf`, `.EndOf`, `.Above`, `.Below`,
`.AlignStartWith`, `.AlignEndWith`, `.AlignTopWith`, `.AlignBottomWith`, `.AlignHorizontalCenterWith`,
`.AlignVerticalCenterWith`). When both edges on an axis are constrained and the child has no fixed size along
that axis, it stretches to fill the span; `.Gap(...)`, `.ColumnGap(...)`, and `.RowGap(...)` space adjacent
siblings, and start/end constraints mirror automatically right to left.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Grids.cs#relative -->
```csharp
public static Node AnchoredToolbar()
{
    StackLayout icon = Stack().Width(24).Height(24).AlignStartWithPanel().AlignVerticalCenterWithPanel().TestId("icon");
    StackLayout action = Stack().Width(48).Height(24).AlignEndWithPanel().AlignVerticalCenterWithPanel().TestId("action");
    StackLayout title = Stack().Height(24).EndOf(icon).StartOf(action).AlignVerticalCenterWithPanel().TestId("title");
    return RelativePanel(icon, title, action).ColumnGap(8).Width(240).Height(40);
}
```
<!-- endsnippet -->

## Absolute positioning

`Absolute(...)` places each child at explicit edge offsets (`.Start`, `.End`, `.Top`, `.Bottom`, `.At`) relative to
its container, as WinUI's `Canvas` panel does. When opposing edges on an axis are both set under bounded constraints
and the child has no fixed size on that axis, the child stretches across the span between those offsets; `.ZIndex`
controls front-to-back paint and hit-test order, and `.Clip()` clips children that extend past its bounds. For a
non-rectangular clip on any node, `.Clip(IShape?)` or `.Clip(VectorPath?)` (`Shapes.Circle`, `Shapes.Capsule`,
`Shapes.Path`, `Shapes.FittedPath`, `Shapes.Custom`) clips background, border, content, descendants and hit testing
while leaving outer shadows and focus rings unclipped. Start and end coordinates mirror automatically in right-to-left
layout.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Grids.cs#absolute -->
```csharp
public static Node PinnedCanvas() =>
    Absolute(
            Stack(Text("Banner")).Height(28).Start(12).End(12).Top(12).TestId("banner"),
            Stack(Text("Corner")).Width(72).Height(28).End(12).Bottom(12).ZIndex(2).TestId("corner"),
            Stack(Text("Placed")).Width(80).Height(28).At(16, 48).ZIndex(1).TestId("placed"))
        .Width(240)
        .Height(140)
        .Clip();
```
<!-- endsnippet -->

## Scrolling

`ScrollView(content)` shows its content through a clipped viewport and scrolls it with the wheel, the trackpad, the
keyboard and its scroll bars. It scrolls only along an axis where its own size is limited, so it needs a bounded
size: `.Grow()` in a column, a fixed height, or a parent that limits it. A `ScrollView` that is free to be as tall as
its content never scrolls.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Lists.cs#scroll -->
```csharp
public static Node Article(string[] paragraphs) =>
    Column(
        Text("Release notes").FontSize(20),
        ScrollView(
            Column(For(() => paragraphs, p => p, p => Text(p))).Gap(8)
        ).Grow().TestId("scroll")
    ).Padding(16).Gap(12);
```
<!-- endsnippet -->

`ScrollView(content, ScrollAxes.Horizontal)` or `ScrollAxes.Both` scroll the other axis. `ScrollOffset`,
`ViewportSize`, `ContentSize` and `MaxScrollOffset` are tracked, so a lambda that reads them follows the scroll;
`ScrollTo`, `ScrollBy` and `ScrollIntoView` scroll from code. Scrolling moves content and repaints; it lays
nothing out. The offset keeps any value a trackpad gives it, and the content is shown at the nearest whole device pixel
to it. `.ScrollBars(false)` hides the bars.

Scroll bars follow Windows 11: thin indicators over the content that widen when the pointer rests on them and hide
when nothing moves. Where the system asks for scroll bars that are always shown, Fuju follows it:

| System | Setting | Fuju's bars |
|---|---|---|
| Windows | Settings, Accessibility, Visual effects, "Always show scrollbars" | Always shown, over the content |
| macOS | Appearance, "Show scroll bars": Always, or Automatically with a mouse connected | Always shown, beside the content |
| Linux (GNOME) | Overlay scrolling turned off | Always shown, beside the content |

Bars beside the content take 14 logical pixels at the end edge and the bottom. `AppTheme.ScrollBars` overrides the
system's setting for the application. The bars' colours are theme tokens (`ScrollBarColors`). Linux reads the setting through the desktop portal.
The web, Android and iOS report no such setting, and there the bars hide unless `AppTheme.ScrollBars` says otherwise.

## The lazy list

`List(source, key, template)` takes the same arguments as `For`, but creates nodes only for the items in or near
its viewport, and scrolls. Use it for any sequence that can be long; `For` always creates a node for every item.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Lists.cs#message -->
```csharp
public sealed partial class Message : Observable
{
    public required int Id { get; init; }

    public required string Subject { get; init; }

    [State] public partial bool IsStarred { get; set; }
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Lists.cs#inbox -->
```csharp
public sealed partial class Inbox : Component
{
    public StateList<Message> Messages { get; } = [];

    protected override Node Build() =>
        Column(
            Text("Inbox").FontSize(20),
            List(() => Messages, message => message.Id, message =>
                Row(
                    Text(message.Subject),
                    Spacer(),
                    Text(() => message.IsStarred ? "Starred" : ""),
                    Button("Star", () => message.IsStarred = !message.IsStarred)
                ).Gap(8).AlignItems(Align.Center)
            ).Grow()
        );
}
```
<!-- endsnippet -->

What to know about it:

- **Keys.** Items are matched by key across changes, as with `For`: an item that stays keeps its node, a moved
  item's node moves, and the scroll position stays on the item at the top of the view even when items are
  inserted or removed above it. A list at its very top is the exception: it stays at the top, so items inserted
  before the first show (new items after a pull to refresh). A list that loads earlier items when its top is reached
  (a conversation's older messages) asks with `.KeepItemsInViewAtStart()` to keep what is in view there as well. Keys
  must be unique; a repeated key throws.
- **Overscan.** Items are created for the viewport and for 120 logical pixels beyond each end of it, so that a
  short scroll shows rows that already exist. `.Overscan(pixels)` changes the distance.
- **Items are destroyed when they scroll out of range,** with their scope and everything in it. State that must
  survive scrolling therefore belongs in the data, as `IsStarred` above, not in the row. The exception is the row
  that holds the keyboard focus, which stays until the focus leaves it.
- **It needs a bounded size along its axis**: `.Grow()` in a column, a fixed height, or a parent that limits it.
  A list with an unbounded height throws an `InvalidOperationException` when it is laid out, saying so.
- **Sizes.** A row is measured when it is first created. Until then the list estimates its height from the rows
  it has measured (40 pixels before it has measured any; `.EstimatedItemSize(...)` changes that), so the scroll
  bar's thumb can move a little as you scroll. `.ItemExtent(height)` gives every row the same height and makes
  every position exact: use it for long lists of uniform rows.
- `.Gap(...)` and `.AlignItems(...)` work as on a column; `ScrollToIndex` and `ScrollToItem` (by key) bring an item into
  view, or [a place inside a long one](controls/containers.md#the-lazy-list); `FirstVisibleIndex` and
  `LastVisibleIndex` are tracked.
- **An item's node.** `MaterializedNode(index)` is the node that shows an item while the list has it built, and `null`
  when it has not: look it up when you need it rather than keeping it, since scrolling destroys it. With
  `.StickyHeaders(isHeader)`, `MaterializedNode(PinnedHeaderIndex)` is the header pinned at the top, where it is
  drawn, to measure or place something by it.

This row keeps its state in itself, and loses it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Lists.cs#row-state -->
```csharp
// Wrong: the row keeps its own state, which is lost whenever the row scrolls out of the list.
public sealed partial class MessageRow : Component
{
    private readonly Message _message;

    public MessageRow(Message message) => _message = message;

    [State] public partial bool IsStarred { get; set; }

    protected override Node Build() =>
        Row(
            Text(_message.Subject),
            Spacer(),
            Text(() => IsStarred ? "Starred" : ""),
            Button("Star", () => IsStarred = !IsStarred)
        ).Gap(8).AlignItems(Align.Center);
}
```
<!-- endsnippet -->

Star the first message, scroll to the end and back, and the star is gone: the row was destroyed when it left the
view and built again, with a new `MessageRow`, when it came back.

The list is described in full on `ListNode` (`src/Fuju/Nodes/ListNode.cs`), including scrolling across its axis
(`.ScrollsAcross(...)`), which the table control is built on, and `HierarchyList` for trees.

## Right-to-left layout

Layout is written in terms of a *start* and an *end* edge instead of left and right. In left-to-right layout start
is the left; in right-to-left layout (Arabic, Hebrew, Persian and other right-to-left scripts) it is the right, and
the whole layout is mirrored. The window's direction is set in its description:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/RightToLeft.cs#window -->
```csharp
protected override Window MainWindow() =>
    new Window("الملاحظات", new Size(480, 320), () => RightToLeft.Header())
    {
        Direction = LayoutDirection.RightToLeft,
    };
```
<!-- endsnippet -->

Every node inherits its parent's direction. `.Direction(...)` sets it for a subtree, which is how a left-to-right
fragment such as a phone number stays left to right in a right-to-left window; `AppWindow.Direction` changes the
window's while it runs.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/RightToLeft.cs#subtree -->
```csharp
public static Node PhoneNumber() =>
    Column(
        Text("رقم الهاتف"),
        Row(Text("+1"), Text("555 0100")).Gap(4).Direction(LayoutDirection.LeftToRight).TestId("number")
    );
```
<!-- endsnippet -->

The same code then lays out correctly in both directions. In this header, "Back" is at the left in left-to-right
layout and at the right in right-to-left layout, with the 16-pixel start padding beside it on either side:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/RightToLeft.cs#header -->
```csharp
public static Node Header() =>
    Row(
        Text("Back").TestId("back"),
        Spacer(),
        Text("Inbox").TestId("title")
    ).Padding(start: 16, end: 8);
```
<!-- endsnippet -->

What mirrors and what does not:

| Mirrors | Does not mirror |
|---|---|
| The order of a row's children, a wrapping line's, a horizontal list's | Vertical order: a column's children, a grid's rows, the lines of a horizontal `Wrap` |
| Padding, border widths and anything else given as `Insets` | Values given as `Edges` (physical left and right) |
| `Align.Start` and `Align.End` horizontally, `Justify.Start` and `End` | `.Translate(x, y)`: a positive x moves right in both directions |
| Grid columns (the first is on the right) | Corner radii given as `CornerRadii` (physical corners) |
| Corner radii given as `RelativeCornerRadii` | Images |
| Horizontal scroll offsets (zero shows the content's right edge) | Vector icons, unless the path is marked `MirroredWhenRightToLeft` |

Corner radii have a start/end form for shapes that are rounded on one side only, such as the first and last
segments of a segmented control. `RelativeCornerRadii.Start(r)` rounds both start corners and `End(r)` both end
corners; `new RelativeCornerRadii(topStart, topEnd, bottomEnd, bottomStart)` sets each. The background, border,
clip, shadow and focus visual follow them.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/RightToLeft.cs#segments -->
```csharp
public static Node Segments() =>
    Row(
        Stack(Text("Day")).Padding(12, 4).CornerRadius(RelativeCornerRadii.Start(4)).TestId("first"),
        Stack(Text("Week")).Padding(12, 4),
        Stack(Text("Month")).Padding(12, 4).CornerRadius(RelativeCornerRadii.End(4)).TestId("last")
    ).Gap(1);
```
<!-- endsnippet -->

`.Translate(...)` moves a node after layout, where it is drawn and where the pointer hits it, and stays physical: this
square is drawn 20 pixels to the right of the centre in both directions. If an offset should follow the direction, use padding or alignment
instead, or negate it yourself from `Node.ResolvedDirection`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/RightToLeft.cs#translate -->
```csharp
public static Node Nudged() =>
    Stack(
        Stack().Width(10).Height(10).Background(Color.Hex(0xC42B1C)).Translate(20, 0).TestId("nudged")
    ).AlignItems(Align.Center).Width(100).Height(10);
```
<!-- endsnippet -->

The direction of the *text inside* a text node is a separate matter, decided per paragraph by the Unicode
bidirectional algorithm; see [Text](text.md).

## Writing your own container

A container is a class derived from `Layout` that implements one method, `Arrange`: it measures its children with
the constraints it chooses, places them, and returns its own content size. This one divides its width equally:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Containers.cs#container -->
```csharp
/// <summary>A row that divides its width equally between its children.</summary>
public sealed class EqualRow : Layout
{
    private float _spacing;

    public float Spacing
    {
        get => _spacing;
        set
        {
            _spacing = value;
            InvalidateLayout();
        }
    }

    public void Add(Node child) => AddChild(child);

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (!constraints.HasBoundedWidth)
            throw new InvalidOperationException("An EqualRow needs a bounded width.");

        int count = children.Count;
        PixelGrid grid = children.Grid;
        float spacing = grid.Round(_spacing);
        float space = constraints.MaxWidth - spacing * (count - 1);
        float height = 0;
        float x = 0;
        for (int i = 0; i < count; i++)
        {
            // Equal shares in whole device pixels that still fill the width: each one ends where the running total,
            // rounded to the grid, ends. Each child is measured once, at exactly its share.
            float share = grid.Round(space * (i + 1) / count) - grid.Round(space * i / count);
            Size size = children[i].Measure(new Constraints(share, share, 0, constraints.MaxHeight));
            height = MathF.Max(height, size.Height);

            // Positions are measured from the start edge; right-to-left layout mirrors them afterwards.
            children[i].Place(x, 0);
            x += share + spacing;
        }

        return new Size(constraints.MaxWidth, height);
    }
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Containers.cs#use -->
```csharp
public static Node Choices()
{
    var row = new EqualRow { Spacing = 8 };
    row.Add(Button("Yes", () => { }).TestId("yes"));
    row.Add(Button("Not now", () => { }).TestId("not-now"));
    return Column(row).Width(300);
}
```
<!-- endsnippet -->

The rules:

- **Measure each child at most once per layout.** `children[i].Measure(...)` lays out the child's whole subtree;
  measuring it twice would do that twice and makes layout cost grow with the depth of nesting. A Debug build of
  Fuju throws an `InvalidOperationException` when a child is measured twice. The Fuju packages an application
  references are Release builds, which do not check, so in an application nothing reports the mistake. If a child's size
  depends on another's, measure the one that decides first, as `Row` measures its fixed children before it shares
  the rest between the growing ones. (`Grid` and `Wrap` measure a child again only where it stretches to a size its
  siblings decided, and keep the sizes they have measured, so nesting them does not multiply the work.)
- **The constraints are for the content**: the container's padding has already been taken off, and positions are
  relative to the content's top start corner. The size you return is clamped to the constraints afterwards.
- **Results are whole device pixels without your help**: `Measure` rounds the constraints you pass to the nearest device
  pixel, a child's size is on that grid, and `Place` rounds the position. What is left to you is dividing space:
  shares computed as `space / count` round each on their own and may no longer add up to the space, leaving a gap or an
  overlap of a pixel. Round the running total instead, as `EqualRow` does with `children.Grid` (a `PixelGrid`, whose
  `Share` divides by weights the same way), and round a spacing of your own with `Grid.Round`.
- **Work from the start edge.** `Place(x, y)` takes `x` as the distance from the start edge, and in right-to-left
  layout Fuju mirrors every placement after `Arrange` returns, so the container above is right in both directions
  without a line about direction. `children.Direction` tells you the direction for the rare layout that is not
  symmetric.
- **Hidden children are not passed to you**, and the children of `Show`, `For` and `Dynamic` inside your container
  arrive as if they were its own.
- A property that changes the arrangement calls `InvalidateLayout()`, as `Spacing` does above. `child.Node` gives
  you a child's own modifiers (`GrowFactor`, `HorizontalSelfAlignment`, ...) to honour.
- **To align by text**, read `children[i].FirstLine` after measuring the child. Your container is then laid out
  again whenever that line moves, even where the child's size cannot change. `BaselineGroup` places the children the
  way a row aligned by baseline does, centred when the container is taller:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Containers.cs#baseline -->
```csharp
/// <summary>Children side by side, aligned by their first line of text as a row aligned by baseline places them.</summary>
public sealed class BaselineStrip : Layout
{
    private TextLine[] _lines = [];

    public void Add(Node child) => AddChild(child);

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int count = children.Count;
        if (_lines.Length < count)
            _lines = new TextLine[count];

        var group = new BaselineGroup(children.Grid);
        float width = 0;
        for (int i = 0; i < count; i++)
        {
            Size size = children[i].Measure(new Constraints(0, float.PositiveInfinity, 0, constraints.MaxHeight));
            _lines[i] = children[i].FirstLine;
            group.Add(_lines[i], size.Height);
            width += size.Width;
        }

        // As tall as the group, unless the constraints make it taller: then the group is centred.
        Size own = constraints.Constrain(new Size(width, group.Height));
        float top = group.OffsetIn(own.Height);
        float x = 0;
        for (int i = 0; i < count; i++)
        {
            children[i].Place(x, top + group.TopOf(_lines[i], children[i].Size.Height));
            x += children[i].Size.Width;
        }

        return own;
    }
}
```
<!-- endsnippet -->

This is the mistake the first rule forbids:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Layout/Containers.cs#twice -->
```csharp
// Wrong: a container may measure each child once per layout. A Debug build of Fuju throws here.
public sealed class TwiceMeasuringRow : Layout
{
    public void Add(Node child) => AddChild(child);

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size natural = children[0].Measure(Constraints.Unbounded);
        Size doubled = children[0].Measure(Constraints.Tight(new Size(natural.Width * 2, natural.Height)));
        children[0].Place(0, 0);
        return doubled;
    }
}
```
<!-- endsnippet -->

The built-in containers in `src/Fuju/Layout/Containers.cs`, `GridLayout.cs` and `WrapLayout.cs` are written the
same way and are the best examples to read. Gallery demonstrations of every container are in
[`samples/Gallery`](../../samples/Gallery).

Next: [Styling and themes](styling.md), or [Text](text.md).
