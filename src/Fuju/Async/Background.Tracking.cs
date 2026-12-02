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

    private static List<Pending>? s_pending;

    /// <summary>
    /// The number of operations started with <c>Run</c> on the UI thread whose results have not been handed back
    /// to the UI thread yet and whose scope is still alive: work an <c>await</c> on the UI thread is still waiting
    /// for. Read it on the UI thread.
    /// </summary>
    /// <remarks>
    /// Counted only while the runtime switch <see cref="TrackingSwitch"/> is on, which Fuju.Testing does so that a
    /// test can run a component's work to quiescence; always zero otherwise. It is a testing surface: an
    /// application has no use for it, and in a published application the counting is compiled out.
    /// </remarks>
    public static int PendingCount
    {
        get
        {
            if (!IsTracked || s_pending is not { } pending)
                return 0;
            pending.RemoveAll(static p => p.Completion.IsCompleted || p.Scope is { IsDisposed: true });
            return pending.Count;
        }
    }

    [FeatureSwitchDefinition(TrackingSwitch)]
    private static bool IsTracked => AppContext.TryGetSwitch(TrackingSwitch, out bool on) && on;

    private static void Track(Task completion, Scope? scope)
    {
        List<Pending> pending = s_pending ??= [];
        // Finished work is dropped as new work arrives, so that the list does not keep scopes alive.
        pending.RemoveAll(static p => p.Completion.IsCompleted || p.Scope is { IsDisposed: true });
        pending.Add(new Pending(completion, scope));
    }

    private readonly struct Pending(Task completion, Scope? scope)
    {
        public readonly Task Completion = completion;
        public readonly Scope? Scope = scope;
    }
}
