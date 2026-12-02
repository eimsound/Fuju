using Fuju.Animation;

namespace Fuju;

/// <summary>
/// How each grapheme cluster of a range revealed with <see cref="TextNode.Reveal"/> looks, as a function of the time
/// since the reveal: its opacity, translation, scale and colour. Built-in effects are in <see cref="TextEffects"/>.
/// </summary>
/// <remarks>
/// <para>
/// An effect is a transition into the text's own look: once <see cref="GetDuration"/> has passed, the range is dropped
/// and the text is drawn as it is. <see cref="Apply"/> is called for every cluster of a range in every frame the
/// text is painted while the range runs, so it must be pure (depend only on its arguments) and should not allocate.
/// One instance can serve any number of ranges and text nodes.
/// </para>
/// <para>
/// A cluster knows its place in its range by cluster, and by word and by line when the effect asks for them with
/// <see cref="UsesWords"/> and <see cref="UsesLines"/>; an effect that does not is not given them, and the text is not
/// walked for them.
/// </para>
/// <para>
/// Only the drawing moves: hit testing, the caret, selection rectangles and links use the laid-out positions.
/// </para>
/// </remarks>
public abstract class TextEffect
{
    /// <summary>Creates an effect.</summary>
    protected TextEffect()
    {
    }

    /// <summary>
    /// Whether the effect reads the clusters' words: <see cref="TextEffectContext.WordIndex"/> and
    /// <see cref="TextEffectCounts.Words"/> are zero unless it does. Read once, when a range is revealed.
    /// </summary>
    public virtual bool UsesWords => false;

    /// <summary>
    /// Whether the effect reads the clusters' lines: <see cref="TextEffectContext.LineIndex"/> and
    /// <see cref="TextEffectCounts.Lines"/> are zero unless it does. Read once, when a range is revealed.
    /// </summary>
    public virtual bool UsesLines => false;

    /// <summary>
    /// How long after the reveal every cluster of a range has reached its final look: opacity 1, no translation, scale
    /// 1 and its own colour. The range is dropped then. Asked again when the counts change: after an edit inside the
    /// range, and, for an effect that <see cref="UsesLines"/>, when the text is laid out again.
    /// </summary>
    /// <param name="counts">The numbers of clusters, words and lines in the range.</param>
    public abstract TimeSpan GetDuration(in TextEffectCounts counts);

    /// <summary>The look of one cluster at a moment of its range's effect.</summary>
    /// <param name="context">The time since the reveal, the cluster's place in its range, its size and colour.</param>
    /// <param name="state">Arrives as the final look (see <see cref="TextEffectState(Color)"/>); set what the effect changes.</param>
    public abstract void Apply(in TextEffectContext context, ref TextEffectState state);
}

/// <summary>What a <see cref="TextEffect"/> staggers by: each cluster, each word or each line of a range.</summary>
public enum TextEffectUnit
{
    /// <summary>Each grapheme cluster: a letter, an emoji, a letter with its accents.</summary>
    Cluster,

    /// <summary>
    /// Each word with the punctuation, symbols and white space after it: what white space separates, and also a run
    /// of ideographs, kana or Hangul, which are written without spaces and start a word after punctuation.
    /// </summary>
    Word,

    /// <summary>Each line the text is laid out on.</summary>
    Line,
}

/// <summary>The numbers of clusters, words and lines in a range revealed with a <see cref="TextEffect"/>.</summary>
public readonly struct TextEffectCounts : IEquatable<TextEffectCounts>
{
    /// <summary>Creates counts.</summary>
    /// <param name="Clusters">The number of grapheme clusters.</param>
    /// <param name="Words">The number of words; zero unless the effect <see cref="TextEffect.UsesWords"/>.</param>
    /// <param name="Lines">The number of lines; zero unless the effect <see cref="TextEffect.UsesLines"/>.</param>
    public TextEffectCounts(int Clusters, int Words, int Lines)
    {
        this.Clusters = Clusters;
        this.Words = Words;
        this.Lines = Lines;
    }

    /// <summary>The number of grapheme clusters in the range.</summary>
    public int Clusters { get; }

    /// <summary>
    /// The number of words in the range (see <see cref="TextEffectUnit.Word"/>); zero unless the effect
    /// <see cref="TextEffect.UsesWords"/>.
    /// </summary>
    public int Words { get; }

    /// <summary>
    /// The number of lines the range is laid out on, from the line it starts on to the line it ends on; zero unless
    /// the effect <see cref="TextEffect.UsesLines"/>.
    /// </summary>
    public int Lines { get; }

    /// <summary>The count of <paramref name="unit"/>: <see cref="Clusters"/>, <see cref="Words"/> or <see cref="Lines"/>.</summary>
    /// <param name="unit">What is counted.</param>
    public int CountOf(TextEffectUnit unit) => unit switch
    {
        TextEffectUnit.Word => Words,
        TextEffectUnit.Line => Lines,
        _ => Clusters,
    };

    /// <inheritdoc/>
    public bool Equals(TextEffectCounts other) => Clusters == other.Clusters && Words == other.Words && Lines == other.Lines;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextEffectCounts other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Clusters, Words, Lines);

    /// <summary>Whether two counts are equal.</summary>
    public static bool operator ==(TextEffectCounts left, TextEffectCounts right) => left.Equals(right);

    /// <summary>Whether two counts differ.</summary>
    public static bool operator !=(TextEffectCounts left, TextEffectCounts right) => !left.Equals(right);
}

/// <summary>What a <see cref="TextEffect"/> knows of one grapheme cluster at one moment.</summary>
public readonly struct TextEffectContext : IEquatable<TextEffectContext>
{
    private readonly long _elapsed;

    /// <summary>Creates a context.</summary>
    /// <param name="Elapsed">The time since the range was revealed; zero before.</param>
    /// <param name="Index">The cluster's position in its range, from 0, in logical (reading) order.</param>
    /// <param name="WordIndex">The position in the range of the cluster's word, from 0.</param>
    /// <param name="LineIndex">The position in the range of the cluster's line, from 0 for the line the range starts on.</param>
    /// <param name="Counts">The numbers of clusters, words and lines in the range.</param>
    /// <param name="FontSize">The cluster's font size, in logical pixels.</param>
    /// <param name="Color">The cluster's text colour, resolved.</param>
    /// <param name="IsRightToLeft">Whether the cluster is in a right-to-left run.</param>
    public TextEffectContext(TimeSpan Elapsed, int Index, int WordIndex, int LineIndex, TextEffectCounts Counts, float FontSize, Color Color,
        bool IsRightToLeft)
    {
        _elapsed = Elapsed.Ticks;
        this.Index = Index;
        this.WordIndex = WordIndex;
        this.LineIndex = LineIndex;
        this.Counts = Counts;
        this.FontSize = FontSize;
        this.Color = Color;
        this.IsRightToLeft = IsRightToLeft;
    }

    /// <summary>The time since the range was revealed; zero before the reveal (during a delay).</summary>
    public TimeSpan Elapsed => new(_elapsed);

    /// <summary>The cluster's position in its range, from 0, in logical (reading) order whatever the direction.</summary>
    public int Index { get; }

    /// <summary>
    /// The position in the range of the cluster's word, from 0, in reading order; the range's first cluster is in
    /// word 0 wherever in a word the range starts. Zero unless the effect <see cref="TextEffect.UsesWords"/>.
    /// </summary>
    public int WordIndex { get; }

    /// <summary>
    /// The position in the range of the line the cluster is laid out on, from 0 for the line the range starts on;
    /// it follows the lines when the text wraps again. Zero unless the effect <see cref="TextEffect.UsesLines"/>.
    /// </summary>
    public int LineIndex { get; }

    /// <summary>The numbers of clusters, words and lines in the range.</summary>
    public TextEffectCounts Counts { get; }

    /// <summary>The number of clusters in the range.</summary>
    public int Count => Counts.Clusters;

    /// <summary>The number of words in the range; zero unless the effect <see cref="TextEffect.UsesWords"/>.</summary>
    public int WordCount => Counts.Words;

    /// <summary>The number of lines in the range; zero unless the effect <see cref="TextEffect.UsesLines"/>.</summary>
    public int LineCount => Counts.Lines;

    /// <summary>The cluster's position by <paramref name="unit"/>: <see cref="Index"/>, <see cref="WordIndex"/> or <see cref="LineIndex"/>.</summary>
    /// <param name="unit">What the position counts.</param>
    public int IndexOf(TextEffectUnit unit) => unit switch
    {
        TextEffectUnit.Word => WordIndex,
        TextEffectUnit.Line => LineIndex,
        _ => Index,
    };

    /// <summary>The cluster's font size, in logical pixels.</summary>
    public float FontSize { get; }

    /// <summary>The cluster's text colour, resolved: the colour its final look has.</summary>
    public Color Color { get; }

    /// <summary>Whether the cluster is in a right-to-left run.</summary>
    public bool IsRightToLeft { get; }

    /// <inheritdoc/>
    public bool Equals(TextEffectContext other) =>
        _elapsed == other._elapsed && Index == other.Index && WordIndex == other.WordIndex && LineIndex == other.LineIndex &&
        Counts == other.Counts && FontSize.Equals(other.FontSize) && Color == other.Color && IsRightToLeft == other.IsRightToLeft;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextEffectContext other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_elapsed, Index, WordIndex, LineIndex, Counts, FontSize, Color, IsRightToLeft);

    /// <summary>Whether two contexts are equal.</summary>
    public static bool operator ==(TextEffectContext left, TextEffectContext right) => left.Equals(right);

    /// <summary>Whether two contexts differ.</summary>
    public static bool operator !=(TextEffectContext left, TextEffectContext right) => !left.Equals(right);
}

/// <summary>How a <see cref="TextEffect"/> draws one grapheme cluster: its opacity, translation, scale and colour.</summary>
/// <remarks>
/// The glyphs of a cluster move together. The opacity reaches colour glyphs (emoji) as it does other glyphs, and the
/// cluster's stretch of an underline or strikethrough. A caller that draws text in a colour of its own (a link in
/// its state's colour, selected text in the selection's) keeps that colour; the opacity, translation and scale apply.
/// </remarks>
public struct TextEffectState : IEquatable<TextEffectState>
{
    /// <summary>The final look: opaque, in place, at its size, in <paramref name="color"/>.</summary>
    /// <param name="color">The cluster's own colour.</param>
    public TextEffectState(Color color)
    {
        Opacity = 1;
        Translation = default;
        Scale = 1;
        Color = color;
    }

    /// <summary>The opacity, from 0 (not drawn) to 1; values outside are clamped.</summary>
    public float Opacity { get; set; }

    /// <summary>How far the cluster is moved from its place, in logical pixels, y downwards.</summary>
    public Point Translation { get; set; }

    /// <summary>The scale, about the centre of the cluster's advance on its baseline; 1 is its size.</summary>
    public float Scale { get; set; }

    /// <summary>The colour of the cluster's glyphs; arrives as its own (<see cref="TextEffectContext.Color"/>).</summary>
    public Color Color { get; set; }

    /// <inheritdoc/>
    public readonly bool Equals(TextEffectState other) =>
        Opacity.Equals(other.Opacity) && Translation == other.Translation && Scale.Equals(other.Scale) && Color == other.Color;

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is TextEffectState other && Equals(other);

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(Opacity, Translation, Scale, Color);

    /// <summary>Whether two states are equal.</summary>
    public static bool operator ==(TextEffectState left, TextEffectState right) => left.Equals(right);

    /// <summary>Whether two states differ.</summary>
    public static bool operator !=(TextEffectState left, TextEffectState right) => !left.Equals(right);
}

/// <summary>The built-in <see cref="TextEffect"/>s, made from a motion and the distances you choose.</summary>
public static class TextEffects
{
    /// <summary>
    /// Each cluster fades in from transparent over <paramref name="motion"/>; each <paramref name="unit"/> (a
    /// cluster, a word or a line) starts <paramref name="stagger"/> after the one before it in reading order.
    /// </summary>
    /// <param name="motion">Each cluster's fade: its duration and curve.</param>
    /// <param name="stagger">How long after a unit the next one starts; zero fades the range at once.</param>
    /// <param name="unit">What fades in together, one after another: each cluster, each word or each line.</param>
    /// <exception cref="ArgumentOutOfRangeException">A duration is negative, or the unit is not a <see cref="TextEffectUnit"/>.</exception>
    public static TextEffect Fade(Motion motion, TimeSpan stagger = default, TextEffectUnit unit = TextEffectUnit.Cluster) =>
        new FadeEffect(motion, stagger, 0, unit);

    /// <summary>
    /// Each cluster fades in from transparent and rises into place from <paramref name="distance"/> below it over
    /// <paramref name="motion"/>; each <paramref name="unit"/> (a cluster, a word or a line) starts
    /// <paramref name="stagger"/> after the one before it in reading order.
    /// </summary>
    /// <param name="motion">Each cluster's fade and rise: its duration and curve.</param>
    /// <param name="distance">How far below its place a cluster starts, in logical pixels; negative starts above.</param>
    /// <param name="stagger">How long after a unit the next one starts; zero moves the range at once.</param>
    /// <param name="unit">What moves together, one after another: each cluster, each word or each line.</param>
    /// <exception cref="ArgumentOutOfRangeException">A duration is negative, or the unit is not a <see cref="TextEffectUnit"/>.</exception>
    public static TextEffect FadeAndRise(Motion motion, float distance, TimeSpan stagger = default, TextEffectUnit unit = TextEffectUnit.Cluster) =>
        new FadeEffect(motion, stagger, distance, unit);

    /// <summary>Fades clusters in, optionally rising, one cluster, word or line after another.</summary>
    private sealed class FadeEffect : TextEffect
    {
        private readonly long _duration;
        private readonly long _stagger;
        private readonly Easing _easing;
        private readonly float _distance;
        private readonly TextEffectUnit _unit;

        public FadeEffect(Motion motion, TimeSpan stagger, float distance, TextEffectUnit unit)
        {
            if (motion.Duration.Ticks < 0)
                throw new ArgumentOutOfRangeException(nameof(motion), "The duration must not be negative."); // Not ThrowIf…: FUJU0206.
            if (stagger.Ticks < 0)
                throw new ArgumentOutOfRangeException(nameof(stagger), "Must not be negative.");
            if ((uint)unit > (uint)TextEffectUnit.Line)
                throw new ArgumentOutOfRangeException(nameof(unit), "Not a TextEffectUnit.");
            _duration = motion.Duration.Ticks;
            _easing = motion.Easing;
            _stagger = stagger.Ticks;
            _distance = distance;
            _unit = unit;
        }

        public override bool UsesWords => _unit == TextEffectUnit.Word;

        public override bool UsesLines => _unit == TextEffectUnit.Line;

        public override TimeSpan GetDuration(in TextEffectCounts counts) => new(_duration + (_stagger * Math.Max(0, counts.CountOf(_unit) - 1)));

        public override void Apply(in TextEffectContext context, ref TextEffectState state)
        {
            long elapsed = context.Elapsed.Ticks - (_stagger * context.IndexOf(_unit));
            float progress = _duration > 0 ? _easing.Evaluate((float)((double)elapsed / _duration)) : elapsed >= 0 ? 1 : 0;
            state.Opacity *= progress;
            if (_distance != 0)
                state.Translation = new Point(state.Translation.X, state.Translation.Y + (_distance * (1 - progress)));
        }
    }
}
