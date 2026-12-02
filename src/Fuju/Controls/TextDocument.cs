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
/// <b>Input methods.</b> While an input method composes in a text area, the text being composed is in the document,
/// as it is in a browser's text area: reads see it and <see cref="TextChanged"/> reports it with
/// <see cref="TextChange.IsComposition"/> set; the accepted text replaces it as one ordinary change when the
/// composition ends. It is not in the undo history.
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
    internal readonly ParagraphBuffer Buffer = new();
    internal readonly UndoHistory History = new();
    private readonly List<TextEditor> _editors = [];
    private int _version;

    /// <summary>Creates a document holding a text.</summary>
    public TextDocument(string text = "")
    {
        ArgumentNullException.ThrowIfNull(text);
        Buffer.Load(text);
    }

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
            Track(ref _version);
            return Buffer.ToString();
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            VerifyAccess();
            for (int i = 0; i < _editors.Count; i++)
                _editors[i].BeforeDocumentReset();
            int oldLength = Buffer.Length;
            int oldLines = Buffer.ParagraphCount;
            Buffer.Load(value);
            History.Clear();
            for (int i = 0; i < _editors.Count; i++)
                _editors[i].AfterDocumentReset(oldLines);
            _version++;
            Changed(ref _version);
            TextChanged?.Invoke(new TextChange(0, oldLength, Buffer.Length, 0, oldLines, Buffer.ParagraphCount, false));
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
        if (start == end && text.Length == 0)
            return;
        string removed = Buffer.GetText(start, end);
        int inserted = Apply(start, end, text, origin: null, composition: false);
        History.Record(EditKind.Other, start, removed, Buffer.GetText(start, start + inserted), 0, 0, start + inserted, start + inserted, owner: null);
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

    internal bool IsComposing
    {
        get
        {
            for (int i = 0; i < _editors.Count; i++)
            {
                if (_editors[i].IsComposing)
                    return true;
            }

            return false;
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
    internal int Apply(int start, int end, ReadOnlySpan<char> text, TextEditor? origin, bool composition)
    {
        VerifyAccess();
        int length = Buffer.Replace(start, end, text, out int first, out int removed, out int inserted);
        for (int i = 0; i < _editors.Count; i++)
            _editors[i].OnParagraphsReplaced(first, removed, inserted);
        for (int i = 0; i < _editors.Count; i++)
        {
            if (_editors[i] != origin)
                _editors[i].OnReplacedElsewhere(start, end - start, length);
        }

        Report(new TextChange(start, end - start, length, first, removed, inserted, composition));
        return length;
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
        Apply(entry.Start, entry.Start + entry.InsertedLength, entry.RemovedText, editor, composition: false);
        if (editor is not null && entry.Owner == editor)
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
        Apply(entry.Start, entry.Start + entry.Removed.Length, entry.InsertedText, editor, composition: false);
        if (editor is not null && entry.Owner == editor)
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

    /// <summary>Whether this is an input method's provisional text, which a later change replaces when it ends.</summary>
    public bool IsComposition { get; }
}
