namespace Fuju.Typography.Unicode;

/// <summary>How the base direction of a paragraph is chosen (UAX #9, rules P2 and P3, or a higher-level protocol).</summary>
public enum BidiParagraphDirection : byte
{
    /// <summary>From the first strong character outside isolates; left-to-right if there is none.</summary>
    Auto = 0,

    /// <summary>Left-to-right: paragraph embedding level 0.</summary>
    LeftToRight = 1,

    /// <summary>Right-to-left: paragraph embedding level 1.</summary>
    RightToLeft = 2,
}

/// <summary>The result of resolving one paragraph.</summary>
public readonly struct BidiParagraph : IEquatable<BidiParagraph>
{
    /// <summary>Creates a paragraph result.</summary>
    /// <param name="Length">The number of UTF-16 code units of the paragraph, including its paragraph separator.</param>
    /// <param name="Level">The paragraph embedding level: 0 for left-to-right, 1 for right-to-left.</param>
    public BidiParagraph(int Length, byte Level)
    {
        this.Length = Length;
        this.Level = Level;
    }

    /// <summary>The number of UTF-16 code units of the paragraph, including its paragraph separator if it has one.</summary>
    public int Length { get; init; }

    /// <summary>The paragraph embedding level: 0 for left-to-right, 1 for right-to-left.</summary>
    public byte Level { get; init; }

    /// <inheritdoc/>
    public bool Equals(BidiParagraph other) => Length == other.Length && Level == other.Level;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BidiParagraph other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Length, Level);

    /// <summary>Whether two results are equal.</summary>
    public static bool operator ==(BidiParagraph left, BidiParagraph right) => left.Equals(right);

    /// <summary>Whether two results differ.</summary>
    public static bool operator !=(BidiParagraph left, BidiParagraph right) => !left.Equals(right);
}

/// <summary>A run of one embedding level on a line, in visual order.</summary>
public readonly struct BidiRun : IEquatable<BidiRun>
{
    /// <summary>Creates a run.</summary>
    /// <param name="Start">The UTF-16 index of the run's first code unit in the line, in logical order.</param>
    /// <param name="Length">The number of UTF-16 code units of the run.</param>
    /// <param name="Level">The embedding level; odd levels are right-to-left.</param>
    public BidiRun(int Start, int Length, byte Level)
    {
        this.Start = Start;
        this.Length = Length;
        this.Level = Level;
    }

    /// <summary>The UTF-16 index of the run's first code unit in the line, in logical order.</summary>
    public int Start { get; init; }

    /// <summary>The number of UTF-16 code units of the run.</summary>
    public int Length { get; init; }

    /// <summary>The embedding level; odd levels are right-to-left.</summary>
    public byte Level { get; init; }

    /// <summary>Whether the run is displayed right-to-left: its characters are laid out from its end to its start.</summary>
    public bool IsRightToLeft => (Level & 1) != 0;

    /// <inheritdoc/>
    public bool Equals(BidiRun other) => Start == other.Start && Length == other.Length && Level == other.Level;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BidiRun other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Start, Length, Level);

    /// <summary>Whether two runs are equal.</summary>
    public static bool operator ==(BidiRun left, BidiRun right) => left.Equals(right);

    /// <summary>Whether two runs differ.</summary>
    public static bool operator !=(BidiRun left, BidiRun right) => !left.Equals(right);
}
