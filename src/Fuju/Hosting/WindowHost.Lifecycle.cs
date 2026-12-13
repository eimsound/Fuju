using Fuju.Platform;

namespace Fuju;

/// <summary>Whether the user can see the window, and what the window stops doing while the user cannot; see <see cref="AppWindow.IsOnScreen"/>.</summary>
/// <remarks>
/// <para>
/// A window is on the screen while it is open, not hidden by the application, not minimised, and not occluded as the
/// platform reports it (<see cref="IPlatformWindow.IsOccluded"/>). Off the screen it draws nothing: a frame it asks for
/// waits until it comes back, so its animations, the caret's blinking and other timed frames stop costing anything; the
/// application's state goes on changing, and the effects that follow it run from the platform's queue instead of a
/// frame. Animations are timed by the frames' clock, so one that was running is where its time has taken it when the
/// window comes back (a transition has ended).
/// </para>
/// <para>
/// Popups follow their platform: a platform closes them where the window is minimised, and draws those it keeps.
/// </para>
/// </remarks>
public sealed partial class WindowHost
{
    private bool _occluded;
    private bool _minimized;
    private bool _onScreen;
    private bool _frameWaiting; // A frame was asked for while the window was off the screen.
    private bool _flushPosted;
    private Action? _postedFlush;
    private LifecycleMonitor? _lifecycle;

    /// <summary>Whether the user can see the window now; see <see cref="AppWindow.IsOnScreen"/>.</summary>
    internal bool IsOnScreen => _onScreen;

    /// <summary>Whether a window the platform has just created will be on the screen, before it is attached.</summary>
    internal static bool StartsOnScreen(IPlatformWindow window, bool hidden) =>
        !hidden && window.State != WindowState.Minimized && !window.IsOccluded;

    /// <summary>
    /// The window opened: it takes part in the application's lifecycle on its platform. A popup does not: it counts
    /// through its owner, which keeps the focus while it is open.
    /// </summary>
    private void StartLifecycle(IPlatformWindow window)
    {
        _occluded = window.IsOccluded;
        _minimized = window.State == WindowState.Minimized;
        _onScreen = !_hidden && !_minimized && !_occluded;
        _lifecycle = LifecycleMonitor.For(_platform);
        _lifecycle.Add(this);
    }

    /// <summary>The window closed: it no longer counts in its platform's lifecycle.</summary>
    private void EndLifecycle()
    {
        _onScreen = false;
        _frameWaiting = false;
        _lifecycle?.Remove(this);
        _lifecycle = null;
    }

    /// <inheritdoc/>
    public void OnOcclusionChanged(bool occluded)
    {
        if (_closed || occluded == _occluded)
            return;
        _occluded = occluded;
        UpdateOnScreen();
    }

    /// <summary>The platform reported a change of state: a minimised window is off the screen.</summary>
    private void OnMinimizedChanged(WindowState state)
    {
        bool minimized = state == WindowState.Minimized;
        if (minimized == _minimized)
            return;
        _minimized = minimized;
        UpdateOnScreen();
    }

    /// <summary>Works out again whether the window is on the screen, and tells whoever follows it.</summary>
    private void UpdateOnScreen()
    {
        bool onScreen = !_closed && !_hidden && !_minimized && !_occluded;
        if (onScreen == _onScreen)
            return;
        _onScreen = onScreen;
        _extensions?.Control?.OnScreenChanged(onScreen);
        if (onScreen && _frameWaiting)
        {
            _frameWaiting = false;
            RequestFrame();
        }

        _lifecycle?.Update();
        if (!onScreen && !_inFrame)
            Reactive.Flush(); // Whatever follows the window lets go before the system's notice returns.
    }

    /// <summary>
    /// A frame asked for while the window is off the screen: it waits until the window comes back, and the effects the
    /// application's state has meanwhile run from the platform's queue. Whether the frame waits.
    /// </summary>
    private bool HoldFrame()
    {
        if (_onScreen || Owner is not null)
            return false;
        _frameWaiting = true;
        if (Reactive.HasPendingWork)
            PostFlush();
        return true;
    }

    /// <summary>Runs the application's pending effects from the platform's queue, once per wake.</summary>
    private void PostFlush()
    {
        if (_flushPosted)
            return;
        _flushPosted = true;
        _platform.Post(_postedFlush ??= () =>
        {
            _flushPosted = false;
            if (!_closed)
                Reactive.Flush();
        });
    }
}
