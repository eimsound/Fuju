namespace Fuju;

/// <summary>
/// Compares lengths that were reached by different sums. What a container adds up from its children's sizes, and what is
/// left of its own size once padding and gaps are taken off, differ in the last bits of a float where they are the same length.
/// </summary>
internal static class Fit
{
    /// <summary>How far apart two lengths about this large may be and still count as the same: float error, and nothing that shows.</summary>
    public static float Slack(float value) => float.IsFinite(value) ? (1f / 1024) + (MathF.Abs(value) * (1f / (1 << 20))) : 0;

    /// <summary>Whether something needs more than there is, float error allowed for.</summary>
    public static bool Exceeds(float needed, float available) => needed > available + Slack(available);
}
