namespace Fuju;

/// <summary>
/// A document of text and tokens, such as mentions, files or tags. Editors share its content and undo history.
/// Each editor supplies its own nodes for the tokens. A computation that reads the document runs again when it changes.
/// </summary>
/// <remarks>
/// <para>
/// <b>Positions</b> count UTF-16 code units. Each token and line break takes one position. Ranges exclude the end.
/// <see cref="GetText"/> returns U+FFFC for a token. The same character can also occur in ordinary text.
/// Use <see cref="GetFragment()"/> to identify the tokens.
/// </para>
/// <para>
/// <b>Occurrences.</b> Each insertion of a token is an occurrence of its own, which moves with the text around it and comes
/// back when its deletion is undone.
/// </para>
/// <para>
/// <b>Input methods.</b> During composition the document holds provisional text. Other editors may change text
/// outside that range. Undo, redo and <see cref="TryReset"/> are unavailable until the composition ends.
/// </para>
/// <para>Like every state, a document belongs to the UI thread.</para>
/// </remarks>
/// <example>
/// <code>
/// var draft = new InlineDocument();
/// draft.TryReset(new InlineFragment(
///     InlineSegment.FromText("Ask "), InlineSegment.FromToken(new InlineToken(person, "@Ada"))));
/// InlineFragment message = draft.GetFragment();
/// </code>
/// </example>
public sealed partial class InlineDocument
{
    private readonly List<InlineOccurrence> _occurrences = [];
    private string? _plainText;

    /// <summary>Creates an empty document.</summary>
    /// <param name="singleLine">Use true for <c>TextField</c> and false for <c>TextArea</c>.</param>
    public InlineDocument(bool singleLine = false)
    {
        IsSingleLine = singleLine;
        Store = new TextDocument(this);
    }

    /// <summary>Whether the document holds one line. A single-line document drops line breaks inserted from code.</summary>
    public bool IsSingleLine { get; }

    /// <summary>The length in UTF-16 code units, counting each token as one.</summary>
    public int Length => Store.Length;

    /// <summary>A number that increases with every change, and when an input method starts or ends composing.</summary>
    public int Version => Store.Version;

    /// <summary>Whether an input method is composing in a text box showing the document.</summary>
    public bool IsComposing
    {
        get
        {
            _ = Store.Version; // Tracked: a composition starting or ending changes it.
            return Store.IsComposing;
        }
    }

    /// <summary>Whether there is an edit to undo, and no composition in progress.</summary>
    public bool CanUndo => Store.CanUndo;

    /// <summary>Whether there is an undone edit to redo, and no composition in progress.</summary>
    public bool CanRedo => Store.CanRedo;

    /// <summary>A snapshot of the whole document.</summary>
    public InlineFragment GetFragment() => GetFragment(0, Store.Length);

    /// <summary>A snapshot from <paramref name="start"/> up to, but excluding, <paramref name="end"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within the document.</exception>
    public InlineFragment GetFragment(int start, int end)
    {
        _ = Store.Version;
        CheckRange(start, end);
        if (start == end)
            return InlineFragment.Empty;
        var segments = new List<InlineSegment>();
        int at = start;
        for (int i = FirstOccurrence(start); i < _occurrences.Count && _occurrences[i].Index < end; i++)
        {
            InlineOccurrence occurrence = _occurrences[i];
            if (occurrence.Index > at)
                segments.Add(InlineSegment.FromText(Store.Buffer.GetText(at, occurrence.Index)));
            segments.Add(InlineSegment.FromToken(occurrence.Token));
            at = occurrence.Index + 1;
        }

        if (at < end)
            segments.Add(InlineSegment.FromText(Store.Buffer.GetText(at, end)));
        return new InlineFragment(segments.ToArray());
    }

    /// <summary>The text of a range with U+FFFC in each token's place.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within the document.</exception>
    public string GetText(int start, int end)
    {
        CheckRange(start, end);
        return Store.GetText(start, end);
    }

    /// <summary>
    /// The whole text, with each object's alternative text in its place. It is built once after each change of the content.
    /// </summary>
    public string ToPlainText()
    {
        _ = Store.Version; // Tracked, whether or not the string is built.
        if (_occurrences.Count == 0)
            return Store.Text;
        if (_plainText is not null)
            return _plainText;

        // A screen reader can request this for each keystroke. Copy directly from the
        // buffer into the result, without allocating a fragment or a string per run.
        int length = Store.Buffer.Length - _occurrences.Count;
        foreach (InlineOccurrence occurrence in _occurrences)
            length = checked(length + occurrence.Token.AlternativeText.Length);
        return _plainText = string.Create(length, this, static (output, document) =>
        {
            int at = 0;
            foreach (InlineOccurrence occurrence in document._occurrences)
            {
                int count = occurrence.Index - at;
                document.Store.Buffer.CopyTo(at, output[..count]);
                string alternative = occurrence.Token.AlternativeText;
                alternative.CopyTo(output[count..]);
                output = output[(count + alternative.Length)..];
                at = occurrence.Index + 1;
            }

            document.Store.Buffer.CopyTo(at, output);
        });
    }

    /// <summary>
    /// Replaces a range as one undo step. An empty fragment deletes the range. Selections move with the text.
    /// A document edit is independent of each editor's length limit and read-only state.
    /// </summary>
    /// <returns>False if the edit would disturb composition or both the range and fragment are empty.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within the document.</exception>
    public bool TryReplace(int start, int end, InlineFragment fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        CheckRange(start, end);
        string text = fragment.Flatten(IsSingleLine, paste: false, out InlineMark[]? inlines);
        return Store.TryReplace(start, end, text, inlines);
    }

    /// <summary>Loads a fragment or empties the document. Clears undo history and expires the local clipboard copy.</summary>
    /// <returns>False if an input method is composing.</returns>
    public bool TryReset(InlineFragment? fragment = null)
    {
        if (Store.IsComposing)
            return false;
        string text = (fragment ?? InlineFragment.Empty).Flatten(IsSingleLine, paste: false, out InlineMark[]? inlines);
        ClearClipboard();
        Store.Reset(text, inlines);
        return true;
    }

    /// <summary>Undoes the last edit, made anywhere.</summary>
    /// <returns>True if the operation succeeded.</returns>
    public bool Undo() => Store.Undo();

    /// <summary>Redoes the last undone edit.</summary>
    /// <returns>True if the operation succeeded.</returns>
    public bool Redo() => Store.Redo();

    // ---- For the editors ----

    /// <summary>The text, its history and its editors.</summary>
    internal TextDocument Store { get; }

    /// <summary>The untracked list of occurrences in document order.</summary>
    internal IReadOnlyList<InlineOccurrence> Occurrences => _occurrences;

    /// <summary>Checks for an occurrence at an index without tracking a dependency.</summary>
    internal bool IsTokenAt(int index)
    {
        int i = FirstOccurrence(index);
        return i < _occurrences.Count && _occurrences[i].Index == index;
    }

    /// <summary>The number in <see cref="Occurrences"/> of the first object at or after an index.</summary>
    internal int FirstOccurrence(int index)
    {
        int low = 0, high = _occurrences.Count;
        while (low < high)
        {
            int middle = (low + high) >>> 1;
            if (_occurrences[middle].Index < index)
                low = middle + 1;
            else
                high = middle;
        }

        return low;
    }

    /// <summary>The tokens with offsets relative to the range, or null if it has none.</summary>
    internal InlineMark[]? Capture(int start, int end)
    {
        int first = FirstOccurrence(start), last = FirstOccurrence(end);
        if (first == last)
            return null;
        var inlines = new InlineMark[last - first];
        for (int i = 0; i < inlines.Length; i++)
            inlines[i] = new InlineMark(_occurrences[first + i].Index - start, _occurrences[first + i]);
        return inlines;
    }

    /// <summary>Captures two adjacent graphemes in reverse order. Each can hold at most one token.</summary>
    internal InlineMark[]? CaptureSwapped(int start, int middle, int end)
    {
        InlineMark[]? marks = Capture(start, end);
        if (marks is null)
            return null;
        if (marks.Length == 2)
        {
            InlineOccurrence left = marks[0].Occurrence;
            marks[0] = new InlineMark(0, marks[1].Occurrence);
            marks[1] = new InlineMark(1, left);
        }
        else
        {
            marks[0] = new InlineMark(marks[0].Offset == 0 ? end - middle : 0, marks[0].Occurrence);
        }

        return marks;
    }

    /// <summary>Removes occurrences in a replaced range, shifts those after it and adds the new ones.</summary>
    internal void OnReplaced(int start, int removedLength, int insertedLength, InlineMark[]? inlines)
    {
        _plainText = null;
        int first = FirstOccurrence(start), last = FirstOccurrence(start + removedLength);
        for (int i = first; i < last; i++)
            _occurrences[i].Index = -1;
        _occurrences.RemoveRange(first, last - first);
        int delta = insertedLength - removedLength;
        if (delta != 0)
        {
            for (int i = first; i < _occurrences.Count; i++)
                _occurrences[i].Index += delta;
        }

        if (inlines is null)
            return;
        var added = new InlineOccurrence[inlines.Length];
        for (int i = 0; i < added.Length; i++)
        {
            added[i] = inlines[i].Occurrence;
            added[i].Index = start + inlines[i].Offset;
        }

        _occurrences.InsertRange(first, added);
    }

    /// <summary>Throws unless a range is within the document.</summary>
    internal void CheckRange(int start, int end)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(end, Store.Buffer.Length);
    }
}

/// <summary>
/// Each insertion has its own identity. History retains the occurrence so undo can restore it without retaining a view.
/// </summary>
internal sealed class InlineOccurrence(InlineToken token)
{
    public InlineToken Token { get; } = token;

    /// <summary>The current position, or -1 while detached.</summary>
    public int Index { get; internal set; } = -1;
}

/// <summary>An object at an offset in a piece of text.</summary>
internal readonly struct InlineMark(int offset, InlineOccurrence occurrence)
{
    public readonly int Offset = offset;
    public readonly InlineOccurrence Occurrence = occurrence;
}
