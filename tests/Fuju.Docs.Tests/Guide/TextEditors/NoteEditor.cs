using Fuju;
using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;
using Fuju.Typography;

namespace TextEditorsGuide;

// snippet: document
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
// endsnippet: document

// snippet: editor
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
// endsnippet: editor
