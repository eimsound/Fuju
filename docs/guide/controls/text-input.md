# Text input

This page covers the controls that edit text: the single-line `TextField`, the multi-line `TextArea` and the
`PasswordBox`. It explains how they bind to state, how selection, the clipboard, undo and input methods work, and
in which order key presses reach your handlers and the text box. Read [State and structure](../state.md) for the
binding form and [Text](../text.md) for how text is laid out and styled.

All three edit plain text. `TextField` and `TextArea` can also edit [text with tokens](#mentions-and-other-inline-tokens)
such as people and file attachments. For a different document model or formatting commands see
[Text editors of your own](../text-editors.md).

They work on every system Fuju runs on: macOS, Windows, Linux, the web, Android and iOS.

## The three controls

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#fields -->
```csharp
public sealed partial class SignIn : Component
{
    [State] public partial string Name { get; set; } = "";
    [State] public partial string Password { get; set; } = "";
    [State] public partial string Notes { get; set; } = "";

    protected override Node Build() =>
        Column(
            TextField(() => Name, v => Name = v).Placeholder("Your name").Header("Name"),
            PasswordBox(() => Password, v => Password = v).Header("Password"),
            TextArea(() => Notes, v => Notes = v).Height(120).Header("Notes"),
            Text(() => $"Hello, {Name}").TestId("greeting")
        ).Gap(12).Padding(16);
}
```
<!-- endsnippet -->

| Control | What it is |
|---|---|
| `TextField(() => Value, v => Value = v)` | One line. `Enter` inserts nothing and goes on to the ancestors (a form's handler, a dialog). |
| `TextArea(() => Value, v => Value = v)` | Several lines. Lines wrap at its width; `Enter` inserts a line break (`\n`). Give it a height: when the text is taller, it scrolls, with an auto-hiding scroll bar. |
| `PasswordBox(() => Value, v => Value = v)` | One line, shown as bullets (●). It cannot be copied or cut, the caret moves through it as one word, and the input method is told it is a password. |

The look is WinUI's `TextBox`: at least 32 px tall and 64 px wide, with the accent-coloured bottom edge when
focused. A text box takes focus by a click or by `Tab`; `Tab` selects all its text.

Each also has a form without a binding, `TextField("initial")`, which keeps its own text in `TextEditorNode.Text`.

## Binding

The first argument is a tracked lambda that reads your state; the second is called with the whole new text after
each change the user makes. When the value changes elsewhere, the box shows the new value and puts the
caret at the end. Assigning `Text` directly does the same. For large texts use the [document binding](#large-texts-the-document-binding).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/TextInputTests.cs#typing-test -->
```csharp
[TestMethod]
public void TypingUpdatesTheBoundValue()
{
    using var ui = UITest.Mount(() => new SignIn());
    var name = ui.FindAll<TextEditorNode>()[0];

    ui.Type(name, "Ada");
    ui.Press(Key.Backspace);
    ui.Type("a");

    Assert.AreEqual("Ada", ui.Find<SignIn>().Name);
    Assert.AreEqual("Hello, Ada", ui.FindByTestId<TextNode>("greeting").Content);
}
```
<!-- endsnippet -->

The second argument is not called for changes your code makes. It is called with `\n` between lines.

Text set from code into a single-line field loses its line breaks (`"one\ntwo"` shows as `onetwo`), as browsers do
for an `<input>`.

## Options

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#options -->
```csharp
public sealed partial class Options : Component
{
    [State] public partial string Code { get; set; } = "";
    [State] public partial bool Locked { get; set; }

    protected override Node Build() =>
        Column(
            TextField(() => Code, v => Code = v).MaxLength(6).ReadOnly(() => Locked).TestId("code"),
            CheckBox("Locked", () => Locked, v => Locked = v)
        ).Gap(8);
}
```
<!-- endsnippet -->

| Modifier | Effect |
|---|---|
| `.Placeholder("...")` | Text shown, dimmed, while the box is empty. |
| `.PlaceholderOpacity(0.5f)` | Fades the placeholder further, down to 0 (not drawn), as a floating label does while it makes room. Takes a tracked lambda for an animated value. |
| `.TextAlign(TextAlignment.Center)` | Places the lines at the start (the default), centred or at the end, as the field's layout direction has them. The caret, the selection, clicks, the input method's candidates and the placeholder follow the text; a line wider than the field scrolls as usual. A text area aligns each line. `Justify` places lines as `Start` does. A native field aligns its own text. |
| `.CaretColor(color)` | The caret's colour, a `Color` or a `ColorToken` read from the theme; by default the text's colour. On a native field it is the system field's tint. |
| `.Header("...")` | A label above the box. It is also the box's name for screen readers. |
| `.HelpText("...")` | A description below the box, also given to screen readers. |
| `.MaxLength(n)` | At most `n` UTF-16 code units; typing and pasting stop there, at whole characters. |
| `.InputPurpose(TextInputPurpose.Email)` | Ask for a keyboard suited to the field. The hint leaves the text unchanged. |
| `.ReadOnly(true)` | The text can be selected and copied, not changed. |
| `.Enabled(false)` | No focus, no input, the disabled look. |

A single-line field takes `Text`, `Number`, `Phone`, `Email`, `Url` or `Search` from `Fuju.Platform.TextInputPurpose`.
A password box keeps `Password` and a text area keeps `MultilineText`. A number box requests `Number` unless it
accepts expressions, which need the full keyboard. An auto-suggest box with a query icon requests `Search`.

Like other changeable modifiers, `.InputPurpose`, `.Placeholder`, `.ReadOnly` and `.MaxLength` take a tracked lambda, as
`.ReadOnly(() => Locked)` above does. `.Wrap(false)` turns wrapping off in a text area.

## Large texts: the document binding

The string binding builds the whole text as a string on every keystroke. For a text area holding a large document,
bind it to a `TextDocument` instead: the area edits the document in place.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Document.cs#document -->
```csharp
public sealed class Editor : Component
{
    public TextDocument Notes { get; } = new("Title\nFirst line\nSecond line");
    public int ChangedLine { get; private set; } = -1;

    protected override Node Build()
    {
        Notes.TextChanged += change => ChangedLine = change.FirstLine;
        return Column(
            TextArea(Notes).Height(400),
            Text(() => $"{Notes.LineCount} lines").TestId("lines")
        ).Gap(8);
    }
}
```
<!-- endsnippet -->

- A `TextDocument` is tracked state: a lambda that reads `LineCount`, `Length`, `Text`, `Version`, `CanUndo` or a
  line runs again after each change.
- `TextChanged` reports each change, whoever made it, with the range and the lines replaced (`FirstLine`,
  `RemovedLines`, `InsertedLines`, `Start`, `RemovedLength`, `InsertedLength`).
- Read with `GetLine`, `GetLineSpan` and `GetText(start, end)`. Reading `Text` builds the whole string.
- Change it from code with `Replace`, `Insert`, or by setting `Text`. `Replace` and `Insert` are undoable steps.
  Setting `Text` clears the undo history.
- Undo belongs to the document: two text areas showing one document share one history, and each keeps its own
  caret and selection.
- A text area with a bounded height shapes only the lines in view, so a very large document opens quickly.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/DocumentTests.cs#document-test -->
```csharp
[TestMethod]
public void TheAreaEditsTheDocumentInPlace()
{
    using var ui = UITest.Mount(() => new Editor());
    var editor = ui.Find<Editor>();
    var area = ui.Find<TextEditorNode>();

    ui.Focus(area);
    area.Select(5, 5); // the end of "Title"
    ui.Press(Key.Enter);

    Assert.AreEqual("Title", editor.Notes.GetLine(0));
    Assert.AreEqual(0, editor.ChangedLine);
    Assert.AreEqual("4 lines", ui.FindByTestId<TextNode>("lines").Content);

    editor.Notes.Insert(0, "# "); // from code: one undo step
    ui.RunUntilIdle();
    Assert.AreEqual("# Title", editor.Notes.GetLine(0));
    Assert.IsTrue(editor.Notes.Undo());
    Assert.AreEqual("Title", editor.Notes.GetLine(0));
}
```
<!-- endsnippet -->

Only `TextArea` takes a plain `TextDocument`.

## Mentions and other inline tokens

Use an `InlineDocument` when part of the text has a value of its own. In a message, two people named Sam can
have different IDs. Give each mention an `InlineToken` with the person and the words to copy or read aloud.
The editor creates a node for each occurrence. A remove button acts on that occurrence even if the same
person appears twice or someone inserts text before it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Mentions.cs#mentions -->
```csharp
public sealed record Person(long Id, string Name);

public sealed class Composer(Action<long> openProfile) : Component
{
    public InlineDocument Draft { get; } = new();
    public TextEditorNode Box { get; private set; } = null!;

    protected override Node Build() => Box = TextArea(Draft, item => Row(
        Name(item.Token),
        Button("×", () => item.TryRemove())
            .Enabled(() => item.CanRemove)
            .AccessibleName($"Remove {item.Token.AlternativeText}")));

    private Node Name(InlineToken token) =>
        Button(token.AlternativeText, () => openProfile(((Person)token.Value).Id));

    // The suggestion belongs to the query from '@' up to the caret.
    public bool Accept(Person person, int start, int caret, int version) =>
        Box.IsFocused && !Draft.IsComposing && Draft.Version == version &&
        Box.Selection == (caret, caret) &&
        Box.TryReplaceToken(start, caret, new InlineToken(person, "@" + person.Name));

    public TextNode Message(InlineFragment sent) => Text(sent, Name).Wrap().Selectable();
}
```
<!-- endsnippet -->

**Offering completions.** The application chooses when to look up a name. Use `.OnEditStateChanged(box => ...)`
to check the text before a collapsed selection after an edit, caret move or composition update. Read
`Draft.GetText(start, caret)` in UTF-16 offsets. Hide suggestions while `Draft.IsComposing` is true so the
input method keeps the arrow keys and Enter. For an asynchronous lookup also discard the request when the
user dismisses it, leaves the box or starts a new one. The Gallery's *Inline code and objects* example uses
`ShowPopup` with `TakesKeyboard = false` and `AnchorRect = () => box.CaretBoundsInWindow`. The anchor follows
the caret after layout, including scrolling and movement of the box.

**Accepting a name.** Replace the query directly. Undo then restores both the query and the original selection.
Every token counts as one position for movement, deletion and `MaxLength`. To insert a space too, pass a
fragment containing `InlineSegment.FromToken(token)` and `InlineSegment.FromText(" ")` to `box.TryReplace`.
If the whole fragment cannot fit, the box leaves the draft alone. For a single line use
`TextField(new InlineDocument(singleLine: true), render)`. The document fixes the line rule for every view.
An inline field always uses Fuju's drawn editor, including when empty.

**Sending and restoring.** When composition has ended, take `Draft.GetFragment()`. Walk its `Segments` in order,
writing `part.Text` for text and the application's stable ID from `part.Token.Value` for each token. The snapshot
keeps value references and the original alternative text. Use immutable values. A successful send can call
`Draft.TryReset()` if the version is still the one sent. To load a draft, validate the IDs, construct a fragment
and call `Draft.TryReset(fragment)`. Both forms clear undo history and expire the local clipboard copy.

**Strings.** `Draft.ToPlainText()` expands each token into its alternative text. `box.Text` and `Draft.GetText`
give the indexed text with a U+FFFC at each token. A U+FFFC typed or pasted as text has no associated value.
Setting `box.Text` or installing an input or output transformation throws on an inline editor because a string
cannot identify the tokens. For a code edit shared by every view use `Draft.TryReplace(start, end, fragment)`.

## Selection

The user selects by dragging, double-clicking a word, triple-clicking a paragraph, shift-clicking, or holding
`Shift` with the movement keys. A drag held beyond the box's edge scrolls its text on, the faster the further beyond,
and the selection follows: a text area's lines up and down, a single-line field's text sideways. From code, `Select(anchor, caret)` and `SelectAll()` set it and `Selection` reads it,
in UTF-16 code units. The caret moves by whole characters (grapheme clusters), and in visual order in text that
mixes directions. A word, for word movement, word deletion and double-click, is a run of letters and digits with their
accents, of ideographs, of kana, of Hangul, of white space or of punctuation; any other character is a word on its
own: a symbol, an emoji with its skin tone, a flag, a family emoji. A double-click on punctuation selects the one mark. Every word step lands between whole characters.

With a finger, a tap focuses the box and puts the caret where the finger lifted, letting any selection go. A second
tap soon after the first (a double tap) selects a word; a press that was held or dragged starts no double tap. A touch
that moves on becomes a scroll of what is around the box: it neither focuses the box nor selects. A long press selects
the word under the finger, with the phone's short vibration, and a finger that goes on without lifting extends the selection by words. A selection made
with a finger has a handle below each end, above the rest of the window; dragging one moves that end. A tap anywhere
else in the window lets the selection go and leaves the caret where it ended; a key, a click or another selection
takes the handles away too. When an on-screen keyboard comes up, the box scrolls into sight above it.

## The edit menu and the edit bar

A secondary click (a `Control`-click on macOS), the menu key or `Shift`+`F10` opens the edit menu: Cut, Copy, Paste,
Undo and Select All, each available when it can apply (a password box cuts and copies nothing). A secondary click
outside the selection first moves the caret there. Both the menu and the edit bar omit Paste when the clipboard
reports that it has no text. On a system that cannot tell without reading it (such as a browser), Paste stays
available. Opening a menu never reads your clipboard or asks for permission.

A finger gets the edit bar instead: the same commands but Undo, short buttons in a row above the selection, only those
that apply. It opens after a long press or a double tap once the finger lifts, and after a handle is let go; a tap on
the caret of a box that has the focus shows or hides it (Paste, Select All). While a finger scrolls or drags a
handle it hides, and it comes back once the selection is still. It takes neither the focus nor the keyboard. Its look
is the design's `MenuPresenter.EditBarSurface`, `EditBarItem` and `EditBarSeparator`. On iOS the bar is the system's
edit menu, drawn by iOS with the same commands.

The item names come from `ControlStrings` (`Cut`, `Copy`, `Paste`, `Undo`, `SelectAll`).

To add commands or leave some out, give the box `.EditMenu(...)`. Its function gets the standard entries each time the
menu or the bar opens, and returns the ones to show: `menu.Items` has them all, `menu.Copy` and its siblings one each
(`null` where a command is not offered), and `menu.IsEditBar` says which of the two is opening. The bar shows only
entries that are enabled, by their texts, so it leaves out separators, headers and submenus. On iOS your entries stand
among the system's. Returning no entries opens nothing. A context menu of your own, `.ContextMenu(...)`, takes the
place of both the menu and the bar.

The commands can also run from code, for a toolbar: `Cut()`, `Copy()`, `Paste()`, `Undo()` and `Redo()` do what the
keys do, edits reaching your change handler and the undo history, and return whether they applied. `CanCut`,
`CanCopy`, `CanPaste`, `CanUndo` and `CanRedo` are tracked, so a button follows them. The clipboard's own state is not
tracked: `CanPaste` is only as fresh as the last read.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#edit-commands -->
```csharp
public sealed partial class Comment : Component
{
    [State] public partial string Body { get; set; } = "";

    protected override Node Build()
    {
        TextEditorNode box = TextArea(() => Body, v => Body = v).TestId("comment");
        box.EditMenu(menu => [.. menu.Items, MenuFlyoutItem("Insert the date", () => Body += "2026-05-12")]);
        return Column(
            Row(
                Button("Undo", () => box.Undo()).Enabled(() => box.CanUndo).TestId("undo"),
                Button("Cut", () => box.Cut()).Enabled(() => box.CanCut).TestId("cut")
            ).Gap(8),
            box
        ).Gap(8);
    }
}
```
<!-- endsnippet -->

## The on-screen keyboard

On iOS and Android the system keyboard comes up when the user taps a box or when your code calls `Focus()` on one.
It does not come up when focus returns to a box by itself, after the focused element went away, nor when `Tab`
moves to one (there is a physical keyboard then). Focus moving away from every text box puts it away.

## Clipboard

Copy, cut and paste use the system's keys (`Ctrl`+`C`, `X`, `V` where its shortcuts use `Control`; `⌘C`, `⌘X`, `⌘V`
on macOS and iOS and in a browser on an Apple system) and the system clipboard. A password box does not copy or cut. On iOS, Paste in the edit menu and the keyboard's
paste button read what another application copied without iOS asking the user; `⌘V` on a hardware keyboard reads the
clipboard itself, which iOS answers with its permission prompt or with nothing.

Pasting several lines into a single-line field keeps all the text: line breaks at the end are dropped, and every
other line break (`\r\n` counting as one) becomes a space. Tabs are kept. This is what Firefox and Chromium do for
an `<input>`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/TextInputTests.cs#clipboard-test -->
```csharp
[TestMethod]
public void PastingSeveralLinesIntoAFieldJoinsThemWithSpaces()
{
    using var ui = UITest.Mount(() => new SignIn());
    ui.Click(ui.FindAll<TextEditorNode>()[0]);

    ui.Platform.TestClipboard.Text = "Ada\nLovelace\n";
    ui.PressShortcut(Key.FromCodePoint('v'));

    Assert.AreEqual("Ada Lovelace", ui.Find<SignIn>().Name);
}
```
<!-- endsnippet -->

Copying a token puts its alternative text on the system clipboard. On Windows, macOS and Linux the latest copy
can also be pasted back into the same draft with its values intact. Only a random marker goes in the extra
clipboard format. The values stay in the application. Another draft, a clipboard with only text, an expired
marker or changed text gives ordinary text. On Android, iOS and the web even a paste into the same field takes
the text. Use a fragment when the application needs to transfer the values explicitly.

## Undo and redo

`Ctrl`+`Z` undoes (`⌘Z` on macOS); `Ctrl`+`Y` or `Ctrl`+`Shift`+`Z` redoes (`⌘⇧Z`). Typing is grouped into one step
per word: a step ends where a space follows a word, when the caret moves, or when another kind of edit happens.
Consecutive backspaces are one step, and so are consecutive forward deletions. Text accepted from an input method is
one step. Setting the text from code clears the history.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/TextInputTests.cs#undo-test -->
```csharp
[TestMethod]
public void UndoTakesBackAWordAtATime()
{
    using var ui = UITest.Mount(() => new SignIn());
    ui.Type(ui.FindAll<TextEditorNode>()[0], "h");
    foreach (char c in "ello world")
        ui.Type(c.ToString()); // one key at a time, as a user types

    ui.PressShortcut(Key.FromCodePoint('z'));
    Assert.AreEqual("hello", ui.Find<SignIn>().Name);

    ui.PressShortcut(Key.FromCodePoint('z'), KeyModifiers.Shift);
    Assert.AreEqual("hello world", ui.Find<SignIn>().Name);
}
```
<!-- endsnippet -->

## Key presses: your handler first

A key press goes to the focused node and then up through its ancestors. At each node your `.OnKeyDown` handlers
run first, in the order you added them; only if they leave the press unhandled does the control's own behaviour
run. So a handler on a text area sees `Enter` before the line break is inserted, and can turn it into "send":

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#send -->
```csharp
public sealed partial class Chat : Component
{
    [State] public partial string Draft { get; set; } = "";
    public List<string> Sent { get; } = [];

    protected override Node Build() =>
        TextArea(() => Draft, v => Draft = v)
            .OnKeyDown(e =>
            {
                if (e.Key == Key.Enter && e.Modifiers == KeyModifiers.None)
                {
                    Sent.Add(Draft);
                    Draft = "";
                    e.Handled = true; // the text area never sees this Enter
                }
            });
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/TextInputTests.cs#send-test -->
```csharp
[TestMethod]
public void EnterSendsAndShiftEnterBreaksTheLine()
{
    using var ui = UITest.Mount(() => new Chat());
    var chat = ui.Find<Chat>();

    ui.Type(ui.Find<TextEditorNode>(), "first");
    ui.Press(Key.Enter, KeyModifiers.Shift);
    ui.Type("line");
    ui.Press(Key.Enter);

    CollectionAssert.AreEqual(new[] { "first\nline" }, chat.Sent);
    Assert.AreEqual("", chat.Draft);
}
```
<!-- endsnippet -->

What goes on past the text box:

- A key that types a character (without `Control`, `Alt` or `Meta`) stops at the text box: an ancestor's handler
  does not see it, so no container scrolls on `Space` while you type.
- Keys the text box uses (arrows, `Backspace`, the editing shortcuts) are handled there. Keys it does not use go on
  to the ancestors: `Escape`, `Tab` (which moves focus), and `Enter` in a single-line field.
- While an input method is composing, `Enter` goes to the input method, not to your handler (macOS, Windows, and
  Linux on Wayland, where the compositor gives keys to the input method first). On X11, Fuju offers each key to the
  application before IBus, so a handler that handles `Enter` during a composition takes it from the input method.
- While a text box has focus, a shortcut on a character key fires only with `Control` or `Meta` (on `A` alone, or
  with `Alt`, the key types). A shortcut on a named key the text box does not use, such as `Escape` or `F5`, fires as
  usual: `.Shortcut(new KeyChord(Key.Escape), Close)` on a panel closes it while its search field has focus.

The whole routing rule is in the documentation of `InputModifiers` (`src/Fuju/Modifiers.Input.cs`).

## Key bindings

Where the system's shortcuts use `Control` (Windows, Linux, Android, and the web outside Apple's systems) the editing
keys are Fuju's table of Windows' text box keys: arrows, `Ctrl` with arrows for
words and paragraphs, `Home` and `End` for the line, `Ctrl`+`Home` and `Ctrl`+`End` for the document, `Page Up`
and `Page Down`, `Ctrl`+`Backspace` and `Ctrl`+`Delete` for words, and the clipboard and undo keys above. Every
movement extends the selection with `Shift`.

On macOS a key in a text box goes through the system's own key binding mechanism (`interpretKeyEvents:`), after your
handlers. So the system's standard bindings apply, and so do bindings the user adds in
`~/Library/KeyBindings/DefaultKeyBinding.dict`. Among the standard ones:

| Keys | Action |
|---|---|
| `⌥←`, `⌥→` | previous word start, next word end |
| `⌘←`, `⌘→` | line start or end |
| `⌥↑`, `⌥↓`, `Ctrl`+`A`, `Ctrl`+`E` | paragraph start or end |
| `⌘↑`, `⌘↓` | document start or end |
| `Home`, `End`, `Page Up`, `Page Down` | scroll without moving the caret, as in TextEdit |
| `⌥⌫`, `⌘⌫` | delete a word, delete to the line start |
| `Ctrl`+`K`, `Ctrl`+`Y` | cut to the paragraph end into the kill buffer, and paste it back |
| `Ctrl`+`T` | transpose the characters around the caret |

Menu items' standard actions (Copy, Cut, Paste, Select All, Undo, Redo, Delete) reach the focused text box.

On iOS and in a browser on an Apple system, a hardware keyboard's keys go through Fuju's macOS table. It has the
movement and deletion keys above, but in it `Home` and `End` move the caret to the document's ends, `Ctrl`+`K`
deletes without filling the kill buffer, and there is no `Ctrl`+`Y` or `Ctrl`+`T`.

Tests choose which of these they run as. `TestOptions.PrimaryModifier` picks the table (`Control`, the default, for
Windows' keys; `Meta` for the macOS table), and `TestOptions.InterpretsKeys` with `Meta` makes the test window decide
as a Mac does, through AppKit's standard key bindings, so that `Home` scrolls and `Ctrl`+`T` transposes. The same keys
reach an editor you write yourself (see [Text editors of your own](../text-editors.md)).

## Input methods

Text from an input method (Chinese, Japanese, Korean, and dead keys) arrives as a composition: the text being
composed sits in the box, underlined (each clause thin, the clause being converted thick), and is replaced by the
accepted text when the composition ends. The system's candidate window is placed at the caret (on macOS, at the
text being converted). Losing focus cancels a composition in a drawn field. When Fuju takes focus from a native
field, it commits the text the field is still composing.

| System | Through |
|---|---|
| macOS | `NSTextInputClient`, with the clauses the input method marks. The input method reads the text around the caret, so reconversion (a Japanese or Chinese input method converting text already in the box again) and the accent menu that holding a letter opens replace text in the box; a password box gives it nothing |
| Windows | IMM32 messages, which Windows 11's input methods (Text Services Framework services) reach through TSF's compatibility layer, with their clauses. The input method reads the text around the caret: it reconverts text already in the box, and its predictions follow what comes before the caret |
| Web | The browser's composition events, on the element text is typed into: the focused field's copy in the page's accessibility mirror, or a hidden text element moved to the caret, so that the candidate window opens there. A password box types into a password element, which turns input methods off |
| iOS | `UITextInput`. The keyboard reads the text around the caret, so its suggestions, autocorrection and automatic capitals work as in a system text field (a search box gets no capitals; addresses, numbers and passwords none of them) |
| Android | `InputConnection`, as an `EditText` offers it: the keyboard reads the text around the caret, so its suggestions, autocorrection and automatic capitals work, with the same exceptions as on iOS, and no corrections in a search box |
| Linux | Wayland's `zwp_text_input_v3` (the compositor's input method sees a key before Fuju does). On X11, IBus through its D-Bus interface (`ibus-daemon`, or Fcitx 5 through its IBus frontend), and dead keys and `Compose` sequences from the compose table where no input method takes the key. IBus's clauses are passed on; Wayland's protocol has none. Both backends tell the input method the text around the caret and let it delete around the caret, which engines use for their corrections, predictions and reconversion; what an engine does with it is the engine's. |

What is being composed shows in its own text box only. A `TextDocument` holds accepted text: its `Text`, its
`TextChanged` and the other text areas showing it do not see the composition, and the accepted text reaches it as one
change and one undo step. Meanwhile edits made elsewhere, undo included, go on and move the composition with the text
around it. An edit that changes the text the composition is to replace ends it.

An `InlineDocument` holds the text while it is composed, and restores any tokens the composition covered if the user
cancels. Other views can edit outside the composition. Undo, redo and reset wait until composition ends.

On every system a password box gives the input method no text.

## Content around the text

`.StartContent(...)` and `.EndContent(...)` put a text or any content inside a `TextField`'s frame, before and after its
text, as Fluent 2's `Input` has `contentBefore` and `contentAfter`: a currency sign, a unit, a counter, an icon, a button
with a text. It is in the secondary text colour and stands on the text's line; the text begins 4 px after it. Content
taller than the field makes the field taller, and content without a width, such as a `Show` that shows nothing, takes no
room. A press on it is the field's, unless something in it takes the press. In a text area both throw.

`.Header(...)` and `.HelpText(...)` take content too, and so does the icon of an end button. They are
[slots](README.md#labels-content-and-icons): a string is a text, and a lambda goes through `Slot(...)`. The field is
named by the header and described by the help text: by the name given with the content, or else by the first text in it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#field-slots -->
```csharp
public sealed partial class Payment : Component
{
    [State] public partial string Amount { get; set; } = "";
    [State] public partial string Account { get; set; } = "";
    [State] public partial bool Copied { get; set; }

    protected override Node Build() =>
        Column(
            TextField(() => Amount, v => Amount = v)
                .Header(Slot(() => Row(Text("Amount"), Text("*").Foreground(ThemeColors.Critical)).Gap(4), "Amount, required"))
                .StartContent("€")
                .EndContent(Slot(() => $"{Amount.Length}/9"))
                .MaxLength(9)
                .TestId("amount"),
            TextField(() => Account, v => Account = v)
                .Header("Account")
                .HelpText(Slot(() => Text(Span("Printed on your card. "), Hyperlink("Where?", () => { })).Wrap()))
                .StartContent(Slot(() => Icon(Glyphs.Search)))
                .EndButton(Slot(() => Copied ? FluentIcons.Checkmark16Regular : FluentIcons.Copy16Regular), "Copy", () => Copied = true)
                .TestId("account")
        ).Gap(12);
}
```
<!-- endsnippet -->

## Buttons inside a field

A `TextField` shows a clear button at its end while it has focus and text; a `PasswordBox` shows a reveal button
that shows the password while it is held. Neither takes focus. `.ClearButton(false)` and `.RevealButton(false)`
remove them (each takes a tracked condition too). `.EndButton(icon, name, onClick)` adds a button of your own after
them, always shown, as WinUI's `AutoSuggestBox` has its query button; call it again for more. It does not take focus
either, so give its action a keyboard path as well:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#end-button -->
```csharp
public sealed partial class Search : Component
{
    [State] public partial string Query { get; set; } = "";
    [State] public partial int Searches { get; set; }

    protected override Node Build() =>
        TextField(() => Query, v => Query = v)
            .Placeholder("Search")
            .EndButton(Glyphs.Search, "Search", () => Searches++)
            .OnKeyDown(e => { if (e.Key == NamedKey.Enter) { Searches++; e.Handled = true; } })
            .TestId("search");
}
```
<!-- endsnippet -->

A text area has no buttons at its end: place a button next to it.

## Suggestions

`.Suggestions(suggestions, key, itemText, choose)` shows a list beside any text box while the function returns something
and the box has focus: people after an `@`, commands after a `/`, completions of a word. With `atCaret: true` it opens
at the caret, otherwise under the box and at least as wide:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#suggestions -->
```csharp
public sealed partial class Message : Component
{
    private static readonly string[] People = ["Ada", "Alan", "Grace"];

    [State] public partial string Draft { get; set; } = "";

    private int At => Draft.LastIndexOf('@');

    protected override Node Build() =>
        TextArea(() => Draft, v => Draft = v)
            .Suggestions(Matches, person => person, person => person, Mention, atCaret: true)
            .Height(96);

    private IEnumerable<string> Matches() =>
        At < 0 ? [] : People.Where(p => p.StartsWith(Draft[(At + 1)..], StringComparison.OrdinalIgnoreCase));

    private void Mention(string person) => Draft = Draft[..(At + 1)] + person + " ";
}
```
<!-- endsnippet -->

The text box keeps the keyboard. The first suggestion is highlighted, `Up` and `Down` move the highlight around, `Enter`
or a click calls `choose` with the suggestion, and `Escape` hides the list until the text or the suggestions change.
While no list shows, the keys are the text box's own. The key identifies a suggestion when the others change, so that
the highlight stays on it. `SuggestionsBehaviour<T>.Of(textBox)` tells whether the list is open and hides it from code.

For a search box use `AutoSuggestBox`, which starts without a highlight, so that `Enter` submits the text
(`onQuerySubmitted`) unless the user has moved to a suggestion, and puts the chosen one's text into the box itself. Its
list grows to 360 px before it scrolls; `MaxDropDownHeight` on the node changes that. Both build only the rows in view,
so neither needs its suggestions cut to the first few.

To show more than a text, give `.Suggestions` an `itemTemplate`, or an `AutoSuggestBox` `.ItemTemplate(...)`; the text of
`itemText` is still what is put into the box and read to a screen reader. `itemContainer` and `.ItemContainer(...)` change a
suggestion's row, as [for a `ComboBox`](overlays.md#combobox): the arrows pass over one it disables.

### How a password is masked

`.PasswordMasking(...)` decides what a password box shows as it is typed. `PasswordMasking.All`, the default, masks
every character at once, as Windows and macOS do. `RevealLastTyped` shows the character just typed for 1.5 seconds
or until the next edit, as phones do; pasted text, text typed over a selection and an input method's text are masked
at once, and a screen reader is never read the shown character. `System` follows the system's own password fields:
it reveals on iOS, and on Android while the user's "Show passwords" setting is on
(`SystemAppearance.ShowsTypedPasswordCharacters`), and masks everything elsewhere. A native password field keeps the
system's own behaviour.

`IsPasswordRevealed` on the box's node reads whether the whole password is shown, by the reveal button while it is
held or by the application, and sets it: a design with a toggle button of its own sets it from that button
and removes the built-in one with `.RevealButton(false)`. What the application reveals stays revealed until it sets the property back.

## Validation

WinUI's text box has no validation state; Fuju's follows Fluent 2's field: `.Validation(...)` takes
`Validation.Error(message)`, `Warning(message)`, `Success(message)` or `Validation.None`, usually as a tracked
function of the value. The message shows 2 px below the box in the caption style after an icon of its state; an error
is red and turns the box's border red while it does not have focus, marks the box invalid for screen readers, and the
message describes it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#validation -->
```csharp
public sealed partial class Email : Component
{
    [State] public partial string Address { get; set; } = "";

    private bool IsValid => Address.Contains('@');

    protected override Node Build() =>
        Column(
            TextField(() => Address, v => Address = v)
                .Header("Email")
                .Validation(() => Address.Length > 0 && !IsValid ? Validation.Error("Enter an address with an @.") : Validation.None)
                .TestId("email"),
            AccentButton("Subscribe", () => { }).Enabled(() => IsValid).TestId("subscribe")
        ).Gap(8);
}
```
<!-- endsnippet -->

A [`ComboBox`](overlays.md#combobox) and an `AutoSuggestBox` take `.Validation(...)` too.

The message can be any content, given through `Slot(...)`, such as a text with a link, and a second argument puts another
icon in the place of the state's. Content is built again for each new validation the function returns.

`ValidationMessage(() => ...)` is the message by itself, for a control other than a text box. It takes no room for
`Validation.None`. `.DescribedBy(message)` on the control tells screen readers which one it is about:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#validation-message -->
```csharp
public sealed partial class Terms : Component
{
    [State] public partial bool Accepted { get; set; }

    protected override Node Build()
    {
        Node message = ValidationMessage(() => Accepted ? Validation.None : Validation.Error("Accept the terms to go on."));
        return Column(
            CheckBox("I accept the terms", () => Accepted, v => Accepted = v).DescribedBy(message).TestId("terms"),
            message
        ).Gap(2);
    }
}
```
<!-- endsnippet -->

Validation tells the user what is wrong; a setter can also refuse or rewrite what is typed. After each change the
field reads its value again and shows what the state holds, so a rejected letter disappears and the caret stays
where it was typed:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#filter -->
```csharp
public sealed partial class Quantity : Component
{
    [State] public partial string Digits { get; set; } = "";

    protected override Node Build() =>
        TextField(() => Digits, v => Digits = new string(v.Where(char.IsAsciiDigit).ToArray())).TestId("digits");
}
```
<!-- endsnippet -->

The getter must therefore return what the setter stored: a getter that returns something else undoes every edit.
A rewritten value replaces the box's text as a binding does, which clears its undo history.

## Input and output transformations

A transformation does the same inside the field, as part of the edit. `.InputTransformation(...)` sees each edit the
user makes (typed, pasted, deleted, or accepted from an input method) as a `TextFieldEdit`: the text before, the text
the edit proposes and the selection after it. It may delete, insert or replace in the proposal, move the selection, or
reject the edit. What it leaves is applied as one undo step, so undo goes back to before the edit. It does not see text
set from code, undo and redo, or a composition while the input method is composing; the accepted text is transformed
when the input method commits it.

`.OutputTransformation(...)` changes only what a single-line field shows. Its `TextOutputBuffer` takes insertions and
replacements at indices of the value. The value, the binding, the selection and what is copied stay untransformed. The
caret steps over the inserted text, and a press on it lands where it was inserted. Screen readers read the displayed
text:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/ControlsTextInput/Fields.cs#transformations -->
```csharp
public sealed partial class BirthDate : Component
{
    /// <summary>The date as its digits, MMDDYYYY: the value the application keeps.</summary>
    [State] public partial string Digits { get; set; } = "";

    /// <summary>Only digits, at most eight: a typed slash or letter is dropped, a paste keeps its digits.</summary>
    private static readonly TextInputTransformation EightDigits = TextInputTransformation.Create(static edit =>
    {
        for (int i = edit.Text.Length - 1; i >= 0; i--)
        {
            if (!char.IsAsciiDigit(edit.Text[i]))
                edit.Delete(i, i + 1);
        }

        if (edit.Text.Length > 8)
            edit.Reject();
    });

    /// <summary>The digits shown as MM/DD/YYYY, without the slashes being part of the value.</summary>
    private static readonly TextOutputTransformation Slashes = TextOutputTransformation.Create(static shown =>
    {
        if (shown.Text.Length > 2)
            shown.Insert(2, "/");
        if (shown.Text.Length > 4)
            shown.Insert(4, "/");
    });

    protected override Node Build() =>
        TextField(() => Digits, v => Digits = v)
            .InputTransformation(EightDigits)
            .OutputTransformation(Slashes)
            .Placeholder("MM/DD/YYYY")
            .TestId("date");
}
```
<!-- endsnippet -->

A caret where text is shown inserted sits before the inserted text; a selection that ends there takes it in. A text
area or a password box takes no output transformation (a password box has its mask). A transformation whose result
depends on other state (a date pattern that follows the language) runs again when `InvalidateOutput()` is called on
the field. On a platform that edits through native text fields, the native field shows the value; the input
transformation applies there too.

## What they do not do

- No rich text editing or spell checking.
- The maximum length is not exposed to screen readers: neither UI Automation's value pattern nor AccessKit has
  such a property.

Next: [Basic controls](basic.md), [Testing](../testing.md) for `UITest.Type`, `Press` and `PressShortcut`.
