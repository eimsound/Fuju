# Text editors of your own

This page is for an editor the text boxes cannot be: a code editor, a rich text editor, an editor with several carets
or a view of its own. It builds a small one, wrapped text in any direction that moves by the platform's keys, the
pointer and an input method, and shows how to test it on each system's keyboard. Read [Text](text.md) for how text is
laid out and [Text input](controls/text-input.md) for what the core's text boxes do, which is what an editor of your
own is measured against.

The core's `TextField`, `TextArea` and `PasswordBox` are built on the same public pieces this page uses, so an editor
of your own gets what they have: bidirectional text, font fallback, line breaking, grapheme clusters, every system's
editing keys, input methods and the caret's blink.

## The pieces

| Piece | What it gives |
|---|---|
| `TextSource` | Your document, shown to the layout as paragraphs, in whatever form you keep it. |
| `TextLayout`, `TextLayoutOptions`, `StyleSpan` | Shaping, bidirectional order, wrapping, lines and their metrics, caret rectangles, hit testing, selection rectangles, caret movement and painting. |
| `TextPosition`, `TextAffinity` | A caret's place: an index, and at a wrap, which of the two lines it is on. |
| `TextBoundaries` | Grapheme clusters and words, as the text boxes step and select by them. |
| `ITextInputTarget`, `KeyEventArgs.InterpretEditingKey()` | Typed text, input methods' compositions, and the platform's editing keys as `TextCommand`s. |
| `CaretBlinker` | The caret's blink at the system's rate, on the window's clock. |
| `TextLayoutSemanticText` (`SemanticText`), `DescribeSemantics`, `PerformSemanticAction` | The lines, the annotations, the selection and the edits a screen reader reads and makes. |
| `Scroller`, `EdgeScroller` | Scrolling a long document by the pixel, and on past the edge while a drag selects. |
| `LayoutPass.TextSystem`, `WindowHost.TextSystem`, `WindowHost.EditingConvention`, `WindowHost.SystemAppearance` | The window's text system, whether its keys follow Windows or the Mac, and the system's settings. |

## The document

The layout reads your document a paragraph at a time, so keep it as you like: lines, a rope, a tree of blocks. A
`TextSource` gives the paragraph count, each paragraph's start, text and the length of the separator after it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/TextEditors/NoteEditor.cs#document -->
```csharp
/// <summary>
/// The editor's own document: a list of lines, each but the last ended by one <c>\n</c>. The layout reads it paragraph
/// by paragraph and never as one string.
/// </summary>
public sealed class LineDocument : TextSource
{
    private readonly List<string> _lines = [""];

    public override int ParagraphCount => _lines.Count;

    // A long document keeps its line starts in a structure that answers in O(log n), such as prefix sums.
    public override int ParagraphStart(int paragraph)
    {
        int start = 0;
        for (int p = 0; p < paragraph; p++)
            start += _lines[p].Length + 1;
        return start;
    }

    public override ReadOnlySpan<char> ParagraphText(int paragraph) => _lines[paragraph];

    public override int SeparatorLength(int paragraph) => paragraph < _lines.Count - 1 ? 1 : 0;

    /// <summary>Replaces a range with text, and says which lines it replaced with how many, for the layout.</summary>
    public (int Line, int Removed, int Inserted, int Column) Replace(int start, int end, string text)
    {
        int first = ParagraphOf(start), last = ParagraphOf(end);
        int column = start - ParagraphStart(first);
        string joined = _lines[first][..column] + text + _lines[last][(end - ParagraphStart(last))..];
        string[] lines = joined.Split('\n');
        _lines.RemoveRange(first, last - first + 1);
        _lines.InsertRange(first, lines);
        return (first, last - first + 1, lines.Length, column);
    }

    public override string ToString() => string.Join('\n', _lines);
}
```
<!-- endsnippet -->

- **Indices** are UTF-16 code units from the start of the whole text, separators included.
- **A paragraph's text** may come from a buffer you reuse: the core reads it before it asks for another paragraph.
- **Paragraph formatting** comes from `ParagraphOptions(paragraph)`, a `ParagraphOptions` that overrides the
  layout's settings for that paragraph: alignment, start, end and first-line indents (a list item's level, with its
  marker drawn in the start indent), space before and after, line height and direction. The indents narrow the width
  the lines wrap to. The spacing belongs to the paragraph: `ParagraphTop` is the top of the space above it, so carets,
  hit tests and selections follow without your help. After you change a paragraph's options, call
  `InvalidateParagraph`.
- **A line break inside a paragraph**, a rich text editor's Shift+Enter, is U+2028 LINE SEPARATOR kept in the
  paragraph's text. The line ends after it (`LayoutLine.EndsWithLineBreak`), the caret stops before and after it as at
  a paragraph's end and the next one's start, and the paragraph's formatting goes on across it.
- **The font of the text** is the one a text node in the editor's place would be drawn in:
  `ResolveInheritedFont(textSystem)` gives the family, size, weight, line height, features, letter spacing and language
  the editor takes from the modifiers around it (`.FontSize(...)`, `.FontFamily(...)`, `.TextStyle(...)`) and the
  theme, with the system's text scale applied; its `ToLayoutOptions()` are layout options with them, and
  `FontWith(textSystem, weight, italic)` is the same family's bold or italic face. Resolve it when you lay out, keep
  it, and drop it in `OnInheritedTextChanged`, which is called when any of them changes.
- **Fonts** for a part of a paragraph come from `ParagraphStyles`, as `StyleSpan`s: a font, a size, feature settings,
  and a style index of yours that comes back on each `VisualRun`. Colour is not a style: it is chosen when you paint,
  so colouring tokens anew lays nothing out again.
- **Inline objects**, an image or a formula in a line, are a U+FFFC in the text with a
  `StyleSpan.InlineObject(start, font, size, width, height, alignment)` over it. The layout breaks lines around the
  box and grows its line to fit; the object's `VisualRun` draws nothing, and `layout.TryGetObjectRect(index, out rect)`
  is where you draw it. Navigation and deletion treat the object as one character, even beside a combining
  mark. If your styles are available only after layout, override `TextSource.IsInlineObject(index)` to look up
  the object in your document. A literal U+FFFC in ordinary text still follows the usual grapheme rules.

## The editor

<!-- snippet: tests/Fuju.Docs.Tests/Guide/TextEditors/NoteEditor.cs#editor -->
```csharp
/// <summary>A small editor of wrapped text of any direction, built on the core's public text layout.</summary>
public sealed partial class NoteEditor : Node, ITextInputTarget
{
    private readonly LineDocument _document = new();
    private readonly TextLayout _layout;
    private InheritedFont? _font;
    private readonly CaretBlinker _blinker;
    private TextPosition _caret;
    private int _anchor;
    private float _goalX = float.NaN;
    private int _compositionStart = -1;
    private int _compositionLength;
    private CompositionClause[] _clauses = [];
    private int _clauseCount;

    public NoteEditor()
    {
        _layout = new TextLayout(_document);
        _blinker = new CaretBlinker(this, () => IsFocused && !HasSelection);
        this.OnKeyDown(e =>
        {
            _blinker.Restart();
            e.InterpretEditingKey(); // The platform's editing keys, as commands (OnTextCommand).
        });
        this.OnPointerPressed(e =>
        {
            Focus(FocusOrigin.Pointer); // as a press gives it: nothing scrolls under the pointer
            MoveTo(_layout.HitTest(e.Position), extend: (e.Modifiers & KeyModifiers.Shift) != 0);
        });
        this.OnFocusChanged(focused =>
        {
            if (focused)
                _blinker.Start();
            else
                _blinker.Stop();
            InvalidatePaint();
        });
    }

    public string Text => _document.ToString();

    public TextLayout Layout => _layout;

    public TextPosition Caret => _caret;

    public int SelectionStart => Math.Min(_anchor, _caret.Index);

    public int SelectionEnd => Math.Max(_anchor, _caret.Index);

    public bool HasSelection => _anchor != _caret.Index;

    // ---- Layout and painting ----

    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        // The font a text node here would be drawn in: the modifiers around the editor, then the theme's.
        _font ??= ResolveInheritedFont(pass.TextSystem);
        _layout.Layout(pass.TextSystem, _font.Value.ToLayoutOptions() with
        {
            IsRightToLeft = pass.IsRightToLeft,
            MaxWidth = constraints.MaxWidth,
            Wrapping = TextWrapping.Wrap,
            PixelScale = pass.Grid.Scale,
        });
        Size size = constraints.Constrain(new Size(_layout.Width, _layout.Height));
        _layout.AlignWidth = size.Width;
        return size;
    }

    // A font modifier around the editor, the theme or the system's text scale changed.
    protected override void OnInheritedTextChanged()
    {
        _font = null;
        _layout.InvalidateAll();
        InvalidateLayout();
    }

    protected override void PaintContent(PaintContext context)
    {
        Theme theme = context.Theme;
        Color text = theme.Get(ThemeColors.Foreground);
        if (HasSelection)
            _layout.PaintSelectionBackground(context, default, SelectionStart, SelectionEnd, theme.Get(ThemeColors.SelectionBackground));
        _layout.Paint(context, default, text);
        if (HasSelection)
            _layout.PaintSelectedText(context, default, SelectionStart, SelectionEnd, theme.Get(ThemeColors.SelectionForeground));
        if (_compositionStart >= 0)
            _layout.PaintComposition(context, default, _compositionStart, _compositionLength, _clauses.AsSpan(0, _clauseCount), text);
        if (IsFocused && !HasSelection && _blinker.IsOn)
        {
            Rect caret = _layout.CaretRect(_caret);
            context.FillRect(new Rect(caret.X, caret.Y, 1, caret.Height), text);
        }
    }

    // ---- Commands ----

    public bool OnTextCommand(TextCommand command, bool extendSelection)
    {
        bool vertical = command is TextCommand.MoveUp or TextCommand.MoveDown;
        if (!vertical)
            _goalX = float.NaN;
        switch (command)
        {
            case TextCommand.MoveLeft or TextCommand.MoveRight:
                MoveTo(_layout.MoveVisually(_caret, command == TextCommand.MoveRight), extendSelection);
                return true;
            case TextCommand.MoveWordLeft or TextCommand.MoveWordRight or TextCommand.MoveWordStartLeft or TextCommand.MoveWordEndRight:
                MoveTo(new TextPosition(WordStep(command)), extendSelection);
                return true;
            case TextCommand.MoveLineStart:
                MoveTo(_layout.LineStart(_caret), extendSelection);
                return true;
            case TextCommand.MoveLineEnd:
                MoveTo(_layout.LineEnd(_caret), extendSelection);
                return true;
            case TextCommand.MoveUp or TextCommand.MoveDown:
                // The goal column is kept while the caret goes up and down, so that it comes back after a short line.
                float goal = float.IsNaN(_goalX) ? _layout.CaretRect(_caret).X : _goalX;
                if (_layout.TryMoveToLine(_caret, goal, command == TextCommand.MoveDown, out TextPosition to))
                    MoveTo(to, extendSelection);
                _goalX = goal;
                return true;
            case TextCommand.DeleteBackward or TextCommand.DeleteForward:
                if (!HasSelection)
                {
                    int i = _caret.Index;
                    _anchor = command == TextCommand.DeleteBackward
                        ? TextBoundaries.PreviousGrapheme(_document, i)
                        : TextBoundaries.NextGrapheme(_document, i);
                }

                Insert("");
                return true;
            case TextCommand.InsertLineBreak:
                Insert("\n");
                return true;
            case TextCommand.SelectAll:
                _anchor = 0;
                MoveTo(new TextPosition(_document.TotalLength), extend: true);
                return true;
            default:
                return false; // Leaves the press to go on up the tree.
        }
    }

    /// <summary>A word to the left or right on the screen, by the paragraph's direction and the platform's convention.</summary>
    private int WordStep(TextCommand command)
    {
        int i = _caret.Index;
        bool right = command is TextCommand.MoveWordRight or TextCommand.MoveWordEndRight;
        bool forward = right != _layout.Paragraph(_layout.ParagraphOf(i)).IsRightToLeft;
        if (!forward)
            return TextBoundaries.PreviousWordStart(_document, i);
        bool toEnd = command == TextCommand.MoveWordEndRight || WindowHost?.EditingConvention == TextEditingConvention.Mac;
        return toEnd ? TextBoundaries.NextWordEnd(_document, i) : TextBoundaries.NextWordStart(_document, i);
    }

    private void MoveTo(TextPosition position, bool extend)
    {
        _caret = position;
        if (!extend)
            _anchor = position.Index;
        _blinker.Restart();
        InvalidatePaint();
        InvalidateSemantics(); // The selection assistive technologies are told (NoteEditor.Semantics.cs).
    }

    private void Insert(string text)
    {
        int start = SelectionStart;
        (int line, int removed, int inserted, int column) = _document.Replace(start, SelectionEnd, text);
        _layout.EditParagraphs(line, removed, inserted, column); // Only what the edit can have changed is laid out again.
        _anchor = start + text.Length;
        _caret = new TextPosition(_anchor);
        InvalidateLayout();
        InvalidateSemantics();
    }

    // ---- Text input ----

    TextInputPurpose ITextInputTarget.Purpose => TextInputPurpose.MultilineText;

    Rect ITextInputTarget.CaretBounds => _layout.CaretRect(_caret);

    void ITextInputTarget.OnTextInput(ReadOnlySpan<char> text)
    {
        // The text replaces the selection, or the composition the input method has just accepted.
        if (_compositionStart >= 0)
            SelectComposition();
        _compositionStart = -1;
        Insert(text.ToString());
    }

    void ITextInputTarget.OnCompositionStart()
    {
        Insert(""); // The composition takes the selection's place.
        _compositionStart = _caret.Index;
        _compositionLength = 0;
    }

    void ITextInputTarget.OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength) =>
        UpdateComposition(text, selectionStart, selectionLength, default);

    void ITextInputTarget.OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses) =>
        UpdateComposition(text, selectionStart, selectionLength, clauses);

    void ITextInputTarget.OnCompositionEnd()
    {
        // Ended without being accepted: the provisional text goes.
        if (_compositionStart >= 0)
        {
            SelectComposition();
            Insert("");
        }

        _compositionStart = -1;
        _compositionLength = 0;
        _clauseCount = 0;
    }

    private void UpdateComposition(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)
    {
        if (_compositionStart < 0)
            _compositionStart = SelectionStart;
        SelectComposition();
        Insert(text.ToString());
        _compositionLength = text.Length;
        if (_clauses.Length < clauses.Length)
            _clauses = new CompositionClause[clauses.Length];
        clauses.CopyTo(_clauses);
        _clauseCount = clauses.Length;
        _anchor = _compositionStart + selectionStart;
        _caret = new TextPosition(_anchor + selectionLength);
    }

    private void SelectComposition()
    {
        _anchor = _compositionStart;
        _caret = new TextPosition(_compositionStart + _compositionLength);
    }
}
```
<!-- endsnippet -->

- **Laying out.** `MeasureContent` lays the text out with the pass's text system, which is the window's. The layout
  keeps what it did: laying out again does only what changed since. After an edit, tell it what changed:
  `EditParagraphs` for typing, `ReplaceParagraphs` for lines replaced, `InvalidateParagraph` for a paragraph restyled.
- **Keys.** The key handler calls `InterpretEditingKey()`, after any key of its own (a code editor's `Tab`). The
  platform turns the press into a `TextCommand`: from the system's key bindings on macOS (the user's own included),
  from the convention's table elsewhere. A command the editor does not perform returns `false`, and the press goes on
  up the tree. Handle the commands of both conventions: on a Mac, `Option`+arrows send `MoveWordStartLeft` and
  `MoveWordEndRight`.
- **Moving.** `MoveVisually` steps the arrow keys' way: right on the screen, through a right-to-left word's text
  backwards. `LineStart` and `LineEnd` are the ends of the line on screen; at a wrap, `LineEnd` is upstream, so the
  caret stays at the end of the line. `TryMoveToLine` moves up and down to a goal x the editor keeps.
  `TextBoundaries` gives graphemes for deletion and words for word movement.
- **The pointer.** `HitTest` gives the caret stop nearest a point, a grapheme boundary, with its affinity. A press
  takes focus with `Focus(FocusOrigin.Pointer)`, which neither scrolls nor shows a focus ring, so the page stays still
  under the pointer; focus given back later (a find bar closed) is `Focus(FocusOrigin.Program, preventScroll: true)`.
- **Painting.** In order: `PaintSelectionBackground`, `Paint`, `PaintSelectedText`, then `PaintComposition` for an
  input method's text, which underlines each clause as the system does. Each takes a range, so an editor that colours
  tokens calls `Paint` once for each colour, and a long document paints only the part in view.
- **Input methods.** A composition is provisional text: shown and underlined, then replaced by what the input method
  accepts (`OnTextInput`) or removed when it ends without.

### Where a range is shown

The input method asks where a range of the text is shown to put its windows beside it, and anything that follows a
range over several lines (a highlight of your own, a comment beside a selection) asks the same of any editor through
`ITextInputTarget`. `TextBounds(start, length)` answers with the range's part on its first line, and
`TextBounds(start, length, lines)` with one rectangle for each line, in text order, the first of them being the first
answer's; an empty range is its caret. `TextLayout.GetRangeLineRects` gives the lines; the rectangles are in the
editor's own coordinates and are not clipped to it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/TextEditors/NoteEditor.Bounds.cs#bounds -->
```csharp
/// <summary>Where a range of the text is shown: the first line for the input method's windows, every line for the rest.</summary>
public sealed partial class NoteEditor
{
    int ITextInputTarget.TextBounds(int start, int length, Span<Rect> lines)
    {
        if (lines.IsEmpty)
            return 0;
        int count = length > 0 ? _layout.GetRangeLineRects(start, start + length, lines) : 0;
        if (count > 0)
            return count;
        lines[0] = _layout.CaretRect(new TextPosition(start)); // an empty range: the caret there
        return 1;
    }

    Rect ITextInputTarget.TextBounds(int start, int length)
    {
        Span<Rect> first = stackalloc Rect[1];
        ((ITextInputTarget)this).TextBounds(start, length, first);
        return first[0];
    }
}
```
<!-- endsnippet -->

An editor that answers only the first (the default of the second gives it alone) still serves the input method. On a
line of both directions a line's rectangle runs from the leftmost of the range's stretches on it to the rightmost;
`GetRangeRects` gives each stretch for a selection's highlight.

## Screen readers

A screen reader reads an editor by character, word and line, shows where each is, and selects and edits as a user
does. The editor tells it the lines as its layout placed them, and Fuju finds the characters and words in them by
the rules the caret moves by, so that the reader's next word is the caret's.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/TextEditors/NoteEditor.Semantics.cs#semantics -->
```csharp
/// <summary>What the editor tells assistive technologies: a text input of several lines, its lines, its selection.</summary>
public sealed partial class NoteEditor
{
    private NoteText? _semanticText;

    protected override SemanticRole SemanticRoleHint => SemanticRole.MultilineTextInput;

    // Read again after each InvalidateSemantics: where the selection is, and the requests the editor takes.
    protected override void DescribeSemantics(SemanticsBuilder semantics) =>
        semantics.TextSelection(_anchor, _caret.Index)
            .Actions(SemanticActions.SetTextSelection | SemanticActions.ReplaceSelectedText);

    protected override bool PerformSemanticAction(in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.SetTextSelection: // whole-text indices, whatever line the screen reader named
                _anchor = request.SelectionAnchor;
                MoveTo(new TextPosition(request.SelectionFocus), extend: true);
                return true;
            case SemanticAction.ReplaceSelectedText: // dictation, a correction
                Insert(request.Text ?? "");
                return true;
            default:
                return false;
        }
    }

    // The lines as the layout placed them, read after each layout. The core finds the characters and words.
    protected override SemanticText SemanticText => _semanticText ??= new NoteText(this);

    /// <summary>What a checker found in the text: spelling errors, a search's matches, diagnostics.</summary>
    public IReadOnlyList<TextAnnotation> Annotations
    {
        get => _annotations;
        set
        {
            _annotations = value;
            _semanticText?.Invalidate(); // The lines are read again, cut where an annotation starts and ends.
        }
    }

    private IReadOnlyList<TextAnnotation> _annotations = [];

    private sealed class NoteText(NoteEditor editor) : TextLayoutSemanticText
    {
        protected override TextLayout Layout => editor._layout;

        // Those over the paragraph, in whole-text indices; as many as there are, however many fit.
        protected override int GetAnnotations(int paragraph, Span<TextAnnotation> annotations)
        {
            int start = editor._document.ParagraphStart(paragraph), end = start + editor._document.ParagraphText(paragraph).Length;
            int count = 0;
            foreach (TextAnnotation annotation in editor._annotations)
            {
                if (annotation.Start < end && annotation.End > start)
                {
                    if (count < annotations.Length)
                        annotations[count] = annotation;
                    count++;
                }
            }

            return count;
        }
    }
}
```
<!-- endsnippet -->

- **What it is.** `SemanticRoleHint` makes the editor an element, a text input of several lines; the application names
  it (`.AccessibleName("Notes")`), as it would a text area.
- **Its selection.** `DescribeSemantics` gives the selection's anchor and caret, read again after each
  `InvalidateSemantics()`, which the editor calls when the selection or the text changes.
- **Its lines.** A `TextLayoutSemanticText` gives the document and, from the layout, where each line starts and is, and
  where a character is across its line; the editor says which layout, and where its origin is (`Origin`) when that is
  not its own corner (padding, its scroll). They are read again after each layout of the editor; one that scrolls or
  changes its lines without a layout calls `Invalidate()`. A long document exposes the lines near its view
  (`ExposedParagraphs`), never all of them. An editor laid out another way (a terminal's grid) derives from
  `SemanticText` and gives the lines itself. Override `ObjectText(index)` to give an inline object a name.
  The name is read in full and the selection still counts the object as one. Both this method and
  `TextSource.IsInlineObject` take a UTF-16 index in the whole document.
- **What it is asked.** `PerformSemanticAction` takes the selection a screen reader sets and the text it puts in the
  selection's place (dictation, a correction), as whole-text indices whichever line it named.
- **What was found in it.** `GetAnnotations` gives the spelling errors, search matches and diagnostics on a
  paragraph: a range, a kind and, for a diagnostic, its message as the note. `Invalidate()` when they change.
  [Known issues](accessibility.md#known-issues) says where they are heard; a test reads them:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/TextEditors/TextEditorsTests.cs#annotations -->
```csharp
[TestMethod]
public void WhatACheckerFoundIsOnTheTextAScreenReaderReads()
{
    var editor = new NoteEditor();
    using var ui = UITest.Mount(() => editor.AccessibleName("Notes"), new Size(400, 100));
    ui.Focus(editor);
    ui.Type("call teh foo");
    editor.Annotations =
    [
        new TextAnnotation(5, 8, TextAnnotationKind.SpellingError),
        new TextAnnotation(9, 12, TextAnnotationKind.Error, "The name 'foo' does not exist"),
    ];

    ui.Expect(editor).HasAnnotation(TextAnnotationKind.SpellingError, "teh")
        .HasAnnotation(TextAnnotationKind.Error, "foo", "The name 'foo' does not exist")
        .HasNoAnnotation(TextAnnotationKind.SearchMatch);
    ui.Audit(); // An error without a note would fail it: a screen reader would have nothing to say.
}
```
<!-- endsnippet -->

## A long document

An editor of a long document is a `Scroller` of its own: it scrolls as every scroll view does (the wheel and its
glide, the trackpad, fingers, the keys, the bars), and keeps its position itself, in double precision, as a million
lines are taller than a float places to the pixel.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/TextEditors/LogView.cs#long -->
```csharp
/// <summary>
/// A view of a long text: it scrolls as every scroller does, keeps its own position in double precision, and lays out
/// and paints only what is in view. A drag selects lines, and scrolls on while it is held beyond the top or bottom.
/// </summary>
public sealed class LogView : Scroller
{
    private readonly TextLayout _layout;
    private readonly EdgeScroller _edge;
    private double _top; // The first line of pixels in view, in layout coordinates.
    private Size _viewport;
    private int _anchor = -1, _focus = -1; // The selected lines, from where the drag began to where it is.

    public LogView(TextSource text)
        : base(ScrollAxes.Vertical)
    {
        _layout = new TextLayout(text);
        _layout.UseLazyShaping(); // Only the paragraphs in view, and those asked for, are shaped.
        _edge = new EdgeScroller(this, SelectTo); // Each frame it scrolls, the selection follows the edge.
        AddBars();
        this.Draggable(Drag, pointers: DragPointers.Mouse | DragPointers.Pen); // A finger pans.
    }

    public double Top => _top;

    public (int First, int Last) SelectedLines => (Math.Min(_anchor, _focus), Math.Max(_anchor, _focus));

    private void Drag(DragEventArgs e)
    {
        switch (e.Phase)
        {
            case DragPhase.Started:
                _anchor = _focus = LineAt(e.WindowPosition);
                InvalidatePaint();
                break;
            case DragPhase.Moved:
                SelectTo(_edge.Track(e.WindowPosition)); // The pointer, or the edge while beyond it.
                break;
            default:
                _edge.Stop();
                break;
        }
    }

    private void SelectTo(Point window)
    {
        _focus = LineAt(window);
        InvalidatePaint();
    }

    private int LineAt(Point window)
    {
        Point local = PointFromWindow(window);
        return _layout.ParagraphAtY(_top + FromOverscroll(local.X, local.Y).Y); // What a finger's pull moved is hit where it shows.
    }

    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        _viewport = constraints.Constrain(new Size(constraints.MaxWidth, constraints.MaxHeight));
        FontId font = pass.TextSystem.ResolveFont(new FontDescriptor(Family: "monospace"));
        _layout.SetViewRange(_top, _top + _viewport.Height);
        _layout.Layout(pass.TextSystem, new TextLayoutOptions(font, 14) { MaxWidth = _viewport.Width, Wrapping = TextWrapping.Wrap });
        _layout.AlignWidth = _viewport.Width;
        _top = Math.Clamp(_top, 0, MaxTop);
        Record();
        LayoutBars(pass, _viewport);
        return _viewport;
    }

    protected override void PaintContent(PaintContext context)
    {
        // The paragraphs in view, painted relative to the view's top in double precision, and where a finger's pull past
        // the top or the bottom puts them on a system that shows one.
        PaintContext.TransformState pulled = PushOverscroll(context);
        int first = _layout.ParagraphAtY(_top);
        int last = _layout.ParagraphAtY(_top + _viewport.Height);
        int end = last + 1 < _layout.ParagraphCount ? _layout.ParagraphStart(last + 1) : _layout.Source.TotalLength;
        if (_anchor >= 0)
        {
            (int from, int to) = SelectedLines;
            int toEnd = to + 1 < _layout.ParagraphCount ? _layout.ParagraphStart(to + 1) : _layout.Source.TotalLength;
            _layout.PaintSelectionBackground(context, default, _layout.ParagraphStart(from), toEnd,
                context.Theme.Get(ThemeColors.SelectionBackground), _top);
        }

        _layout.Paint(context, default, context.Theme.Get(ThemeColors.Foreground), _layout.ParagraphStart(first), end, _top);
        context.PopTransform(pulled);
    }

    // The wheel, a glide, a finger and the arrow keys move the view by an amount, added to the exact position.
    protected override void ScrollByCore(float dx, float dy) => MoveTo(_top + dy);

    // A thumb dragged, Home and End move it to an offset.
    protected override void ScrollToCore(Point offset) => MoveTo(offset.Y);

    protected override bool CanScroll(bool vertical, bool forward) =>
        vertical && (forward ? _top < MaxTop - 0.01 : _top > 0.01);

    // The height is an estimate until every paragraph is shaped: glides end where CanScroll says.
    protected override bool KnowsExtents => false;

    protected override void RevealCore(Node descendant, ScrollAlignment alignment)
    {
        // The view draws its text; it has no nodes inside to reveal.
    }

    private double MaxTop => Math.Max(0, _layout.TotalHeight - _viewport.Height);

    private void MoveTo(double top)
    {
        top = Math.Clamp(top, 0, MaxTop);
        if (top == _top)
            return;
        _top = top;
        Record();
        InvalidateLayout(); // The paragraphs now in view are shaped in the next layout.
        InvalidatePaint();
    }

    // What the bars, the accessibility tree and ScrollOffset show: the nearest float, of a size that is an estimate
    // until every paragraph is shaped.
    private void Record() =>
        SetMetrics(new Point(0, (float)_top), _viewport, new Size(_viewport.Width, (float)_layout.TotalHeight));
}
```
<!-- endsnippet -->

- **Moving.** Every movement reaches the scroller as an amount (`ScrollByCore`), which it adds to its own position, or
  as an offset (`ScrollToCore`, from a thumb dragged, `Home` or `End`). `CanScroll` says whether it can go further; a
  wheel turn it cannot take goes on to the scroller around it.
- **What it tells the base.** `SetMetrics` records the offset, the viewport and the content's size for the bars, the
  accessibility tree and `ScrollOffset`, as floats; `LayoutBars` lays the bars out in every layout;
  `ScrollBarAxes` leaves out the bar of an axis that scrolls without one.
- **A pull past the edge.** On a phone a finger pulls the text past its top or bottom, and it springs back. The base
  keeps the pull (`Overscroll`); a scroller that paints its own content shows it by painting between `PushOverscroll`
  and `PopTransform`, and finds what is under a point with `FromOverscroll`. On a desktop both change nothing.
- **The text.** `UseLazyShaping` and `SetViewRange` shape only the paragraphs in view; the others count at an estimated
  height until they are shown. Paragraphs scrolled away are released again past `ShapedParagraphsKept` (512 by
  default), so that memory stays bounded however far the user scrolls; a paragraph's layout from `Paragraph` is read
  before the next `Layout`. Paragraph tops, `TotalHeight` and every query's `originY` are doubles, and painting
  takes the view's top as `originY`, so that what is drawn is placed to the pixel wherever the view is.
- **Selecting past the edge.** A drag that selects goes on scrolling while it is held above or below the view, the
  faster the further beyond, as text views do. `EdgeScroller` does it: `Track` takes each position of the drag and
  returns where to select to (the edge, while it scrolls); after each frame that scrolls it calls back with the edge's
  point, to select to what came into view; `Stop` ends it with the drag. It scrolls the innermost scroller the pointer
  is beyond, the editor itself here, the page around an editor that is not a scroller. The core's text boxes
  scroll the same way, through a scroller of their own inside their frame.

## Testing it

`Fuju.Testing` drives an editor as each system's keyboard does: `TestOptions.PrimaryModifier` chooses the
convention, and `TestOptions.InterpretsKeys` interprets keys through macOS's standard key bindings, as a Mac does.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/TextEditors/TextEditorsTests.cs#test -->
```csharp
[TestMethod]
public void EachSystemsKeysMoveByItsWords()
{
    // Windows' keys: Control+Right goes to the next word's start.
    var editor = new NoteEditor();
    using (var ui = UITest.Mount(() => editor, new Size(400, 100)))
    {
        ui.Focus(editor);
        ui.Type("one two");
        ui.Press(Key.Home);
        ui.Press(Key.ArrowRight, KeyModifiers.Control);
        Assert.AreEqual(4, editor.Caret.Index);
    }

    // A Mac's: the system's key bindings decide, and Option+Right goes to the word's end.
    var mac = new TestOptions { PrimaryModifier = KeyModifiers.Meta, InterpretsKeys = true };
    editor = new NoteEditor();
    using (var ui = UITest.Mount(() => editor, new Size(400, 100), mac))
    {
        ui.Focus(editor);
        ui.Type("one two");
        ui.Press(Key.ArrowLeft, KeyModifiers.Meta);
        ui.Press(Key.ArrowRight, KeyModifiers.Alt);
        Assert.AreEqual(3, editor.Caret.Index);
    }
}
```
<!-- endsnippet -->

`TestOptions.PaintsIntoSink` records what the editor paints: `ui.Sink.TextOf(editor)` gives the text of each run of
glyphs it drew. See [Testing](testing.md) for the rest.

How it is built inside is in [the architecture of text editing surfaces](../architecture/editing.md).
