namespace Fuju.Typography;

/// <summary>
/// Which side of an index a caret belongs to where one index is two places on the screen: the end of a wrapped line
/// and the start of the next.
/// </summary>
public enum TextAffinity : byte
{
    /// <summary>With the character after the index: at a wrap, the start of the next line. The default.</summary>
    Downstream,

    /// <summary>With the character before the index: at a wrap, the end of the earlier line.</summary>
    Upstream,
}

/// <summary>
/// A caret's place in a laid-out text: an index in whole-text UTF-16 code units, and the side it belongs to at a wrap
/// (<see cref="TextAffinity"/>), as <c>NSTextSelection</c>'s affinity and Flutter's <c>TextPosition</c> carry it.
/// </summary>
/// <param name="index">The index, from 0 to the text's length.</param>
/// <param name="affinity">The side it belongs to at a wrap.</param>
public readonly struct TextPosition(int index, TextAffinity affinity = TextAffinity.Downstream) : IEquatable<TextPosition>
{
    /// <summary>The index, in whole-text UTF-16 code units.</summary>
    public int Index { get; } = index;

    /// <summary>The side the position belongs to where its index ends one line and starts the next.</summary>
    public TextAffinity Affinity { get; } = affinity;

    /// <summary>Whether the position belongs with the character before it (<see cref="TextAffinity.Upstream"/>).</summary>
    public bool IsUpstream => Affinity == TextAffinity.Upstream;

    /// <inheritdoc/>
    public bool Equals(TextPosition other) => Index == other.Index && Affinity == other.Affinity;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextPosition other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (Index * 2) + (int)Affinity;

    /// <inheritdoc/>
    public override string ToString() => IsUpstream ? $"{Index} (upstream)" : Index.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Whether two positions are the same index on the same side.</summary>
    public static bool operator ==(TextPosition left, TextPosition right) => left.Equals(right);

    /// <summary>Whether two positions differ in index or side.</summary>
    public static bool operator !=(TextPosition left, TextPosition right) => !left.Equals(right);
}
