using Fuju.Input;
using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>What <see cref="TouchpadGestures"/> makes of a touchpad's fingers.</summary>
internal interface ITouchpadGestureSink
{
    /// <summary>
    /// A step of a pan or of its inertia: how far the content moved, in pixels, to the right and down (the opposite of
    /// how far the view scrolls).
    /// </summary>
    void OnTouchpadPan(float dx, float dy, ScrollPhase phase, bool momentum);

    /// <summary>A step of a pinch, with its scale since it started.</summary>
    void OnTouchpadPinch(PinchPhase phase, float scale);
}

/// <summary>
/// Turns what DirectManipulation reports of a precision touchpad's contacts, a viewport's status and its content's
/// transform, into a scroll gesture with its phases and momentum, or a pinch. No system call is made here.
/// </summary>
/// <remarks>
/// <para>
/// The rules are Chromium's (Source: content/browser/renderer_host/direct_manipulation_event_handler_win.cc), which
/// Firefox's widget/windows/DirectManipulationOwner.cpp follows too:
/// </para>
/// <para>
/// A sequence is a pan or a pinch, never both: while the scale stays 1 the translation pans, and once it leaves 1 the
/// sequence is a pinch to its end, whose translation is noise ("DirectManipulation will send xy transform move to
/// down-right which is noise when pinch zoom"). A pinch may begin with some panning, which then ends.
/// </para>
/// <para>
/// A viewport that goes from running to inertia while panning carries the pan on as momentum: the pan ends and the
/// momentum begins (Firefox: "Send a pan end event before momentum events"), as the events of a macOS trackpad do.
/// Running again after inertia is a new sequence. Ready ends whatever was in progress, and the viewport's transform is
/// then set back to nothing (<see cref="StatusChanged"/> says so), which reports a running and a ready of its own that
/// find nothing to end.
/// </para>
/// </remarks>
internal sealed class TouchpadGestures(ITouchpadGestureSink sink)
{
    private enum Gesture : byte
    {
        None,
        Pan,
        Momentum,
        Pinch,
    }

    private Gesture _gesture;
    private float _scale = 1;
    private float _x, _y;
    private bool _panBegun; // A pan begins with its first step.
    private float _pinchBase = 1;
    private float _pinchScale = 1;
    private int _status;

    /// <summary>Whether the viewport is moving its content, so that it must be asked for updates every frame.</summary>
    public bool IsMoving => _status is DirectManipulation.StatusRunning or DirectManipulation.StatusInertia;

    /// <summary>
    /// The viewport's status changed. Returns whether its content's transform is to be set back to nothing now
    /// (<c>ZoomToRect</c> to the viewport's own rectangle): it had moved, and the sequence is over.
    /// </summary>
    public bool StatusChanged(int current, int previous)
    {
        if (current == previous)
            return false;
        _status = current;
        if (current == DirectManipulation.StatusInertia)
        {
            // Source: Chromium, "Fling must lead by Scroll": inertia after a pinch stays with the pinch.
            if (previous == DirectManipulation.StatusRunning && _gesture == Gesture.Pan)
                Become(Gesture.Momentum);
            return false;
        }

        if (current == DirectManipulation.StatusRunning)
        {
            if (previous == DirectManipulation.StatusInertia)
                Become(Gesture.None); // Fingers back on the touchpad during the inertia: a new sequence.
            return false;
        }

        if (current != DirectManipulation.StatusReady)
            return false;

        // Before the reset is asked for: what it reports finds the transform already at nothing.
        bool moved = _scale != 1 || _x != 0 || _y != 0;
        _scale = 1;
        _x = _y = 0;
        Become(Gesture.None);
        return moved;
    }

    /// <summary>The content's transform changed: its scale and its translation in pixels.</summary>
    public void ContentUpdated(float scale, float x, float y)
    {
        if (scale == 0)
            return; // Source: Chromium, "Ignore if Windows pass scale=0 to us."
        if (Near(scale, _scale) && x == _x && y == _y)
            return;
        if (!Near(scale, 1))
            Become(Gesture.Pinch);
        else if (_gesture == Gesture.None)
            Become(Gesture.Pan);

        float dx = x - _x;
        float dy = y - _y;
        _scale = scale;
        _x = x;
        _y = y;
        switch (_gesture)
        {
            case Gesture.Pan:
                sink.OnTouchpadPan(dx, dy, _panBegun ? ScrollPhase.Changed : ScrollPhase.Began, momentum: false);
                _panBegun = true;
                break;
            case Gesture.Momentum:
                sink.OnTouchpadPan(dx, dy, ScrollPhase.Changed, momentum: true);
                break;
            case Gesture.Pinch:
                _pinchScale = scale / _pinchBase;
                sink.OnTouchpadPinch(PinchPhase.Changed, _pinchScale);
                break;
        }
    }

    private void Become(Gesture next)
    {
        Gesture previous = _gesture;
        if (next == previous)
            return;
        _gesture = next;
        switch (previous)
        {
            case Gesture.Pan:
                if (_panBegun)
                    sink.OnTouchpadPan(0, 0, ScrollPhase.Ended, momentum: false);
                break;
            case Gesture.Momentum:
                sink.OnTouchpadPan(0, 0, ScrollPhase.Ended, momentum: true);
                break;
            case Gesture.Pinch:
                sink.OnTouchpadPinch(PinchPhase.Ended, _pinchScale);
                break;
        }

        bool panned = _panBegun;
        _panBegun = false;
        switch (next)
        {
            case Gesture.Momentum:
                if (panned)
                    sink.OnTouchpadPan(0, 0, ScrollPhase.Began, momentum: true);
                else
                    _gesture = Gesture.None; // Nothing was panned for the inertia to carry on.
                break;
            case Gesture.Pinch:
                _pinchBase = _scale; // 1, or the hair off it the pan before the pinch was let have.
                _pinchScale = 1;
                sink.OnTouchpadPinch(PinchPhase.Started, 1);
                break;
        }
    }

    // Source: Chromium's FloatEquals in direct_manipulation_event_handler_win.cc.
    private static bool Near(float a, float b) =>
        MathF.Abs(a - b) < 0.00001f * MathF.Max(MathF.Max(MathF.Abs(a), MathF.Abs(b)), 0.00001f);
}
