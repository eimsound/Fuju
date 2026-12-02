using Fuju.Platform;

namespace Fuju.Testing;

public sealed partial class UITest
{
    /// <summary>
    /// How much of a system material the platform draws behind popups (<see cref="TestOptions.MaterialSupport"/>, none by
    /// default); setting it tells every window, as turning the system's transparency effects off or on does, and runs
    /// until idle.
    /// </summary>
    public MaterialSupport MaterialSupport
    {
        get => Platform.MaterialSupport;
        set
        {
            ThrowIfDisposed();
            Platform.MaterialSupport = value;
            RunUntilIdle();
        }
    }

    /// <summary>
    /// The material the platform was last asked to show behind an open popup's content: which material, behind which
    /// rounded rectangle of the popup's surface, at which opacity. Default (a solid backdrop) when the
    /// popup asked for none or the platform offers none.
    /// </summary>
    /// <param name="popup">An open popup (a flyout's, menu's, drop-down's or tooltip's <c>Popup</c>).</param>
    /// <exception cref="UITestException">The popup is not open.</exception>
    public MaterialRequest MaterialOf(PopupNode popup)
    {
        ArgumentNullException.ThrowIfNull(popup);
        ThrowIfDisposed();
        if (popup.Popup is { } host)
        {
            foreach (TestWindow window in Platform.Windows)
            {
                if (ReferenceEquals(window.Events, host) && !window.IsClosed)
                    return window.Material;
            }
        }

        throw new UITestException("The popup is not open.");
    }

    /// <summary>
    /// Delivers a frame to each open popup that asks for one (one round). A popup already framed at this time whose only
    /// reason is a running animation is held back when <paramref name="quiet"/>: animations wait for <see cref="AdvanceTime"/>.
    /// Returns whether any was framed.
    /// </summary>
    private bool FramePopups(ref List<TestWindow>? framedAtNow, bool quiet, ref int frames)
    {
        bool framed = false;
        List<TestWindow> windows = Platform.Windows;
        for (int i = 0; i < windows.Count; i++)
        {
            if (windows[i] is not TestPopup popup || popup.IsClosed || !popup.FramePending)
                continue;
            if (quiet && framedAtNow is not null && framedAtNow.Contains(popup) && popup.Events is WindowHost { Clock.IsRunning: true })
                continue;
            if (++frames > 1000)
                throw new UITestException("A popup kept asking for frames without anything changing.");
            popup.FrameAtSameTime();
            (framedAtNow ??= []).Add(popup);
            framed = true;
        }

        return framed;
    }

    /// <summary>Moves the open popups' clocks with the window's.</summary>
    private void AdvancePopups(TimeSpan step)
    {
        List<TestWindow> windows = Platform.Windows;
        for (int i = 0; i < windows.Count; i++)
        {
            if (windows[i] is TestPopup { IsClosed: false } popup)
            {
                popup.AdvanceNow(step);
                popup.PromoteDueFrame();
            }
        }
    }
}
