using Android.Content;
using Android.Content.Res;

namespace Fuju.Android;

/// <summary>
/// The system's memory warnings on Android, for <see cref="Platform.IPlatform.ObserveMemoryPressure"/>: callbacks
/// registered with the application's context, so they arrive whichever activity runs, or none.
/// </summary>
/// <remarks>
/// <c>onLowMemory</c> and <c>onTrimMemory</c> at <c>TRIM_MEMORY_COMPLETE</c> or <c>TRIM_MEMORY_RUNNING_CRITICAL</c>
/// are critical: the process is next to be ended. <c>TRIM_MEMORY_BACKGROUND</c> and <c>TRIM_MEMORY_MODERATE</c> (the
/// process is cached and could be ended), and the running levels below critical, which systems before Android 14 send,
/// are warnings. <c>TRIM_MEMORY_UI_HIDDEN</c> only says that the user interface left the screen, which the activities'
/// stops already report, and is not passed on.
/// </remarks>
internal sealed class AndroidMemory : Java.Lang.Object, IComponentCallbacks2
{
    private static AndroidMemory? s_callbacks;
    private Action<bool>? _warned;

    /// <summary>Starts (or, with <see langword="null"/>, stops) reporting warnings. Main thread only.</summary>
    internal static void Observe(Action<bool>? warned)
    {
        Context context = global::Android.App.Application.Context;
        if (warned is not null && s_callbacks is null)
        {
            s_callbacks = new AndroidMemory();
            context.RegisterComponentCallbacks(s_callbacks);
        }
        else if (warned is null && s_callbacks is not null)
        {
            context.UnregisterComponentCallbacks(s_callbacks);
            s_callbacks.Dispose();
            s_callbacks = null;
        }

        if (s_callbacks is not null)
            s_callbacks._warned = warned;
    }

    /// <summary>Whether a shortage at <paramref name="level"/> is reported, and whether it is critical.</summary>
    internal static bool Classify(TrimMemory level, out bool critical)
    {
#pragma warning disable CA1422 // The running levels are deprecated from API 34, which no longer sends them; earlier systems do.
        critical = level is TrimMemory.Complete or TrimMemory.RunningCritical;
        return level is not TrimMemory.UiHidden && (critical || level is TrimMemory.Background or TrimMemory.Moderate or TrimMemory.RunningLow or TrimMemory.RunningModerate);
#pragma warning restore CA1422
    }

    public void OnTrimMemory(TrimMemory level)
    {
        if (Classify(level, out bool critical))
            _warned?.Invoke(critical);
    }

    public void OnLowMemory() => _warned?.Invoke(true);

    public void OnConfigurationChanged(Configuration newConfig)
    {
    }
}
