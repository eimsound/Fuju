# `Fuju.Editing`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`CaretBlinker`](#caretblinker) | A text caret's blinking, as the system blinks its own: on and off for the system's half period (`SystemAppearance.CaretBlinkMilliseconds`, else WinUI's 500 ms), solid again after every edit or move, steady where the user turned blinking off, and solid with reduced motion. It repaints the node that draws the caret at each toggle and nothing else, and sleeps between toggles, so a caret blinking in an idle window asks for one frame per toggle, not one per display refresh, and its frames allocate nothing. |
| [`EdgeScroller`](#edgescroller) | Scrolling while a drag that selects is held beyond the edge of a scrolling container, as text views and browsers scroll a selection: the container moves on each frame, the faster the further beyond its edge the pointer is, while the pointer stays still, and the owner extends its selection to the content that comes under the edge. |
| [`TextBoundaries`](#textboundaries) | Grapheme and word boundaries, as the core's text boxes step by them: where caret movement, deletion and double-click selection stop. Over a whole text (`Typography.TextSource`, whole-text indices, every paragraph separator a boundary of every kind) or over one paragraph's text (a span, indices within it). |
| [`TextEditingConvention`](#texteditingconvention) | Whose text editing conventions a window follows: which keys edit text, and the few movements that differ beyond the keys. The core takes it from the platform's primary modifier (`IPlatform.PrimaryModifier`): `Command` means `TextEditingConvention.Mac`, `Control` means `TextEditingConvention.Windows`. |
| [`TextKeyBinding`](#textkeybinding) | One entry of a `Editing.TextKeyBindings` table: a key pressed with exactly these modifiers runs a command. |
| [`TextKeyBindings`](#textkeybindings) | The editing keys of one convention's text boxes: the table from key presses to `Platform.TextCommand`s that `KeyEventArgs.InterpretEditingKey` uses where the system does not interpret keys itself. |

## CaretBlinker

`sealed class CaretBlinker : IAnimator`

A text caret's blinking, as the system blinks its own: on and off for the system's half period (`SystemAppearance.CaretBlinkMilliseconds`, else WinUI's 500 ms), solid again after every edit or move, steady where the user turned blinking off, and solid with reduced motion. It repaints the node that draws the caret at each toggle and nothing else, and sleeps between toggles, so a caret blinking in an idle window asks for one frame per toggle, not one per display refresh, and its frames allocate nothing.

**Constructors**

- `CaretBlinker(Node caret, Func<bool>? shown = null)`: Creates a blinker for a node that draws a caret.

**Properties**

- `bool IsOn { get; }`: Whether the caret is drawn now: true while solid and in the visible half of a period.
- `bool IsRunning { get; }`: Whether it runs: on its window's clock, or asleep until its next toggle.

**Methods**

- `void Restart()`: Shows the caret solid from the next frame, starting a new period: after an edit or a move.
- `void Start()`: Starts blinking, from a solid caret, on the caret node's window; nothing while the node is in no window or already blinks there.
- `void Stop()`: Stops blinking and leaves the caret on, for when it is not to be seen.


## EdgeScroller

`sealed class EdgeScroller : IAnimator`

Scrolling while a drag that selects is held beyond the edge of a scrolling container, as text views and browsers scroll a selection: the container moves on each frame, the faster the further beyond its edge the pointer is, while the pointer stays still, and the owner extends its selection to the content that comes under the edge.

**Constructors**

- `EdgeScroller(Node node, Action<Point> follow)`: Creates the edge scrolling of a node that selects by dragging.

**Properties**

- `bool IsScrolling { get; }`: Whether a container is being scrolled because the pointer is held beyond its edge.

**Methods**

- `Point Track(Point window, Node? from = null)`: Follows the pointer of a drag that selects: starts scrolling when it is beyond the edge of a container that can move that way, and stops when it is back inside.
- `void Stop()`: Stops scrolling: the drag ended or was cancelled.


## TextBoundaries

`static class TextBoundaries`

Grapheme and word boundaries, as the core's text boxes step by them: where caret movement, deletion and double-click selection stop. Over a whole text (`Typography.TextSource`, whole-text indices, every paragraph separator a boundary of every kind) or over one paragraph's text (a span, indices within it).

**Methods**

- `static (int Start, int End) WordAt(ReadOnlySpan<char> text, int index)`: The word around an index in a paragraph's text, as `TextBoundaries.WordAt`.
- `static (int Start, int End) WordAt(TextSource source, int index)`: The word around an index, for a double click: the run of one class it is in (a run of white space included; a punctuation mark by itself), or the run before it at a paragraph's end; an empty range in an empty paragraph.
- `static bool IsGraphemeBoundary(ReadOnlySpan<char> text, int index)`: Whether a grapheme boundary falls at an index of a paragraph's text (its start and end are boundaries).
- `static int NextGrapheme(ReadOnlySpan<char> text, int index)`: The next grapheme boundary after an index in a paragraph's text, or its length.
- `static int NextGrapheme(TextSource source, int index)`: The next grapheme boundary after an index; a paragraph separator (CR LF included) is one step.
- `static int NextWordEnd(ReadOnlySpan<char> text, int index)`: The end of the word at or after an index in a paragraph's text, or its length.
- `static int NextWordEnd(TextSource source, int index)`: The end of the word at or after an index, past white space before it: the Mac's word step to the right.
- `static int NextWordStart(ReadOnlySpan<char> text, int index)`: The start of the next word after an index in a paragraph's text, past white space, or its length.
- `static int NextWordStart(TextSource source, int index)`: The start of the next word after an index, past white space: Windows' word step to the right.
- `static int PreviousGrapheme(ReadOnlySpan<char> text, int index)`: The previous grapheme boundary before an index in a paragraph's text, or 0.
- `static int PreviousGrapheme(TextSource source, int index)`: The previous grapheme boundary before an index; a paragraph separator is one step.
- `static int PreviousWordStart(ReadOnlySpan<char> text, int index)`: The start of the word at or before an index in a paragraph's text, past white space, or 0.
- `static int PreviousWordStart(TextSource source, int index)`: The start of the word at or before an index, past white space: the word step to the left, and word deletion backwards.
- `static int SnapToGrapheme(TextSource source, int index)`: The grapheme boundary at or before an index: where a hit test or an index from elsewhere may put a caret.


## TextEditingConvention

`enum TextEditingConvention : byte`

Whose text editing conventions a window follows: which keys edit text, and the few movements that differ beyond the keys. The core takes it from the platform's primary modifier (`IPlatform.PrimaryModifier`): `Command` means `TextEditingConvention.Mac`, `Control` means `TextEditingConvention.Windows`.

**Fields**

- `Mac = 1`: macOS's text views, which iOS with a hardware keyboard and the web on Apple's systems share: a word step to the right goes to the word's end, and `Up` on the first line goes to the text's start (`Down` on the last, to its end).
- `Windows = 0`: Windows' text boxes, which Linux, Android and the web outside Apple's systems share: a word step to the right goes to the next word's start, and `Up` on the first line of a text (or `Down` on its last) does not move.


## TextKeyBinding

`readonly struct TextKeyBinding : IEquatable<TextKeyBinding>`

One entry of a `Editing.TextKeyBindings` table: a key pressed with exactly these modifiers runs a command.

**Constructors**

- `TextKeyBinding(NamedKey key, KeyModifiers modifiers, TextCommand command, bool extendsSelection = false)`: Binds a named key.
- `TextKeyBinding(char character, KeyModifiers modifiers, TextCommand command, bool extendsSelection = false)`: Binds a character key, whatever its case.

**Properties**

- `KeyModifiers Modifiers { get; }`: The modifiers held with the key, exactly.
- `NamedKey Key { get; }`: The named key, or `NamedKey.Character` for a character key.
- `TextCommand Command { get; }`: The command the key runs.
- `bool ExtendsSelection { get; }`: Whether the command, a movement, extends the selection rather than moving the caret.
- `char Character { get; }`: For a character key, the character in lower case; otherwise U+0000.

**Methods**

- `bool Equals(TextKeyBinding other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextKeyBinding left, TextKeyBinding right)`: Whether two bindings differ.
- `static bool operator ==(TextKeyBinding left, TextKeyBinding right)`: Whether two bindings are equal.


## TextKeyBindings

`sealed class TextKeyBindings`

The editing keys of one convention's text boxes: the table from key presses to `Platform.TextCommand`s that `KeyEventArgs.InterpretEditingKey` uses where the system does not interpret keys itself.

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<TextKeyBinding> Bindings { get; }`: Every binding, movements first, each followed by its form with `Shift`.
- `TextEditingConvention Convention { get; }`: The convention whose keys these are.
- `static TextKeyBindings Mac { get; }`: macOS's text view keys (`NSStandardKeyBindingResponding`'s defaults, Emacs keys included), used where the system does not interpret keys itself: on iOS with a hardware keyboard and on the web on Apple's systems. On macOS the system's own key bindings decide instead (see `KeyEventArgs.InterpretEditingKey`); there `Home` and `End` scroll, and here they move to the text's ends.
- `static TextKeyBindings Windows { get; }`: Windows' text box keys, which Linux, Android and the web outside Apple's systems share.

**Methods**

- `bool TryMatch(in KeyEvent keyEvent, out TextKeyBinding binding)`: Finds the binding for a key press, if there is one.
- `static TextKeyBindings For(TextEditingConvention convention)`: The table of a convention.
