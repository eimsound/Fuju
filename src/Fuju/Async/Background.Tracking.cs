using System.Diagnostics.CodeAnalysis;

namespace Fuju;

public static partial class Background
{
    /// <summary>The runtime switch that turns on <see cref="PendingCount"/>.</summary>
    /// <remarks>
    /// Fuju.Testing turns it on in test projects; the Fuju package's build file turns it off in every other
    /// executable with <c>Trim="true"</c>, so that trimming and Native AOT remove the counting code.
    /// </remarks>
    public const string TrackingSwitch = "Fuju.Background.TrackPending";

    /// <summary>
    /// The number of operations started with <c>Run</c> on the UI thread whose results have not been handed back
    /// to the UI thread yet. This includes work finishing after its caller unmounted. Read it on the UI thread.
    /// </summary>
    /// <remarks>
    /// Counted only while the runtime switch <see cref="TrackingSwitch"/> is on, which Fuju.Testing does so that a
    /// test can run a component's work to quiescence; always zero otherwise. It is a testing surface: an
    /// application has no use for it, and in a published application the counting is compiled out.
    /// </remarks>
    public static int PendingCount => IsTracked ? UIDispatcher.Current?.PendingBackground ?? 0 : 0;

    [FeatureSwitchDefinition(TrackingSwitch)]
    private static bool IsTracked => AppContext.TryGetSwitch(TrackingSwitch, out bool on) && on;
}
