# Layout, input and accessibility

This file states how the core assembly `Fuju` lays nodes out (the protocol, invalidation, direction, the containers,
scrolling and the lazy lists), how it routes pointer, keyboard and scroll input and moves focus, and how it builds
the semantic tree that assistive technologies read. It is part of the architecture document; the principles, the
layers, the coding rules and the map of every section title are in [`../architecture.md`](../architecture.md). The
frame that runs layout, the nodes and the scopes are in [`ui-model.md`](ui-model.md); what the platforms deliver
(input events, the accessibility adapters) is in [`platforms.md`](platforms.md). The guide pages
[Layout](../guide/layout.md) and [Accessibility](../guide/accessibility.md) teach the same to application authors.

## Layout

### The protocol

Containers decide layout. A parent passes constraints (minimum and maximum size, `src/Fuju/Layout/Constraints.cs`)
down; the child narrows them by its own sizing (limits, fixed size, aspect ratio), measures its content and reports a
size clamped to them; the parent positions the child. Sizes and positions are in logical pixels. One layout pass is a
`LayoutPass` (`src/Fuju/Layout/LayoutPass.cs`); the window runs it (step 5 of "One frame" in
[`ui-model.md`](ui-model.md)).

**Layout results lie on the device pixel grid.** Every node's size and its position relative to its parent are whole
numbers of device pixels in each axis, multiples of `1 / scale` (`PixelGrid`, `src/Fuju/Layout/PixelGrid.cs`; the pass's
`LayoutPass.Grid`, a container's `LayoutChildren.Grid`, from `WindowHost.Scale`). Painting rounds every edge and baseline
by its absolute position (see "Painting and retained paint" in [`graphics.md`](graphics.md)), so with layout on the grid
a subtree paints the same pixels wherever it is placed, and things that share an edge in layout share it on screen.
Rounding happens at two choke points, so that every container and every node that measures itself is covered:

- `Node.Measure` rounds the constraints (after the node's limits, fixed size and aspect ratio) and the padding to the
  nearest grid value, and the content's size plus padding up, then clamps: a grid value between grid values. A text is
  therefore never given less width than it asked for; `TextNode` breaks lines at its width plus the float error a grid
  value carries (`PixelGrid.Slack`), so a text measured unbounded fits the width it was rounded up to.
- `Node.SetPosition` rounds to the nearest grid value (`LayoutChild.Place` and `LayoutPass.Mirror` go through it), which
  takes care of centring offsets, baseline offsets and scroll offsets: a scroller keeps the offset it is given, and its
  content is placed at the offset rounded.

What a container must do itself is keep parts adding up to the whole: the free space a row shares between its growing
children and a grid between its star tracks (`Distribution.Share`) is rounded by running totals, so that the shares
are on the grid and still sum to the space, and a share held at a limit stays at it; gaps, grid tracks (fixed, auto
spreads, star tracks sized to content), a list's gap and fixed item extent, scroll bar arrows and thumb, and the text
editor's centring and bands are rounded where they are computed; `Layout` rounds the content size `Arrange` returns
before mirroring. Halfway goes to the larger value. Grid values are inexact in floats at fractional scales
(`27 / 1.25`), so every rounding allows a tolerance of 1/1024 of a device pixel plus about eight units in the last place
(`PixelGrid.Tolerance`): a value already on the grid stays where it is, and a half rounds the same way everywhere. Tests:
`PixelGridTests.EveryPositionAndSizeIsWholeDevicePixelsAndAScaleChangeLaysOutAgain`,
`PixelGridTests.TheSameSubtreeAtTwoPlacesShowsTheSameDevicePixelDistances`.

- **A change of scale lays everything out again** (`WindowHost.OnScaleChanged`): every node of the window and its
  overlays is marked, since a measurement cached under the same constraints was rounded to the old grid. A popup is
  measured on its owner's grid until its own window reports its scale.
- **Inside a `ViewboxNode`** the grid is the window's, in the child's own coordinates: the child is measured unbounded,
  before its scale is known, and the scale is a paint-time transform painted without snapping (`subpixel`). The
  viewbox's own size, and the scaled child's box it aligns, are on the window's grid, so the viewbox as a whole paints
  the same wherever it is. A `ScrollViewNode`'s zoomed extent is rounded up the same way.
- **Text lines** are on the grid too: see "Paragraph layout" in [`text.md`](text.md).

A container derives from `Layout` (`src/Fuju/Layout/Layout.cs`) and implements one function that measures and places
its children:

```csharp
protected override Size Arrange(LayoutChildren children, Constraints constraints)
```

- The constraints are already reduced by the padding; the returned content size is clamped to them afterwards.
- Hidden children are not passed in; the children of `Show`, `For`, `Dynamic` and `Await` are passed as the
  container's own.
- **Each child is measured at most once per pass.** A Debug build of Fuju enforces it: measuring a node twice in one
  pass throws (`Node.CheckMeasuredOnce`, `[Conditional("DEBUG")]`). Release builds, and so the published packages, do not check,
  so a container that breaks the rule fails only when Fuju itself is built in Debug. A clean child measured again
  under the same constraints and direction returns its cached size, but the call still counts as its one
  measurement. `List` is written to this rule; `Grid` and `Wrap` measure again only the children that stretch to a size
  their siblings decided (`ChildMeasures`, below).
- `Place(x, y)` is relative to the content's *start* edge (see "Direction").
- **A node reports its first line of text** (`Node.FirstLine`, a `TextLine`: the baseline and the middle of the
  letters, down from the node's top; `src/Fuju/Layout/TextLine.cs`), as of its last layout, for a parent to align by
  (`LayoutChild.FirstLine`, read after measuring the child). The protected virtual `GetFirstLine` finds it: by default
  the first visible child that has one (looking through fragments, as `LayoutPass.Gather` does), moved by the child's
  position and scaled as the node shows it (`ScaleOfChild`). `TextNode` gives its first laid-out line inside its padding
  (its `Baseline` includes the half-leading of a fixed line height), with the letters' middle of its default font at
  its size (`FontMetrics.LetterMiddle`). `TextEditorNode` gives its text's first line where it is unscrolled (below the
  header, centred in a single-line field), so a label beside a field aligns with the typed text and the placeholder
  alike. A `Scroller` (`ScrollViewNode`, the lists) gives none: its content moves. `Node.LastLine` and `GetLastLine` are the
  same from the other end, for `Align.LastBaseline`: the last visible child's last line, a text's last laid-out line, and
  a text area's only while all its text is in view.
- The framework's nodes that are not containers in this sense (among them `ScrollViewNode`, `ListNode`, `ScrollBar`,
  `TextNode`, `TextEditorNode`, `IconNode`, `ImageNode`, `ViewboxNode`, `ProgressRing` and many controls) override
  the protected internal `Node.MeasureContent` instead of `Arrange`; a node that places children this way must mirror
  its placements itself.

Spacing between children is `.Gap()` (on rows, columns, grids, wraps and lists; grids and wraps also have separate
gaps per axis); space inside a node is `.Padding()`, given as direction-relative `Insets`. A border is drawn inside
the node's bounds and takes no layout space: `.Border(1, ...)` changes neither the node's size nor where its content
goes, so content overlaps a border unless padding makes room for it.

### Invalidation and relayout boundaries

- A property that can change the node's own size calls `InvalidateLayout` (children added, removed or moved;
  padding; a container's gap, alignment, justification or tracks). It marks the node and its ancestors up to the
  nearest relayout boundary, which is scheduled with the window (`Node.Propagate`, `src/Fuju/Nodes/Node.cs`;
  `WindowHost.ScheduleLayout`). A property that changes how the parent places the node (visibility, fixed size, grow
  factor, limits, aspect ratio, self alignment, grid cell and span) marks the parent too.
- **A node whose constraints are tight becomes a relayout boundary** after it is measured: a change inside it cannot
  change its size, so the window re-runs it alone with its last constraints (`WindowHost.Layout`). Tests:
  `AChangeInsideAFixedSizeNodeLaysOutOnlyThatSubtree`, `AChangeThatResizesANodeLaysOutItsAncestorsButNotCleanSiblings`,
  `ARelayoutBoundaryKeepsTheInheritedDirection`.
- **The exception: a first line that was read.** A parent that aligned by a child's first line depends on something
  that can change while the child's size cannot (a font size inside a box of fixed size). Reading `Node.FirstLine`
  sets `FirstLineRead` on the node, and the default search sets it on every node it visits; `Propagate` does not stop
  at a boundary that carries it, and clears it on every node it passes, so the change lays the reader out again and the
  reader, reading anew, sets it again. The flag outlives the node's own measurements (which set `LayoutBoundary`
  afresh), so a boundary laid out alone in between still passes the next change on. Test:
  `ARowAlignedByBaselineFollowsAFontChangeInsideAFixedSizeChild`.
- `InvalidateOwnLayout` (protected internal) schedules a node alone, for changes that can alter neither its size nor its first
  line (list scrolling, the text editor's caret).
- While a node's content is measured it counts as needing layout, so mutations made during layout (the lazy list
  creating items) do not propagate upward.
- A node measured again is marked for paint; a paint-only change (a colour, an opacity) does not lay out
  (`TransitionTests.AnAnimatedPaintPropertyRepaintsAndALayoutPropertyLaysOutEachFrame`). A node whose position changes marks its parent for paint (`Node.SetPosition`;
  see "Painting and retained paint" in [`graphics.md`](graphics.md)).

### Direction

Layout is written in start and end terms; vertical layout is the same in both directions
(`src/Fuju/Layout/Direction.cs`). A window starts in `Window.Direction` (left to right by default) and can change it
at run time through `WindowHost.Direction`; a subtree sets its own with `.Direction(...)` (`Node.FlowDirection`;
`LayoutDirection.Inherit` by default). `Node.ResolvedDirection` is the direction as of the last layout. A change of
direction counts as a change of constraints.

- **What is mirrored.** `Arrange` placements (the framework mirrors them after `Arrange` returns, so a container
  written once is correct in both directions), the default overlay of a plain node's children, padding and border
  widths (`Insets` with `Start`/`End`), corner radii given as `RelativeCornerRadii` (`src/Fuju/Layout/RelativeCornerRadii.cs`:
  the fill, border, clip, backdrop layer, shadow and focus visual follow them, and a transition of them mirrors
  rather than restarts on a direction change), horizontal `Start`/`End` alignment and justification, grid columns,
  horizontal wrapping, the line position of text in a wider node, scroll offsets and wheel and arrow deltas, scroll
  bars (the vertical bar stays on the end edge, which is the left in right-to-left layout), list item positions and
  cross-axis list scrolling, and vector icons whose path is marked `MirroredWhenRightToLeft`. Painting and hit testing
  use the mirrored physical positions. Tests: `tests/Fuju.Tests/Layout/DirectionTests.cs`,
  `GridTests.EachRowAlignsItsChildrenByBaselineSizedAndCentredAsAGroup` and
  `WrapTests.EachLineAlignsItsChildrenByBaselineAndCentresTheGroupInATallerLine` (each also mirrored),
  `ScrollBarModeTests.BarsBesideTheContentTakeItsSpaceAtTheEndEdge`, `ListTests.AHorizontalListFlowsFromTheStartEdge`,
  `tests/Fuju.Tests/Styling/RetainedStyleTests.Radii.cs`, `PathPaintTests.DirectionalGlyphsMirrorInARightToLeftLayoutAndOthersDoNot`.
- **What is not, by decision.** `CornerRadii` (physical corners, for shapes that do not mirror), `.Translate` (a
  physical paint-time offset: a positive x moves right in either direction), images, and icons whose path is not
  marked. Text shaping takes no direction: the order of glyphs in a line comes from the text system (see "Text" in
  [`text.md`](text.md)).
- **Rule:** everything added to layout must work mirrored, with a test in right-to-left layout. Read
  `LayoutChildren.Direction` only for an arrangement that is not symmetric.

### Sizing limits

`.MinWidth`, `.MaxWidth`, `.MinHeight`, `.MaxHeight`, `.Width`, `.Height` (`NaN` sizes to content) and `.AspectRatio`
(`src/Fuju/Layout/LayoutExtras.cs`, `Node.Layout.cs`). They apply in that order: the limits narrow the parent's
constraints but are clamped into them, so the parent always wins and a tight constraint is never loosened; a fixed
size is clamped into the limits; the aspect ratio takes the available width (else height), is corrected to the
limits, and is ignored when the constraints are tight or both axes are unbounded. Growing children respect their
main-axis limits. Tests: `tests/Fuju.Tests/Layout/SizingTests.cs`.

### Row, Column and Stack

`LinearLayout` (`src/Fuju/Layout/Containers.cs`) measures the children that do not grow first, unbounded along its
axis; if the axis is bounded, the growing children then share the free space in proportion to their grow factors
(`Distribution.Share`) as tight constraints; on an unbounded axis they take their natural size. Across the axis each
child gets the container's maximum, forced to it when the alignment is `Stretch`. The container fills its axis when
anything grows and fits its content otherwise. `.Justify` distributes along the axis (`Start`, `Center`, `End`,
`SpaceBetween`), `.AlignItems` across it, and a child's `.AlignSelf` overrides it. `Spacer()` grows with factor 1.
Across a row, the children aligned `Align.Baseline` form one group (`BaselineGroup`,
`src/Fuju/Layout/BaselineGroup.cs`, public so that a container outside the core places children the same way; the
wrap's lines and the grid's rows use it too): the children with a first line have their baselines on one line, and one
without has its centre on the letters' middle of the child whose letters are tallest (largest `Baseline - Middle`); the
shared baseline is as low as the deepest first baseline, or as a child without text needs to keep its top in the group,
rounded to the nearest device pixel; first lines are on the grid already, so the baselines meet exactly. With no text
among them the children are centred on each other, which puts the tallest at the top. The group's height
(`BaselineGroup.Height`) is the lowest bottom of its members, computed from the extremes it keeps without storing
them. The row is as tall as the group, or as its constraints or a taller child aligned otherwise make it; such children
are never stretched. In a row taller than the group the group is centred as a whole (`BaselineGroup.OffsetIn`): half the
free space, rounded to the grid once and added to every member's top, so distances inside the group stay as they are and
`Baseline` serves wherever `Center` would beside text. A child aligned `Align.LastBaseline` joins the same group with its
last line (`LinearLayout.LineOf`), rather than a group of its own as in CSS, so a first and a last line can share a
baseline (`AChildAlignedByItsLastLineSharesTheBaselineOfTheFirstLinesBesideIt`). The row's own first line is still found by the default search,
from where its children are placed, and the dependency on its children's lines is the one described under "The
exception: a first line that was read". Elsewhere (a column's cross axis, `Stack`, a vertical `Wrap`, a `Grid`'s
columns, the lists, `Viewbox`, `RelativePanel`, image alignment) `Baseline` is `Start` and `LastBaseline` is `End`. Tests:
`ARowAlignedByBaselineLinesUpFirstLinesAndCentresTheRestOnTheLetters`, `ARowTallerThanItsBaselineGroupCentresTheGroupAsAWhole`,
`WithoutTextBaselineAlignedChildrenAreCentredOnEachOtherAtTheTop`.
`Stack` (`StackLayout`) measures every child with its maximum and aligns each per axis; it is as large as its largest
child.

### Grid

Tracks are typed values (`src/Fuju/Layout/GridTrack.cs`): a number is a fixed track, `Auto` sizes to content, `Star`
shares the rest, `2 * Star` weighs a share, and `.AtLeast`/`.AtMost` limit a track:
`Grid(columns: [Auto, Star, 2 * Star, 120], ...)`. Children are placed with `.Cell(column, row)` and
`.Span(columns, rows)`; explicit cells are placed first, the rest fill free cells row by row; rows beyond those given
are `Auto`.

To measure most children once, tracks are sized in a fixed order (`GridLayout.cs`): fixed tracks; `Auto` columns from the
children that span no `Star` column; `Star` columns share what is left; the remaining children outside `Star` rows
are measured with their final widths and size the `Auto` rows; `Star` rows share the height and their children are
measured last. A child that stretches across an `Auto` column is measured again at the column's width before the rows
are sized, and one that stretches down an `Auto` row at the row's height last (CSS Grid's order).

`ChildMeasures` (`src/Fuju/Layout/ChildMeasures.cs`, shared with `Wrap`) does these measurements and keeps a layout in
which nothing changed from measuring or allocating anything. Measuring a child up to three times would multiply with every
such container nested in another; three rules keep the number per node constant however deep the nesting
(`NestingDoesNotMultiplyHowOftenAChildIsLaidOut`):

- **Sizes are kept by constraints**, up to eight per child, until the child changes. One level asks the next about few
  different constraints, whatever the depth.
- **Sizing is not laying out.** While a container measures a child it will measure again (`LayoutPass.IsSizing`),
  containers inside leave out the final sizes of their children, which do not change their own size. A node that holds
  something left out is marked and measured again in the end, even under the same constraints. Reading a line of its text
  (`Node.FirstLine`, `LastLine`) finishes its layout first, so rows aligned by baseline at every level cost a few
  layouts per level instead.
- **Offering less is not asking anew.** A child that took less than a finite extent it was offered in this layout, and
  still fits, keeps that size. One that fills what it is offered took all of it and is measured again.

The later measurements give a child a fixed size that came from its siblings, which must not make it, or a node inside
it, a relayout boundary: a change inside would no longer reach the grid and its row would not grow.
`LayoutPass.IsMeasuringAgain` therefore lets no node become a boundary while a size its container keeps was measured
under other constraints where it was none. Tests: `tests/Fuju.Tests/Layout/StretchedTrackTests.cs`.

Vertically, the children aligned `Align.Baseline` whose cells start in a row form that row's `BaselineGroup`; a child
spanning several rows joins the group of its first row (CSS Grid's start-most row). Their first lines are read once, when
the children that size `Auto` rows have all been measured; a member then needs its top in the group plus its height,
which `Auto` rows grow to (a spanning member spreads it as any spanning child does), and so do `Star` rows sized to
content. Members that also span a `Star` row of a bounded grid are measured last and join their group at placement,
growing no `Auto` row. Each group is centred in its row by the members that end there, the offset limited so that no
member spanning further rows passes the end of its area; a row whose members all span further keeps its group at the
top. Tests: `tests/Fuju.Tests/Layout/GridTests.cs`, `GridTests.EachRowAlignsItsChildrenByBaselineSizedAndCentredAsAGroup`.

### Wrap

`WrapLayout` flows children along an axis and starts a new line when the next one does not fit
(`src/Fuju/Layout/WrapLayout.cs`). Each child is measured with at most the main-axis maximum; a child too long
for any line gets a line of its own; an unbounded axis gives one line. As CSS's `flex-wrap`, a line's growing children
then share what it has left on top of their own sizes, and those that `Stretch` are measured again as thick as the
line, both through `ChildMeasures`; lines are not stretched to a thicker container. In a horizontal flow, the
children of a line aligned `Align.Baseline` form a `BaselineGroup` once the line's children are known; the line is at
least as thick as the group, which is centred in a thicker line as in a row. Tests: `WrapTests.cs`,
`WrapTests.EachLineAlignsItsChildrenByBaselineAndCentresTheGroupInATallerLine`.

### ScrollView

`Scroller` (`src/Fuju/Layout/Scroller.cs`) is the base of `ScrollViewNode` and `ListNode`: it owns the offset, viewport and
content size as tracked state, clips its content and is focusable. The offset is clamped to the content; only a
finger's pull past an edge shows the content beyond it, where the platform shows one (see Touch below).

- `ScrollViewNode` measures its content unbounded along the scrolling axes and takes the content size clamped to its own
  constraints, so it scrolls only where its size is limited. Its padding scrolls with the content.
- **Scrolling never lays out.** It moves the content and repaints; the content's position is the offset rounded to
  the device pixel grid, so retained paint replays the content moved by whole device pixels (`ScrollingRepaintsWithoutLayout`, `RetainedPaintTests.ScrollingByWholePixelsReplaysTheContentMoved`).
  The bars are laid out again only when the extents change.
- **Wheel and trackpad** events are taken only if the container can move in that direction, else they go to the outer
  container; a trackpad gesture and its momentum stay with the container that took it
  (`ScrollPolishTests.AGlideStopsAtTheEdgeAndTheNextNotchGoesToTheOuterContainer`,
  `AGestureAndItsMomentumStayWithTheContainerThatTookIt`). A container of one axis takes its own component
  of an event (`ScrollDefaultTests`), except where a container around it scrolls along the other axis and overflows
  there: an event, with phases or without, whose angle is nearer that axis (vertical from 45 degrees on, as Compose's
  `toSingleAxisDeltaFromAngle`) then bubbles on whole, or moves nothing while the gesture is the inner container's
  (`ScrollGestureTests`). Precise deltas apply at once; wheel notches glide to their
  target (`Scroller.SmoothScrollDuration`), and at an edge the glide stops and the next notch goes to the outer
  container. A vertical wheel delta with `Shift` scrolls horizontally (precise deltas are not converted); unshifted
  vertical wheel events pass through horizontal-only containers to enclosing vertical scrollers
  (`AVerticalWheelScrollsAHorizontalContainerOnlyWithShift`). A `ScrollViewNode` whose zoom is enabled takes the
  primary modifier with the wheel as a zoom before it scrolls.
- **Touch and pen** (`src/Fuju/Layout/Scroller.Touch.cs`, installed by the first scroller). A pen's tip pans as a
  finger does (`TouchScroll.Pans`), as on Windows, iOS, Android and the web; pressed with its barrel button it is a
  secondary press, and where a drag takes pens (`DragPointers.Pen`), in a text editor, where it selects, and on a
  scroll bar it does that instead (`APensTipPansAsAFingerDoesExceptWhereADragTakesPens`). Over selectable text it
  taps, double-taps and holds as a finger does. What follows says finger for both. A finger that moves more than a
  slop (`TouchScroll.TouchSlop`, 8 logical pixels) over a scroller pans the nearest enclosing one that can move along
  the drag's main axis, else the nearest that can move at all, and cancels the press so nothing is clicked; lifted at
  speed, it flings. Who takes the drag is asked once, at the slop, from the pressed node outwards: each pointer
  tracker and each scroller on the way. A tracker that prevents touch scrolling (`.Draggable` without an axis, an
  expanded scroll bar) takes it; one with an axis takes a finger only along it, and with a direction only that way
  (`DragDirection`: a pull to refresh takes a pull down and leaves a push up to the scrollers around); one that lifts
  only held fingers (a drag source, `DragPointers.HeldTouch`) takes a finger held still for the long-press time first.
  A scroller takes it if it moves along the drag's main axis; past all of them, the nearest scroller pulled past an
  edge, else the nearest that moves at all. The scroller that took the drag keeps it and its fling to the end
  (`ScrollDefaultTests`); only one that chains its pan (`Scroller.ChainsPan`), or that has a `NestedScrollConnection` on
  it or above it, shares it with the scrollers around (`Scroller.Nested.cs`, `NestedScrollTests`). A scroller the user
  may not scroll (`Scroller.IsUserScrollEnabled` off) is passed over in all of this, by the pan, the wheel, the keys and
  the chains, as if it were not there; code and focus still move it. A tracker around the press's own that takes the drag takes the press
  from it (`WindowHost.HandPressTo`): a pull to refresh around a list whose item swipes across still pulls. The
  finger's speed, for a fling, a drag's `DragEventArgs.Velocity` and a scroll gesture's `ScrollEventArgs.Velocity`
  (from its deltas, counted from its `Began`), is measured alike (`PointerVelocity`: over the last 150 ms, at most
  AOSP's 8000 a second), between the times the system gives its events
  ([platforms, "Event time"](platforms.md)), which pointer, scroll, pinch and drag events carry as `Timestamp`. The thin indicator a
  finger sees is not interactive: a finger on it pans. Where the platform shows a pull past an edge
  (`IPlatform.TouchOverscroll`; `Scroller.Overscroll.cs`), a finger that drags overflowing content past an edge pulls
  it there, and a fling that reaches an edge carries on past it; a spring takes it back. On iOS the pull moves the
  content with UIScrollView's resistance, and the content goes back, or a fling carries it past the edge and back, by
  UIScrollView's bounce, with its deceleration rate; a finger that lifts past the edge hands the bounce the speed the
  content was shown moving at, which approximates UIKit (whose choice of speed there is not known), and the fling
  before the edge decelerates as Fuju's flings do everywhere, not at UIKit's rate. On Android 12 and later it stretches the content along the drag from the edge it is
  pulled past, by at most about three hundredths, with the intensity, spring and fling absorption of Android's
  `EdgeEffect`; the content is painted unstretched and shown stretched, so it replays as the stretch changes. The offset
  stays at the edge: the pull only moves or stretches what is painted and hit. `Scroller.Overscroll` reads the pull,
  tracked, for a pull to refresh around a list to show its indicator while the list keeps the finger. Tests:
  `tests/Fuju.Tests/Layout/TouchScrollTests.cs`.
- **Pinch** (`src/Fuju/Input/Pinch.cs`, installed by the first `.OnPinch` or zooming scroll view). A second finger
  that lands while the first is down belongs, with the first, to the nearest node around both that takes a pinch
  (`.OnPinch`, a `ScrollViewNode` whose zoom is enabled, which zooms about the point between the fingers and pans as it
  moves): the first finger's press, long press and pan end, and no other node sees the fingers until they lift. The
  pinch starts, its scale and its rotation counting from there, once the distance between the fingers has changed by
  more than twice the touch slop (Android's `ScaleGestureDetector`; UIKit gives no figure), the fingers have turned
  round each other by an arc as long (Fuju's own rule), or the point between them has moved by more than the touch slop
  (Compose's `detectTransformGestures`, Flutter's `ScaleGestureRecognizer`), so that two fingers moving together pan;
  Android's least span for a pinch, 27 mm, is not applied. The
  rotation is the turn of the line between the fingers, in radians clockwise, added up move by move so that it goes on
  past half a turn. A trackpad's pinch and rotation, as the platform reports them as one (`IWindowEvents.OnPinch`:
  macOS' magnify and rotate, UIKit's pinch and rotation recognizers, Wayland's pinch, Safari's gesture events), go to
  the nearest taker under the pointer. Tests:
  `tests/Fuju.Tests/Input/PinchTests.cs`.
- **Keys.** The focused scroller, and one an unhandled key bubbles to, handles the arrows (`LineStep`), Page Up/Down and
  Space (seven eighths of the viewport) and Home/End, without Control, Alt or Meta; a key that cannot move it is left
  for its ancestors. `Scroller.BringIntoView` reveals a node through every enclosing scroller; keyboard focus uses it.
- **Scroll bars** (`src/Fuju/Layout/ScrollBar.cs`) follow WinUI's auto-hiding bar: a thin indicator while the content
  moves or the pointer is over the container, which fades two seconds later (a delayed frame, not a frame per
  refresh), and which expands into a full bar with track and arrows while the pointer rests on it. They sit at the
  end and bottom edges as overlays. Where the system's setting asks for bars that never hide
  (`ScrollBarMode`, reported as `SystemAppearance.ScrollBars` and applied in `ScrollBar.Mode.cs`), they stay expanded, and with
  `AlwaysBeside` they sit beside the content and take their space from the viewport (`ScrollBarModeTests`). Their
  colours are the theme tokens of `ScrollBarColors`; their sizes, timing and drawing are the design's
  `ScrollBarPresenter` (`Design.ScrollBars`, `ScrollBarPresenterTests`). Thumb dragging, track presses and arrow repeats use the internal
  `IPointerTracker` (`src/Fuju/Layout/IPointerTracker.cs`), the same mechanism the public `.Draggable(...)` behaviour
  uses (`src/Fuju/Controls/Drag.cs`).

### The lazy List

`List(source, key, template)` (`src/Fuju/Nodes/ListNode.cs`) creates nodes only for the items in the viewport plus
`OverscanExtent` (120 logical pixels by default) on each side, and destroys the others with their scope and state.
Nodes are not recycled: state belongs in the data, not in the item nodes.

- The list needs a bounded main axis and throws otherwise; items are measured once per layout, unbounded along the
  axis and, across it, with the list's constraints, stretched to its cross extent unless they align otherwise. With an
  unbounded cross axis the list takes its widest materialised item
  (`ListTests.AListWithAnUnboundedCrossAxisTakesItsWidestItem`).
- **Extents.** Item extents are kept in `ExtentIndex` (`src/Fuju/Layout/ExtentIndex.cs`): two Fenwick trees give prefix
  sums in O(log n); unmeasured items count as the current estimate (the measured average, else `EstimatedItemExtent`),
  so changing the estimate costs nothing; sums are doubles because long lists reach millions of pixels.
  **`FixedItemExtent`** (`.ItemExtent(h)`) is a separate path: every item takes exactly that extent, positions are
  computed rather than summed and a jump to any offset lands exactly (`AFixedExtentSizesEveryItemAndMakesJumpsExact`).
- **The scroll position is an anchor**: the first visible item and the offset into it. Layout places the anchor first,
  so items measured for the first time, or changing size, move only content on the far side of it and visible content
  never jumps (`MeasuringNewItemsNeverMovesVisibleContentInEitherDirection`,
  `InsertingAndRemovingAboveTheViewportKeepsTheVisibleContent`,
  `AnItemAboveTheViewportThatChangesHeightMovesNothingVisible`). The reported offset and content size are therefore
  estimates, corrected only in the scroll bar; jumping with `ScrollTo` or a thumb drag lands where the estimates say.
  `FirstVisibleIndex` and `LastVisibleIndex` are tracked (`TheVisibleRangeIsReportedAndTracked`). At its very top a
  list stays at the top when items are inserted before the first, as scroll anchoring on the web and a UIKit table
  view do, so that they show; `KeepsItemsInViewAtStart` keeps the items in view there too, WinUI's
  `ItemsUpdatingScrollMode.KeepItemsInView` (`AListAtItsVeryTopShowsItemsInsertedBeforeTheFirst`).
- **Keys** must be unique: a key received twice throws
  (`StateListSpliceTests.ListHandlesOverflowClearReplaceAllSortAndDuplicateKeys`); the anchor follows its key, and if
  the anchor item is removed the first surviving item that was materialised keeps its place
  (`ListTests.RemovingTheAnchorKeepsTheNextItemInPlace`). The item that contains focus is never destroyed by scrolling; only
  materialised items take part in Tab order.
- **Scrolling across the axis.** With `ContentCrossExtent` set (`.ScrollsAcross(extent)`), the list also scrolls
  across, with a second bar. An ordinary item is measured with the content's cross extent and moved; an item that
  implements the internal `ICrossScrollFollower` (a table row) is measured with the viewport's cross extent and told
  the visible part, so that it creates only the cells in view: that is how horizontal virtualisation is built
  (`AListScrollsAcrossOverItsCrossExtent`, `AFollowerIsToldTheVisiblePartAndKeepsTheViewportWidth`). The list adds
  no overscan across the axis; what a follower creates is its own (a table row creates no cells beyond the viewport,
  `TableLine.Overscan` in `src/Fuju/Controls/TableViewParts.cs`).
- **Splices.** The private protected `ApplySplice` applies "these items at this index were replaced by those" without
  matching keys, for a source that reports its own changes: the hierarchy list's rows, and a `StateList`, whose
  recorded changes (one insertion, removal, move or replacement, or a batch of them) the list applies instead of
  matching every key, falling back to matching by key when the record cannot be used
  (`StateListSpliceTests.ListSplicesKeepMaterializedNodesWithoutReKeyingAndMaintainIndexOf`). The internal
  `StartAtTopOnNextChange` makes the next change show the list from
  its first item (a table's new sort order).
- **Enter and exit.** Items added by a source change enter when they are created; items brought in by scrolling do
  not. Removed items with an exit style stay until it ends (see "Nodes" in [`ui-model.md`](ui-model.md)).
- **Text selection.** A selection area holds its ends in a list by item index, not by node, and is told of source
  changes and of the list leaving through the internal `ListSelection` hook. `BuildDetached` builds an item that is
  not materialised in a scope of its own, without mounting or laying it out, for a copy to read;
  `.SelectionText(...)` and `.SelectionItemContent(...)` (`AppendSelectionOf`) give a whole item's text, or its text
  and other formats, from its data instead. `ItemsTakePresses` marks
  a list whose rows are controls (a table's, a tree's), which an area passes over. See "Selection" in
  [`text.md`](text.md).
- **Allocation and layout cost.** Scrolling within the created range allocates nothing
  (`ListTests.ScrollingWithinMaterialisedRowsAllocatesNothing`)
  and does not lay out the list's ancestors when the cross axis is bounded (`ScrollingDoesNotLayOutTheListsAncestors`).
- Tests: `tests/Fuju.Tests/Layout/ListTests.cs`, `ListCapabilityTests.cs`, `ListStickyHeaderTests.cs`,
  `tests/Fuju.Tests/State/StateListSpliceTests.cs`, `tests/Fuju.Tests/Controls/ListAnimationTests.cs`.

### The hierarchy list

`HierarchyList(roots, key, children, template)` (`src/Fuju/Nodes/HierarchyListNode.cs`, factory in
`src/Fuju/UI.Layout.cs`) is a lazy list over a hierarchy flattened to its visible rows: the roots and, under each
expanded item, its children; the tree control is built on it.

- Expanding or collapsing an item inserts or removes its descendants' rows as one splice, so the cost is the number of
  rows changed plus one pass over the visible rows, whatever the size of the hierarchy; items under no expanded item
  are never asked for their children (`ExpandingInsertsTheChildrenAndCollapsingRemovesThem`). Rows inserted or
  removed above the viewport leave the visible content where it was.
- The roots and each expanded item's children are read by computations of their own: a children collection that
  changes rebuilds only that item's rows, matched by key (`AChildrenCollectionThatChangesRebuildsOnlyItsRows`).
  Expansion is kept by the list or bound to the application (`ExpansionCanBeBoundToTheApplication`).
- With a loader, children load the first time an item is expanded, in the list's scope with its token, under a
  placeholder row, and the loaded children are kept until `Reload`; a failed load collapses the item and goes to the
  application's error handler (`AFailedLoadCollapsesTheBranchAndReloadDiscardsTheCancelledResult`). The
  loader overloads create a separate object, so a
  synchronous tree does not link `Task`.
- Keys must be unique in the whole hierarchy.

## Input routing and focus

The rules are stated in the remarks of `src/Fuju/Modifiers.Input.cs` and implemented in `src/Fuju/Input/WindowInput.cs`
and `src/Fuju/Hosting/WindowHost.cs`; tests are in `tests/Fuju.Tests/Input/`. What the platform delivers is "Input" in
[`platforms.md`](platforms.md).

- **Hit testing** (`Node.HitTest`, `WindowHost.HitTest`) walks the window's overlay layers and then the tree in reverse
  paint order, skips hidden and exiting nodes, honours clips and looks through fragments. A node may hit only part of
  its bounds (`Node.HitsContent`: a link that wraps covers only its text). Hover is the deepest hit node and its
  ancestors. When a layout or a scroll moves content under a mouse that stays still, the next frame hit-tests its place
  again (`HoverFollowsContentThatMovesUnderAStationaryPointer`): what left the pointer is no longer hovered and its
  tooltip closes. A node is hit where it is drawn: through its transform (`.Translate`, `.Scale`, `.Rotate`,
  `.Transform`), as shown, and a `ScrollViewNode`'s zoom and a `ViewboxNode`'s scale (see
  [Transforms](transforms.md#input-bounds-and-popups)); a transform alone does not take hover again. There is no tunnelling phase:
  every event bubbles.
- **Pointer.** A primary press captures the node under the pointer; its ancestors show as pressed while the pointer is
  over them. On release, the click goes to the innermost clickable ancestor of the captured node that also contains
  the release point; a disabled one gets no click and there is no fallback to an outer one. Other buttons do not
  click. A touch shows no hover, and while one finger holds the capture another is ignored unless the two make a pinch
  (`TouchScrollTests.TouchTapClicksWithoutLeavingHoverState`, `TouchScrollTests.SecondTouchReleaseDoesNotClickFirstCapturedButton`);
  a finger that starts to scroll cancels the press (see "ScrollView"). `Leave` clears hover and keeps the capture; `Cancel` drops the capture without a
  click (`ACancelledPointerEndsThePressWithoutAClick`).
- **Pointer trackers.** During a primary press, the nearest node at or above the pressed one that follows the pointer
  (a scroll bar's thumb, `.Draggable`, `.DragSource`, a selection area) receives the press, the moves and the
  release through `IPointerTracker`, after the window's own press, hover and focus handling; a tracker that turned the
  press into a drag suppresses the click. One node has one tracker: of `.Draggable` and `.DragSource` on the same
  node, the one added last wins.
- **Context requests** (`src/Fuju/Input/ContextRequests.cs`). The secondary button (Control with the primary button on
  Apple systems), a held touch, the menu key and Shift+F10 become a `ContextRequestedEventArgs` that bubbles from the
  node under the pointer, or from the focused node for the keyboard, until a `.OnContextRequested(...)` handler sets
  `Handled`. The routing is installed by the first such modifier, so an application without context menus carries
  none of it.
- **Drag and drop** (`src/Fuju/Input/DragDrop.cs`). A window's `DropRouter` is created when its first drop target
  mounts and routes the platform's drag events by hit testing, as pointer events are routed: the target is the
  nearest drop target at or above the deepest node under the pointer that accepts one of the drag's formats, shares an
  effect with the source and has not refused; disabled subtrees are skipped. The new target's enter runs before the old
  target's leave. Steady moves allocate nothing. Tests: `tests/Fuju.Tests/Desktop/DragSourceTests.cs`,
  `DropTargetTests.cs`.
- **Focus.** At most one node has focus. A node can take it when it is mounted, focusable (by default if it is
  clickable or takes text; `.Focusable(bool)` overrides), visible and enabled, ancestors included, and not exiting.
  Focus arrives by a primary press (the nearest focusable node at or above the one pressed; pressing anything else
  clears focus; a touch gives it when the finger lifts, so a finger that scrolls moves no focus), by Tab and
  Shift+Tab, or by `Node.Focus`. Where it comes from (`FocusOrigin`, WinUI's `FocusState`) decides how it shows:
  keyboard focus is *visible* (the `FocusVisible` style); pointer focus is not visible; programmatic focus is visible
  if the keyboard was used last. Keyboard and programmatic focus scroll into view unless the caller prevents it
  (`Node.Focus(origin, preventScroll)`, the web's `focus({ preventScroll })`); pointer focus does not
  (`ScrollViewTests.FocusMovedByTheKeyboardOrTheProgramIsScrolledIntoViewAndShownByWhereItComesFrom`). A control gives
  the origin of the input that moved focus: a selection area, which takes focus from a scroller pressed inside it,
  gives `Pointer`. Focus restored after the focused node went keeps whether it showed, and does not scroll.
  Both focus styles show only while the window has keyboard focus. When the window loses focus the held key is
  released, a composition ends and focus styles hide; the focused node is kept.
- **Restoration.** When the focused node is removed, hidden, disabled or starts exiting, focus moves to its nearest
  ancestor that can take it, then to the most recent node of an eight-entry history that still can, then to nothing.
- **Traversal order** is tree order, stably sorted by `.FocusOrder` within each `.FocusScope`; a nested scope is one
  stop whose contents follow as a block; Tab wraps, and inside a containing scope (`.FocusScope(contain: true)`, a
  modal dialog) within the scope. `.TabStop(false)` keeps a focusable node out of Tab order while letting it take
  focus otherwise: a radio group's unselected buttons and selection areas use it. A selection area takes focus from
  a press inside it even where a focusable node (a scroller) lies between (`WindowInput.FocusFromPointer`). Exiting nodes are skipped
  (`TabSkipsAnExitingNode`). Mirrored layout does not change the order.
- **Keys** go to the focused node and bubble to the root. At each node: the application's key handlers, in the order
  added; then the node's own behaviour as a control (a text box's editing keys, a slider's arrows, a list's or a
  scroller's navigation, a dialog's Escape); for the focused node, clickable activation (Enter clicks on press, Space
  on release, both suppressed by Control, Alt or Meta, repeats swallowed); its shortcuts. A character key sent to a
  node that takes text stops after that node, unhandled, so that the platform turns it into text; a field backed by
  the system's own text control leaves it the keys it edits with (arrows, Home, End, deletion) the same way. Then,
  with context requests installed, the menu key and Shift+F10. Then every other shortcut in the window, front-most
  first, limited to the containing scope that holds focus. Then Tab without Control, Alt or Meta
  (`WindowInput.OnKey`). `KeyEventArgs.Handled` also stops the press from becoming text.
- **Popups.** A popup never takes the system's keyboard focus. While a window has open popups, its key events go to
  the innermost popup's tree (`WindowHost.KeyboardTarget`), and an Escape nothing handled dismisses the last opened
  light-dismissed popup. A popup starts with its owner's keyboard modality, so focus that a keyboard-opened menu gives
  its first item is visible (`WindowInput.InheritModality`).
- **Shortcuts** (`src/Fuju/Input/KeyChord.cs`) match logical keys case-insensitively, or physical keys with
  `KeyChord.Physical`; modifiers must match exactly once `Primary` is resolved (except that `Shift` may be held for a
  logical character that has no case), lock states are ignored, releases never match. They are inactive on hidden,
  disabled or exiting nodes (ancestors included; `AShortcutOnAnExitingNodeOrInsideOneDoesNotFire`) and while the
  window lacks keyboard focus; while a text target has focus, a character key matches only chords with Control or
  Meta, and a named key the field left unhandled (Escape, a function key) matches as usual
  (`PointerEventTests.EscapeIsAShortcutWhileATextFieldHasFocus`).
- **Scroll events** go to the deepest node under the pointer and bubble until handled, skipping disabled subtrees.
  A wheel turned with Control or Meta (and without Alt) asks for a zoom: a scroller that does not zoom and a text
  field leave it unhandled, so it reaches the nearest ancestor that zooms (a zooming `ScrollView`, a semantic zoom).
  **The cursor** is that of the nearest enabled node that sets one, starting from the captured node or else the
  hovered one; otherwise the arrow. A node can set one under a condition on where the pointer is (a selection area
  shows the text cursor over its text only); where the condition fails, the search goes on up the tree.
- **Text and compositions** go only to a focused node that implements `ITextInputTarget`
  (`src/Fuju/Input/ITextInputTarget.cs`); moving focus ends a composition; the caret is reported to the platform when
  focus changes and after each frame, only when it changed. Focus that a press or the program gives such a node asks
  the platform for the on-screen keyboard (`IPlatformWindow.ShowSoftKeyboard`).
- **Allocation.** Each window reuses one event object per kind, and routing allocates nothing (`InputAllocationTests`).
- **Repainting interaction states.** A change of hover, pressed, focus or focus-visible repaints only the node whose
  state changed, and only if it has a layer for that state or a variant style with layers
  (`WindowInput.ApplyFocusState`, `Interaction.OnStateChanged` in `src/Fuju/Nodes/NodeExtras.cs`); nodes that follow
  another node's state (`InteractionStateFrom`) are told as well.

### Selection in tables and trees

Tables, trees, list views and grid views select by key through one type, `ItemSelection<TKey>` (`src/Fuju/Controls/ItemSelection.cs`),
in one of four `SelectionMode`s: `None` (clicks and keys move the current item only), `Single`, `Toggle`, WinUI's
`ListViewSelectionMode.Multiple`, and `Multiple`, which follows WinUI's `ListViewSelectionMode.Extended` (Control, or Command on macOS, with a click or Space adds or removes
one item, and with the arrows moves without selecting; Shift selects the range from the anchor; Control+A selects
everything). The selection is either a set the control keeps or a pair the application binds
(`.Selects(mode, () => Selected, s => Selected = s)`, an `IReadOnlySet<TKey>`). Every change writes a new set, so the
application can keep it in an ordinary state property; reading whether a key is selected is tracked through the
application's getter. Tests: `TableViewTests.ClicksSelectWithControlAndShiftRanges`,
`ListViewTests.SelectionModesSingleMultipleNoneAndBoundSelectionWork`,
`TreeViewReorderTests.ClickSelectsWithModifiersAndChevronExpandsWhenOnReorderIsAttached`. 

List views and trees, and lists of the application's own rows (`.ItemNavigation(...)`), drive it with one
`ItemNavigator<TKey>` (`src/Fuju/Controls/ItemNavigator.cs`) over an `ItemSource<TKey>` (`ItemSources.cs`), which knows the
items and which one lies in which direction. The list has the focus and the rows never do, so the navigator does for the
current row what focus would: it sets the row's focus-visible state, names it as the list's active descendant, and has the
menu key ask it for a context menu (`NodeInput.KeyboardContextTarget`). Tests: `ItemNavigationTests`.

Rows select in `Interaction.Click` (reading press modifiers from `WindowHost`) with `Focusability.NotFocusable`, leaving `Interaction.Tracker` free for `.OnReorder(...)`
(`src/Fuju/Controls/TreeView.Reorder.cs`, `TreeViewReorderTests`) or custom `.DragSource(...)` content. The tables' and trees'
own rules are under "Controls" in [`styling.md`](styling.md).

## Accessibility

The core builds, for each top-level window, a *semantic tree*: the elements assistive technologies (screen readers,
UI automation) see, derived from the node tree. It is in `src/Fuju/Accessibility/`; the platform contract it is handed
through is `src/Fuju/Platform/Accessibility.cs` (`AccessibilityTree`, `IPlatformAccessibility`,
`IPlatformWindow.ConnectAccessibility`), and the adapters that connect it to the systems are in
[`platforms.md`](platforms.md). What an element can say (roles and their mapping on each system, relations, custom
actions, items a node draws itself, what reaches which system) is in [`accessibility.md`](accessibility.md). Tests are
in `tests/Fuju.Tests/Accessibility/`.

- **Pay for use.** The feature switch `Fuju.Accessibility.IsSupported` (`SemanticTree.IsSupported`), set from the
  MSBuild property `FujuAccessibility` (true by default; `src/Fuju/build/Fuju.targets`), decides whether an application
  keeps accessibility at all. Turned off, trimming removes the semantic tree, the AccessKit bindings and the platforms'
  adapters. Turned on, an application on a platform that connects through AccessKit links it from the native library
  and needs that library built.
- **Connected when the window opens, built on the first question.** `WindowHost.ConnectSemantics` creates the window's
  `SemanticTree` and calls `IPlatformWindow.ConnectAccessibility`; a platform that returns null (the default) has no
  accessibility, and the window keeps no tree. Nothing else exists until an assistive technology asks
  (`AccessibilityTree.Activate`, or `RequestActivation` from another thread): until then `WindowHost.ActiveSemantics`
  is null, and every hook in the nodes is one null check (`NothingIsBuiltUntilAnAssistiveTechnologyAsks`). The web's
  adapter (`WebAccessibility`) asks for activation as soon as it connects. Activation builds the whole tree from the
  current layout. Popups are not connected: their content is part of the tree of the window that opened them.
- **Which nodes are elements** (`SemanticTree.IsExposed`). A node is an element if it is a control (clickable, a
  behaviour implementing `ISemanticBehaviour`, a popup attached to it that contributes to it, or explicitly
  focusable), if its type exposes itself (text, a scroll container, a list, a text field, a separator, a progress bar,
  a popup: `Node.SemanticRoleHint`), or if the application set accessibility data on it. An image or icon is
  decoration, and no element, unless the application describes it (a name, a role, a describer). Fragments and other
  nodes are transparent: their exposed descendants are children of the nearest exposed ancestor. Hidden and exiting nodes, nodes marked `.AccessibilityHidden()` and their
  subtrees are left out, and while a modal overlay shows, the content behind it is left out. Which nodes are elements
  is decided by type, behaviours and modifiers, so it never flips with a value. An element is dropped as soon as its
  node leaves the tree; a node that comes back gets a new identifier.
- **How a node contributes** (`SemanticTree.DescribeNode`), in this order, each able to override the one before: the
  node type (`Node.DescribeSemantics`, overridden in `Accessibility/Nodes/*.Semantics.cs`); a click handler (role
  button, action click); its place in a `List` (list item, position in the whole source, without materialising the
  rest); its behaviour (`ISemanticBehaviour.Describe`, the extension point for controls: `.Checkable`, `.Adjustable`,
  tables, trees, overlays, in `Accessibility/Behaviours/`); what the popups attached to it add (a tooltip, a flyout, a
  menu, a context menu: `Interaction.AttachedSemantics`, `Node.AddSemanticBehaviour`), in the order attached;
  focusability; the application's modifiers
  (`NodeSemantics`, from `.Role`, `.AccessibleName`, `.AccessibleDescription`, the relations (`.LabelledBy`,
  `.DescribedBy`, `.Controls` and the rest), `.AccessibleCurrent`, `.Heading`, `.LiveRegion`, `.Semantics(...)`,
  `.AccessibleAction`, `.SemanticItems`, in `Modifiers.Accessibility.cs`); the test id, exposed as the
  author identifier (UI Automation's AutomationId, macOS's accessibility identifier). Buttons, check boxes, switches,
  radio buttons, links, tabs, menu items, list box options, list items, headings, header and data cells, tooltips,
  disclosure triangles and tree items take the text inside them (and the names of images in it) as their name, and
  that text is not exposed separately (`SemanticTree.FoldsContent`). A text field whose behaviour is a control around it (a number box's) and
  that has no name or label of its own is named or labelled as that control is
  (`AFieldThatIsPartOfAControlIsNamedByTheControlWhenItHasNoNameOfItsOwn`).
- **Several behaviours on one node.** A node has one control behaviour (`Interaction.Semantics`, which a later
  behaviour modifier replaces) and any number of popup contributions beside it, so a toggle button with a tooltip and
  a context menu is a toggle button that has a description while its tooltip shows and a "show context menu" action
  (`EveryBehaviourOnANodeDescribesItAndActsForIt`). A conflict resolves by order, value by value: the control
  behaviour first, then the contributions in the order attached, then the application's modifiers, the last to set a
  value winning it; contributions set no role. An action goes to the first that handles it in the order given under
  "Actions" below, which puts the application's own behaviour first.
- **What a role promises.** A role is chosen for what the adapters make of it, and a state is set only on a role that
  carries it. A list view or grid view whose items can be selected is a list box of options with their selected state
  (multiselectable when it takes several); one that selects nothing is a list of list items with no selected state,
  since to the adapters an element with a selected state, even false, is selectable, and UI Automation's then drops
  Invoke (`ListsThatSelectAreListBoxesOfOptionsAndOthersAreLists`). A table is a grid whose header is row 0 and whose
  cells carry their row's selected state as well as the row, because UI Automation's adapter reads selection only on
  grid cells. A grid cell belongs to a row, as ARIA requires: where a control lays cells out in one grid (the
  calendar), each row is a layout node of its own with the grid's columns
  (`ACalendarIsAGridOfWeekRowsUnderAHeaderRowOfWeekdays`). A `.Selectable` node keeps the role it was given, and a button with a selected state is to AccessKit a
  selectable item, for which UI Automation's adapter drops Invoke: a pager's page buttons are radio buttons instead,
  checked for the current page (`APagersPagesAreRadioButtonsCheckedForTheCurrentPage`). A role brings its keyboard: a
  list box, tree, tab list or radio group is one `Tab` stop, on its selected item, with the arrow keys moving inside
  it (in the pager's, focus alone; in the navigation view's, on into the footer's too), as the navigation view's items and the pager's pages are (`TheItemsAndTheFooterAreEachOneTabStopOnTheSelectedItem`,
  `ThePageButtonsAreOneTabStopWhoseArrowsMoveFocusWithoutTurningThePage`). A menu holds items, groups and separators only, as ARIA's does: a header's
  section is a group named by the header, so the section is a layout node of its own around the header (left out of
  the tree) and its entries, laid out as the menu's column lays them out
  (`AMenuHeaderNamesAGroupOfTheItemsAfterItUpToTheNextSeparatorOrHeader`). A menu flyout makes its target a menu button
  (has popup, expanded, controlling the open menu); a context menu leaves its target its own role and states and adds the "show context menu" action
  (`AContextMenuLeavesItsOwnerItsRoleAndStates`). A description that is the element's name again is not exposed, by
  the snapshot and by the AccessKit writer alike (`SemanticTree.ExposedDescription`,
  `ATooltipThatRepeatsTheNameIsNoDescription`).
- **Incremental and tracked.** Each element is described by a computation (`SemanticComputation`) in the window's root
  scope, so state its describers read marks it like any binding. Changes a computation cannot see come through hooks
  that reuse the framework's invalidation: children changed, shown or hidden, enabled changed, text changed, laid
  out, a paint-time transform painted, focus moved, a popup opened, placed or closed, overlays changed, the
  application's accessibility data or the window's title changed (`SemanticTree.On*`). Each hook marks the nearest element and asks for a frame. `Node.InvalidateSemantics()` is the
  public hook for a value a describer reads that is not tracked state.
- **When it is sent.** After the frame (step 9 of "One frame" in [`ui-model.md`](ui-model.md)) `SemanticTree.AfterFrame`
  describes the marked elements once and, if any differ, calls `IPlatformAccessibility.TreeChanged`; only elements
  that differ are sent (`AChangeSendsOnlyTheElementsThatChanged`). A focus change outside a frame is sent at once when
  its element already exists (`FocusIsSentAtOnceOutsideAFrame`). A frame in which nothing was marked costs one check
  and allocates nothing, idle or repainting (`AnIdleFrameAllocatesNothing` and
  `ChurnWithItemsKeepsTheTreeConsistentAndSteadyFramesAllocateNothing`).
- **What an adapter receives.** `AccessibilityTree` gives a platform two ways to read the tree. Through AccessKit, the
  route of macOS, Windows, Linux, iOS and Android: function pointers for AccessKit's activation, action and
  deactivation handlers and its update factory, which turn the tree into AccessKit tree updates
  (`AccessKit/AccessKitWriter.cs`; only that file knows AccessKit's numbering); a platform whose adapter never performs
  AccessKit's focus action (iOS) sets `DescribesFocusAction` to false when it connects. Without AccessKit (the web,
  whose `WebAccessibility` mirrors the tree into a hidden DOM tree): `AccessibilityTree.ReadRoot()` returns an
  `AccessibleElement` snapshot, `FocusedElementId` names the focused element, and `Acknowledge()` marks the reported
  changes delivered. `WindowHost.ReadAccessibility()` returns the same snapshot for tests (Fuju.Testing's
  `UITest.Accessibility`). Coordinates are logical
  pixels from the window's content multiplied by `CoordinateScale` (the window's scale); bounds
  are relative to the parent element, so a scroll re-sends only the scroll container's direct children. Every member is
  for the UI thread except `RequestActivation`, `Deactivate` and the AccessKit callbacks marked as callable from any
  thread, which post to it.
- **Actions** (`AccessibilityTree.Perform`, `SemanticActionRouter`) take the paths the pointer and the keyboard take:
  the behaviour the application attached (`.Semantics(ISemanticBehaviour)`) first, then the node type, then its
  control behaviour (`ISemanticBehaviour.Perform`) and the popups' contributions in the order attached, then the
  application's custom actions (`.AccessibleAction`, whose identifiers are negative), then the framework's routing (a click or an expand or collapse goes to the click
  handler, focus to `Node.Focus`, blur clears focus, scrolling to the scroller or, to bring a node into view, the
  enclosing scrollers). An action on an item a node draws itself goes to its `SemanticItems.Perform`, then focus and
  scrolling to the node. A disabled control does nothing except focus and scrolling
  (`ADisabledNodeAndEverythingInItAreDisabled`, `ScrollActionsBlurDisabledScrollIntoViewRestartAndTransformBoundsWorkCleanly`).
  Requests that arrive on another thread are copied and posted to the UI thread.
- **Popups, text, announcements.** A popup's content is the child of its `PopupNode`, placed where its surface is,
  because popups never take the system's focus and this is how focus inside a menu reaches a screen reader
  (`MenusFlyoutsAndAComboBoxExposeTheirPopupsWhereTheyAreDeclared`). Text fields, the text of selection areas, and any node with a `SemanticText`
  expose their lines as text runs with the selection and caret (each text its own part of an area's selection). They
  take selection and editing requests (`SemanticText.cs`, `SemanticTextRuns.cs`;
  `ATextFieldExposesItsTextLinesAndSelectionAndTakesEdits`), and a large document exposes the lines near its view and
  those of the selection ([The semantic model](accessibility.md#text-a-node-draws-itself)). A password box exposes no
  text. `WindowHost.Announce`
  adds a live region to the window (`AnAnnouncementIsALiveRegionOfTheWindow`).
- **Consistency.** AccessKit aborts the process on an inconsistent update. `ChurnKeepsTheTreeConsistent` adds,
  removes and moves `For` items, switches a `Dynamic`, opens popups, scrolls a list and edits a field, and checks every
  update; `ChurnWithItemsKeepsTheTreeConsistentAndSteadyFramesAllocateNothing` does the same with a node's items.
- **Rule for contributors.** A node type that exposes something overrides `SemanticRoleHint`, `DescribeSemantics` and
  `PerformSemanticAction` in a `*.Semantics.cs` partial file; a control behaviour implements `ISemanticBehaviour` and
  stores itself in `Interaction.Semantics`, and what a popup adds to its target goes through
  `Node.AddSemanticBehaviour`. Anything a describer reads must be tracked state or be followed by a hook;
  a new hook must be a null check on `ActiveSemantics` when no assistive technology is attached.
