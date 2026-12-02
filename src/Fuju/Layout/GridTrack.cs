using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fuju;

/// <summary>How a grid track (a column or a row) gets its size.</summary>
public enum GridTrackKind : byte
{
    /// <summary>A fixed size in logical pixels.</summary>
    Fixed,

    /// <summary>Sized to the content of the children in it.</summary>
    Auto,

    /// <summary>A share of the space left by the other tracks, in proportion to its weight.</summary>
    Star,
}

/// <summary>
/// One column or row of a <see cref="GridLayout"/>, written in the typed track syntax:
/// <c>columns: [Auto, Star, 2 * Star, 120]</c> (with <c>using static Fuju.UI;</c>), where a number is a
/// fixed size, <see cref="Auto"/> sizes to content, <see cref="Star"/> takes a share of the rest and
/// <c>n * Star</c> takes <c>n</c> shares. <see cref="AtLeast"/> and <see cref="AtMost"/> limit any of
/// them: <c>Star.AtLeast(100)</c>, <c>Auto.AtMost(240)</c>.
/// </summary>
/// <remarks>
/// See <see cref="GridLayout"/> for how tracks are sized. A plain struct rather than a record struct;
/// see the note in Geometry.cs.
/// </remarks>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("{Kind} {Value} [{MinSize}, {MaxSize}]")]
public readonly struct GridTrack : IEquatable<GridTrack>
{
    private GridTrack(GridTrackKind kind, float value, float minSize, float maxSize)
    {
        Kind = kind;
        Value = value;
        MinSize = minSize;
        MaxSize = maxSize;
    }

    /// <summary>A track sized to its content.</summary>
    public static GridTrack Auto => new(GridTrackKind.Auto, 0, 0, float.PositiveInfinity);

    /// <summary>A track that takes one share of the space the other tracks leave.</summary>
    public static GridTrack Star => new(GridTrackKind.Star, 1, 0, float.PositiveInfinity);

    /// <summary>How the track gets its size.</summary>
    public GridTrackKind Kind { get; }

    /// <summary>The size of a fixed track, or the weight of a star track; zero for an auto track.</summary>
    public float Value { get; }

    /// <summary>The smallest size the track takes; zero unless set with <see cref="AtLeast"/>.</summary>
    public float MinSize { get; }

    /// <summary>The largest size the track takes; infinite unless set with <see cref="AtMost"/>.</summary>
    public float MaxSize { get; }

    /// <summary>A track of a fixed size.</summary>
    /// <param name="size">The size in logical pixels; not negative.</param>
    public static GridTrack Fixed(float size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        return new GridTrack(GridTrackKind.Fixed, size, 0, float.PositiveInfinity);
    }

    /// <summary>A star track with a weight.</summary>
    /// <param name="weight">The number of shares; positive.</param>
    public static GridTrack Stars(float weight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(weight);
        return new GridTrack(GridTrackKind.Star, weight, 0, float.PositiveInfinity);
    }

    /// <summary>The same track with a minimum size.</summary>
    public GridTrack AtLeast(float size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        return new GridTrack(Kind, Value, size, MathF.Max(size, MaxSize));
    }

    /// <summary>The same track with a maximum size.</summary>
    public GridTrack AtMost(float size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        return new GridTrack(Kind, Value, MathF.Min(MinSize, size), size);
    }

    /// <summary>A fixed track: <c>120</c> in a track list.</summary>
    public static implicit operator GridTrack(float size) => Fixed(size);

    /// <summary>A fixed track from a double-precision size: <c>120.5</c> in a track list.</summary>
    public static implicit operator GridTrack(double size) => Fixed((float)size);

    /// <summary>Multiplies a star track's weight (<c>2 * Star</c>) or a fixed track's size.</summary>
    /// <exception cref="InvalidOperationException">The track is <see cref="Auto"/>, which has nothing to multiply.</exception>
    public static GridTrack operator *(float factor, GridTrack track)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(factor);
        if (track.Kind == GridTrackKind.Auto)
            throw new InvalidOperationException("An Auto track cannot be multiplied; only Star weights and fixed sizes can.");
        return new GridTrack(track.Kind, track.Value * factor, track.MinSize, track.MaxSize);
    }

    /// <inheritdoc cref="op_Multiply(float, GridTrack)"/>
    public static GridTrack operator *(GridTrack track, float factor) => factor * track;

    /// <inheritdoc/>
    public bool Equals(GridTrack other) =>
        Kind == other.Kind && Value.Equals(other.Value) && MinSize.Equals(other.MinSize) && MaxSize.Equals(other.MaxSize);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is GridTrack other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, Value, MinSize, MaxSize);

    /// <summary>Whether two tracks are equal.</summary>
    public static bool operator ==(GridTrack left, GridTrack right) => left.Equals(right);

    /// <summary>Whether two tracks differ.</summary>
    public static bool operator !=(GridTrack left, GridTrack right) => !left.Equals(right);
}
