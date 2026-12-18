using Fuju.Editing;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// An edit the user is making to a text field, offered to its <see cref="TextInputTransformation"/> before it is
/// applied: the text before, the text the edit proposes and the selection after it. The transformation may change the
/// proposed text and selection, or reject the edit.
/// </summary>
/// <remarks>
/// Indices are UTF-16 code units of <see cref="Text"/>. <see cref="Replace"/> moves the selection with the text: a
/// position before the replaced range stays, one after it moves by the change in length, and one inside it goes to the
/// end of the new text.
/// </remarks>
public sealed class TextFieldEdit
{
    private string _text;
    private int _anchor;
    private int _caret;

    internal TextFieldEdit(string original, string proposed, int anchor, int caret)
    {
        OriginalText = original;
        _text = proposed;
        _anchor = anchor;
        _caret = caret;
    }

    /// <summary>The field's text before the edit.</summary>
    public string OriginalText { get; }

    /// <summary>The text the edit leaves, with every change made so far.</summary>
    public string Text => _text;

    /// <summary>Where the selection after the edit starts (its fixed end).</summary>
    public int Anchor => _anchor;

    /// <summary>Where the caret is after the edit.</summary>
    public int Caret => _caret;

    /// <summary>Whether <see cref="Reject"/> was called: the field keeps its text and selection.</summary>
    public bool IsRejected { get; private set; }

    /// <summary>Replaces a range of <see cref="Text"/>, moving the selection with it.</summary>
    /// <param name="start">The first code unit replaced.</param>
    /// <param name="end">The code unit after the last one replaced.</param>
    /// <param name="text">The new text.</param>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within <see cref="Text"/>.</exception>
    public void Replace(int start, int end, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if ((uint)start > (uint)_text.Length || end < start || end > _text.Length)
            throw new ArgumentOutOfRangeException(nameof(start), "The range is not within the text.");
        _text = string.Concat(_text.AsSpan(0, start), text, _text.AsSpan(end));
        int delta = text.Length - (end - start);
        _anchor = Map(_anchor);
        _caret = Map(_caret);

        int Map(int index) => index <= start ? index : index >= end ? index + delta : start + text.Length;
    }

    /// <summary>Inserts text at an index of <see cref="Text"/>.</summary>
    public void Insert(int index, string text) => Replace(index, index, text);

    /// <summary>Removes a range of <see cref="Text"/>.</summary>
    public void Delete(int start, int end) => Replace(start, end, "");

    /// <summary>Sets the selection after the edit; the indices are clamped to <see cref="Text"/>.</summary>
    public void Select(int anchor, int caret)
    {
        _anchor = Math.Clamp(anchor, 0, _text.Length);
        _caret = Math.Clamp(caret, 0, _text.Length);
    }

    /// <summary>Rejects the edit: the field keeps the text and selection it had.</summary>
    public void Reject() => IsRejected = true;
}

/// <summary>
/// Filters or rewrites what the user types, pastes, deletes or accepts from an input method in a text field before it
/// changes the field's value: digits only, upper case, a pattern. Set it with
/// <see cref="TextModifiers.InputTransformation(TextEditorNode, TextInputTransformation?)"/>.
/// </summary>
/// <remarks>
/// <para>
/// The transformation sees each edit once, after the field's own rules (a single-line field's line breaks, the length
/// limit), and the result is one undo step. It is not applied to the text set from code (<see cref="TextEditorNode.Text"/>
/// or a binding), to undo and redo, or to an input method's composition while it is composing: the accepted text is
/// transformed when the input method commits it. A result longer than the field's
/// <see cref="TextEditorNode.LengthLimit"/> is rejected.
/// </para>
/// <para>
/// What the field shows, as distinct from its value, is an <see cref="TextOutputTransformation"/>'s.
/// </para>
/// </remarks>
public abstract class TextInputTransformation
{
    /// <summary>Changes or rejects an edit before it is applied.</summary>
    /// <param name="edit">The edit: change its text and selection, or call <see cref="TextFieldEdit.Reject"/>.</param>
    public abstract void Transform(TextFieldEdit edit);

    /// <summary>A transformation that runs a function.</summary>
    public static TextInputTransformation Create(Action<TextFieldEdit> transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        return new FunctionInput(transform);
    }

    private sealed class FunctionInput(Action<TextFieldEdit> transform) : TextInputTransformation
    {
        public override void Transform(TextFieldEdit edit) => transform(edit);
    }
}

/// <summary>
/// The text a <see cref="TextOutputTransformation"/> changes for display: the field's value, and the insertions and
/// replacements to show in its place.
/// </summary>
/// <remarks>
/// Every index is in the value (<see cref="Text"/>), not in what earlier calls produced, so the calls may come in any
/// order. Replaced ranges must not overlap one another; several insertions at one index are shown in the order they were
/// made, before a replacement that starts there.
/// </remarks>
public sealed class TextOutputBuffer
{
    private readonly List<TextOffsetMap.Change> _changes = [];

    internal TextOutputBuffer(string text) => Text = text;

    /// <summary>The field's value.</summary>
    public string Text { get; }

    internal List<TextOffsetMap.Change> Changes => _changes;

    /// <summary>Shows text at an index of the value, inserted before the character there.</summary>
    public void Insert(int index, string text) => Replace(index, index, text);

    /// <summary>Shows other text in place of a range of the value.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The range is not within <see cref="Text"/>.</exception>
    /// <exception cref="ArgumentException">The range overlaps a range already replaced.</exception>
    public void Replace(int start, int end, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if ((uint)start > (uint)Text.Length || end < start || end > Text.Length)
            throw new ArgumentOutOfRangeException(nameof(start), "The range is not within the text.");
        if (start == end && text.Length == 0)
            return;
        foreach (char ch in text)
        {
            if (TextSource.IsSeparator(ch))
                throw new ArgumentException("What a single-line field shows cannot hold a line break.", nameof(text));
        }

        int at = _changes.Count;
        for (int i = 0; i < _changes.Count; i++)
        {
            TextOffsetMap.Change c = _changes[i];
            if (start < end && c.Start < c.End && start < c.End && c.Start < end)
                throw new ArgumentException("The range overlaps one already replaced.", nameof(start));
            if (start > c.Start && start < c.End)
                throw new ArgumentException("The index is inside a range already replaced.", nameof(start));
            if (c.Start > start && c.Start < end)
                throw new ArgumentException("The range overlaps one already replaced.", nameof(start));
            // Sorted by start; at one start, insertions in call order, then the replacement.
            if (at == _changes.Count && (c.Start > start || (c.Start == start && c.Start < c.End && start == end)))
                at = i;
        }

        _changes.Insert(at, new TextOffsetMap.Change(start, end, text));
    }
}

/// <summary>
/// Changes how a single-line text field shows its value without changing the value: separators in a date or a phone
/// number, grouping in a card number, a unit after an amount. Set it with
/// <see cref="TextModifiers.OutputTransformation(TextEditorNode, TextOutputTransformation?)"/>.
/// </summary>
/// <remarks>
/// <para>
/// The value (<see cref="TextEditorNode.Text"/>, the binding, the selection, undo, what is copied) is the untransformed
/// text; only the display is transformed. The caret and the selection are mapped between the two: a caret where text was
/// inserted is shown before the inserted text, a selection covers the whole of what its ends map to, and a press or a
/// caret movement that lands in inserted text goes to the index it was inserted at. Assistive technologies read what is
/// shown, with the selection in its terms.
/// </para>
/// <para>
/// Only a single-line field that is not a password box takes one. The transformation runs again after every change of
/// the value; one whose result depends on other state calls <see cref="TextEditorNode.InvalidateOutput"/> when that
/// state changes. On a platform that edits text in a native field of its own, the native field shows the value.
/// </para>
/// </remarks>
public abstract class TextOutputTransformation
{
    /// <summary>Says what to show in place of the value.</summary>
    /// <param name="buffer">The value and the changes to show.</param>
    public abstract void Transform(TextOutputBuffer buffer);

    /// <summary>A transformation that runs a function.</summary>
    public static TextOutputTransformation Create(Action<TextOutputBuffer> transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        return new FunctionOutput(transform);
    }

    private sealed class FunctionOutput(Action<TextOutputBuffer> transform) : TextOutputTransformation
    {
        public override void Transform(TextOutputBuffer buffer) => transform(buffer);
    }
}

/// <summary>Maps indices between a value and the text an output transformation shows for it.</summary>
internal sealed class TextOffsetMap
{
    internal readonly struct Change(int start, int end, string text)
    {
        public readonly int Start = start;
        public readonly int End = end;
        public readonly string Text = text;
    }

    private Change[] _changes = [];
    private int[] _shownStarts = [];

    public string Shown { get; private set; } = "";

    public bool IsIdentity => _changes.Length == 0;

    /// <summary>Transforms <paramref name="value"/> again.</summary>
    public void Update(string value, TextOutputTransformation transformation)
    {
        var buffer = new TextOutputBuffer(value);
        transformation.Transform(buffer);
        List<Change> changes = buffer.Changes;
        // Insertions at one index are one inserted text.
        for (int i = changes.Count - 1; i > 0; i--)
        {
            Change a = changes[i - 1], b = changes[i];
            if (a.Start == a.End && b.Start == b.End && a.Start == b.Start)
            {
                changes[i - 1] = new Change(a.Start, a.End, a.Text + b.Text);
                changes.RemoveAt(i);
            }
        }

        _changes = changes.ToArray();
        _shownStarts = new int[_changes.Length];
        if (_changes.Length == 0)
        {
            Shown = value;
            return;
        }

        var shown = new System.Text.StringBuilder(value.Length + 16);
        int from = 0;
        for (int i = 0; i < _changes.Length; i++)
        {
            ref readonly Change c = ref _changes[i];
            shown.Append(value, from, c.Start - from);
            _shownStarts[i] = shown.Length;
            shown.Append(c.Text);
            from = c.End;
        }

        shown.Append(value, from, value.Length - from);
        Shown = shown.ToString();
    }

    /// <summary>
    /// Where an index of the value is shown. At an insertion the start of the range (<paramref name="end"/> false) is
    /// before the inserted text and its end after it; inside a replaced range, the start or end of what replaces it.
    /// </summary>
    public int ToShown(int index, bool end = false)
    {
        int shift = 0;
        for (int i = 0; i < _changes.Length; i++)
        {
            ref readonly Change c = ref _changes[i];
            if (index < c.Start || (index == c.Start && (!end || c.Start < c.End)))
                break;
            if (index < c.End || (index == c.End && c.Start == c.End))
                return _shownStarts[i] + (end ? c.Text.Length : 0);
            shift += c.Text.Length - (c.End - c.Start);
        }

        return index + shift;
    }

    /// <summary>
    /// The index of the value shown at <paramref name="shown"/>: inside inserted text, the index it was inserted at;
    /// inside replacing text, the start of the replaced range at its start and its end anywhere after.
    /// </summary>
    public int ToValue(int shown)
    {
        int shift = 0;
        for (int i = 0; i < _changes.Length; i++)
        {
            ref readonly Change c = ref _changes[i];
            int start = _shownStarts[i];
            if (shown <= start)
                break;
            if (shown < start + c.Text.Length || (shown == start + c.Text.Length && c.Start < c.End))
                return shown == start ? c.Start : c.Start == c.End ? c.Start : c.End;
            shift += c.Text.Length - (c.End - c.Start);
        }

        return shown - shift;
    }
}

/// <summary>A single-line field's display text under an output transformation, transformed again after each change.</summary>
internal sealed class TransformedSource(ParagraphBuffer document) : TextSource
{
    private readonly TextOffsetMap _map = new();
    private TextOutputTransformation? _transformation;
    private bool _stale = true;

    public TextOutputTransformation? Transformation
    {
        get => _transformation;
        set
        {
            _transformation = value;
            _stale = true;
        }
    }

    /// <summary>The value changed, or what the transformation makes of it.</summary>
    public void Invalidate() => _stale = true;

    public TextOffsetMap Map
    {
        get
        {
            if (_stale)
            {
                _stale = false;
                _map.Update(document.ToString(), _transformation!);
            }

            return _map;
        }
    }

    public override int ParagraphCount => 1;

    public override int ParagraphStart(int paragraph) => 0;

    public override int ParagraphOf(int index) => 0;

    public override int SeparatorLength(int paragraph) => 0;

    public override ReadOnlySpan<char> ParagraphText(int paragraph) => Map.Shown;
}
