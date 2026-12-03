namespace Fuju;

/// <summary>
/// The children of a row, or of a line of a flow, that align by their first line of text (<see cref="Align.Baseline"/>),
/// gathered to find where each one goes. The group's top is at zero.
/// </summary>
/// <remarks>
/// The children with a line have their baselines on one line, as low as the deepest first baseline among them needs. A
/// child without one is centred on the middle of that line's letters, taking the child whose letters are tallest; the
/// shared baseline moves down as far as such a child needs to keep its top inside the group. Without any text the
/// children are centred on each other. Add every child first, then read where each goes.
/// </remarks>
internal struct BaselineGroup
{
    private float _baseline;
    private float _letters;
    private float _halfBox;

    /// <summary>Adds a child: its first line (<see cref="TextLine.None"/> for none) and its height.</summary>
    public void Add(TextLine line, float height)
    {
        if (line.IsNone)
        {
            _halfBox = MathF.Max(_halfBox, height / 2);
            return;
        }

        _baseline = MathF.Max(_baseline, line.Baseline);
        _letters = MathF.Max(_letters, line.LetterMiddle);
    }

    /// <summary>The shared baseline, down from the group's top.</summary>
    public readonly float Baseline => MathF.Max(_baseline, _letters + _halfBox);

    /// <summary>Where the top of a child added with this line and height goes, down from the group's top.</summary>
    public readonly float TopOf(TextLine line, float height) =>
        line.IsNone ? Baseline - _letters - (height / 2) : Baseline - line.Baseline;
}
