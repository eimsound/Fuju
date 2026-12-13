using Fuju.Typography;

namespace Fuju;

// The spans of a rich text node: the list and where each starts, their style indices, the links' nodes, and the edits
// waiting to reach the layout.
public sealed partial class TextNode
{
    // The spans in order (null for a plain node), and where each starts in the text: _spanStarts[i] for span i, and
    // the text's length after the last.
    private TextSpan[]? _spanList;
    private int _spanCount;
    private int[] _spanStarts = [0];

    // Style indices: a span keeps the one it is given while it is in the node, so that the layout of text an edit
    // does not reach, and a link's node, stay valid whatever is added or removed around it. _spans[id - 1] is the span
    // with index id (null while free), _styles[id] its resolved style; freed indices are given out again.
    private int _slotCount;
    private int[] _freeSlots = [];
    private int _freeCount;
    private Node[] _childScratch = [];
    private int _backLayers;

    // What has changed since the layout last saw the text: one window, in which _windowRemoved characters at
    // _windowStart gave way to _windowInserted (edits merge into it); the style spans from _stylesFrom on; the
    // spans to resolve from _resolveFrom on.
    private bool _hasWindow;
    private int _windowStart;
    private int _windowRemoved;
    private int _windowInserted;
    private int _stylesFrom = int.MaxValue;
    private int _resolveFrom = int.MaxValue;

    /// <summary>
    /// Makes the node's content these spans. Spans that are already the node's (the same objects) stay, with their
    /// links' focus and hover; the others are added, and the node's spans not among them are removed. The node lays
    /// out only the text the change reaches, and a selection outside it stays. On a node made from plain text, the
    /// spans take the text's place.
    /// </summary>
    /// <param name="spans">The spans, in reading order; each belongs to this node only, once.</param>
    /// <exception cref="ArgumentException">A span belongs to another node, or appears twice.</exception>
    public void SetSpans(params ReadOnlySpan<TextSpan> spans)
    {
        if (_spanList is null)
        {
            ReplaceSpans(0, 0, spans);
            return;
        }

        // The spans kept at either end, compared by reference, are left alone.
        ReadOnlySpan<TextSpan> old = Spans;
        int prefix = 0;
        while (prefix < old.Length && prefix < spans.Length && ReferenceEquals(old[prefix], spans[prefix]))
            prefix++;
        int suffix = 0;
        while (suffix < old.Length - prefix && suffix < spans.Length - prefix && ReferenceEquals(old[^(suffix + 1)], spans[^(suffix + 1)]))
            suffix++;
        ReplaceSpans(prefix, old.Length - prefix - suffix, spans[prefix..^suffix]);
    }

    /// <summary>Adds a span at the end. See <see cref="ReplaceSpans"/>.</summary>
    /// <param name="span">The span; it belongs to this node only.</param>
    public void AppendSpan(TextSpan span)
    {
        ArgumentNullException.ThrowIfNull(span);
        InsertSpans(_spanCount, new ReadOnlySpan<TextSpan>(in span));
    }

    /// <summary>Inserts spans before the span at <paramref name="index"/>. See <see cref="ReplaceSpans"/>.</summary>
    /// <param name="index">Where they go, from 0 to the number of spans.</param>
    /// <param name="spans">The spans; each belongs to this node only, once.</param>
    public void InsertSpans(int index, params ReadOnlySpan<TextSpan> spans) => ReplaceSpans(index, 0, spans);

    /// <summary>Removes <paramref name="count"/> spans from <paramref name="index"/> on, and the nodes of their links. See <see cref="ReplaceSpans"/>.</summary>
    /// <param name="index">The first span removed.</param>
    /// <param name="count">How many.</param>
    public void RemoveSpans(int index, int count) => ReplaceSpans(index, count, default);

    /// <summary>
    /// Replaces <paramref name="count"/> spans from <paramref name="index"/> on with <paramref name="spans"/>; the
    /// other ways of changing the spans are this one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A span among <paramref name="spans"/> that is one of those replaced stays: a link keeps its node, so its focus
    /// and hover survive. A removed link's node leaves the tree. The node's identity never changes.
    /// </para>
    /// <para>
    /// The text is compared where it changed: a selection before the first character that differs, or after the last,
    /// stays where it is, and the layout keeps what the change cannot reach (the paragraphs before it, and in its
    /// paragraph the shaping and lines before it). Only the new spans' fonts are resolved. On a node made from plain
    /// text (whose <see cref="Spans"/> is empty), the spans take the text's place.
    /// </para>
    /// </remarks>
    /// <param name="index">The first span replaced, from 0 to the number of spans.</param>
    /// <param name="count">How many are replaced.</param>
    /// <param name="spans">The spans that take their place; each belongs to this node only, once.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> or <paramref name="count"/> is outside the spans.</exception>
    /// <exception cref="ArgumentException">A span belongs to another node, appears twice, or is one of the node's spans outside those replaced.</exception>
    public void ReplaceSpans(int index, int count, params ReadOnlySpan<TextSpan> spans)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)_spanCount, nameof(index));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)count, (uint)(_spanCount - index), nameof(count));
        Mark(spans, index, count);
        string? plain = null;
        if (_spanList is null)
        {
            plain = _content;
            _spanList = new TextSpan[Math.Max(4, spans.Length)];
        }

        // The text that changed, compared through the spans' characters.
        TextSpan[] list = _spanList;
        int start = _spanStarts[index];
        int oldLength = _spanStarts[index + count] - start;
        int newLength = 0;
        for (int i = 0; i < spans.Length; i++)
            newLength += spans[i].Length;
        ReadOnlySpan<TextSpan> replaced = new(list, index, count);
        int prefix = CommonPrefix(replaced, spans);
        int suffix = CommonSuffix(replaced, spans, Math.Min(oldLength, newLength) - prefix);

        // A new span in the place of a removed one takes its style index; the layout keeps the text before the first
        // span whose font, size or length differs, and after the last span kept at the end.
        int sameStart = 0;
        bool same = true;
        for (int j = 0; j < Math.Min(count, spans.Length); j++)
        {
            TextSpan was = replaced[j];
            TextSpan now = spans[j];
            bool alike = ReferenceEquals(was, now);
            if (!alike && now.Owner is null && !was.Marked)
            {
                now.StyleId = was.StyleId;
                was.StyleId = 0;
                alike = now.SameFont(was);
            }

            if (same && alike && was.Length == now.Length)
            {
                sameStart += was.Length;
            }
            else if (same)
            {
                sameStart += alike ? Math.Min(was.Length, now.Length) : 0;
                same = false;
            }
        }

        int sameEnd = 0;
        for (int j = 1; j <= Math.Min(count, spans.Length) && ReferenceEquals(replaced[^j], spans[^j]); j++)
            sameEnd += spans[^j].Length;

        // Out with the spans not kept.
        bool links = false;
        for (int j = 0; j < count; j++)
        {
            TextSpan was = replaced[j];
            if (was.Marked)
                continue;
            if (was.StyleId != 0)
                FreeSlot(was.StyleId);
            was.Owner = null;
            was.Index = -1;
            was.StyleId = 0;
            was.NeedsStyle = false;
            if (was is HyperlinkSpan { Node: { } node } link)
            {
                Detach(node);
                link.Node = null;
                links = true;
            }
            else if (was is InlineObjectSpan { Holder: { } holder })
            {
                Detach(holder);
                _objectCount--;
                links = true;
            }
        }

        // In with the new list.
        int total = _spanCount - count + spans.Length;
        if (list.Length < total)
        {
            Array.Resize(ref _spanList, Math.Max(total, list.Length * 2));
            list = _spanList;
        }

        Array.Copy(list, index + count, list, index + spans.Length, _spanCount - index - count);
        for (int j = 0; j < spans.Length; j++)
        {
            TextSpan now = spans[j];
            now.Marked = false;
            list[index + j] = now;
            if (now.Owner == this)
            {
                links |= now is HyperlinkSpan or InlineObjectSpan && now.Index != index + j;
                continue;
            }

            now.Owner = this;
            if (now.StyleId == 0)
                now.StyleId = AllocateSlot();
            _spans![now.StyleId - 1] = now;
            now.NeedsStyle = true;
            if (now is HyperlinkSpan link)
            {
                link.Node = new HyperlinkNode(this, link);
                links = true;
            }
            else if (now is InlineObjectSpan inline)
            {
                inline.Holder ??= new InlineObjectNode(inline);
                _objectCount++;
                links = true;
            }
        }

        for (int i = total; i < _spanCount; i++)
            list[i] = null!;
        _spanCount = total;
        if (_spanStarts.Length < total + 1)
            Array.Resize(ref _spanStarts, Math.Max(total + 1, _spanStarts.Length * 2));
        for (int i = index; i < total; i++)
        {
            list[i].Index = i;
            _spanStarts[i + 1] = _spanStarts[i] + list[i].Length;
        }

        if (links)
            PlaceLinks();
        _backgrounds = 0;
        _content = null;
        _stylesFrom = Math.Min(_stylesFrom, index);
        _resolveFrom = Math.Min(_resolveFrom, index);
        InvalidateTextPaint(); // A span's colour or decorations may differ even where the text does not.

        if (plain is not null)
        {
            // From plain text: every style is new, and the text is compared as a whole.
            string text = Content;
            DropFont();
            int p = plain.AsSpan().CommonPrefixLength(text);
            int s = TextSpan.CommonSuffixLength(plain.AsSpan(p), text.AsSpan(p));
            if (p != plain.Length || p != text.Length)
                OnTextEdited(p, plain.Length - p - s, text.Length - p - s);
            return;
        }

        int layoutStart = Math.Min(prefix, sameStart);
        int layoutEnd = Math.Min(suffix, sameEnd);
        if (oldLength - layoutStart - layoutEnd > 0 || newLength - layoutStart - layoutEnd > 0)
            MarkEdited(start + layoutStart, oldLength - layoutStart - layoutEnd, newLength - layoutStart - layoutEnd);
        _contentDirty = true; // The new spans' styles are resolved at the next layout, even where the text is the same.
        InvalidateLayout();

        if (oldLength - prefix - suffix > 0 || newLength - prefix - suffix > 0)
            OnTextEdited(start + prefix, oldLength - prefix - suffix, newLength - prefix - suffix);
    }

    /// <summary>Checks the spans of an edit and marks them, so that the replaced spans among them are known.</summary>
    private void Mark(ReadOnlySpan<TextSpan> spans, int index, int count)
    {
        for (int i = 0; i < spans.Length; i++)
        {
            TextSpan span = spans[i];
            string? error = span is null ? "A span is null."
                : span.Marked ? "A span appears twice; create a new one for each place."
                : span.Owner is null ? null
                : span.Owner != this ? "A span belongs to one text node; create a new one for each."
                : span.Index < index || span.Index >= index + count ? "The span is already one of the node's, outside the spans replaced."
                : null;
            if (error is not null)
            {
                for (int j = 0; j < i; j++)
                    spans[j].Marked = false;
                throw new ArgumentException(error, nameof(spans));
            }

            span!.Marked = true;
        }
    }

    /// <summary>The length of the common start of two runs of spans' text.</summary>
    private static int CommonPrefix(ReadOnlySpan<TextSpan> a, ReadOnlySpan<TextSpan> b)
    {
        int total = 0;
        int i = 0, j = 0, x = 0, y = 0;
        while (i < a.Length && j < b.Length)
        {
            ReadOnlySpan<char> sa = a[i].Chars[x..];
            ReadOnlySpan<char> sb = b[j].Chars[y..];
            int n = sa.CommonPrefixLength(sb);
            total += n;
            if (n < Math.Min(sa.Length, sb.Length))
                return total;
            x += n;
            y += n;
            if (x == a[i].Length)
            {
                i++;
                x = 0;
            }

            if (y == b[j].Length)
            {
                j++;
                y = 0;
            }
        }

        return total;
    }

    /// <summary>The length of the common end of two runs of spans' text, at most <paramref name="limit"/>.</summary>
    private static int CommonSuffix(ReadOnlySpan<TextSpan> a, ReadOnlySpan<TextSpan> b, int limit)
    {
        int total = 0;
        int i = a.Length - 1, j = b.Length - 1, x = 0, y = 0;
        while (i >= 0 && j >= 0 && total < limit)
        {
            ReadOnlySpan<char> sa = a[i].Chars[..(a[i].Length - x)];
            ReadOnlySpan<char> sb = b[j].Chars[..(b[j].Length - y)];
            int n = Math.Min(TextSpan.CommonSuffixLength(sa, sb), limit - total);
            total += n;
            if (n < Math.Min(sa.Length, sb.Length))
                return total;
            x += n;
            y += n;
            if (x == a[i].Length)
            {
                i--;
                x = 0;
            }

            if (y == b[j].Length)
            {
                j--;
                y = 0;
            }
        }

        return total;
    }

    private int AllocateSlot()
    {
        if (_freeCount > 0)
            return _freeSlots[--_freeCount];
        int id = ++_slotCount;
        if (_spans is null || _spans.Length < id)
            Array.Resize(ref _spans, Math.Max(id, Math.Max(4, (_spans?.Length ?? 0) * 2)));
        if (_styles.Length < id + 1)
            Array.Resize(ref _styles, Math.Max(id + 1, _styles.Length * 2));
        return id;
    }

    private void FreeSlot(int id)
    {
        _spans![id - 1] = null;
        if (_freeCount == _freeSlots.Length)
            Array.Resize(ref _freeSlots, Math.Max(4, _freeCount * 2));
        _freeSlots[_freeCount++] = id;
    }

    /// <summary>
    /// Puts the links' nodes and the inline objects' holders among the children in reading order, between the
    /// behaviour's back and front layers.
    /// </summary>
    private void PlaceLinks()
    {
        ReadOnlySpan<Node> children = Children;
        int links = 0;
        for (int i = 0; i < _spanCount; i++)
            links += _spanList![i] is HyperlinkSpan or InlineObjectSpan ? 1 : 0;
        int layers = 0;
        for (int i = 0; i < children.Length; i++)
            layers += IsSpanNode(children[i]) ? 0 : 1;
        int total = layers + links;
        if (_childScratch.Length < total)
            _childScratch = new Node[Math.Max(total, _childScratch.Length * 2)];
        int n = 0;
        int back = 0;
        for (int i = 0; i < children.Length && back < _backLayers; i++)
        {
            if (!IsSpanNode(children[i]))
            {
                _childScratch[n++] = children[i];
                back++;
            }
        }

        for (int i = 0; i < _spanCount; i++)
        {
            if (_spanList![i] is HyperlinkSpan { Node: { } node })
                _childScratch[n++] = node;
            else if (_spanList[i] is InlineObjectSpan { Holder: { } holder })
                _childScratch[n++] = holder;
        }

        int skipped = 0;
        for (int i = 0; i < children.Length; i++)
        {
            if (IsSpanNode(children[i]))
                continue;
            if (skipped++ < back)
                continue;
            _childScratch[n++] = children[i];
        }

        ReplaceChildren(_childScratch.AsSpan(0, n));
        Array.Clear(_childScratch, 0, n);
    }

    /// <summary>Whether a child stands for a span: a link's node or an inline object's holder.</summary>
    private static bool IsSpanNode(Node child) => child is HyperlinkNode or InlineObjectNode;

    /// <summary>Removes the spans, for plain text in their place.</summary>
    private void DetachSpans()
    {
        TextSpan[] spans = _spanList!;
        bool links = false;
        for (int i = 0; i < _spanCount; i++)
        {
            TextSpan span = spans[i];
            span.Owner = null;
            span.Index = -1;
            span.StyleId = 0;
            span.NeedsStyle = false;
            if (span is HyperlinkSpan { Node: { } node } link)
            {
                Detach(node);
                link.Node = null;
                links = true;
            }
            else if (span is InlineObjectSpan { Holder: { } holder })
            {
                Detach(holder);
                links = true;
            }
        }

        _objectCount = 0;
        _backgrounds = 0;
        _spanList = null;
        _spanCount = 0;
        _spanStarts[0] = 0;
        if (_spans is not null)
            Array.Clear(_spans);
        _slotCount = 0;
        _freeCount = 0;
        if (links)
            PlaceLinks();
        DropFont();
    }

    /// <summary>A span's text changed: <paramref name="removed"/> characters at <paramref name="start"/> in it gave way to <paramref name="inserted"/>.</summary>
    internal void OnSpanTextChanged(TextSpan span, int start, int removed, int inserted)
    {
        int index = span.Index;
        int delta = inserted - removed;
        if (delta != 0)
        {
            for (int i = index + 1; i <= _spanCount; i++)
                _spanStarts[i] += delta;
        }

        int at = _spanStarts[index] + start;
        _content = null;
        _stylesFrom = Math.Min(_stylesFrom, index);
        MarkEdited(at, removed, inserted);
        OnTextEdited(at, removed, inserted);
    }

    /// <summary>A span's font or size changed: its style is resolved again and its text laid out again.</summary>
    internal void OnSpanFontChanged(TextSpan span)
    {
        int index = span.Index;
        span.NeedsStyle = true;
        _resolveFrom = Math.Min(_resolveFrom, index);
        _stylesFrom = Math.Min(_stylesFrom, index);
        MarkEdited(_spanStarts[index], span.Length, span.Length);
        _contentDirty = true;
        InvalidateLayout();
    }

    internal void OnSpanPaintChanged() => InvalidateTextPaint();

    /// <summary>The span with a style index, or null for the node's own (0).</summary>
    internal TextSpan? SpanOfStyle(int style) => style > 0 && _spans is { } spans ? spans[style - 1] : null;

    /// <summary>
    /// Records that <paramref name="removed"/> characters at <paramref name="start"/> gave way to
    /// <paramref name="inserted"/>, for the layout's next pass: the edit merges into the window of those not yet laid out.
    /// </summary>
    private void MarkEdited(int start, int removed, int inserted)
    {
        if (!_hasWindow)
        {
            _hasWindow = true;
            _windowStart = start;
            _windowRemoved = removed;
            _windowInserted = inserted;
            return;
        }

        // In the current text the window ends at windowEnd; past it, characters stand (inserted - removed) from where
        // they stood before the window's edits.
        int windowEnd = _windowStart + _windowInserted;
        int first = Math.Min(_windowStart, start);
        int currentEnd = Math.Max(windowEnd, start + removed);
        int originalEnd = Math.Max(_windowStart + _windowRemoved, start + removed - (_windowInserted - _windowRemoved));
        _windowStart = first;
        _windowRemoved = originalEnd - first;
        _windowInserted = currentEnd + inserted - removed - first;
    }

    /// <summary>The whole text into the source, for a layout from scratch.</summary>
    private void FillSource()
    {
        if (_spanList is null)
        {
            _source.SetText(_content!);
        }
        else
        {
            CopyText(0, _source.BeginSetText(TextLength));
            _source.EndSetText();
        }

        _hasWindow = false;
    }

    /// <summary>The window of edits into the source; returns the paragraphs it replaced.</summary>
    private ParagraphEdit ApplyEdits()
    {
        _hasWindow = false;
        if (_spanList is null)
            return _source.SetText(_content!, _windowStart, _windowRemoved, _windowInserted);
        CopyText(_windowStart, _source.BeginReplace(_windowStart, _windowRemoved, _windowInserted));
        return _source.EndReplace();
    }

    /// <summary>Copies the spans' text from <paramref name="start"/> on into <paramref name="destination"/>.</summary>
    private void CopyText(int start, Span<char> destination)
    {
        // The last span that starts at or before the start.
        int lo = 0;
        int hi = _spanCount - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (_spanStarts[mid] <= start)
                lo = mid;
            else
                hi = mid - 1;
        }

        int written = 0;
        for (int i = lo; i < _spanCount && written < destination.Length; i++)
        {
            ReadOnlySpan<char> chars = _spanList![i].Chars;
            int from = Math.Max(0, start + written - _spanStarts[i]);
            if (from >= chars.Length)
                continue;
            int n = Math.Min(chars.Length - from, destination.Length - written);
            chars.Slice(from, n).CopyTo(destination[written..]);
            written += n;
        }
    }

    /// <summary>The style spans from span <paramref name="from"/> on into the source.</summary>
    private void UpdateStyles(int from)
    {
        if (_spanList is null)
        {
            _source.SetStyles(default);
            _sourceSpans = 0;
            return;
        }

        // The source keeps its entries before the first changed span; past those it had, every entry is written.
        from = Math.Min(from, _sourceSpans);
        _sourceSpans = _spanCount;
        if (_spanScratch.Length < _spanCount)
            Array.Resize(ref _spanScratch, Math.Max(_spanCount, _spanScratch.Length * 2));
        for (int i = Math.Min(from, _spanCount); i < _spanCount; i++)
        {
            TextSpan span = _spanList[i];
            ref ResolvedRunStyle style = ref _styles[span.StyleId];
            var styleSpan = new StyleSpan(_spanStarts[i], span.Length, style.Font, style.Size, span.StyleId)
            {
                PaddingStart = span.HorizontalPadding,
                PaddingEnd = span.HorizontalPadding,
                Features = style.Features,
                LetterSpacing = style.LetterSpacing,
            };
            if (span is InlineObjectSpan inline)
                DescribeObject(inline, ref styleSpan);
            _spanScratch[i] = styleSpan;
        }

        _source.SetStyles(new ReadOnlySpan<StyleSpan>(_spanScratch, 0, _spanCount), from);
    }

    private string JoinSpans()
    {
        TextSpan[] spans = _spanList!;
        if (_spanCount == 1)
            return spans[0].Text;
        return string.Create(TextLength, this, static (destination, node) => node.CopyText(0, destination));
    }
}
