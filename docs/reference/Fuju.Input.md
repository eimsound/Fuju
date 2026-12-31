# `Fuju.Input`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`ContextRequestSource`](#contextrequestsource) | How the user asked for a context menu. |
| [`ContextRequestedEventArgs`](#contextrequestedeventargs) | A request for a context menu on its way from the node it concerns (the node under the pointer, or the focused node for the keyboard) up through its ancestors. Set `ContextRequestedEventArgs.Handled` once a node has shown its menu. |
| [`DragContent`](#dragcontent) | What a drag source offers, created when the drag starts. Every provider is called lazily, when a target reads the format, and may never be called. |
| [`DragData`](#dragdata) | The data of a drag over or dropped on a drop target. |
| [`DragResult`](#dragresult) | How a drag that started from a drag source ended. |
| [`DropEventArgs`](#dropeventargs) | A drag entering, moving over or dropped on a drop target. |
| [`FocusOrigin`](#focusorigin) | Where focus comes from, which decides whether it is shown as keyboard focus (the `FocusVisible` style) and whether it is scrolled into view: WinUI's `FocusState` given to `Control.Focus`, and the web's `:focus-visible` heuristic with `focus({ preventScroll })`. |
| [`ITextInputTarget`](#itextinputtarget) | Implemented by a node that takes typed text, such as a text field. While such a node has focus, the window enables the platform's text input, sends it committed text and input-method compositions, and tells the platform where its caret is. |
| [`KeyChord`](#keychord) | A key combination that triggers a shortcut: modifiers and either a logical key (what the layout produces) or a physical key (where it is). |
| [`KeyEventArgs`](#keyeventargs) | A key press or release on its way from the focused node up through its ancestors. Set `KeyEventArgs.Handled` to stop it. |
| [`NestedScrollConnection`](#nestedscrollconnection) | Shares the movement of a finger or pen, and what a wheel or a trackpad leaves, with a scrolling container. Attach with `InputModifiers.NestedScroll` to the scroller or an ancestor. |
| [`NestedScrollSource`](#nestedscrollsource) | What is moving a nested scrolling container. |
| [`PasteEventArgs`](#pasteeventargs) | A paste the user asked for, on its way from the focused node up through its ancestors, before a text box takes the clipboard's text. Set `PasteEventArgs.Handled` to take the paste over. |
| [`PasteKinds`](#pastekinds) | What a paste handler takes from the clipboard; see `InputModifiers.OnPaste`. |
| [`PinchEventArgs`](#pincheventargs) | A pinch on its way to the node that takes it (`.OnPinch(...)`): two fingers on a touch screen, or a trackpad's pinch or rotation where the system reports one. The fingers spread or come together (`PinchEventArgs.Scale`), turn (`PinchEventArgs.Rotation`) and move (`PinchEventArgs.Centre`) at once; a handler uses what it needs. |
| [`PinchPhase`](#pinchphase) | Where a pinch is. |
| [`PointerEventArgs`](#pointereventargs) | A pointer press, release or move on its way from the deepest node under the pointer up through its ancestors. Set `PointerEventArgs.Handled` to stop it there. |
| [`ScrollEventArgs`](#scrolleventargs) | A wheel or trackpad scroll on its way from the node under the pointer up through its ancestors. Set `ScrollEventArgs.Handled` once a node has scrolled. |

## ContextRequestSource

`enum ContextRequestSource : byte`

How the user asked for a context menu.

**Fields**

- `Hold = 2`: A touch or a pen held still: a long press.
- `Keyboard = 1`: The menu key, or `Shift`+`F10`.
- `Pointer = 0`: The secondary button (or, on Apple systems, the primary button with `Control` held).


## ContextRequestedEventArgs

`sealed class ContextRequestedEventArgs`

A request for a context menu on its way from the node it concerns (the node under the pointer, or the focused node for the keyboard) up through its ancestors. Set `ContextRequestedEventArgs.Handled` once a node has shown its menu.

**Constructors**

None that is public or protected.

**Properties**

- `AppWindow Window { get; }`: The window the request arrived in.
- `ContextRequestSource Source { get; }`: How the user asked.
- `Node? Target { get; }`: The node the request concerns: the deepest node under the pointer, or the focused node.
- `Point? Position { get; }`: Where the pointer was, in logical pixels relative to the window's content, for `ContextRequestSource.Pointer` and `ContextRequestSource.Hold`; for the keyboard there is no point, and a menu goes beside its node.
- `bool Handled { get; set; }`: Set it to stop the request from reaching the ancestors.

**Methods**

- `void WhenReleased(Action released)`: For a long press (`ContextRequestSource.Hold`) this handler handles: calls `released` once when the finger or pen that held lifts, the system cancels it, or the window closes, so that what the long press showed (a tooltip) can stay while it is held and go after. The press itself has ended: lifting clicks nothing. For the other sources nothing is held and the action is not called.


## DragContent

`sealed class DragContent`

What a drag source offers, created when the drag starts. Every provider is called lazily, when a target reads the format, and may never be called.

**Constructors**

- `DragContent()`

**Properties**

- `DragEffects AllowedEffects { get; init; }`: The effects the source allows; copy and move by default.
- `Func<string>? Text { get; init; }`: Provides plain text.
- `Func<string>? Url { get; init; }`: Provides a URL.
- `Func<string[]>? Files { get; init; }`: Provides the full paths of files and folders.
- `Node? Image { get; init; }`: The node drawn under the pointer: by default the node the drag starts from. It must be mounted in the same window; it is rendered once, as it looks when the drag starts.
- `bool NoImage { get; init; }`: Whether to draw no image at all.

**Methods**

- `DragContent Add(DataFormat format, Func<object> value, Func<object, byte[]>? serialize = null)`: Adds a custom format.


## DragData

`sealed class DragData`

The data of a drag over or dropped on a drop target.

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<DataFormat> Formats { get; }`: The formats the drag offers, in the source's order.
- `bool IsLocal { get; }`: Whether the drag was started by this application, in any of its windows.

**Methods**

- `ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default)`: Reads the files and folders: `Fuju.FileItem`s and `Fuju.FolderItem`s, read and written through the items as those a `Fuju.FilePicker` returns. Only after the drop.
- `ValueTask<byte[]?> GetBytesAsync(DataFormat format, CancellationToken cancellationToken = default)`: Reads a custom format as bytes: what the source's serialiser produced. Only after the drop. For a drag within the application, prefer `DragData.GetLocal`, which does not serialise.
- `ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)`: Reads the text. Only after the drop.
- `ValueTask<string?> GetUrlAsync(CancellationToken cancellationToken = default)`: Reads the URL. Only after the drop.
- `bool Contains(DataFormat format)`: Whether the drag offers a format.
- `object? GetLocal(DataFormat format)`: The application's own object for a custom format, when the drag was started by this application; otherwise `null`. The source's provider runs once per drag, on first use. Works while the drag hovers.


## DragResult

`readonly struct DragResult : IEquatable<DragResult>`

How a drag that started from a drag source ended.

**Constructors**

- `DragResult(DragEffects Effect)`: Creates a result.

**Properties**

- `DragEffects Effect { get; }`: What the drop did: one effect, or `DragEffects.None` when the drag was cancelled or no target took it. After `DragEffects.Move` the source removes what it dragged.
- `bool IsCancelled { get; }`: Whether the drag was cancelled, or dropped where nothing took it.

**Methods**

- `bool Equals(DragResult other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(DragResult left, DragResult right)`: Whether two results differ.
- `static bool operator ==(DragResult left, DragResult right)`: Whether two results are equal.


## DropEventArgs

`sealed class DropEventArgs`

A drag entering, moving over or dropped on a drop target.

**Constructors**

None that is public or protected.

**Properties**

- `AppWindow Window { get; }`: The window the drag is over.
- `DragData Data { get; }`: The drag's data: formats now, contents after the drop.
- `DragEffects AllowedEffects { get; }`: The effects the source allows, narrowed by the modifier keys held and the target's own effects.
- `DragEffects Effect { get; set; }`: The effect a drop would have. It starts as the framework's choice among `DropEventArgs.AllowedEffects` (move for a drag within the application, copy for one from elsewhere, where allowed); a handler may change it. Set it to `DragEffects.None` in an enter handler to refuse the drag, so that it goes on to an enclosing target; in an over handler, to refuse it at this position. A value outside `DropEventArgs.AllowedEffects` counts as `DragEffects.None`. In a drop handler, a change made before its first `await` is what the source is told.
- `KeyModifiers Modifiers { get; }`: The modifier keys held.
- `Node Target { get; }`: The drop target: the node whose handler runs.
- `Point LocalPosition { get; }`: Where the pointer is relative to the target's top-left corner, as of the last layout.
- `Point Position { get; }`: Where the pointer is, in logical window coordinates.


## FocusOrigin

`enum FocusOrigin : byte`

Where focus comes from, which decides whether it is shown as keyboard focus (the `FocusVisible` style) and whether it is scrolled into view: WinUI's `FocusState` given to `Control.Focus`, and the web's `:focus-visible` heuristic with `focus({ preventScroll })`.

**Fields**

- `Keyboard = 2`: The keyboard: a control moving focus with arrow keys among its parts, or a shortcut that focuses a field. Shown as keyboard focus, and scrolled into view.
- `Pointer = 1`: A pointer: a press the node handles itself, or focus a control passes on for a press (an editor focused as it is pressed). Never shown as keyboard focus, and never scrolled: the press was where the user was looking.
- `Program = 0`: The program, on its own account (a dialog focusing its first field): shown as keyboard focus when the user last used the keyboard, and scrolled into view.


## ITextInputTarget

`interface ITextInputTarget`

Implemented by a node that takes typed text, such as a text field. While such a node has focus, the window enables the platform's text input, sends it committed text and input-method compositions, and tells the platform where its caret is.

**Properties**

- `Rect CaretBounds { get; }`: The caret, or the first line of the selection, in the node's own logical coordinates.
- `TextInputContent Content { get; }`: The node's text as the input method may see it (see `Platform.TextInputContent`): read with `ITextInputTarget.CaretBounds` and passed on to the platform when it changes. The default is not available: the input method sees only its composition, and the platform turns off suggestions, autocorrection and automatic capitals.
- `TextInputPurpose Purpose { get; }`: What kind of text the node takes.

**Methods**

- `Rect TextBounds(int start, int length)`: Where a range of the text is shown, in the node's own logical coordinates (as `ITextInputTarget.CaretBounds`): the part of it on its first line, or the caret at its start when it is empty, so that the input method can put its windows beside the text it works on. The default is `ITextInputTarget.CaretBounds`. `ITextInputTarget.TextBounds` gives every line.
- `bool OnTextCommand(TextCommand command, bool extendSelection)`: The system turned a key press or a menu action into an editing command (macOS: `doCommandBySelector:`, the `copy:` family). The default performs nothing.
- `int HitTestText(Point point)`: The offset of the character under a point in the node's own logical coordinates, for the input method; -1 where there is none (past a line's end, outside the text). The default is -1.
- `int TextBounds(int start, int length, Span<Rect> lines)`: Where a range of the text is shown, line by line: one rectangle for each line the range is on, in text order, each the part of the range on that line as `ITextInputTarget.TextBounds` gives the first line's, which is the first rectangle; the caret at its start, alone, when the range is empty. For whatever follows a range over several lines: a highlight or a comment drawn beside a selection, an assistive technology's bounds.
- `string ReadText(int start, int length)`: The characters of a range of the text, clamped to it, for the input method. The default gives none.
- `void OnCompositionEnd()`: The composition ended. Remove the provisional text; if the input method accepted it, the accepted text has just arrived through `ITextInputTarget.OnTextInput`.
- `void OnCompositionStart()`: An input method started a composition at the caret.
- `void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)`: The composition changed. Show it in place of the previous one, marked as provisional.
- `void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)`: The composition changed, with the clauses the input method marks (see `Platform.CompositionClause`). The default ignores the clauses.
- `void OnTextInput(ReadOnlySpan<char> text)`: Text was entered. Insert it at the caret, replacing the selection and any composition.
- `void ReplaceText(int start, int length, ReadOnlySpan<char> text)`: The input method replaces a range of the text (see `IWindowEvents.OnTextReplace`). The default does nothing.
- `void SelectText(int anchor, int caret)`: The input method moves the selection. The default does nothing.


## KeyChord

`readonly struct KeyChord : IEquatable<KeyChord>`

A key combination that triggers a shortcut: modifiers and either a logical key (what the layout produces) or a physical key (where it is).

**Constructors**

- `KeyChord(Key key, KeyModifiers modifiers = KeyModifiers.None)`: A chord on a logical key.

**Properties**

- `Key Key { get; }`: The logical key, for a chord that is not physical.
- `KeyCode Code { get; }`: The physical key, for a physical chord; otherwise `KeyCode.Unidentified`.
- `KeyModifiers Modifiers { get; }`: The modifiers, possibly including `KeyModifiers.Primary`.
- `bool IsPhysical { get; }`: Whether the chord matches by physical key.

**Methods**

- `bool Equals(KeyChord other)`: (Inherited documentation.)
- `bool Matches(in KeyEvent keyEvent, KeyModifiers primary)`: Whether a key press triggers this chord.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static KeyChord Physical(KeyCode code, KeyModifiers modifiers = KeyModifiers.None)`: A chord on a physical key, matched by position whatever the layout.

**Operators**

- `static bool operator !=(KeyChord left, KeyChord right)`: Whether two chords differ.
- `static bool operator ==(KeyChord left, KeyChord right)`: Whether two chords are the same.


## KeyEventArgs

`sealed class KeyEventArgs`

A key press or release on its way from the focused node up through its ancestors. Set `KeyEventArgs.Handled` to stop it.

**Constructors**

None that is public or protected.

**Properties**

- `AppWindow Window { get; }`: The window the event arrived in.
- `Key Key { get; }`: What the key means with the current layout.
- `KeyCode Code { get; }`: The physical key.
- `KeyEvent Event { get; }`: The event as the platform reported it.
- `KeyEventKind Kind { get; }`: Whether the key went down (or repeats) or up.
- `KeyModifiers Modifiers { get; }`: The modifiers held.
- `Node? Target { get; }`: The node the event was sent to: the focused node, or `null` when nothing has focus.
- `TextEditingConvention EditingConvention { get; }`: The text editing conventions of the window the press arrived in (`WindowHost.EditingConvention`).
- `bool Handled { get; set; }`: Set it to stop the event: no further handler, behaviour or shortcut sees it, and the platform does not turn the key press into text.
- `bool IsRepeat { get; }`: Whether this is an automatic repeat.

**Methods**

- `bool InterpretEditingKey()`: Has the platform decide what this press does as a text editing key, and has the focused node that takes text (an `Input.ITextInputTarget`) carry it out, here, at the calling handler's place in the press's route. A node that edits text calls it from its key handler, after its own keys, so that the application's handlers before it come first and an unhandled press goes on up the tree.
- `bool Matches(KeyChord chord)`: Whether this press triggers a chord, with `KeyModifiers.Primary` resolved for this platform.


## NestedScrollConnection

`abstract class NestedScrollConnection`

Shares the movement of a finger or pen, and what a wheel or a trackpad leaves, with a scrolling container. Attach with `InputModifiers.NestedScroll` to the scroller or an ancestor.

**Constructors**

- `protected NestedScrollConnection()`

**Methods**

- `virtual Point OnPostFling(Point consumed, Point available)`: When coasting ends, or at once if it never started, from the inside out.
- `virtual Point OnPostScroll(Point consumed, Point available, NestedScrollSource source)`: After the content moves, from the innermost connection outwards. A refresh indicator can use the movement remaining at the top of a list.
- `virtual Point OnPreFling(Point available)`: On release, from the outside in, even when the velocity is zero. A pull can settle here.
- `virtual Point OnPreScroll(Point available, NestedScrollSource source)`: Before the content moves, from the outermost connection inwards. A collapsing header can move first.
- `virtual void OnCancel()`: A drag or fling was interrupted. Restore any transient state without committing a pull.


## NestedScrollSource

`enum NestedScrollSource : byte`

What is moving a nested scrolling container.

**Fields**

- `Drag = 0`: A finger or pen is dragging the content.
- `Fling = 1`: The content is coasting after the pointer lifted.
- `Wheel = 2`: A mouse wheel or a trackpad moved the content: each delta, or each frame of a wheel notch's glide, once the content has moved. It is offered to `NestedScrollConnection.OnPostScroll` only, never to `NestedScrollConnection.OnPreScroll`, and is followed by no fling: a trackpad's momentum arrives as more deltas.


## PasteEventArgs

`sealed class PasteEventArgs`

A paste the user asked for, on its way from the focused node up through its ancestors, before a text box takes the clipboard's text. Set `PasteEventArgs.Handled` to take the paste over.

**Constructors**

None that is public or protected.

**Properties**

- `AppWindow Window { get; }`: The window the paste was made in.
- `IClipboard Clipboard { get; }`: The clipboard to read. A browser gives a page the files of a paste only if they are asked for before the handler returns or first awaits.
- `Node Target { get; }`: The node the paste was made in: the focused one, a text box usually.
- `bool Handled { get; set; }`: Set it to take the paste over: no further handler sees it and the text box pastes nothing by itself.

**Methods**

- `bool Continue()`: Makes the paste a handler took over after all, as if none had: the text box inserts the clipboard's text where its caret is now. For a handler that found, after waiting for the clipboard, that the content is not for it. It works once.


## PasteKinds

`[Flags] enum PasteKinds : byte`

What a paste handler takes from the clipboard; see `InputModifiers.OnPaste`.

**Fields**

- `Files = 4`: Files and folders.
- `Image = 2`: An image.
- `Text = 1`: Plain text, with or without other formats beside it.


## PinchEventArgs

`sealed class PinchEventArgs`

A pinch on its way to the node that takes it (`.OnPinch(...)`): two fingers on a touch screen, or a trackpad's pinch or rotation where the system reports one. The fingers spread or come together (`PinchEventArgs.Scale`), turn (`PinchEventArgs.Rotation`) and move (`PinchEventArgs.Centre`) at once; a handler uses what it needs.

**Constructors**

None that is public or protected.

**Properties**

- `PinchPhase Phase { get; }`: Whether the pinch started, changed or is over.
- `Point Centre { get; }`: The point between the fingers (for a trackpad, the pointer) relative to the top-left corner of the node whose handler is running, as of its last layout, in logical pixels. As it moves, two fingers pan.
- `Point WindowCentre { get; }`: The point between the fingers (for a trackpad, the pointer) in logical window coordinates.
- `TimeSpan Timestamp { get; }`: When the event that moved the pinch happened, on the clock of frame timestamps (`AnimationClock.Now`), as a drag's `DragEventArgs.Timestamp` is.
- `float Rotation { get; }`: How far the fingers have turned since the pinch started, in radians, clockwise on the screen (as a rotation in CSS): the line between them for two fingers, the system's rotation for a trackpad. It keeps counting past a whole turn.
- `float Scale { get; }`: How far the fingers are apart now over how far they were when the pinch started: above 1 they spread (zoom in), below 1 they came together (zoom out). For a trackpad, the system's magnification since the start, in the same terms.


## PinchPhase

`enum PinchPhase : byte`

Where a pinch is.

**Fields**

- `Cancelled = 3`: The system took the fingers away (they became a system gesture): undo what the pinch did, if anything.
- `Changed = 1`: The fingers moved.
- `Ended = 2`: A finger lifted, or the trackpad's pinch ended: the last `PinchEventArgs.Scale` and `PinchEventArgs.Rotation` stand.
- `Started = 0`: Two fingers moved enough to be a pinch (apart, together, round each other, or both the same way), or a trackpad's pinch began: `PinchEventArgs.Scale` is 1 and `PinchEventArgs.Rotation` 0.


## PointerEventArgs

`sealed class PointerEventArgs`

A pointer press, release or move on its way from the deepest node under the pointer up through its ancestors. Set `PointerEventArgs.Handled` to stop it there.

**Constructors**

None that is public or protected.

**Properties**

- `KeyModifiers Modifiers { get; }`: The modifiers held.
- `Node? Target { get; }`: The deepest node under the pointer, where the event started.
- `Point Position { get; }`: The pointer relative to the top-left corner of the node whose handler is running, as of its last layout, in logical pixels (x grows to the right in either layout direction).
- `Point WindowPosition { get; }`: The pointer in logical window coordinates.
- `PointerButton Button { get; }`: The button pressed or released; `PointerButton.None` for a move.
- `PointerEvent Event { get; }`: The event as the platform reported it.
- `PointerEventKind Kind { get; }`: Whether the pointer was pressed, released, moved or cancelled.
- `PointerType PointerType { get; }`: The kind of device.
- `TimeSpan Timestamp { get; }`: When the event happened, on the clock of frame timestamps (`AnimationClock.Now`), as a drag's `DragEventArgs.Timestamp` is: the system's own time for the event where the platform gives it (`PointerEvent.Time`), else the moment the window handled it. It advances while the window is still, as the animation clock's own time does not, and a test's window advances it.
- `WindowHost Window { get; }`: The window the event arrived in.
- `bool Handled { get; set; }`: Set it to stop the event from reaching the ancestors. It does not cancel a click or a drag.
- `int ClickCount { get; }`: For a press or a release, its place in a series of presses in quick succession at about the same place, counted by the system's rules (its double-click time and distance): 1 for a single click, 2 for the second press of a double click. Zero for a move.


## ScrollEventArgs

`sealed class ScrollEventArgs`

A wheel or trackpad scroll on its way from the node under the pointer up through its ancestors. Set `ScrollEventArgs.Handled` once a node has scrolled.

**Constructors**

None that is public or protected.

**Properties**

- `AppWindow Window { get; }`: The window the event arrived in.
- `KeyModifiers Modifiers { get; }`: The modifiers held.
- `Node? Target { get; }`: The deepest node under the pointer.
- `Point Position { get; }`: The pointer position, in logical window coordinates.
- `Point Velocity { get; }`: How fast the gesture has been scrolling, in `ScrollEventArgs.DeltaX`'s and `ScrollEventArgs.DeltaY`'s units and direction a second, over its last 150 milliseconds, as a drag's `DragEventArgs.Velocity` is measured: at a touchpad's `ScrollPhase.Ended`, the speed the fingers lifted at, which tells a flick from a slow release. A gesture counts from its `ScrollPhase.Began` (or `ScrollPhase.MayBegin`); wheel events without phases count from the first after a pause.
- `ScrollEvent Event { get; }`: The event as the platform reported it; see `Platform.ScrollEvent` for the conventions.
- `ScrollPhase Phase { get; }`: Where the event falls in a gesture.
- `TimeSpan Timestamp { get; }`: When the event happened, on the clock of frame timestamps (`AnimationClock.Now`), as a drag's `DragEventArgs.Timestamp` is: the system's own time for the event where the platform gives it (`ScrollEvent.Time`), else the moment the window handled it.
- `bool Handled { get; set; }`: Set it to stop the event from reaching the ancestors.
- `bool IsMomentum { get; }`: Whether the system generated the event as momentum.
- `bool IsPrecise { get; }`: Whether the delta is continuous (trackpad) rather than converted from wheel notches.
- `float DeltaX { get; }`: How far to scroll horizontally, in logical pixels; positive scrolls right.
- `float DeltaY { get; }`: How far to scroll vertically, in logical pixels; positive scrolls down.
