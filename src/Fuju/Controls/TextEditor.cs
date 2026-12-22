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
/// The editing engine shared by plain and inline documents. It handles visual movement by grapheme, word, line,
/// paragraph, page and document, undo and redo, input methods, length limits, read-only and password modes.
/// Both the editor node and tests drive it without a platform dependency.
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
/// <b>Composition.</b> While an input method composes, its text shows in this editor at the caret, in the place of the
/// selection (<see cref="EditorText"/>). It is not in the document, so no other editor or reader sees it, and it holds
/// no history up: an edit made elsewhere, an undo included, moves it with the text, and ends it if it changes the text
/// the composition is to replace. Committed, the accepted text is one edit of the document, one undo step, which also
/// restores the selection it replaced; cancelled, it is gone. The maximum length applies to the accepted text.
/// </para>
/// <para>
/// In a document with objects the composition is in the document, outside its undo history, until it ends: one editor
/// composes at a time, and meanwhile edits overlapping it are refused and undo waits.
/// </para>
/// </remarks>
internal sealed partial class TextEditor
{
    private readonly TextDocument _owner;
    private readonly EditorText _document;
    private readonly MaskedSource? _mask;
    private TransformedSource? _shown;
    private readonly TextLayout _layout;
    private ITextSystem? _textSystem;
    private TextLayoutOptions _options;
    private int _anchor;
    private int _caret;
    private bool _upstream;
    private float _goalX = float.NaN;

    private int _compositionStart = -1;
    private int _compositionLength;
    private int _compositionSelectionStart;
    private int _compositionSelectionLength;
    private string _compositionReplaced = "";
    private InlineMark[]? _compositionInlines;
    private int _compositionAnchor;
    private int _compositionCaret;

    /// <param name="password">Whether the editor masks its text.</param>
    /// <param name="document">The document to edit, shared with whoever else holds it; a private one if null.</param>
    public TextEditor(bool password = false, TextDocument? document = null)
    {
        _owner = document ?? new TextDocument();
        _document = new EditorText(_owner.Buffer, keepsBuffer: !password);
        if (password && _owner.Inlines is not null)
            throw new ArgumentException("A password box does not edit a document with objects.", nameof(document));
        HistoryId = _owner.NextEditorId();
        if (password)
            _mask = new MaskedSource(_document);
        _layout = new TextLayout(_mask is null ? _document : _mask);
        _owner.Attach(this);
    }

    /// <summary>The characters edited: the document's, with what the editor's input method composes among them.</summary>
    public EditorText Document => _document;

    /// <summary>The document's text, without what the editor's input method composes in a plain one.</summary>
    public string CommittedText => _owner.Buffer.ToString();

    /// <summary>A number that increases when the text changes, what the input method composes included.</summary>
    public int Version => _owner.CurrentVersion + _document.Version;

    /// <summary>The document edited: the application's, or the editor's own.</summary>
    public TextDocument Owner => _owner;

    private UndoHistory History => _owner.History;

    /// <summary>What names the editor in the document's undo steps.</summary>
    internal int HistoryId { get; }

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
        _shown?.Invalidate();
        _layout.ReplaceParagraphs(0, _layout.ParagraphCount, _document.ParagraphCount);
        _layout.InvalidateAll();
        ParagraphsReplaced?.Invoke(0, int.MaxValue, _document.ParagraphCount);
        SetSelectionRaw(_anchor, _caret);
        NotifyChanged();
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

    /// <summary>
    /// Whether a password editor shows a character just typed (one grapheme typed over no selection) as it is, until
    /// <see cref="HideTypedCharacter"/>; asked at each such edit.
    /// </summary>
    public Func<bool>? RevealsTypedCharacter { get; set; }

    /// <summary>Whether a character just typed into a password is shown as it is.</summary>
    public bool IsRevealingTypedCharacter => _mask is { IsRevealing: true };

    /// <summary>Masks a character just typed again; returns whether one was shown (the layout then shapes again).</summary>
    public bool HideTypedCharacter()
    {
        if (_mask is null || !_mask.Hide())
            return false;
        if (_layout.ParagraphCount > 0)
            _layout.InvalidateParagraph(0);
        return true;
    }

    /// <summary>After an edit inserted <paramref name="inserted"/> code units at <paramref name="start"/> over <paramref name="replaced"/>.</summary>
    private void RevealIfTyped(EditKind kind, int start, int replaced, int inserted)
    {
        if (_mask is null || kind != EditKind.Typing || replaced != 0 || inserted == 0 || RevealsTypedCharacter?.Invoke() != true)
            return;
        Span<char> text = inserted <= 16 ? stackalloc char[inserted] : new char[inserted];
        _document.CopyTo(start, text);
        if (Breaker.NextGrapheme(text, 0) == inserted)
            _mask.Reveal(start, start + inserted);
    }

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

    /// <summary>What filters or rewrites the user's edits before they apply, if anything.</summary>
    public TextInputTransformation? InputTransformation { get; set; }

    /// <summary>Whether the input transformation changed the last edit it saw: a native field then shows the result.</summary>
    public bool Rewrote { get; set; }

    /// <summary>What changes the display of a single-line editor's text, if anything.</summary>
    public TextOutputTransformation? OutputTransformation
    {
        get => _shown?.Transformation;
        set
        {
            if (value is null)
            {
                if (_shown is null)
                    return;
                _shown = null;
                _layout.SetSource(_document);
                return;
            }

            if (IsMultiline || _mask is not null)
                throw new InvalidOperationException("Only a single-line field that is not a password box shows its text transformed.");
            if (_shown is null)
            {
                _shown = new TransformedSource(_document) { Transformation = value };
                _layout.SetSource(_shown);
                return;
            }

            _shown.Transformation = value;
            InvalidateOutput();
        }
    }

    /// <summary>Transforms the display again: what the output transformation makes of the text changed.</summary>
    public void InvalidateOutput()
    {
        if (_shown is null)
            return;
        _shown.Invalidate();
        _layout.ReplaceParagraphs(0, _layout.ParagraphCount, _document.ParagraphCount);
    }

    /// <summary>Where an index of the text is shown: itself, unless an output transformation changes the display.</summary>
    /// <param name="index">The index in the text.</param>
    /// <param name="end">Whether it ends a range, which then takes in text shown inserted at it.</param>
    public int ToShown(int index, bool end = false) => _shown is null ? index : _shown.Map.ToShown(index, end);

    /// <summary>The index of the text shown at an index of the display.</summary>
    public int ToValue(int shown) => _shown is null ? shown : _shown.Map.ToValue(shown);

    /// <summary>Whether an output transformation changes what is shown.</summary>
    public bool TransformsOutput => _shown is not null;

    /// <summary>The caret's rectangle at an index of the text, in layout coordinates.</summary>
    /// <param name="index">The index in the text.</param>
    /// <param name="upstream">Whether it is at the end of a wrapped line.</param>
    /// <param name="originY">Where y is measured from.</param>
    /// <param name="rangeEnd">Whether the index ends a range (a selection's end), which takes in text shown inserted at it.</param>
    public Rect CaretRect(int index, bool upstream, double originY = 0, bool rangeEnd = false) =>
        _layout.CaretRect(ToShown(index, rangeEnd), upstream, originY);

    public int Anchor => _anchor;

    public int Caret => _caret;

    public bool IsUpstream => _upstream;

    public int SelectionStart => Math.Min(_anchor, _caret);

    public int SelectionEnd => Math.Max(_anchor, _caret);

    public bool HasSelection => _anchor != _caret;

    public bool IsComposing => _compositionStart >= 0;

    /// <summary>The composition's range in the text, while composing.</summary>
    public int CompositionStart => _compositionStart;

    public int CompositionLength => _compositionLength;

    /// <summary>The text the composition replaces (the selection it started over), while composing.</summary>
    public string CompositionReplaced => _document.IsComposing
        ? _owner.Buffer.GetText(_document.CompositionStart, _document.CompositionStart + _document.ReplacedLength)
        : _compositionReplaced;

    /// <summary>The input method's selection inside the composition (its target clause), relative to the document.</summary>
    public int CompositionTargetStart => _compositionStart + _compositionSelectionStart;

    public int CompositionTargetLength => _compositionSelectionLength;

    public bool CanUndo => History.CanUndo && !IsComposing && !_owner.IsComposing;

    public bool CanRedo => History.CanRedo && !IsComposing && !_owner.IsComposing;

    /// <summary>The text, built on demand.</summary>
    public string Text => _document.ToString();

    /// <summary>Called when paragraphs from the first argument, as many as the second, were replaced by as many as the third.</summary>
    public Action<int, int, int>? ParagraphsReplaced { get; set; }

    /// <summary>
    /// Called after the text changed. The argument says whether the document did, or only what the input method composes:
    /// a composition that enters nothing changes no document.
    /// </summary>
    public Action<bool>? TextChanged { get; set; }

    /// <summary>Called after the selection, the caret or the composition changed (and after the text changed).</summary>
    public Action? SelectionChanged { get; set; }

    /// <summary>
    /// Called once after an edit, or a change of the selection or the composition alone, when the text, its objects, the
    /// history and the selections of every editor are up to date. In a document with objects <see cref="TextChanged"/>
    /// and <see cref="SelectionChanged"/> wait until then too, each called once at most, before this.
    /// </summary>
    public Action? EditCompleted { get; set; }

    private bool _completionPending;
    private bool _textPending;

    /// <summary>The text (unless told otherwise), the selection or the composition changed.</summary>
    /// <param name="text">Whether the text shown changed.</param>
    /// <param name="document">Whether the document did, in a plain one, and not only what the input method composes.</param>
    private void NotifyChanged(bool text = true, bool document = true)
    {
        _completionPending = true;
        if (_owner.Inlines is not null)
        {
            _textPending |= text;
        }
        else
        {
            if (text)
                TextChanged?.Invoke(document);
            SelectionChanged?.Invoke();
        }

        if (!_owner.IsEditing)
            ReportCompleted();
    }

    /// <summary>Delivers any notifications deferred during the edit. Returns true if it delivered one.</summary>
    internal bool ReportCompleted()
    {
        if (!_completionPending)
            return false;
        bool text = _textPending;
        _completionPending = _textPending = false;
        if (_owner.Inlines is not null)
        {
            if (text)
                TextChanged?.Invoke(!IsComposing); // The composition is in the document.
            SelectionChanged?.Invoke();
        }

        EditCompleted?.Invoke();
        return true;
    }

    // ---- Layout ----

    /// <summary>Lays the display text out with a text system and options; later navigation re-uses them.</summary>
    public void LayOut(ITextSystem textSystem, in TextLayoutOptions options)
    {
        _textSystem = textSystem;
        _options = options;
        _layout.Layout(textSystem, options);
    }

    /// <summary>Lays out what an edit changed, with the options of the last <see cref="LayOut"/>.</summary>
    public void EnsureLayout()
    {
        if (_textSystem is not null)
            _layout.Layout(_textSystem, _options);
    }

    // ---- Text ----

    /// <summary>Replaces the whole text from outside (a binding): clears the history and the composition, puts the caret at the end.</summary>
    public void SetText(string text)
    {
        if (_owner.Inlines is not null)
            throw new InvalidOperationException("A string cannot say which objects it holds: replace the content through the InlineDocument.");
        if (string.Equals(text, CommittedText, StringComparison.Ordinal))
            return;
        ReadOnlySpan<char> filtered = Filter(text, fromCode: true);
        _owner.Text = filtered.Length == text.Length ? text : filtered.ToString(); // Resets every editor of it, this one too.
    }

    /// <summary>The document's whole content is about to be replaced.</summary>
    internal void BeforeDocumentReset() => CancelComposition();

    /// <summary>The document's whole content was replaced: lay it out afresh and put the caret at the end.</summary>
    internal void AfterDocumentReset(int oldParagraphs)
    {
        OnParagraphsReplaced(new ParagraphChange(0, oldParagraphs, _document.ParagraphCount));
        _anchor = _caret = _document.Length;
        _upstream = false;
        _goalX = float.NaN;
        NotifyChanged();
    }

    /// <summary>The document changed, through any editor or code: lay out the paragraphs that did.</summary>
    internal void OnReplaced(in TextChange change) => OnParagraphsReplaced(_document.OnReplaced(change));

    private void OnParagraphsReplaced(ParagraphChange change)
    {
        _shown?.Invalidate();
        _mask?.Hide(); // An edit shows what it typed again after this (RevealIfTyped).
        _layout.ReplaceParagraphs(change.First, change.Removed, change.Inserted);
        ParagraphsReplaced?.Invoke(change.First, change.Removed, change.Inserted);
    }

    /// <summary>
    /// Moves the selection and the composition with a change made in another editor or from code. In a plain document
    /// one that took text the composition replaces has ended it: the selection it was started over comes back, as the
    /// change left it.
    /// </summary>
    internal void OnReplacedElsewhere(in TextChange change)
    {
        if (!IsComposing)
        {
            _anchor = change.Map(_anchor);
            _caret = change.Map(_caret);
        }
        else if (_owner.Inlines is not null)
        {
            // A change that touches the composition was refused.
            if (change.Start + change.RemovedLength <= _compositionStart)
            {
                int delta = change.InsertedLength - change.RemovedLength;
                _compositionStart += delta;
                _compositionAnchor += delta;
                _compositionCaret += delta;
            }

            _anchor = change.Map(_anchor);
            _caret = change.Map(_caret);
        }
        else if (_document.IsComposing)
        {
            MoveComposition(change);
        }
        else
        {
            _anchor = change.Map(_compositionAnchor);
            _caret = change.Map(_compositionCaret);
            ClearComposition();
        }

        _upstream = false;
        _goalX = float.NaN;
        NotifyChanged();
    }

    /// <summary>The composition's text has moved with a change of a plain document: so do its start and the selections.</summary>
    private void MoveComposition(in TextChange change)
    {
        int from = _compositionStart, end = from + _compositionLength, added = _compositionLength - _document.ReplacedLength;
        int to = _document.CompositionStart;
        if (_document.ReplacedLength > 0)
        {
            // The ends of the text it replaces, which the change left whole.
            _compositionAnchor += to - from;
            _compositionCaret += to - from;
        }
        else
        {
            _compositionAnchor = change.Map(_compositionAnchor);
            _compositionCaret = change.Map(_compositionCaret);
        }

        _anchor = Move(change, _anchor);
        _caret = Move(change, _caret);
        _compositionStart = to;

        // Inside the composition a position moves with it; after it, it is the document's plus what the composition adds.
        int Move(in TextChange change, int index) =>
            index < from ? change.Map(index) : index <= end ? index - from + to : change.Map(index - added) + added;
    }

    /// <summary>After an undo or redo through this editor: the selection the step recorded.</summary>
    internal void RestoreSelection(int anchor, int caret)
    {
        SetSelectionRaw(anchor, caret);
        NotifyChanged();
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
        if (IsReadOnly || (IsComposing && _owner.Inlines is not null) || _owner.IsComposedElsewhere(start, end, this))
            return false;
        if (IsComposing)
        {
            // Code replaces a range of the text shown (a clear button): what is composed is given up, and with it goes
            // what it replaces where the range takes it in.
            using TextDocument.EditScope edit = _owner.BeginEdit();
            int compositionEnd = _compositionStart + _compositionLength, added = _compositionLength - _document.ReplacedLength;
            start = start <= _compositionStart ? start : Math.Max(start, compositionEnd) - added;
            end = end >= compositionEnd ? end - added : Math.Min(end, _compositionStart);
            CancelComposition();
            return Replace(start, Math.Max(start, end), text, kind);
        }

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
        if (InputTransformation is { } transformation)
            return ReplaceTransformed(start, end, filtered, kind, transformation);

        ApplyEdit(start, end, filtered, kind);
        return true;
    }

    /// <summary>
    /// Replaces a range and records the undo step. The selection ends at the indices given, or after the new text.
    /// </summary>
    private void ApplyEdit(int start, int end, ReadOnlySpan<char> text, EditKind kind, InlineMark[]? inlines = null, int anchor = -1, int caret = -1)
    {
        using TextDocument.EditScope edit = _owner.BeginEdit();
        string removed = _document.GetText(start, end);
        InlineMark[]? removedInlines = _owner.Inlines?.Capture(start, end);
        bool after = _owner.IsAfterComposition(start);
        int beforeAnchor = _owner.ToHistory(_anchor, start, after), beforeCaret = _owner.ToHistory(_caret, start, after);
        int inserted = ReplaceRaw(start, end, text, inlines: inlines);
        RevealIfTyped(kind, start, end - start, inserted);
        int length = _document.Length;
        _anchor = anchor < 0 ? start + inserted : Math.Min(anchor, length);
        _caret = caret < 0 ? start + inserted : Math.Min(caret, length);
        _upstream = false;
        _goalX = float.NaN;
        Span<char> insertedText = History.Scratch(inserted);
        _document.CopyTo(start, insertedText);
        History.Record(kind, _owner.ToHistory(start, start, after), removed, insertedText, beforeAnchor, beforeCaret,
            _owner.ToHistory(_anchor, start, after), _owner.ToHistory(_caret, start, after), HistoryId, removedInlines, inlines);
        NotifyChanged();
    }

    /// <summary>
    /// An edit through the input transformation: the text it proposes is offered whole, and what the transformation
    /// leaves is applied as the one range that differs, recorded as one undo step.
    /// </summary>
    private bool ReplaceTransformed(int start, int end, ReadOnlySpan<char> text, EditKind kind, TextInputTransformation transformation)
    {
        string original = _document.ToString();
        string typed = text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal); // As the document stores it.
        string proposed = string.Concat(original.AsSpan(0, start), typed, original.AsSpan(end));
        int after = start + typed.Length;
        var edit = new TextFieldEdit(original, proposed, after, after);
        transformation.Transform(edit);
        if (edit.IsRejected)
        {
            Rewrote = true;
            return false;
        }

        string result = edit.Text;
        ReadOnlySpan<char> kept = Filter(result);
        if (kept.Length != result.Length)
            result = kept.ToString();
        if (MaxLength > 0 && result.Length > MaxLength)
            return false;
        if (!string.Equals(result, proposed, StringComparison.Ordinal))
        {
            kind = EditKind.Other;
            Rewrote = true;
        }

        // The one range that differs from the text before.
        int prefix = original.AsSpan().CommonPrefixLength(result);
        int suffix = 0;
        while (suffix < original.Length - prefix && suffix < result.Length - prefix &&
               original[original.Length - 1 - suffix] == result[result.Length - 1 - suffix])
            suffix++;
        int from = prefix, to = original.Length - suffix;
        ReadOnlySpan<char> insert = result.AsSpan(prefix, result.Length - suffix - prefix);
        int anchor = Math.Clamp(edit.Anchor, 0, result.Length), caret = Math.Clamp(edit.Caret, 0, result.Length);
        if (from == to && insert.IsEmpty)
        {
            if (anchor == _anchor && caret == _caret)
                return false;
            Select(anchor, caret);
            return true;
        }

        ApplyEdit(from, to, insert, kind, anchor: anchor, caret: caret);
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
    private int ReplaceRaw(int start, int end, ReadOnlySpan<char> text, InlineMark[]? inlines = null) =>
        _owner.Apply(start, end, text, this, inlines);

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
        NotifyChanged(text: false);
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
        using TextDocument.EditScope edit = _owner.BeginEdit();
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
        return _document.ParagraphStart(p) + _document.ParagraphText(p).Length;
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

        if (IsPassword)
        {
            // One line of one direction, stepped through the text's own clusters rather than the bullets shown.
            MoveTo(right ? TextBoundaries.NextGrapheme(_document, Breaker, _caret) : TextBoundaries.PreviousGrapheme(_document, Breaker, _caret), extend);
            return;
        }

        if (_shown is not null)
        {
            // Through what is shown, until the caret moves in the text: text shown inserted is stepped over.
            TextPosition at = Position(ToShown(_caret), upstream: false);
            int target = _caret;
            while (target == _caret)
            {
                TextPosition next = _layout.MoveVisually(at, right);
                if (next.Index == at.Index)
                    break;
                at = next;
                target = ToValue(at.Index);
            }

            MoveTo(target, extend);
            return;
        }

        TextPosition to = _layout.MoveVisually(Position(_caret, _upstream), right);
        MoveTo(to.Index, extend, to.IsUpstream);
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
        TextPosition from = Position(ToShown(caret), _upstream && caret == _caret);
        TextPosition target = end ? _layout.LineEnd(from) : _layout.LineStart(from);
        MoveTo(ToValue(target.Index), extend, target.IsUpstream && _shown is null);
    }

    /// <summary>The logical start or end of the visual line holding an index.</summary>
    private int LineEdge(int index, bool upstream, bool end)
    {
        EnsureLayout();
        TextPosition from = Position(ToShown(index), upstream);
        return ToValue(end ? _layout.LineEnd(from).Index : _layout.LineStart(from).Index);
    }

    private static TextPosition Position(int index, bool upstream) =>
        new(index, upstream ? TextAffinity.Upstream : TextAffinity.Downstream);

    private void MoveVertically(bool down, bool extend, float distance)
    {
        if (HasSelection && !extend)
        {
            // Collapse, then move from that end.
            int from = down ? SelectionEnd : SelectionStart;
            Select(from, from);
        }

        TextPosition caret = Position(ToShown(_caret), _upstream);
        float goal = float.IsNaN(_goalX) ? _layout.CaretRect(caret).X : _goalX;
        bool moved = distance > 0
            ? _layout.TryMoveByDistance(caret, goal, down ? distance : -distance, out TextPosition to)
            : _layout.TryMoveToLine(caret, goal, down, out to);
        if (!moved)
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

        int index = TextBoundaries.SnapToGrapheme(_document, Breaker, ToValue(to.Index));
        MoveTo(index, extend, to.IsUpstream && _shown is null);
        _goalX = goal;
    }

    private bool ParagraphIsRightToLeft(int index)
    {
        int p = _layout.ParagraphOf(ToShown(index));
        return p < _layout.ParagraphCount && _layout.Paragraph(p).IsRightToLeft;
    }

    // ---- Pointer helpers ----

    /// <summary>The caret position nearest a point in layout coordinates, at a grapheme boundary.</summary>
    /// <param name="point">The point, its y relative to <paramref name="originY"/>.</param>
    /// <param name="upstream">Whether the index is at a wrapped line's end.</param>
    /// <param name="originY">Where the point's y is measured from, in double precision (a text area's scroll offset).</param>
    public int HitTest(Point point, out bool upstream, double originY = 0)
    {
        EnsureLayout();
        TextPosition position = _layout.HitTest(point, originY);
        upstream = position.IsUpstream && _shown is null;
        return TextBoundaries.SnapToGrapheme(_document, Breaker, ToValue(position.Index));
    }

    /// <summary>The word around an index (the whole text in password mode).</summary>
    public (int Start, int End) WordAt(int index) => IsPassword ? (0, _document.Length) : TextBoundaries.WordAt(_document, Breaker, index);

    public (int Start, int End) ParagraphAt(int index) => TextBoundaries.ParagraphAt(_document, index);

    // ---- Composition ----

    public void StartComposition()
    {
        if (IsComposing || _owner.IsComposing)
            return; // A document with objects takes one composition at a time.
        using TextDocument.EditScope edit = _owner.BeginEdit();
        _compositionAnchor = _anchor;
        _compositionCaret = _caret;
        int start = SelectionStart, end = IsReadOnly ? start : SelectionEnd;
        if (_owner.Inlines is null)
        {
            ParagraphChange change = _document.StartComposition(start, end);
            if (end > start)
                OnParagraphsReplaced(change);
        }
        else if (end > start)
        {
            _compositionReplaced = _document.GetText(start, end);
            _compositionInlines = _owner.Inlines.Capture(start, end);
            ReplaceRaw(start, end, default);
        }

        _compositionStart = start;
        _compositionLength = 0;
        _compositionSelectionStart = _compositionSelectionLength = 0;
        _anchor = _caret = start;
        History.EndCoalescing();
        _owner.OnCompositionChanged();
        NotifyChanged(text: end > start, document: false);
    }

    public void UpdateComposition(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
    {
        _clauseCount = 0;
        if (IsReadOnly)
            return;
        using TextDocument.EditScope edit = _owner.BeginEdit();
        if (!IsComposing)
            StartComposition();
        if (!IsComposing)
            return; // Another editor of the document composes.
        ReadOnlySpan<char> filtered = Filter(text);
        int length;
        if (_owner.Inlines is null)
        {
            OnParagraphsReplaced(_document.Compose(filtered));
            length = _document.CompositionLength;
        }
        else
        {
            length = ReplaceRaw(_compositionStart, _compositionStart + _compositionLength, filtered);
        }

        _compositionLength = length;
        _compositionSelectionStart = Math.Clamp(selectionStart, 0, length);
        _compositionSelectionLength = Math.Clamp(selectionLength, 0, length - _compositionSelectionStart);
        _anchor = _caret = _compositionStart + _compositionSelectionStart + _compositionSelectionLength;
        _upstream = false;
        NotifyChanged(document: false);
    }

    /// <summary>
    /// Commits the composition in one undo step. An input method can also return an unchanged reconversion
    /// range. In that case restore the original tokens without adding a step.
    /// </summary>
    private bool CommitComposition(ReadOnlySpan<char> text)
    {
        using TextDocument.EditScope edit = _owner.BeginEdit();
        int start = _compositionStart, end = start + (_owner.Inlines is null ? _document.ReplacedLength : _compositionReplaced.Length);
        int anchor = _compositionAnchor, caret = _compositionCaret;
        bool unchanged = !IsReadOnly && _compositionInlines is not null && text.SequenceEqual(_compositionReplaced);

        // Back to the text before the composition, then one recorded edit.
        TakeCompositionBack();
        if (unchanged)
        {
            SetSelectionRaw(end, end); // Where accepted text leaves the caret.
            NotifyChanged();
            return true;
        }

        _anchor = anchor;
        _caret = caret;
        bool changed = !IsReadOnly && Replace(start, end, text, EditKind.Other);
        if (!changed)
            NotifyChanged(document: false);

        return changed;
    }

    /// <summary>The composition ended; if no text was accepted, it is removed and the selection it replaced comes back.</summary>
    public void EndComposition() => CancelComposition();

    private void CancelComposition()
    {
        if (!IsComposing)
            return;
        using TextDocument.EditScope edit = _owner.BeginEdit();
        int anchor = _compositionAnchor, caret = _compositionCaret;
        TakeCompositionBack();
        SetSelectionRaw(anchor, caret);
        NotifyChanged(document: false);
    }

    /// <summary>Ends the composition with the text as it was before it, leaving the selection to the caller.</summary>
    private void TakeCompositionBack()
    {
        if (_owner.Inlines is null)
            OnParagraphsReplaced(_document.EndComposition());
        else
            ReplaceRaw(_compositionStart, _compositionStart + _compositionLength, _compositionReplaced, _compositionInlines);
        ClearComposition();
    }

    private void ClearComposition()
    {
        _compositionStart = -1;
        _clauseCount = 0;
        _compositionLength = 0;
        _compositionSelectionStart = _compositionSelectionLength = 0;
        _compositionReplaced = "";
        _compositionInlines = null;
        _owner.OnCompositionChanged();
    }

}

/// <summary>
/// A password field's display text: one bullet (U+25CF, WinUI's <c>PasswordChar</c>) per character, with the second
/// half of a surrogate pair shown as nothing (U+200B) so that indices match the document's; the character just typed may
/// be shown as it is for a moment (<see cref="Reveal"/>).
/// </summary>
internal sealed class MaskedSource(TextSource document) : TextSource
{
    private const char Bullet = '\u25CF';
    private const char Nothing = '\u200B';
    private char[] _buffer = new char[32];
    private int _revealStart = -1;
    private int _revealEnd = -1;
    private MaskedSource? _hidden;

    /// <summary>The same text with nothing revealed, for assistive technology.</summary>
    public MaskedSource Hidden => _hidden ??= new MaskedSource(document);

    /// <summary>Whether a character is shown as it is.</summary>
    public bool IsRevealing => _revealStart >= 0;

    /// <summary>Shows a range of the document (one character just typed) as it is.</summary>
    public void Reveal(int start, int end)
    {
        _revealStart = start;
        _revealEnd = end;
    }

    /// <summary>Masks everything again; returns whether something was shown.</summary>
    public bool Hide()
    {
        if (_revealStart < 0)
            return false;
        _revealStart = _revealEnd = -1;
        return true;
    }

    public override int ParagraphCount => document.ParagraphCount;

    public override int ParagraphStart(int paragraph) => document.ParagraphStart(paragraph);

    public override int ParagraphOf(int index) => document.ParagraphOf(index);

    public override int SeparatorLength(int paragraph) => document.SeparatorLength(paragraph);

    public override ReadOnlySpan<char> ParagraphText(int paragraph)
    {
        ReadOnlySpan<char> text = document.ParagraphText(paragraph);
        if (_buffer.Length < text.Length)
            _buffer = new char[Math.Max(text.Length, _buffer.Length * 2)];
        int start = document.ParagraphStart(paragraph);
        for (int i = 0; i < text.Length; i++)
        {
            int at = start + i;
            _buffer[i] = at >= _revealStart && at < _revealEnd ? text[i]
                : char.IsLowSurrogate(text[i]) && i > 0 && char.IsHighSurrogate(text[i - 1]) ? Nothing : Bullet;
        }

        return new ReadOnlySpan<char>(_buffer, 0, text.Length);
    }
}
