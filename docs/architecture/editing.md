# Text editing surfaces

This file covers the public model a node that edits text is built on: how editing keys become commands on each
system, what the core gives such a node, and how the core's own text boxes are built on the same model. It is part of
the architecture document; the principles, the coding rules and the map of sections are in
[`../architecture.md`](../architecture.md). How text is laid out and how the core's text boxes behave is in
[`text.md`](text.md); the platform contract for text input is in [`platforms.md`](platforms.md).

**Who it is for.** The core's `TextField`, `TextArea` and `PasswordBox` are one node, `TextEditorNode`, over one editing
engine. The field and area can also host [inline tokens](text.md#editable-inline-objects).
An editor that needs another document (a rope with syntax colours, a rich text document), several carets or
another view is written outside the core, in a package of its own, against the public API alone. Every part described
here is public, and `TextEditorNode` reaches each through the same public member an outside editor uses.

## Editing keys and commands

An editing key means different things on different systems, and on macOS what it means is the system's decision (the
user's `DefaultKeyBinding.dict` included). So a node that edits text never matches keys itself: it receives commands.

- **The command set** is `TextCommand` (`src/Fuju/Platform/TextCommands.cs`): visual movements (`MoveLeft`, `MoveRight`,
  `MoveWordLeft`, `MoveWordEndRight`), logical ones (`MoveBackward`, `MoveWordForward`), line, paragraph, page and
  document movements, deletions by the same units, the clipboard, undo, `InsertLineBreak`, the commands macOS's key
  bindings add (`ScrollPageUp`, `ScrollToStart`, `CenterCaret`, `Transpose`, `Yank`, the mark), and the selections
  (`SelectWord`, `SelectParagraph`). A command arrives with `extendSelection`, which turns a movement into an extension
  of the selection. It is the vocabulary of AppKit's `NSStandardKeyBindingResponding`, which is also what Chromium's
  editing commands and Windows' text boxes do, so each system's keys map onto it without loss.
- **Delivery** is `ITextInputTarget.OnTextCommand(command, extendSelection)`, the same member through which macOS sends
  the commands its key bindings produce. It returns whether the node performed the command; one it did not perform
  leaves the press unhandled, to go on up the tree (`Enter` in a single-line field reaches the form).
- **The one call.** A node that edits text calls `KeyEventArgs.InterpretEditingKey()` from its key handler, after the keys
  it handles itself (a code editor's `Tab`, its find shortcut), at its place in the press's route:
  - Where the system interprets keys (`IPlatformWindow.InterpretKey`, which macOS implements with `interpretKeyEvents:`),
    the press goes to the system then and there, through the host that is handling the press (a popup's presses go
    through its owner). The text, compositions and commands the system makes of it reach the focused
    `ITextInputTarget` before the call returns.
  - Elsewhere, the convention's table (`TextKeyBindings`) gives the command, and it reaches the target through the same
    `OnTextCommand`.
  - The Edit menu's commands (select all, copy, cut, paste, undo, redo) come from the table everywhere: macOS sends them
    from its menu's key equivalents, not from its key bindings.

  The press is handled when the target performed a command, or, where the system interpreted it, took anything the
  system made of it; `WindowInput.TextActions`, a count on the UI thread, tells the call so.
- **Conventions.** `TextEditingConvention` is `Windows` (Windows, Linux, Android, the web outside Apple's systems) or
  `Mac` (macOS, iOS, the web on Apple's systems), from the platform's primary modifier; `WindowHost.EditingConvention`
  and `KeyEventArgs.EditingConvention` give it. Besides choosing the table it decides two behaviours that are not
  keys, which an editor applies to the commands it carries out: on the Mac a word step to the right ends at the word's
  end, and `Up` on the first line goes to the text's start (`Down` on the last, to its end); on Windows neither moves.
- **The tables** (`TextKeyBindings.Windows`, `TextKeyBindings.Mac`, `src/Fuju/Controls/TextKeyBindings.cs`) are public,
  so a node that selects without taking text, which the system does not interpret keys for, matches them itself:
  `SelectionArea` does, for its `Shift` movements, select-all and copy. Every movement is bound with and without
  `Shift`. The Mac table stands for the system on iOS and in a browser: there `Home` and `End` go to the text's ends,
  where macOS's own bindings scroll.
- **Who uses it.** `TextEditorNode`'s key handler is `InterpretEditingKey()`, and its `OnTextCommand` performs every
  command, from either route. A native text field (`IPlatformNativeTextFields`) takes the table's keys itself.

### Testing the keys of each system

`Fuju.Testing` runs a window as any of the systems' keyboards: `TestOptions.PrimaryModifier` chooses the convention,
and `TestOptions.InterpretsKeys` makes the test window interpret keys as macOS's does. Its `InterpretKey` sends the
commands of AppKit's standard key bindings (`SystemKeyBindings` in `src/Fuju.Testing`: `Home` scrolls, `Option`+`Up`
sends two selectors, `Control`+`T` transposes) through `IWindowEvents.OnTextCommand`, once per press, as `MacWindow`
does; keys that type text are left to `Type`, as on the test platform's other keyboards. So a test of an editor written
outside the core drives the same route on every convention (`EditingKeyTests` in `tests/Fuju.Tests/Input/`).

| System | `PrimaryModifier` | `InterpretsKeys` |
|---|---|---|
| Windows, Linux, Android, the web elsewhere | `Control` (the default) | `false` |
| iOS with a hardware keyboard, the web on Apple's systems | `Meta` | `false` |
| macOS | `Meta` | `true` |

## What the window gives an editor

- **The text system.** Text is measured by the text system of the window it is shown in: `LayoutPass.TextSystem` while
  a node measures, and `WindowHost.TextSystem` outside a pass (a key handled before the first frame). Both are the
  window's platform's, or in a test the test platform's, so nothing needs a running application, and windows of
  different platforms in one process each measure with their own.
- **The font the node inherits.** `Node.ResolveInheritedFont(textSystem)` is the font a text node in the editor's
  place would be drawn in, as an `InheritedFont`: the face, size, line height, features, letter spacing and language
  resolved from the modifiers around the node and the theme by the walk every text resolves its font through
  (`TextInheritance`), with the system's text scale, and the family, weight, slant and axes behind the face, from
  which `FontWith` gives the family's other weights and slants. `Node.OnInheritedTextChanged` tells the node when to
  resolve it again. `TextEditorNode` takes its font from the same resolution
  (`AnEditorOfOnesOwnIsDrawnInTheFontItsPlaceInherits`).
- **The system's settings.** `WindowHost.SystemAppearance` is what the platform last reported: the caret's blink
  period, the hover and long-press times, the text scale. It is not tracked; an editor reads a value when it uses it.
  A double click is counted by the platform (`PointerEvent.ClickCount`), so an editor reads no interval of its own.
- **The caret's blink.** `CaretBlinker` (`src/Fuju/Controls/CaretBlinker.cs`) blinks a caret drawn by a node of its
  own: the system's half period, else WinUI's 500 ms, steady where the user turned blinking off, solid with reduced
  motion and after every `Restart`. It runs on the window's clock and sleeps in the window's delays between toggles,
  so an idle editor asks for one frame per toggle and allocates nothing; it repaints only the caret's node. The owner
  starts it while the caret is to be seen and stops it otherwise, and may give a condition it checks at each toggle.
  `TextEditorNode` blinks its caret with one (`ABlinkingCaretAsksForAFrameOnlyWhenItChanges`).

## Text and its boundaries

- **The text.** An editor keeps its document as it likes and shows it to the core as a `TextSource`
  (`src/Fuju/Typography/TextSource.cs`): paragraphs, each with its text and the length of the separator after it, in
  whole-text indices. A subclass gives the paragraph count, each paragraph's start, text and separator length;
  `ParagraphOf` is a binary search over the starts, which a document that knows faster overrides;
  `TextSource.IsSeparator` says which characters split paragraphs where the core splits a string. The core's labels
  use one over a string and its text boxes one over a paragraph buffer, both internal.
- **The boundaries.** `TextBoundaries` (`src/Fuju/Controls/TextBoundaries.cs`) gives where the core's text boxes stop:
  the next and previous grapheme (UAX #29's extended clusters), the grapheme boundary at or before an index, the next
  word's start (Windows' word step to the right), the word's end (the Mac's), the previous word's start (both
  conventions' step to the left and word deletion backwards), and the word around an index (a double click). Each is
  given over a `TextSource`, where a paragraph separator is one step and a boundary of every kind, and over one
  paragraph's span, so that an editor whose lines are not a source steps within a line and decides itself what is
  across one. Indices out of range are clamped.
- **One set of rules.** The core's own callers pass the breaker the layout uses (`TextBreaker`, internal), which is the
  same Unicode breaker; the public functions take it themselves. So an outside editor's words and graphemes are the
  text boxes', the screen reader's word stops and the double click's, and it reads no tables of its own. The tables are in an application only once something calls these. Over a source nothing allocates; over a
  span the word functions copy the span into a buffer each thread keeps
  (`AnEditorsOwnDocumentStepsAsTheTextBoxesDoAndAParagraphsSpanAsItsSource`).

## Laying out, moving and painting text

`TextLayout` (`src/Fuju/Typography/TextLayout*.cs`) lays a `TextSource` out as the core's text nodes and text boxes
do, and is what `TextEditorNode` lays its text out, moves its caret and paints through. Its model is TextKit 2's and
Flutter's: a layout of paragraphs that the owner of the text tells what changed, a position with an affinity, and
queries in whole-text indices.

- **Input.** The text is the source's; each paragraph's fonts come from `TextSource.ParagraphStyles` as `StyleSpan`s
  (font, size, feature settings, letter spacing, and the caller's style index, which the layout carries to each
  `VisualRun`; or an inline object's box, `StyleSpan.InlineObject`, placed by `TryGetObjectRect`), each paragraph's own formatting comes from
  `TextSource.ParagraphOptions` (alignment, indents, spacing, line height, direction), and the rest from `TextLayoutOptions`: the font of text no span covers, the direction
  (`TextDirection`, and the surface's own for `Auto` and `Inherit`), the width, wrapping, line limit and ellipsis, the
  line height, the tab stops and the pixel grid baselines snap to. Colour is not an input: it is chosen when the text
  is painted, so recolouring (a code editor's tokens) lays nothing out again.
- **Changes.** `Layout(textSystem, options)` shapes what changed since the last call and breaks lines where the width
  or the line options changed. The owner says what changed: `InvalidateParagraph`, `ReplaceParagraphs`, `InvalidateAll`,
  and `EditParagraphs` for typing, which lays out again only the part of the paragraph the edit can have changed.
  `ChangedTop` tells a retained layer how far down the lines stayed as they were.
- **Paragraphs and lines.** `Paragraph(i)` is a `ParagraphLayout`: its base direction, its `LayoutLine`s (start, end,
  top, height, baseline, ascent, descent, width without the trailing white space), each line's `VisualRun`s in visual
  order (level, style, font, size, x, width) and each run's `ShapedGlyph`s. `ParagraphTop`, `TotalHeight` and every
  query's `originY` are doubles, as a document of a million lines is taller than a float places to the pixel.
  `UseLazyShaping` shapes only the paragraphs in the view range (`SetViewRange`) and those asked for, and counts the
  rest at an estimated height; it keeps `ShapedParagraphsKept` paragraphs out of view shaped, the most recently asked
  for, and releases the others, which keep their heights and are shaped again when asked for.
- **Positions.** A `TextPosition` is an index and a `TextAffinity`: at a wrap, one index is the end of a line
  (`Upstream`) and the start of the next (`Downstream`), as `NSTextSelection` and Flutter's `TextPosition` carry it.
  `CaretRect`, `HitTest` (which returns caret stops, grapheme boundaries), `GetRangeRects` (a selection's
  rectangles, one for each stretch on a line of both directions) and `GetRangeLineRects` (one for each line) take and
  give positions in layout coordinates.
- **Caret movement.** `MoveVisually` is the arrow keys' step: a grapheme on a line of one direction, the nearest caret
  stop on that side by x on a line that mixes directions. `LineStart` and `LineEnd` are a visual line's logical ends,
  the end of a wrapped line upstream. `TryMoveToLine` and `TryMoveByDistance` move up and down to a goal x the editor
  keeps, and say when the move leaves the text, for the editor to apply its convention. Word, grapheme and paragraph
  steps are `TextBoundaries`' (above).
- **Painting.** `Paint` draws the glyphs of a range in a colour (the whole text, the part in view, or one colour of
  many); `PaintSelectionBackground` before it and `PaintSelectedText` after it give a selection's highlight and its
  text's colour, clipped so that a ligature the selection cuts changes colour where the highlight is;
  `PaintComposition` underlines an input method's composition as the systems do, thin under each clause and thick
  under the one being converted. A paint sink receives the text each run of glyphs stands for. `TextEditorNode` paints
  through the same members (`TextPainter`).
- **Justification** stretches lines only after `UseJustification`, so that a program that never justifies carries
  none of its code.

`TextEditorNode` lays out what it shows, which is not always its value: a password box's mask (one bullet per
character, so indices match), or a single-line field's `TextOutputTransformation`, whose display may be longer or
shorter. The editing core keeps the value's indices everywhere (selection, undo, the input method, the binding) and maps
them through one offset map only where it asks the layout for geometry (caret and range rectangles, hit tests, the
arrows' visual steps, line ends, the painted selection and composition); semantic text is the display's, with the
selection mapped to it. A `TextInputTransformation` runs inside `TextEditor.Replace`, after the single-line and length
rules: the whole proposed text is offered, and the one range that differs from the text before is applied and recorded
as one undo step.

`NoteEditor` in `tests/Fuju.Docs.Tests/Guide/TextEditors/`, written against the public API alone, is an editor of
wrapped text of both directions, with movement by the platform's keys, a pointer, selection and an input method's
composition (`AnEditorOnThePublicLayoutMovesEditsAndPaintsWrappedTextOfBothDirections`).

## Scrolling a long document

`Scroller` (`src/Fuju/Layout/Scroller*.cs`) is public to subclass: `ScrollViewNode` and the lazy list are two, and an
editor's view of a long document is another. The base owns the input and the look of scrolling: the wheel and its
glide, the trackpad and its latching, fingers and flings, the keys, the bars and the window's bar setting, the
accessibility tree's scroll position. The subclass owns where its content is; a pull past an edge, which the scroll
view and the lazy list show as the system's bounce or stretch, does not show in a subclass of one's own.

- **Positions are the subclass's.** Every movement reaches it as an amount (`ScrollByCore`: a notch's glide step, a
  trackpad's delta, a finger, an arrow key) or as an offset (`ScrollToCore`: a thumb, `Home`, `End`, `ScrollTo`). A
  subclass that keeps its position in double precision adds the amounts to it, so that a document taller than a float
  places moves by the pixel at its end as at its start; the lazy list keeps an anchor item and an offset in it.
- **The base's record** (`SetMetrics`: offset, viewport, content size) is in floats, for the bars, `ScrollOffset` and
  the semantic tree; a content size that is an estimate says so (`KnowsExtents`), and glides then run until
  `CanScroll` says the edge is reached.
- **The rest of the contract**: the subclass adds the bars after its content (`AddBars`), lays them out in every layout
  (`LayoutBars`, with `BesideSpace` for a bar the window's setting puts beside the content), reveals a descendant node
  (`RevealCore`, with `RevealOffset` for the arithmetic), and stops a glide when its content is replaced
  (`StopScrollAnimation`).

`TextEditorNode` scrolls its text through a `Scroller` of its own (`TextScroller`, `TextEditorNode.Scrolling.cs`), a
child that fills the frame inside its border and holds the viewport that clips the text, because the box itself has a
first line others align by and a frame around its text, which a scroller has not. The box keeps the position, down the
document in double precision, and the scroller tells it every movement (`ScrollByCore`, `ScrollToCore`) and is told
what is shown (`SetMetrics`); the wheel and its glide, the trackpad, a finger and its fling and the bar are the
base's. The scroller takes no focus and is no element for assistive technologies, so the keys and the text input are
the box's; it shows a bar down the text only (`ScrollBarAxes`), as WinUI's `TextBox` shows none across. `LogView` in `tests/Fuju.Docs.Tests/Guide/TextEditors/` scrolls two
million lines through a lazily shaped `TextLayout` by keys, the trackpad and the bars, and paints only what is in view
(`AScrollerOfOnesOwnMovesALongTextByThePixelAndPaintsWhatIsInView`).

A drag that selects scrolls the container it is held beyond through `EdgeScroller` (`src/Fuju/Controls/EdgeScroller.cs`):
on the window's clock, for the innermost `Scroller` around the node (or the node) that the pointer is beyond and that
can move that way, at 15 pixels a second for each pixel beyond, up to 1500 (ours: as browsers scroll a selection),
calling the owner back with the point inside the edge after each frame's scroll. A selection area uses it
(`SelectionArea.Input.cs`), and an editor outside the core does
(`ADragHeldBelowAScrollerOfOnesOwnScrollsOnAndSelectsWhatComesIntoView`); its frames allocate nothing
(`AnEditorOnThePublicModelBlinksMovesPaintsAndScrollsAtTheEdgeAllocatingNothing`). The text boxes do, for a drag of
the pointer, of a finger after a long press and of a selection handle: a text area down its lines and a single-line
field across its line (`ADragHeldBeyondATextBoxsEdgeScrollsItOnAndExtendsTheSelection`). While the text scrolls on, the
selection ends at what is last in view and the caret is not brought further into view, so the speed is the scroll's.

## Assistive technologies

An editor's text reaches assistive technologies through the semantic model's `SemanticText`
([accessibility.md](accessibility.md)): the editor gives its `TextSource` and, from the public layout, each line's
start (`ParagraphLayout.Lines`), its bounds (`TextLayout.LineLeft`, `ParagraphTop`, the line's metrics) and a
character's extent across it (`CaretRect` at its two ends, the end upstream); the semantic tree finds characters and
words with `TextBoundaries`, the text boxes' rules. `TextLayoutSemanticText` does all of it for an editor laid out
by a `TextLayout`, which says only which layout and where its origin is (its padding, less its scroll); an editor of a
long document also says which paragraphs are exposed, and one laid out another way (a terminal's grid) derives from
`SemanticText` itself. The core's text boxes and selectable text give theirs through the same class.
`NoteEditor.Semantics.cs` in `tests/Fuju.Docs.Tests/Guide/TextEditors/` is the example
(`AnEditorOfOnesOwnGivesAssistiveTechnologiesItsWrappedLinesItsSelectionAndItsEdits`).
