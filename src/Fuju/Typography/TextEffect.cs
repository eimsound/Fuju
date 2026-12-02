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
    /// How long after the reveal every cluster of a range of <paramref name="count"/> clusters has reached its final
    /// look: opacity 1, no translation, scale 1 and its own colour. The range is dropped then.
    /// </summary>
    /// <param name="count">The number of clusters in the range.</param>
    public abstract TimeSpan GetDuration(int count);

    /// <summary>The look of one cluster at a moment of its range's effect.</summary>
    /// <param name="context">The time since the reveal, the cluster's place in its range, its size and colour.</param>
    /// <param name="state">Arrives as the final look (see <see cref="TextEffectState(Color)"/>); set what the effect changes.</param>
    public abstract void Apply(in TextEffectContext context, ref TextEffectState state);
}

/// <summary>What a <see cref="TextEffect"/> knows of one grapheme cluster at one moment.</summary>
public readonly struct TextEffectContext : IEquatable<TextEffectContext>
{
    private readonly long _elapsed;

    /// <summary>Creates a context.</summary>
    /// <param name="Elapsed">The time since the range was revealed; zero before.</param>
    /// <param name="Index">The cluster's position in its range, from 0, in logical (reading) order.</param>
    /// <param name="Count">The number of clusters in the range.</param>
    /// <param name="FontSize">The cluster's font size, in logical pixels.</param>
    /// <param name="Color">The cluster's text colour, resolved.</param>
    /// <param name="IsRightToLeft">Whether the cluster is in a right-to-left run.</param>
    public TextEffectContext(TimeSpan Elapsed, int Index, int Count, float FontSize, Color Color, bool IsRightToLeft)
    {
        _elapsed = Elapsed.Ticks;
        this.Index = Index;
        this.Count = Count;
        this.FontSize = FontSize;
        this.Color = Color;
        this.IsRightToLeft = IsRightToLeft;
    }

    /// <summary>The time since the range was revealed; zero before the reveal (during a delay).</summary>
    public TimeSpan Elapsed => new(_elapsed);

    /// <summary>The cluster's position in its range, from 0, in logical (reading) order whatever the direction.</summary>
    public int Index { get; }

    /// <summary>The number of clusters in the range.</summary>
    public int Count { get; }

    /// <summary>The cluster's font size, in logical pixels.</summary>
    public float FontSize { get; }

    /// <summary>The cluster's text colour, resolved: the colour its final look has.</summary>
    public Color Color { get; }

    /// <summary>Whether the cluster is in a right-to-left run.</summary>
    public bool IsRightToLeft { get; }

    /// <inheritdoc/>
    public bool Equals(TextEffectContext other) =>
        _elapsed == other._elapsed && Index == other.Index && Count == other.Count && FontSize.Equals(other.FontSize) &&
        Color == other.Color && IsRightToLeft == other.IsRightToLeft;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextEffectContext other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_elapsed, Index, Count, FontSize, Color, IsRightToLeft);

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
    /// Each cluster fades in from transparent over <paramref name="motion"/>, the next one <paramref name="stagger"/>
    /// after it in reading order.
    /// </summary>
    /// <param name="motion">Each cluster's fade: its duration and curve.</param>
    /// <param name="stagger">How long after a cluster the next one starts; zero fades the range at once.</param>
    /// <exception cref="ArgumentOutOfRangeException">A duration is negative.</exception>
    public static TextEffect Fade(Motion motion, TimeSpan stagger = default) => new FadeEffect(motion, stagger, 0);

    /// <summary>
    /// Each cluster fades in from transparent and rises into place from <paramref name="distance"/> below it over
    /// <paramref name="motion"/>, the next one <paramref name="stagger"/> after it in reading order.
    /// </summary>
    /// <param name="motion">Each cluster's fade and rise: its duration and curve.</param>
    /// <param name="distance">How far below its place a cluster starts, in logical pixels; negative starts above.</param>
    /// <param name="stagger">How long after a cluster the next one starts; zero moves the range at once.</param>
    /// <exception cref="ArgumentOutOfRangeException">A duration is negative.</exception>
    public static TextEffect FadeAndRise(Motion motion, float distance, TimeSpan stagger = default) => new FadeEffect(motion, stagger, distance);

    /// <summary>Fades clusters in, optionally rising, one after another.</summary>
    private sealed class FadeEffect : TextEffect
    {
        private readonly long _duration;
        private readonly long _stagger;
        private readonly Easing _easing;
        private readonly float _distance;

        public FadeEffect(Motion motion, TimeSpan stagger, float distance)
        {
            if (motion.Duration.Ticks < 0)
                throw new ArgumentOutOfRangeException(nameof(motion), "The duration must not be negative."); // Not ThrowIf…: FUJU0206.
            if (stagger.Ticks < 0)
                throw new ArgumentOutOfRangeException(nameof(stagger), "Must not be negative.");
            _duration = motion.Duration.Ticks;
            _easing = motion.Easing;
            _stagger = stagger.Ticks;
            _distance = distance;
        }

        public override TimeSpan GetDuration(int count) => new(_duration + (_stagger * Math.Max(0, count - 1)));

        public override void Apply(in TextEffectContext context, ref TextEffectState state)
        {
            long elapsed = context.Elapsed.Ticks - (_stagger * context.Index);
            float progress = _duration > 0 ? _easing.Evaluate((float)((double)elapsed / _duration)) : elapsed >= 0 ? 1 : 0;
            state.Opacity *= progress;
            if (_distance != 0)
                state.Translation = new Point(state.Translation.X, state.Translation.Y + (_distance * (1 - progress)));
        }
    }
}
