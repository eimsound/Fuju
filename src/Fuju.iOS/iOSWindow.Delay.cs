extern alias ios;

using ios::Foundation;
using Fuju.Platform;

namespace Fuju.iOS;

/// <summary>Delayed frames: <see cref="IPlatformWindow.RequestFrameAfter"/> with a one-shot timer.</summary>
/// <remarks>
/// An <c>NSTimer</c> in the main run loop's common modes, so it also fires while a scroll tracks a finger, replaced by
/// each later request. When it fires it asks for a frame (<see cref="RequestFrame"/>), whose timestamp is the display
/// link's target time, never earlier than the moment the timer fired. Until then the display link stays paused. The
/// timer goes when the window closes.
/// </remarks>
internal sealed partial class iOSWindow
{
    private NSTimer? _delayTimer;

    /// <inheritdoc/>
    public void RequestFrameAfter(TimeSpan delay)
    {
        if (_closed)
            return;
        StopDelayTimer();
        if (delay <= TimeSpan.Zero)
        {
            RequestFrame();
            return;
        }

        _delayTimer = NSTimer.CreateTimer(delay.TotalSeconds, false, _ =>
        {
            StopDelayTimer();
            RequestFrame();
        });
        NSRunLoop.Main.AddTimer(_delayTimer, NSRunLoopMode.Common);
    }

    private void StopDelayTimer()
    {
        if (_delayTimer is null)
            return;
        _delayTimer.Invalidate();
        _delayTimer.Dispose();
        _delayTimer = null;
    }
}
