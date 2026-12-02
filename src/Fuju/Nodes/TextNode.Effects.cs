using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Typography;

namespace Fuju;

// Text effects: ranges of the text revealed with an effect (TextEffect), drawn cluster by cluster until they end.
public sealed partial class TextNode
{
    private TextEffectRanges? _effects;

    /// <summary>
    /// Reveals the text from <paramref name="start"/> to <paramref name="end"/> (indices into <see cref="Content"/>)
    /// with an effect, which starts at the first frame after the call plus <paramref name="delay"/>.
    /// </summary>
    /// <param name="start">The first character revealed; clamped to the text.</param>
    /// <param name="end">The index after the last; clamped to the text. An empty range does nothing.</param>
    /// <param name="effect">How each grapheme cluster of the range looks as the effect runs.</param>
    /// <param name="delay">How long after that frame the effect starts; until then the range shows the effect's start.</param>
    /// <remarks>
    /// <para>
    /// The range runs for <see cref="TextEffect.GetDuration"/> of its cluster count and is then dropped: the text is
    /// drawn as it is, and the node asks for no more frames. A range that overlaps an older one takes the overlapped
    /// part from it; a range next to one with the same effect, revealed in the same frame with the same delay, joins
    /// it, so that its clusters are numbered on. Ranges follow edits of the text: one after the edit moves with the
    /// text, the part of one that the edit removes is dropped, and text inserted inside a range joins it.
    /// </para>
    /// <para>
    /// With reduced motion (<see cref="AnimationClock.ReducesMotion"/>) the text shows its final look at once. A node
    /// that is not in a window starts its ranges at its first frame in one; one that leaves its window stops them, and
    /// when it returns the ranges whose time has passed are dropped.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="effect"/> is null.</exception>
    public void Reveal(int start, int end, TextEffect effect, TimeSpan delay = default)
    {
        ArgumentNullException.ThrowIfNull(effect);
        int length = TextLength;
        start = Math.Clamp(start, 0, length);
        end = Math.Clamp(end, start, length);
        if (end == start)
            return;
        if (_effects is null)
        {
            _effects = new RevealedRanges(this);
            if (_behavior is null && _wrapping == TextWrapping.NoWrap)
                InvalidateLayout(); // Shaped again with the grapheme breaker, so that clusters are graphemes.
        }

        _effects.Add(start, end, effect, Math.Max(0, delay.Ticks));
    }

    /// <summary>Drops every revealed range at once: the text shows its final look.</summary>
    public void ClearEffects() => _effects?.Clear();

    /// <summary>Whether a range revealed with <see cref="Reveal"/> is still running.</summary>
    public bool HasActiveEffects => _effects is { IsActive: true };

    /// <summary>The number of revealed ranges kept, for tests.</summary>
    internal int EffectRangeCount => _effects?.Count ?? 0;
}

/// <summary>Which decorations a run has and where they may be drawn on its line, for drawing them cluster by cluster.</summary>
internal readonly struct DecorationSpan(TextDecorations decorations, float start, float end)
{
    public TextDecorations Decorations { get; } = decorations;

    public float Start { get; } = start;

    public float End { get; } = end;
}

/// <summary>
/// The ranges of a text node revealed with effects. The node reaches them through this abstract type, created by
/// <see cref="TextNode.Reveal"/>, so an application that reveals no text carries none of the code.
/// </summary>
internal abstract class TextEffectRanges
{
    /// <summary>The number of ranges kept.</summary>
    public abstract int Count { get; }

    /// <summary>Whether any range runs.</summary>
    public abstract bool IsActive { get; }

    /// <summary>The breaker the node's text is shaped with, so that clusters are graphemes.</summary>
    public abstract TextBreaker Breaker { get; }

    /// <summary>Adds a range; see <see cref="TextNode.Reveal"/>.</summary>
    public abstract void Add(int start, int end, TextEffect effect, long delayTicks);

    /// <summary>Drops every range.</summary>
    public abstract void Clear();

    /// <summary>Whether a range covers part of the whole-text span from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public abstract bool Touches(int start, int end);

    /// <summary>Draws a run that a range touches, cluster by cluster; see <see cref="TextNode.PaintGlyphs"/>.</summary>
    public abstract void PaintRun(PaintContext context, ParagraphLayout paragraph, in VisualRun run, int paragraphStart, Point origin, Color color,
        bool ownColor, in ResolvedRunStyle style, in DecorationSpan decorations);

    /// <summary>
    /// The opacity the effects give the cluster at a whole-text index now, 1 outside every range: what a span's
    /// background under it is drawn at.
    /// </summary>
    public abstract float OpacityAt(int index, float size, Color color, bool rightToLeft);

    /// <summary>The text changed: <paramref name="removed"/> characters at <paramref name="start"/> gave way to <paramref name="inserted"/>.</summary>
    public abstract void OnTextEdited(int start, int removed, int inserted);

    /// <summary>The node entered a window.</summary>
    public abstract void Mounted();

    /// <summary>The node left its window.</summary>
    public abstract void Unmounted();
}

/// <summary>
/// The revealed ranges of one text node, sorted by start and never overlapping, in a reused array; the node's
/// animator on its window's clock while any runs.
/// </summary>
/// <remarks>
/// <para>
/// Nothing is kept per character: a range is its bounds, its effect, its reveal moment and its cluster count (counted
/// once the text is laid out, since clusters are the layout's). A caller that adds at most one range per frame keeps
/// at most (the longest duration ÷ the frame interval + 1) ranges alive, whatever the speed of the text.
/// </para>
/// <para>
/// A run no range touches is drawn as it always is. In a run a range touches, every cluster is looked up by binary
/// search over the ranges, and numbered in its range by a cursor that moves forward in logical order (a right-to-left
/// run is walked from its logical start), so a frame costs a pass over each range's text, not a scan per glyph.
/// </para>
/// </remarks>
internal sealed class RevealedRanges(TextNode node) : TextEffectRanges, ISlottedAnimator
{
    /// <summary>The reveal moment of a range added since the last frame, which the next frame sets.</summary>
    private const long Pending = long.MinValue;

    private Range[] _ranges = new Range[4];
    private int _count;
    private AnimationClock? _clock;

    public override int Count => _count;

    public override bool IsActive => _count > 0;

    public override TextBreaker Breaker => UnicodeTextBreaker.Instance;

    int ISlottedAnimator.ClockSlot { get; set; } = -1;

    public override void Add(int start, int end, TextEffect effect, long delayTicks)
    {
        if (node.Host is { } host && host.Clock.ReducesMotion)
            return; // Shown at its final look at once.
        int at = Cut(start, end);
        Insert(at, new Range(start, end, effect, delayTicks));

        // Ranges revealed in the same frame with the same delay and effect are one range.
        if (at + 1 < _count && CanJoin(_ranges[at], _ranges[at + 1]))
        {
            _ranges[at].End = _ranges[at + 1].End;
            RemoveAt(at + 1, 1);
        }

        if (at > 0 && CanJoin(_ranges[at - 1], _ranges[at]))
        {
            _ranges[at - 1].End = _ranges[at].End;
            RemoveAt(at, 1);
            at--;
        }

        _ranges[at].Uncount();
        Start();
        Repaint();
    }

    private static bool CanJoin(in Range left, in Range right) =>
        left.End == right.Start && left.Reveal == Pending && right.Reveal == Pending && left.Delay == right.Delay &&
        ReferenceEquals(left.Effect, right.Effect);

    /// <summary>Takes the span from <paramref name="start"/> to <paramref name="end"/> out of the ranges; returns where a range for it goes.</summary>
    private int Cut(int start, int end)
    {
        int lo = FirstEndingAfter(start);
        int hi = lo;
        while (hi < _count && _ranges[hi].Start < end)
            hi++;
        if (hi == lo)
            return lo;

        if (hi - lo == 1 && _ranges[lo].Start < start && _ranges[lo].End > end)
        {
            // Inside one range: it is split in two around the new one.
            Range right = _ranges[lo];
            right.Start = end;
            right.Uncount();
            _ranges[lo].End = start;
            _ranges[lo].Uncount();
            Insert(lo + 1, right);
            return lo + 1;
        }

        int first = lo;
        int last = hi;
        if (_ranges[lo].Start < start)
        {
            _ranges[lo].End = start;
            _ranges[lo].Uncount();
            first++;
        }

        if (_ranges[hi - 1].End > end)
        {
            _ranges[hi - 1].Start = end;
            _ranges[hi - 1].Uncount();
            last--;
        }

        if (last > first)
            RemoveAt(first, last - first);
        return first;
    }

    public override void Clear()
    {
        if (_count == 0)
            return;
        Array.Clear(_ranges, 0, _count);
        _count = 0;
        _clock?.Remove(this);
        Repaint();
    }

    public override bool Touches(int start, int end)
    {
        if (_count == 0 || node.Host is not { } host || host.Clock.ReducesMotion)
            return false;
        int i = FirstEndingAfter(start);
        return i < _count && _ranges[i].Start < end;
    }

    public override void OnTextEdited(int start, int removed, int inserted)
    {
        if (_count == 0)
            return;
        if (removed == 0 && inserted == 0)
            return;
        int editEnd = start + removed;
        int delta = inserted - removed;
        int kept = 0;
        for (int i = 0; i < _count; i++)
        {
            Range range = _ranges[i];
            if (range.Start >= editEnd)
            {
                // After the edit (text inserted where it starts included): moved with the text.
                range.Start += delta;
                range.End += delta;
            }
            else if (range.End > start)
            {
                // The edit cuts into it: what the edit removed is dropped, and what it inserted inside joins it.
                int newStart = range.Start < start ? range.Start : start + inserted;
                int newEnd = range.End > editEnd ? range.End + delta : start;
                range.Start = newStart;
                range.End = newEnd;
                range.Uncount();
            }

            if (range.End > range.Start)
                _ranges[kept++] = range;
        }

        Array.Clear(_ranges, kept, _count - kept);
        _count = kept;
        if (_count == 0)
            _clock?.Remove(this);
    }

    public override void Mounted() => Start();

    public override void Unmounted()
    {
        _clock?.Remove(this);
        _clock = null;
    }

    private void Start()
    {
        if (_count == 0 || node.Host is not { } host)
            return;
        _clock = host.Clock;
        _clock.Add(this);
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (reduceMotion || !node.IsEffectivelyVisible)
        {
            // Jumps to the final look; hidden text has nothing to show meanwhile.
            Array.Clear(_ranges, 0, _count);
            _count = 0;
            Repaint();
            return false;
        }

        long time = now.Ticks;
        bool countable = !node.NeedsLayout && node.Layout is not null;
        bool changed = false;
        int kept = 0;
        for (int i = 0; i < _count; i++)
        {
            ref Range range = ref _ranges[i];
            if (range.Reveal == Pending)
                range.Reveal = time + range.Delay;
            if (range.Duration < 0 && countable)
                CountRange(ref range);
            if (range.Duration >= 0 && time >= range.Reveal + range.Duration)
            {
                changed = true; // Ended: drawn as the text is from now on.
                continue;
            }

            changed |= time > range.Reveal;
            _ranges[kept++] = range;
        }

        Array.Clear(_ranges, kept, _count - kept);
        _count = kept;
        if (changed)
            Repaint();
        return _count > 0;
    }

    /// <summary>Repaints everything that draws the node's glyphs: the node or its glyph layer, its links and a selection's layer.</summary>
    private void Repaint()
    {
        if (node.Behavior is not null)
            node.InvalidateSubtreePaint();
        else
            node.InvalidateTextPaint();
    }

    public override void PaintRun(PaintContext context, ParagraphLayout paragraph, in VisualRun run, int paragraphStart, Point origin, Color color,
        bool ownColor, in ResolvedRunStyle style, in DecorationSpan decorations)
    {
        ReadOnlySpan<ShapedGlyph> glyphs = paragraph.GlyphsOf(run);
        int n = glyphs.Length;
        long now = node.Host!.Clock.Now.Ticks;
        bool rtl = run.IsRightToLeft;

        // Clusters no range covers are gathered into one stretch of the glyph array and drawn as text is.
        int plainLo = 0;
        int plainHi = 0;

        // A right-to-left run's glyphs are in visual order: it is walked from its end, so that clusters come in
        // logical order and each range's numbering cursor only moves forward.
        int g = rtl ? n - 1 : 0;
        while (rtl ? g >= 0 : g < n)
        {
            int cluster = glyphs[g].Cluster;
            int lo = g;
            int hi = g + 1;
            if (rtl)
            {
                while (lo > 0 && glyphs[lo - 1].Cluster == cluster)
                    lo--;
                g = lo - 1;
            }
            else
            {
                while (hi < n && glyphs[hi].Cluster == cluster)
                    hi++;
                g = hi;
            }

            // The cluster's characters run to the next cluster in logical order.
            int clusterEnd = rtl ? (lo > 0 ? glyphs[lo - 1].Cluster : run.End) : (hi < n ? glyphs[hi].Cluster : run.End);
            clusterEnd = Math.Max(clusterEnd, cluster + 1);
            int at = Find(paragraphStart + cluster, paragraphStart + clusterEnd);
            if (at < 0)
            {
                if (plainHi == plainLo)
                {
                    plainLo = lo;
                    plainHi = hi;
                }
                else
                {
                    plainLo = Math.Min(plainLo, lo);
                    plainHi = Math.Max(plainHi, hi);
                }

                continue;
            }

            if (plainHi > plainLo)
            {
                PaintPlain(context, glyphs, plainLo, plainHi, run, origin, color, style, decorations);
                plainLo = plainHi = 0;
            }

            ref Range range = ref _ranges[at];
            if (range.Count < 0)
                CountRange(ref range);
            int index = IndexOf(ref range, paragraphStart + cluster);
            long elapsed = range.Reveal == Pending ? 0 : Math.Max(0, now - range.Reveal);
            var effectContext = new TextEffectContext(new TimeSpan(elapsed), index, range.Count, run.Size, color, rtl);
            TextEffect effect = range.Effect;
            var state = new TextEffectState(color);
            effect.Apply(effectContext, ref state);
            PaintCluster(context, glyphs, lo, hi, run, origin, ownColor ? color : state.Color, state, style, decorations);
        }

        if (plainHi > plainLo)
            PaintPlain(context, glyphs, plainLo, plainHi, run, origin, color, style, decorations);
    }

    public override float OpacityAt(int index, float size, Color color, bool rightToLeft)
    {
        if (_count == 0 || node.Host is not { } host || host.Clock.ReducesMotion)
            return 1;
        int at = Find(index, index + 1);
        if (at < 0)
            return 1;
        ref Range range = ref _ranges[at];
        if (range.Count < 0)
            CountRange(ref range);
        int position = IndexOf(ref range, index);
        long elapsed = range.Reveal == Pending ? 0 : Math.Max(0, host.Clock.Now.Ticks - range.Reveal);
        var state = new TextEffectState(color);
        range.Effect.Apply(new TextEffectContext(new TimeSpan(elapsed), position, range.Count, size, color, rightToLeft), ref state);
        float opacity = state.Opacity;
        return opacity > 0 ? Math.Min(opacity, 1) : 0; // NaN too: nothing to draw.
    }

    /// <summary>The left edge of the cluster that starts at glyph <paramref name="index"/>, from the run's left; the run's width past its last.</summary>
    private static float EdgeAt(ReadOnlySpan<ShapedGlyph> glyphs, int index, in VisualRun run) =>
        index == 0 ? 0 : index >= glyphs.Length ? run.Width : glyphs[index].X;

    private static void PaintPlain(PaintContext context, ReadOnlySpan<ShapedGlyph> glyphs, int lo, int hi, in VisualRun run, Point origin, Color color,
        in ResolvedRunStyle style, in DecorationSpan decorations)
    {
        context.DrawGlyphs(glyphs[lo..hi], origin, run.Size, color);
        PaintDecorations(context, glyphs, lo, hi, run, origin, default, color, style, decorations);
    }

    private static void PaintCluster(PaintContext context, ReadOnlySpan<ShapedGlyph> glyphs, int lo, int hi, in VisualRun run, Point origin, Color color,
        in TextEffectState state, in ResolvedRunStyle style, in DecorationSpan decorations)
    {
        float opacity = Math.Clamp(state.Opacity, 0, 1);
        float scale = state.Scale;
        if (!(opacity > 0) || !(scale > 0))
            return; // NaN too: nothing to draw.
        Point move = state.Translation;
        if (scale == 1)
        {
            var moved = new Point(origin.X + move.X, origin.Y + move.Y);
            context.DrawGlyphs(glyphs[lo..hi], moved, run.Size, color, colorGlyphs: true, opacity);
            PaintDecorations(context, glyphs, lo, hi, run, origin, move, color.WithAlpha(color.A * opacity), style, decorations);
            return;
        }

        // Scaled about the centre of the cluster's advance on the baseline, through the paint transform, so that
        // colour glyphs take the rasterisation ladder of scale animations.
        float centre = origin.X + ((EdgeAt(glyphs, lo, run) + EdgeAt(glyphs, hi, run)) / 2);
        PaintContext.TransformState saved = context.PushTransform(move.X, move.Y, scale, centre, origin.Y);
        context.DrawGlyphs(glyphs[lo..hi], origin, run.Size, color, colorGlyphs: true, opacity);
        PaintDecorations(context, glyphs, lo, hi, run, origin, default, color.WithAlpha(color.A * opacity), style, decorations);
        context.PopTransform(saved);
    }

    /// <summary>The stretch of the run's decorations under glyphs <paramref name="lo"/> to <paramref name="hi"/>, moved by <paramref name="move"/>.</summary>
    private static void PaintDecorations(PaintContext context, ReadOnlySpan<ShapedGlyph> glyphs, int lo, int hi, in VisualRun run, Point origin, Point move,
        Color color, in ResolvedRunStyle style, in DecorationSpan decorations)
    {
        if (decorations.Decorations == TextDecorations.None)
            return;
        float start = MathF.Max(origin.X + EdgeAt(glyphs, lo, run), decorations.Start);
        float end = MathF.Min(origin.X + EdgeAt(glyphs, hi, run), decorations.End);
        if (end > start)
            TextNode.PaintDecorations(context, style, decorations.Decorations, start + move.X, origin.Y + move.Y, end - start, color);
    }

    /// <summary>The range that covers part of the whole-text span from <paramref name="start"/> to <paramref name="end"/>, or -1.</summary>
    private int Find(int start, int end)
    {
        int i = FirstEndingAfter(start);
        return i < _count && _ranges[i].Start < end ? i : -1;
    }

    /// <summary>The first range that ends after <paramref name="index"/>, by binary search; the count if none does.</summary>
    private int FirstEndingAfter(int index)
    {
        int lo = 0;
        int hi = _count;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (_ranges[mid].End > index)
                hi = mid;
            else
                lo = mid + 1;
        }

        return lo;
    }

    /// <summary>The position in its range of the cluster holding whole-text index <paramref name="index"/>, from the range's cursor.</summary>
    private int IndexOf(ref Range range, int index)
    {
        int stop = Math.Max(index, range.Start) + 1;
        if (stop < range.CursorAt)
        {
            range.CursorAt = range.Start + 1;
            range.CursorClusters = 1; // The range's first character starts its first cluster, whatever it is.
        }

        if (stop > range.CursorAt)
        {
            range.CursorClusters += CountClusters(range.CursorAt, stop);
            range.CursorAt = stop;
        }

        return range.CursorClusters - 1;
    }

    /// <summary>Counts a range's clusters and so its duration, from the node's layout.</summary>
    private void CountRange(ref Range range)
    {
        range.Count = 1 + CountClusters(range.Start + 1, range.End);
        range.Duration = Math.Max(0, range.Effect.GetDuration(range.Count).Ticks);
    }

    /// <summary>
    /// The number of characters from <paramref name="start"/> to <paramref name="end"/> (whole-text indices) that start a
    /// cluster, by the layout's paragraphs; paragraph separators count for nothing, and text a line limit left
    /// unshaped counts by characters.
    /// </summary>
    private int CountClusters(int start, int end)
    {
        if (end <= start || node.Layout is not { } layout)
            return 0;
        TextSource source = layout.Source;
        int count = 0;
        int paragraphs = source.ParagraphCount;
        for (int p = source.ParagraphOf(start); p < paragraphs; p++)
        {
            int paragraphStart = source.ParagraphStart(p);
            if (paragraphStart >= end)
                break;
            ReadOnlySpan<char> text = source.ParagraphText(p);
            int s = Math.Max(start, paragraphStart) - paragraphStart;
            int e = Math.Min(end, paragraphStart + text.Length) - paragraphStart;
            if (e <= s)
                continue;
            if (p < layout.ParagraphCount && layout.Paragraph(p) is { IsShaped: true } shaped && shaped.Length == text.Length)
            {
                count += shaped.CountClusters(s, e);
                continue;
            }

            for (int i = s; i < e; i++)
                count += char.IsLowSurrogate(text[i]) ? 0 : 1;
        }

        return count;
    }

    private void Insert(int index, in Range range)
    {
        if (_count == _ranges.Length)
            Array.Resize(ref _ranges, _ranges.Length * 2);
        Array.Copy(_ranges, index, _ranges, index + 1, _count - index);
        _ranges[index] = range;
        _count++;
    }

    private void RemoveAt(int index, int count)
    {
        Array.Copy(_ranges, index + count, _ranges, index, _count - index - count);
        Array.Clear(_ranges, _count - count, count);
        _count -= count;
    }

    /// <summary>One revealed range. Times are ticks of the window's clock (no TimeSpan field in a struct kept in an array).</summary>
    private struct Range(int start, int end, TextEffect effect, long delay)
    {
        public int Start = start;
        public int End = end;
        public TextEffect Effect = effect;

        /// <summary>When the effect starts, or <see cref="Pending"/> until the first frame after it was added.</summary>
        public long Reveal = Pending;

        /// <summary>How long after the first frame the effect starts.</summary>
        public long Delay = delay;

        /// <summary>The effect's duration for <see cref="Count"/>, or -1 until counted.</summary>
        public long Duration = -1;

        /// <summary>The number of clusters in the range, or -1 until counted.</summary>
        public int Count = -1;

        /// <summary>The numbering cursor: clusters that start from <see cref="Start"/> to <see cref="CursorAt"/>.</summary>
        public int CursorAt = start + 1;

        public int CursorClusters = 1;

        /// <summary>Forgets the count and the cursor, after the range's bounds changed.</summary>
        public void Uncount()
        {
            Count = -1;
            Duration = -1;
            CursorAt = Start + 1;
            CursorClusters = 1;
        }
    }
}
