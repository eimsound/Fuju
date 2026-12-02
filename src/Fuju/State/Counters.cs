namespace Fuju;

/// <summary>
/// Running totals of the work the core does, for tests and diagnostics: they let a test state that a
/// change touched exactly what it should have. Each is one integer increment where it is counted.
/// </summary>
internal static class Counters
{
    /// <summary>Computation runs.</summary>
    public static long ComputationRuns;

    /// <summary>Nodes constructed.</summary>
    public static long NodesCreated;

    /// <summary>Structural changes to children: insertions, removals and replacements of a child list.</summary>
    public static long TreeMutations;
}
