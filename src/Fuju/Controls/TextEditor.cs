using Fuju.Typography;
using Fuju.Platform;

namespace Fuju.Editing;

/// <summary>What kind of edit an undo step records, for coalescing.</summary>
internal enum EditKind : byte
{
    Other,
    Typing,
    DeleteBackward,
    DeleteForward,
}

/// <summary>
/// The platform-neutral editing core: a plain-text <see cref="TextDocument"/>, its layout, a caret and selection
/// that move by grapheme cluster, word, line, paragraph, page and document in visual order, undo and redo with
/// coalescing, input-method composition, a maximum length, read-only and password modes. It knows nothing of nodes,
/// painting or the platform: the editor node drives it, and tests drive it directly.
/// </summary>
/// <remarks>
/// <para>
/// <b>Selection.</b> <see cref="Anchor"/> is where the selection started and <see cref="Caret"/> where it ends; the
/// caret sits at a grapheme boundary. <see cref="IsUpstream"/> says, for a caret at the end of a wrapped line, that it
/// shows there rather than at the start of the next line.
/// </para>
/// <para>
/// <b>Undo.</b> Typing coalesces into one step until the caret moves, another kind of edit happens, or a space follows
/// a word; consecutive backspaces coalesce, and so do consecutive forward deletions. A committed composition is one
/// step. Setting the whole text from outside clears the history.
/// </para>
/// <para>
/// <b>Composition.</b> While an input method composes, its text sits in the document at the caret, replacing the
/// selection, outside the undo history; it is removed again if the composition is cancelled, and replaced by the
/// accepted text (one undo step, which also restores the selection it replaced) if it is committed. The maximum
/// length applies to the accepted text.
/// </para>
/// </remarks>
internal sealed partial class TextEditor
{
    private readonly TextDocument _owner;
    private readonly ParagraphBuffer _document;
    private readonly MaskedSource? _mask;
    private readonly TextLayout _layout;
    private ITextSystem? _textSystem;
    private TextLayoutParams _params;
    private int _anchor;
    private int _caret;
    private bool _upstream;
    private float _goalX = float.NaN;

    private int _compositionStart = -1;
    private int _compositionLength;
    private int _compositionSelectionStart;
    private int _compositionSelectionLength;
    private string _compositionReplaced = "";
    private int _compositionAnchor;
    private int _compositionCaret;

    /// <param name="password">Whether the editor masks its text.</param>
    /// <param name="document">The document to edit, shared with whoever else holds it; a private one if null.</param>
    public TextEditor(bool password = false, TextDocument? document = null)
    {
        _owner = document ?? new TextDocument();
        _document = _owner.Buffer;
        if (password)
            _mask = new MaskedSource(_document);
        _layout = new TextLayout(_mask is null ? _document : _mask);
        _owner.Attach(this);
    }

    /// <summary>The characters edited.</summary>
    public ParagraphBuffer Document => _document;

    /// <summary>The document edited: the application's, or the editor's own.</summary>
    public TextDocument Owner => _owner;

    private UndoHistory History => _owner.History;

    /// <summary>Stops following the document (a text area that left the tree); <see cref="Reattach"/> catches up.</summary>
    public void Detach()
    {
        CancelComposition();
        _owner.Detach(this);
    }

    /// <summary>Follows the document again, laying it out afresh if it changed meanwhile.</summary>
    public void Reattach(int seenVersion)
    {
        _owner.Attach(this);
        if (seenVersion == _owner.CurrentVersion)
            return;
        _layout.ReplaceParagraphs(0, _layout.ParagraphCount, _document.ParagraphCount);
        _layout.InvalidateAll();
        ParagraphsReplaced?.Invoke(0, int.MaxValue, _document.ParagraphCount);
        SetSelectionRaw(_anchor, _caret);
        TextChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    public TextLayout Layout => _layout;

    /// <summary>What the layout shows: the document, or its mask in password mode.</summary>
    public TextSource Display => _layout.Source;

    public TextBreaker Breaker { get; set; } = UnicodeTextBreaker.Instance;

    /// <summary>The conventions that decide the movements that differ between systems (see <see cref="TextEditingConvention"/>).</summary>
    public TextEditingConvention Convention { get; set; }

    /// <summary>Whether line breaks may be typed or pasted; a single-line editor turns pasted ones into spaces (see <see cref="Filter"/>).</summary>
    public bool IsMultiline { get; set; }

    public bool IsReadOnly { get; set; }

    public bool IsPassword => _mask is not null;

    /// <summary>Whether a password is shown as its text (the reveal button held) rather than as bullets.</summary>
    public bool RevealsPassword { get; private set; }

    /// <summary>Shows a password's text or its bullets; the layout shapes again.</summary>
    public void SetRevealsPassword(bool reveal)
    {
        if (_mask is null || reveal == RevealsPassword)
            return;
        RevealsPassword = reveal;
        _layout.SetSource(reveal ? _document : _mask);
    }

    /// <summary>The most UTF-16 code units the text may hold; zero for no limit.</summary>
    public int MaxLength { get; set; }

    public int Anchor => _anchor;

    public int Caret => _caret;

    public bool IsUpstream => _upstream;

    public int SelectionStart => Math.Min(_anchor, _caret);

    public int SelectionEnd => Math.Max(_anchor, _caret);

    public bool HasSelection => _anchor != _caret;

    public bool IsComposing => _compositionStart >= 0;

    /// <summary>The composition's range in the document, while composing.</summary>
    public int CompositionStart => _compositionStart;

    public int CompositionLength => _compositionLength;

    /// <summary>The text the composition replaced (the selection it started over), while composing.</summary>
    public string CompositionReplaced => _compositionReplaced;

    /// <summary>The input method's selection inside the composition (its target clause), relative to the document.</summary>
    public int CompositionTargetStart => _compositionStart + _compositionSelectionStart;

    public int CompositionTargetLength => _compositionSelectionLength;

    public bool CanUndo => History.CanUndo && !IsComposing;

    public bool CanRedo => History.CanRedo && !IsComposing;

    /// <summary>The text, built on demand.</summary>
    public string Text => _document.ToString();

    /// <summary>Called when paragraphs from the first argument, as many as the second, were replaced by as many as the third.</summary>
    public Action<int, int, int>? ParagraphsReplaced { get; set; }

    /// <summary>Called after the text changed.</summary>
    public Action? TextChanged { get; set; }

    /// <summary>Called after the selection, the caret or the composition changed (and after the text changed).</summary>
    public Action? SelectionChanged { get; set; }

    // ---- Layout ----

    /// <summary>Lays the display text out with a text system and parameters; later navigation re-uses them.</summary>
    public void LayOut(ITextSystem textSystem, in TextLayoutParams parameters)
    {
        _textSystem = textSystem;
        _params = parameters;
        _layout.Layout(textSystem, parameters);
    }

    /// <summary>Lays out what an edit changed, with the parameters of the last <see cref="LayOut"/>.</summary>
    public void EnsureLayout()
    {
        if (_textSystem is not null)
            _layout.Layout(_textSystem, _params);
    }

    // ---- Text ----

    /// <summary>Replaces the whole text from outside (a binding): clears the history and the composition, puts the caret at the end.</summary>
    public void SetText(string text)
    {
        if (string.Equals(text, _document.ToString(), StringComparison.Ordinal))
            return;
        ReadOnlySpan<char> filtered = Filter(text, fromCode: true);
        _owner.Text = filtered.Length == text.Length ? text : filtered.ToString(); // Resets every editor of it, this one too.
    }

    /// <summary>The document's whole content is about to be replaced.</summary>
    internal void BeforeDocumentReset() => CancelComposition();

    /// <summary>The document's whole content was replaced: lay it out afresh and put the caret at the end.</summary>
    internal void AfterDocumentReset(int oldParagraphs)
    {
        OnParagraphsReplaced(0, oldParagraphs, _document.ParagraphCount);
        _anchor = _caret = _document.Length;
        _upstream = false;
        _goalX = float.NaN;
        TextChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    /// <summary>The document's paragraphs changed (through any editor or code): lay out those that did.</summary>
    internal void OnParagraphsReplaced(int first, int removed, int inserted)
    {
        _layout.ReplaceParagraphs(first, removed, inserted);
        ParagraphsReplaced?.Invoke(first, removed, inserted);
    }

    /// <summary>
    /// Another editor or code replaced <paramref name="removedLength"/> characters at <paramref name="start"/> with
    /// <paramref name="insertedLength"/>: the selection moves with the text, and a composition the change runs into is
    /// given up (its text stays as it is).
    /// </summary>
    internal void OnReplacedElsewhere(int start, int removedLength, int insertedLength)
    {
        int Map(int index) => index <= start ? index : index >= start + removedLength ? index + insertedLength - removedLength : start + insertedLength;
        if (IsComposing)
        {
            int end = _compositionStart + _compositionLength;
            if (start + removedLength <= _compositionStart && !(removedLength == 0 && start == _compositionStart))
                _compositionStart += insertedLength - removedLength;
            else if (start < end || (removedLength == 0 && start == _compositionStart))
                ClearComposition();
        }

        _anchor = Map(_anchor);
        _caret = Map(_caret);
        _upstream = false;
        _goalX = float.NaN;
        TextChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    /// <summary>After an undo or redo through this editor: the selection the step recorded.</summary>
    internal void RestoreSelection(int anchor, int caret)
    {
        SetSelectionRaw(anchor, caret);
        TextChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    /// <summary>The selected text, or empty.</summary>
    public string SelectedText => HasSelection ? _document.GetText(SelectionStart, SelectionEnd) : "";

    /// <summary>
    /// Text typed or pasted, or an input method's accepted text: replaces the selection (or the composition) and moves
    /// the caret after it. Ignored when read-only.
    /// </summary>
    public bool Insert(ReadOnlySpan<char> text, EditKind kind = EditKind.Typing)
    {
        if (IsComposing)
            return CommitComposition(text);
        if (IsReadOnly)
            return false;
        if (kind == EditKind.Typing && ContainsControl(text))
        {
            // Typed control characters (a stray Escape or Control+letter that a platform passed on) insert nothing.
            Span<char> kept = text.Length <= 256 ? stackalloc char[text.Length] : new char[text.Length];
            int n = 0;
            foreach (char c in text)
            {
                if (!IsControl(c))
                    kept[n++] = c;
            }

            return n > 0 && Replace(SelectionStart, SelectionEnd, kept[..n], kind);
        }

        return Replace(SelectionStart, SelectionEnd, text, kind);
    }

    private static bool IsControl(char c) => (c < 0x20 && c is not '\t' and not '\n' and not '\r') || c is (>= '\u007F' and <= '\u009F') && c != '\u0085';

    private static bool ContainsControl(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (IsControl(c))
                return true;
        }

        return false;
    }

    /// <summary>Replaces a range as one undoable edit, applying the line and length rules.</summary>
    public bool Replace(int start, int end, ReadOnlySpan<char> text, EditKind kind)
    {
        if (IsReadOnly)
            return false;
        ReadOnlySpan<char> filtered = Filter(text);
        if (MaxLength > 0)
        {
            int room = MaxLength - (_document.Length - (end - start));
            if (room <= 0 && filtered.Length > 0)
            {
                if (end == start)
                    return false;
                filtered = default;
            }
            else if (ParagraphBuffer.NormalizedLength(filtered) > room)
            {
                filtered = TruncateToGraphemes(filtered, room);
            }
        }

        if (filtered.IsEmpty && start == end)
            return false;

        string removed = _document.GetText(start, end);
        int beforeAnchor = _anchor, beforeCaret = _caret;
        int inserted = ReplaceRaw(start, end, filtered);
        _anchor = _caret = start + inserted;
        _upstream = false;
        _goalX = float.NaN;
        Span<char> insertedText = History.Scratch(inserted);
        _document.CopyTo(start, insertedText);
        History.Record(kind, start, removed, insertedText, beforeAnchor, beforeCaret, _anchor, _caret, this);
        TextChanged?.Invoke();
        SelectionChanged?.Invoke();
        return true;
    }

    private char[] _filtered = [];

    /// <summary>
    /// What a single-line editor makes of text with line breaks, as Firefox and Chromium do for an <c>&lt;input&gt;</c>
    /// (Firefox's <c>HandleNewLines</c> under its default <c>editor.singleLine.pasteNewlines</c> = 2, Chromium's
    /// <c>TextFieldInputType::FilterBeforeTextInserted</c>): line breaks at the end are dropped, and every other one
    /// (CR LF counting as one) becomes a space. Tabs are kept. A typed <c>Enter</c> that reaches it as text inserts
    /// nothing. Text set from code drops its line breaks instead, as Chromium's <c>SanitizeValue</c> does.
    /// </summary>
    private ReadOnlySpan<char> Filter(ReadOnlySpan<char> text, bool fromCode = false)
    {
        if (IsMultiline || text.IndexOfAny(SingleLineBreaks) < 0)
            return text;
        int end = text.Length;
        while (end > 0 && TextSource.IsSeparator(text[end - 1]))
            end--;
        if (_filtered.Length < end)
            _filtered = new char[Math.Max(end, 64)];
        int n = 0;
        for (int i = 0; i < end; i++)
        {
            char c = text[i];
            if (!TextSource.IsSeparator(c))
            {
                _filtered[n++] = c;
                continue;
            }

            if (c == '\r' && i + 1 < end && text[i + 1] == '\n')
                i++;
            if (!fromCode)
                _filtered[n++] = ' ';
        }

        return new ReadOnlySpan<char>(_filtered, 0, n);
    }

    private static readonly System.Buffers.SearchValues<char> SingleLineBreaks =
        System.Buffers.SearchValues.Create("\n\r\u000B\u000C\u0085\u2028\u2029");

    private ReadOnlySpan<char> TruncateToGraphemes(ReadOnlySpan<char> text, int room)
    {
        // Keep whole grapheme clusters within the room left.
        int end = 0;
        while (end < text.Length)
        {
            int next = Breaker.NextGrapheme(text, end);
            if (ParagraphBuffer.NormalizedLength(text[..next]) > room)
                break;
            end = next;
        }

        return text[..end];
    }

    /// <summary>Replaces text in the document and tells the layout which paragraphs changed; returns the length inserted.</summary>
    private int ReplaceRaw(int start, int end, ReadOnlySpan<char> text, bool composition = false) =>
        _owner.Apply(start, end, text, this, composition);

    // ---- Undo ----

    public bool Undo() => CanUndo && !IsReadOnly && _owner.UndoCore(this);

    public bool Redo() => CanRedo && !IsReadOnly && _owner.RedoCore(this);

    // ---- Selection ----

    /// <summary>Selects from <paramref name="anchor"/> to <paramref name="caret"/>, ending coalescing.</summary>
    public void Select(int anchor, int caret, bool upstream = false)
    {
        int length = _document.Length;
        anchor = Math.Clamp(anchor, 0, length);
        caret = Math.Clamp(caret, 0, length);
        History.EndCoalescing();
        _goalX = float.NaN;
        if (anchor == _anchor && caret == _caret && upstream == _upstream)
            return;
        _anchor = anchor;
        _caret = caret;
        _upstream = upstream && anchor == caret;
        SelectionChanged?.Invoke();
    }

    public void SelectAll() => Select(0, _document.Length);

    private void SetSelectionRaw(int anchor, int caret)
    {
        _anchor = Math.Clamp(anchor, 0, _document.Length);
        _caret = Math.Clamp(caret, 0, _document.Length);
        _upstream = false;
        _goalX = float.NaN;
    }

    private void MoveTo(int index, bool extend, bool upstream = false, bool keepGoal = false)
    {
        float goal = _goalX;
        Select(extend ? _anchor : index, index, upstream);
        if (keepGoal)
            _goalX = goal;
    }

    // ---- Commands ----

    /// <summary>Runs an editing command. Clipboard commands are the caller's; this returns false for them.</summary>
    /// <param name="command">The command.</param>
    /// <param name="extend">Whether a movement extends the selection.</param>
    /// <param name="pageHeight">How far a page moves, in layout coordinates.</param>
    /// <returns>Whether the command applied (so the key is handled).</returns>
    public bool Execute(TextCommand command, bool extend, float pageHeight = 0)
    {
        if (IsComposing)
            return false;
        EnsureLayout();
        switch (command)
        {
            case TextCommand.MoveLeft:
            case TextCommand.MoveRight:
                MoveHorizontally(command == TextCommand.MoveRight, extend);
                return true;
            case TextCommand.MoveWordLeft:
            case TextCommand.MoveWordStartLeft:
            case TextCommand.MoveWordRight:
            case TextCommand.MoveWordEndRight:
                MoveByWord(command, extend);
                return true;
            case TextCommand.MoveLineStart:
            case TextCommand.MoveLineEnd:
                MoveToLineEdge(command == TextCommand.MoveLineEnd, extend);
                return true;
            case TextCommand.MoveParagraphStart:
            case TextCommand.MoveParagraphEnd:
            {
                (int start, int end) = TextBoundaries.ParagraphAt(_document, _caret);
                int paragraphEnd = end - _document.SeparatorLength(TextBoundaries.ParagraphOf(_document, _caret));
                bool forward = command == TextCommand.MoveParagraphEnd;
                int target = forward ? paragraphEnd : start;

                // Already at that edge: on to the next paragraph's, as the systems do.
                if (target == _caret && !HasSelection)
                    target = forward ? Math.Min(_document.Length, ParagraphEndAfter(end)) : (start > 0 ? TextBoundaries.ParagraphAt(_document, start - 1).Start : 0);
                MoveTo(target, extend);
                return true;
            }

            case TextCommand.MoveUp:
            case TextCommand.MoveDown:
                MoveVertically(command == TextCommand.MoveDown, extend, 0);
                return true;
            case TextCommand.MovePageUp:
            case TextCommand.MovePageDown:
                MoveVertically(command == TextCommand.MovePageDown, extend, Math.Max(pageHeight, 1));
                return true;
            case TextCommand.MoveDocumentStart:
                MoveTo(0, extend);
                return true;
            case TextCommand.MoveDocumentEnd:
                MoveTo(_document.Length, extend);
                return true;
            case TextCommand.SelectAll:
                SelectAll();
                return true;
            case TextCommand.Undo:
                Undo();
                return true;
            case TextCommand.Redo:
                Redo();
                return true;
            case TextCommand.InsertLineBreak:
                if (!IsMultiline)
                    return false;
                Insert("\n", EditKind.Other);
                return true;
            case TextCommand.DeleteBackward:
            case TextCommand.DeleteForward:
            case TextCommand.DeleteWordBackward:
            case TextCommand.DeleteWordForward:
            case TextCommand.DeleteToLineStart:
            case TextCommand.DeleteToParagraphEnd:
                Delete(command);
                return true;
            default:
                return ExecuteMore(command, extend);
        }
    }

    private int ParagraphEndAfter(int index)
    {
        if (index >= _document.Length)
            return _document.Length;
        int p = TextBoundaries.ParagraphOf(_document, index);
        return Display.ParagraphStart(p) + Display.ParagraphText(p).Length;
    }

    private void Delete(TextCommand command)
    {
        if (IsReadOnly)
            return;
        if (HasSelection)
        {
            Replace(SelectionStart, SelectionEnd, default, EditKind.Other);
            return;
        }

        int caret = _caret;
        int start = caret, end = caret;
        EditKind kind = EditKind.DeleteBackward;
        switch (command)
        {
            case TextCommand.DeleteBackward:
                start = TextBoundaries.PreviousGrapheme(_document, Breaker, caret);
                break;
            case TextCommand.DeleteForward:
                end = TextBoundaries.NextGrapheme(_document, Breaker, caret);
                kind = EditKind.DeleteForward;
                break;
            case TextCommand.DeleteWordBackward:
                start = IsPassword ? 0 : TextBoundaries.PreviousWordStart(_document, Breaker, caret);
                kind = EditKind.Other;
                break;
            case TextCommand.DeleteWordForward:
                end = IsPassword ? _document.Length : TextBoundaries.NextWordStart(_document, Breaker, caret);
                kind = EditKind.Other;
                break;
            case TextCommand.DeleteToLineStart:
                start = LineEdge(caret, _upstream, end: false);
                if (start == caret)
                    start = TextBoundaries.PreviousGrapheme(_document, Breaker, caret);
                kind = EditKind.Other;
                break;
            case TextCommand.DeleteToParagraphEnd:
                end = ParagraphEndAfter(caret);
                if (end == caret)
                    end = TextBoundaries.NextGrapheme(_document, Breaker, caret);
                kind = EditKind.Other;
                break;
        }

        if (command == TextCommand.DeleteToLineStart)
            KillFromTable(start, end, prepend: true);
        else if (command == TextCommand.DeleteToParagraphEnd)
            KillFromTable(start, end, prepend: false);
        else
            s_lastWasKill = false;
        if (start != end)
            Replace(start, end, default, kind);
    }

    private void MoveHorizontally(bool right, bool extend)
    {
        if (HasSelection && !extend)
        {
            // Collapse to the side of the arrow, in the caret paragraph's direction.
            bool rtl = ParagraphIsRightToLeft(_caret);
            MoveTo(right != rtl ? SelectionEnd : SelectionStart, extend: false);
            return;
        }

        (int index, bool upstream) = VisualStep(_caret, _upstream, right);
        MoveTo(index, extend, upstream);
    }

    private void MoveByWord(TextCommand command, bool extend)
    {
        bool right = command is TextCommand.MoveWordRight or TextCommand.MoveWordEndRight;
        bool forward = right != ParagraphIsRightToLeft(_caret);
        int target;
        if (IsPassword)
            target = forward ? _document.Length : 0;
        else if (!forward)
            target = TextBoundaries.PreviousWordStart(_document, Breaker, _caret);
        else if (Convention == TextEditingConvention.Mac || command == TextCommand.MoveWordEndRight)
            target = TextBoundaries.NextWordEnd(_document, Breaker, _caret);
        else
            target = TextBoundaries.NextWordStart(_document, Breaker, _caret);
        MoveTo(target, extend);
    }

    private void MoveToLineEdge(bool end, bool extend)
    {
        int caret = end ? SelectionEnd : SelectionStart;
        if (extend)
            caret = _caret;
        int target = LineEdge(caret, _upstream && caret == _caret, end);
        bool upstream = end && IsWrappedLineEnd(target);
        MoveTo(target, extend, upstream);
    }

    /// <summary>The logical start or end of the visual line holding an index.</summary>
    private int LineEdge(int index, bool upstream, bool end)
    {
        int p = _layout.ParagraphOf(index);
        ParagraphLayout paragraph = _layout.Paragraph(p);
        int start = _layout.ParagraphStart(p);
        int l = paragraph.LineOf(index - start, upstream);
        ref readonly LayoutLine line = ref paragraph.LineAt(l);
        if (!end)
            return start + line.Start;
        return l == paragraph.LineCount - 1 ? start + paragraph.Length : start + line.End;
    }

    private bool IsWrappedLineEnd(int index)
    {
        int p = _layout.ParagraphOf(index);
        ParagraphLayout paragraph = _layout.Paragraph(p);
        int local = index - _layout.ParagraphStart(p);
        int l = paragraph.LineOf(local, upstream: true);
        return l < paragraph.LineCount - 1 && paragraph.LineAt(l).End == local;
    }

    private void MoveVertically(bool down, bool extend, float distance)
    {
        if (HasSelection && !extend)
        {
            // Collapse, then move from that end.
            int from = down ? SelectionEnd : SelectionStart;
            Select(from, from);
        }

        // Relative to the caret's paragraph, in double precision: a document of a million lines is taller than a float
        // places to the pixel.
        double origin = _layout.ParagraphTop(_layout.ParagraphOf(_caret));
        Rect caret = _layout.CaretRect(_caret, _upstream, origin);
        float goal = float.IsNaN(_goalX) ? caret.X : _goalX;
        float y = distance > 0
            ? (down ? caret.Y + distance + (caret.Height / 2) : caret.Y - distance + (caret.Height / 2))
            : (down ? caret.Bottom + 0.5f : caret.Y - 0.5f);
        if (origin + y < 0 || origin + y >= _layout.TotalHeight)
        {
            // Past the first or last line: macOS goes to the start or end; Windows stays on a single line, and goes to
            // the start or end of a multi-line field only for page movement.
            bool toEdge = Convention == TextEditingConvention.Mac || distance > 0;
            if (toEdge)
            {
                MoveTo(down ? _document.Length : 0, extend);
                _goalX = goal;
            }

            return;
        }

        int index = _layout.HitTest(new Point(goal, y), out bool upstream, origin);
        index = TextBoundaries.SnapToGrapheme(_document, Breaker, index);
        MoveTo(index, extend, upstream);
        _goalX = goal;
    }

    private bool ParagraphIsRightToLeft(int index)
    {
        int p = _layout.ParagraphOf(index);
        return p < _layout.ParagraphCount && _layout.Paragraph(p).IsRightToLeft;
    }

    /// <summary>
    /// One grapheme to the left or right on screen. On a line of one direction this is a logical step; on a line that
    /// mixes directions it is the nearest caret position in that direction, by x.
    /// </summary>
    private (int Index, bool Upstream) VisualStep(int caret, bool upstream, bool right)
    {
        int p = _layout.ParagraphOf(caret);
        if (p >= _layout.ParagraphCount)
            return (caret, false);
        ParagraphLayout paragraph = _layout.Paragraph(p);
        int start = _layout.ParagraphStart(p);
        int local = caret - start;
        int l = paragraph.LineOf(local, upstream);
        ref readonly LayoutLine line = ref paragraph.LineAt(l);
        bool forward = right != paragraph.IsRightToLeft;
        if (IsUnidirectional(paragraph, line))
        {
            int next = forward ? TextBoundaries.NextGrapheme(_document, Breaker, caret) : TextBoundaries.PreviousGrapheme(_document, Breaker, caret);
            return (next, false);
        }

        // Mixed directions: the nearest boundary on this line on that side of the caret's x.
        float x = _layout.CaretRect(caret, upstream).X;
        int lineEnd = l == paragraph.LineCount - 1 ? paragraph.Length : line.End;
        int best = -1;
        float bestDistance = float.MaxValue;
        ReadOnlySpan<char> text = _document.ParagraphText(p);
        for (int i = line.Start; i <= lineEnd; i = i < text.Length ? Breaker.NextGrapheme(text, i) : i + 1)
        {
            if (i == local)
                continue;
            float cx = _layout.CaretRect(start + i, upstream: i == lineEnd && l < paragraph.LineCount - 1).X;
            float d = right ? cx - x : x - cx;
            if (d > 0.01f && d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }

        if (best >= 0)
            return (start + best, best == lineEnd && l < paragraph.LineCount - 1);

        // Nothing further on this line: step logically into the neighbouring line.
        int step = forward ? TextBoundaries.NextGrapheme(_document, Breaker, caret) : TextBoundaries.PreviousGrapheme(_document, Breaker, caret);
        return (step, false);
    }

    private static bool IsUnidirectional(ParagraphLayout paragraph, in LayoutLine line)
    {
        ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(line);
        for (int r = 0; r < runs.Length; r++)
        {
            if (runs[r].IsRightToLeft != paragraph.IsRightToLeft)
                return false;
        }

        return true;
    }

    // ---- Pointer helpers ----

    /// <summary>The caret position nearest a point in layout coordinates, at a grapheme boundary.</summary>
    /// <param name="point">The point, its y relative to <paramref name="originY"/>.</param>
    /// <param name="upstream">Whether the index is at a wrapped line's end.</param>
    /// <param name="originY">Where the point's y is measured from, in double precision (a text area's scroll offset).</param>
    public int HitTest(Point point, out bool upstream, double originY = 0)
    {
        EnsureLayout();
        int index = _layout.HitTest(point, out upstream, originY);
        return TextBoundaries.SnapToGrapheme(_document, Breaker, index);
    }

    /// <summary>The word around an index (the whole text in password mode).</summary>
    public (int Start, int End) WordAt(int index) => IsPassword ? (0, _document.Length) : TextBoundaries.WordAt(_document, Breaker, index);

    public (int Start, int End) ParagraphAt(int index) => TextBoundaries.ParagraphAt(_document, index);

    // ---- Composition ----

    public void StartComposition()
    {
        if (IsComposing)
            return;
        _compositionAnchor = _anchor;
        _compositionCaret = _caret;
        int start = SelectionStart;
        _compositionReplaced = IsReadOnly ? "" : _document.GetText(start, SelectionEnd);
        if (_compositionReplaced.Length > 0)
            ReplaceRaw(start, SelectionEnd, default, composition: true);
        _compositionStart = start;
        _compositionLength = 0;
        _compositionSelectionStart = _compositionSelectionLength = 0;
        _anchor = _caret = start;
        History.EndCoalescing();
        if (_compositionReplaced.Length > 0)
            TextChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    public void UpdateComposition(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
    {
        _clauseCount = 0;
        if (IsReadOnly)
            return;
        if (!IsComposing)
            StartComposition();
        ReadOnlySpan<char> filtered = Filter(text);
        int length = ReplaceRaw(_compositionStart, _compositionStart + _compositionLength, filtered, composition: true);
        _compositionLength = length;
        _compositionSelectionStart = Math.Clamp(selectionStart, 0, length);
        _compositionSelectionLength = Math.Clamp(selectionLength, 0, length - _compositionSelectionStart);
        _anchor = _caret = _compositionStart + _compositionSelectionStart + _compositionSelectionLength;
        _upstream = false;
        TextChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    /// <summary>The input method accepted text: it replaces the composition as one undo step.</summary>
    private bool CommitComposition(ReadOnlySpan<char> text)
    {
        int start = _compositionStart;
        string replaced = _compositionReplaced;
        int anchor = _compositionAnchor, caret = _compositionCaret;

        // Back to the text before the composition, then one recorded edit.
        ReplaceRaw(start, start + _compositionLength, replaced, composition: true);
        ClearComposition();
        _anchor = anchor;
        _caret = caret;
        bool changed = !IsReadOnly && Replace(start, start + replaced.Length, text, EditKind.Other);
        if (!changed)
        {
            TextChanged?.Invoke();
            SelectionChanged?.Invoke();
        }

        return changed;
    }

    /// <summary>The composition ended; if no text was accepted, it is removed and the selection it replaced comes back.</summary>
    public void EndComposition() => CancelComposition();

    private void CancelComposition()
    {
        if (!IsComposing)
            return;
        int start = _compositionStart;
        ReplaceRaw(start, start + _compositionLength, _compositionReplaced, composition: true);
        int anchor = _compositionAnchor, caret = _compositionCaret;
        ClearComposition();
        SetSelectionRaw(anchor, caret);
        TextChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    private void ClearComposition()
    {
        _compositionStart = -1;
        _clauseCount = 0;
        _compositionLength = 0;
        _compositionSelectionStart = _compositionSelectionLength = 0;
        _compositionReplaced = "";
    }

}

/// <summary>
/// A password field's display text: one bullet (U+25CF, WinUI's <c>PasswordChar</c>) per character, with the second
/// half of a surrogate pair shown as nothing (U+200B) so that indices match the document's.
/// </summary>
internal sealed class MaskedSource(ParagraphBuffer document) : TextSource
{
    private const char Bullet = '\u25CF';
    private const char Nothing = '\u200B';
    private char[] _buffer = new char[32];

    public override int ParagraphCount => document.ParagraphCount;

    public override int ParagraphStart(int paragraph) => document.ParagraphStart(paragraph);

    public override int ParagraphOf(int index) => document.ParagraphOf(index);

    public override int SeparatorLength(int paragraph) => document.SeparatorLength(paragraph);

    public override ReadOnlySpan<char> ParagraphText(int paragraph)
    {
        ReadOnlySpan<char> text = document.ParagraphText(paragraph);
        if (_buffer.Length < text.Length)
            _buffer = new char[Math.Max(text.Length, _buffer.Length * 2)];
        for (int i = 0; i < text.Length; i++)
            _buffer[i] = char.IsLowSurrogate(text[i]) && i > 0 && char.IsHighSurrogate(text[i - 1]) ? Nothing : Bullet;
        return new ReadOnlySpan<char>(_buffer, 0, text.Length);
    }
}
