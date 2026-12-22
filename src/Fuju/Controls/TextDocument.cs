using Fuju.Editing;

namespace Fuju;

/// <summary>
/// A plain-text document that text areas edit in place, for documents too large to rebuild as a string on every
/// keystroke: <c>TextArea(document)</c>. It is tracked state, like a <see cref="StateList{T}"/>: a computation that reads
/// it (<see cref="Text"/>, <see cref="Length"/>, <see cref="LineCount"/>, <see cref="GetText"/>...) runs again after
/// every change; and it reports each change precisely through <see cref="TextChanged"/>, with the range and the lines
/// replaced.
/// </summary>
/// <remarks>
/// <para>
/// <b>Storage.</b> One paragraph per line, each a slice of the string the document was given until it is edited, then
/// a buffer of its own. Line breaks are stored as <c>\n</c>; CR LF, CR and the other Unicode separators become one each
/// as text comes in. Offsets are UTF-16 code units, a line break counting one. Typing a character into a line costs
/// that line, and nothing else is copied; adding or removing lines moves the line table, a linear pass of small records.
/// </para>
/// <para>
/// <b>Undo</b> belongs to the document, not to the text area: edits made in any text area showing it, and
/// <see cref="Replace"/> from code, are steps of one history, so <c>Ctrl</c>+<c>Z</c> in either of two areas undoes the last
/// edit wherever it was made. Setting <see cref="Text"/> clears it.
/// </para>
/// <para>
/// <b>Several text areas</b> may show one document. Each keeps its own caret, selection, scroll position and layout;
/// an edit made through one moves the others' carets and selections with the text, as a change from code does.
/// </para>
/// <para>
/// <b>Input methods.</b> The document holds accepted text only. What an input method composes in a text area shows in
/// that text area alone, in the place of the selection it was started over: no read sees it, <see cref="TextChanged"/>
/// does not report it, and other edits, undo and redo go on meanwhile and move it with the text. The accepted text is
/// then one change and one undo step; a composition given up leaves nothing. An edit made elsewhere that changes the
/// text a composition is to replace ends the composition.
/// </para>
/// <para>Like every state, a document belongs to the UI thread.</para>
/// </remarks>
/// <example>
/// <code>
/// var notes = new TextDocument(File.ReadAllText(path));
/// notes.TextChanged += change => dirtyLines.Add(change.FirstLine);
/// UI.Column(UI.TextArea(notes), UI.Text(() => $"{notes.LineCount} lines"));
/// notes.Replace(0, 0, "Title\n");   // from code: one undo step, carets move with the text
/// </code>
/// </example>
public sealed class TextDocument : Observable
{
    internal readonly ParagraphBuffer Buffer;
    internal readonly UndoHistory History = new();
    private readonly List<TextEditor> _editors = [];
    private int _version;
    private int _editDepth;
    private bool _changed;
    private int _lastEditorId;

    /// <summary>Creates a document holding a text.</summary>
    public TextDocument(string text = "")
    {
        ArgumentNullException.ThrowIfNull(text);
        Buffer = new ParagraphBuffer();
        Buffer.Load(text);
    }

    /// <summary>Creates the empty text of a document with objects.</summary>
    internal TextDocument(InlineDocument inlines) => Buffer = new ParagraphBuffer { Inlines = inlines };

    /// <summary>
    /// The whole text, with <c>\n</c> between lines. Reading it builds the string once after each change (for a large
    /// document that is the cost the string binding pays on every keystroke; prefer <see cref="GetText"/> or
    /// <see cref="GetLine"/>). Setting it replaces the content, clears the undo history and puts each text area's caret
    /// at the end.
    /// </summary>
    public string Text
    {
        get
        {
            _ = Version;
            return Buffer.ToString();
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Reset(value, inlines: null);
        }
    }

    /// <summary>The length of the text, in UTF-16 code units.</summary>
    public int Length
    {
        get
        {
            Track(ref _version);
            return Buffer.Length;
        }
    }

    /// <summary>The number of lines: one more than the line breaks.</summary>
    public int LineCount
    {
        get
        {
            Track(ref _version);
            return Buffer.ParagraphCount;
        }
    }

    /// <summary>A number that increases with every change, for a computation that only needs to know that something changed.</summary>
    public int Version
    {
        get
        {
            Track(ref _version);
            return _version;
        }
    }

    /// <summary>Whether there is an edit to undo.</summary>
    public bool CanUndo
    {
        get
        {
            Track(ref _version);
            return History.CanUndo && !IsComposing;
        }
    }

    /// <summary>Whether there is an undone edit to redo.</summary>
    public bool CanRedo
    {
        get
        {
            Track(ref _version);
            return History.CanRedo && !IsComposing;
        }
    }

    /// <summary>
    /// Reported after every change, whoever made it (the user in a text area, an undo, or code), once the document and
    /// every text area showing it are up to date. The argument says which range and which lines were replaced.
    /// </summary>
    public event Action<TextChange>? TextChanged;

    /// <summary>The text of a range.</summary>
    public string GetText(int start, int end)
    {
        Track(ref _version);
        return Buffer.GetText(start, end);
    }

    /// <summary>The text of one line, without its line break.</summary>
    public string GetLine(int line)
    {
        Track(ref _version);
        ArgumentOutOfRangeException.ThrowIfNegative(line);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(line, Buffer.ParagraphCount);
        return Buffer.ParagraphText(line).ToString();
    }

    /// <summary>
    /// The characters of one line, without its line break, with no string built: valid only until the next change.
    /// </summary>
    public ReadOnlySpan<char> GetLineSpan(int line)
    {
        Track(ref _version);
        ArgumentOutOfRangeException.ThrowIfNegative(line);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(line, Buffer.ParagraphCount);
        return Buffer.ParagraphText(line);
    }

    /// <summary>Where a line starts, as an offset into the text.</summary>
    public int GetLineStart(int line)
    {
        Track(ref _version);
        ArgumentOutOfRangeException.ThrowIfNegative(line);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(line, Buffer.ParagraphCount);
        return Buffer.ParagraphStart(line);
    }

    /// <summary>The line holding an offset; an offset at a line break belongs to the line it ends.</summary>
    public int GetLineOf(int index)
    {
        Track(ref _version);
        return Buffer.ParagraphOf(Math.Clamp(index, 0, Buffer.Length));
    }

    /// <summary>
    /// Replaces a range with text from code: one step of the undo history. Carets and selections in text areas showing
    /// the document move with the text. A text area's length limit and single-line rule do not apply to code.
    /// </summary>
    public void Replace(int start, int end, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        VerifyAccess();
        start = Math.Clamp(start, 0, Buffer.Length);
        end = Math.Clamp(end, start, Buffer.Length);
        TryReplace(start, end, text, inlines: null);
    }

    /// <summary>Inserts text at an offset from code, as <see cref="Replace"/> does.</summary>
    public void Insert(int index, string text) => Replace(index, index, text);

    /// <summary>Undoes the last edit, made anywhere.</summary>
    /// <returns>Whether there was one.</returns>
    public bool Undo() => UndoCore(null);

    /// <summary>Redoes the last undone edit.</summary>
    /// <returns>Whether there was one.</returns>
    public bool Redo() => RedoCore(null);

    /// <summary>Forgets every edit, so that none can be undone.</summary>
    public void ClearUndoHistory()
    {
        VerifyAccess();
        History.Clear();
        Report(default, notify: false);
    }

    // ---- For the editors ----

    /// <summary>The document with objects this is the text of, if it is.</summary>
    internal InlineDocument? Inlines => Buffer.Inlines;

    /// <summary>
    /// Defers <see cref="TextEditor.EditCompleted"/> until the outermost edit scope closes. Inline editors also
    /// defer their other notifications so observers see the final history, occurrences and selections.
    /// </summary>
    internal EditScope BeginEdit()
    {
        _editDepth++;
        return new EditScope(this);
    }

    internal readonly ref struct EditScope(TextDocument document)
    {
        public void Dispose() => document.EndEdit();
    }

    private void EndEdit()
    {
        if (--_editDepth > 0)
            return;
        if (_changed)
        {
            _changed = false;
            Report(default, notify: false);
        }

        // From the first again after each report: what hears it may edit, or attach and detach editors.
        for (int i = 0; i < _editors.Count;)
            i = _editors[i].ReportCompleted() ? 0 : i + 1;
    }

    /// <summary>Whether an edit is in progress, whose reports wait.</summary>
    internal bool IsEditing => _editDepth > 0;

    /// <summary>A number for an editor of the document, which its undo steps carry.</summary>
    internal int NextEditorId() => ++_lastEditorId;

    /// <summary>Starting or ending composition changes the inline document version.</summary>
    internal void OnCompositionChanged()
    {
        if (Inlines is null)
            return;
        using EditScope edit = BeginEdit();
        _changed = true;
    }

    /// <summary>
    /// Checks whether another editor owns a composition overlapping the range or the point of insertion.
    /// </summary>
    internal bool IsComposedElsewhere(int start, int end, TextEditor? origin)
    {
        if (Inlines is null || ComposingEditor is not { } editor || editor == origin)
            return false;
        int from = editor.CompositionStart, to = from + editor.CompositionLength;
        return (start < to && end > from) || (start == end && start == from);
    }

    /// <summary>
    /// Determine the side before applying the edit. A deletion immediately before an empty composition
    /// can leave the start of the edit and the composition at the same index.
    /// </summary>
    internal bool IsAfterComposition(int start) =>
        Inlines is not null && ComposingEditor is { } editor && start >= editor.CompositionStart + editor.CompositionLength;

    /// <summary>
    /// Maps a position to the coordinates used by history, with the original text restored in place of
    /// the provisional composition.
    /// </summary>
    /// <param name="index">The index, before the edit or after it.</param>
    /// <param name="editStart">Where the edit it belongs to starts.</param>
    /// <param name="after">Whether that edit is after the composition (<see cref="IsAfterComposition"/>).</param>
    internal int ToHistory(int index, int editStart, bool after)
    {
        if (Inlines is null || ComposingEditor is not { } editor)
            return index;
        int start = editor.CompositionStart, end = start + editor.CompositionLength;
        // At an empty composition, only the start of an edit after it is past the text given back.
        if (index <= start && !(after && index == editStart))
            return index;
        return Math.Max(index, end) + editor.CompositionReplaced.Length - editor.CompositionLength;
    }

    /// <summary>Replaces the whole content, clears the history and puts every caret at the end.</summary>
    internal void Reset(string text, InlineMark[]? inlines)
    {
        VerifyAccess();
        using EditScope edit = BeginEdit();
        for (int i = 0; i < _editors.Count; i++)
            _editors[i].BeforeDocumentReset();
        int oldLength = Buffer.Length;
        int oldLines = Buffer.ParagraphCount;
        Buffer.Load(text);
        Inlines?.OnReplaced(0, oldLength, Buffer.Length, inlines);
        History.Clear();
        for (int i = 0; i < _editors.Count; i++)
            _editors[i].AfterDocumentReset(oldLines);
        ReportChange(new TextChange(0, oldLength, Buffer.Length, 0, oldLines, Buffer.ParagraphCount, isComposition: false));
    }

    /// <summary>Replaces a range from code, as one undo step.</summary>
    /// <returns>Whether the content changed.</returns>
    internal bool TryReplace(int start, int end, string text, InlineMark[]? inlines)
    {
        VerifyAccess();
        if ((start == end && text.Length == 0) || IsComposedElsewhere(start, end, origin: null))
            return false;
        using EditScope edit = BeginEdit();
        string removed = Buffer.GetText(start, end);
        InlineMark[]? removedInlines = Inlines?.Capture(start, end);
        bool after = IsAfterComposition(start);
        int inserted = Apply(start, end, text, origin: null, inlines);
        int from = ToHistory(start, start, after);
        History.Record(EditKind.Other, from, removed, Buffer.GetText(start, start + inserted), 0, 0, from + inserted, from + inserted, owner: 0,
            removedInlines, inlines);
        return true;
    }

    /// <summary>
    /// Whether the text holds a composition, as an inline document's does while an editor composes in it: its steps are
    /// not undone or redone meanwhile. A plain document's never does.
    /// </summary>
    internal bool IsComposing => Inlines is not null && ComposingEditor is not null;

    /// <summary>An editor composing text. An inline document allows one at a time.</summary>
    internal TextEditor? ComposingEditor
    {
        get
        {
            for (int i = 0; i < _editors.Count; i++)
            {
                if (_editors[i].IsComposing)
                    return _editors[i];
            }

            return null;
        }
    }

    internal int AttachedCount => _editors.Count;

    /// <summary>The version, untracked.</summary>
    internal int CurrentVersion => _version;

    internal void Attach(TextEditor editor)
    {
        if (!_editors.Contains(editor))
            _editors.Add(editor);
    }

    internal void Detach(TextEditor editor) => _editors.Remove(editor);

    /// <summary>
    /// Replaces a range in the buffer and brings every attached editor up to date: each lays out the paragraphs that
    /// changed, and those that did not make the change move their selection with the text. Then reports the change.
    /// </summary>
    /// <returns>The length inserted, after line breaks are normalised.</returns>
    internal int Apply(int start, int end, ReadOnlySpan<char> text, TextEditor? origin, InlineMark[]? inlines = null)
    {
        VerifyAccess();
        using EditScope edit = BeginEdit();
        int length = Buffer.Replace(start, end, text, out int first, out int removed, out int inserted);
        Inlines?.OnReplaced(start, end - start, length, inlines);
        var change = new TextChange(start, end - start, length, first, removed, inserted, isComposition: false);
        for (int i = 0; i < _editors.Count; i++)
            _editors[i].OnReplaced(change);
        for (int i = 0; i < _editors.Count; i++)
        {
            if (_editors[i] != origin)
                _editors[i].OnReplacedElsewhere(change);
            _editors[i].RangeReplaced?.Invoke(start, end - start, length);
        }

        ReportChange(change);
        return length;
    }

    /// <summary>Reports changes to plain text immediately and defers inline changes until the edit ends.</summary>
    private void ReportChange(in TextChange change)
    {
        if (Inlines is null)
            Report(change);
        else
            _changed = true;
    }

    private void Report(in TextChange change, bool notify = true)
    {
        _version++;
        Changed(ref _version);
        if (notify)
            TextChanged?.Invoke(change);
    }

    internal bool UndoCore(TextEditor? editor)
    {
        VerifyAccess();
        if (IsComposing || !History.TryTakeUndo(out UndoEntry? entry))
            return false;
        using EditScope edit = BeginEdit();
        Apply(entry.Start, entry.Start + entry.InsertedLength, entry.RemovedText, editor, entry.RemovedInlines);
        if (editor is not null && entry.Owner == editor.HistoryId)
            editor.RestoreSelection(entry.BeforeAnchor, entry.BeforeCaret);
        else
            editor?.RestoreSelection(entry.Start + entry.Removed.Length, entry.Start + entry.Removed.Length);
        return true;
    }

    internal bool RedoCore(TextEditor? editor)
    {
        VerifyAccess();
        if (IsComposing || !History.TryTakeRedo(out UndoEntry? entry))
            return false;
        using EditScope edit = BeginEdit();
        Apply(entry.Start, entry.Start + entry.Removed.Length, entry.InsertedText, editor, entry.InsertedInlines);
        if (editor is not null && entry.Owner == editor.HistoryId)
            editor.RestoreSelection(entry.AfterAnchor, entry.AfterCaret);
        else
            editor?.RestoreSelection(entry.Start + entry.InsertedLength, entry.Start + entry.InsertedLength);
        return true;
    }
}

/// <summary>
/// One change of a <see cref="TextDocument"/>: the characters from <see cref="Start"/>, <see cref="RemovedLength"/> of
/// them, were replaced by <see cref="InsertedLength"/> new ones; in lines, the <see cref="RemovedLines"/> lines from
/// <see cref="FirstLine"/> are now <see cref="InsertedLines"/> lines.
/// </summary>
public readonly struct TextChange
{
    /// <summary>Creates a change report.</summary>
    public TextChange(int start, int removedLength, int insertedLength, int firstLine, int removedLines, int insertedLines, bool isComposition)
    {
        Start = start;
        RemovedLength = removedLength;
        InsertedLength = insertedLength;
        FirstLine = firstLine;
        RemovedLines = removedLines;
        InsertedLines = insertedLines;
        IsComposition = isComposition;
    }

    /// <summary>Where the change starts, in UTF-16 code units.</summary>
    public int Start { get; }

    /// <summary>How many code units were removed.</summary>
    public int RemovedLength { get; }

    /// <summary>How many code units took their place.</summary>
    public int InsertedLength { get; }

    /// <summary>The first line touched.</summary>
    public int FirstLine { get; }

    /// <summary>How many lines, from <see cref="FirstLine"/>, the change replaced (at least one).</summary>
    public int RemovedLines { get; }

    /// <summary>How many lines are there now in their place (at least one).</summary>
    public int InsertedLines { get; }

    /// <summary>
    /// Whether this is an input method's provisional text, which a later change replaces when it ends. Never in what a
    /// <see cref="TextDocument"/> reports: it holds accepted text only.
    /// </summary>
    public bool IsComposition { get; }

    /// <summary>
    /// Where a position in the text before the change is after it. One inside what was removed goes to the end of what
    /// took its place; one where text was only inserted stays before that text.
    /// </summary>
    internal int Map(int index) =>
        index <= Start ? index : index >= Start + RemovedLength ? index + InsertedLength - RemovedLength : Start + InsertedLength;
}
