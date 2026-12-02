namespace Fuju.Linux.Wayland;

/// <summary>The seat's popup grab: the grabbing popups of this client, the first taken first.</summary>
/// <remarks>
/// xdg-shell allows a grabbing popup only on a toplevel while no popup grabs, or on the topmost grabbing popup (an
/// <c>invalid_grab</c> protocol error otherwise, which ends the connection), and grabbing popups must be destroyed
/// topmost first, which closing children before their owners already ensures. <see cref="WaylandWindow"/>'s popup part
/// asks <see cref="CanGrabOn"/> before it grabs.
/// </remarks>
internal sealed partial class WaylandSeat
{
    private List<WaylandWindow>? _grabbingPopups;

    /// <summary>The topmost grabbing popup of this client on the seat, or null.</summary>
    public WaylandWindow? TopmostGrab => _grabbingPopups is { Count: > 0 } popups ? popups[^1] : null;

    /// <summary>
    /// Whether a popup of <paramref name="owner"/> may grab now: there is a press to name, the window at the
    /// root of the owner's chain has the keyboard focus (a serial older than a press elsewhere would be refused, and the
    /// popup dismissed at once), and the owner is a window while nothing grabs, or the topmost grabbing popup.
    /// </summary>
    public bool CanGrabOn(WaylandWindow owner)
    {
        if (GrabSerial == 0 || KeyboardWindow is null || KeyboardWindow != owner.FocusRoot)
            return false;
        WaylandWindow? topmost = TopmostGrab;
        return topmost is null ? !owner.IsPopup : topmost == owner;
    }

    /// <summary>A popup took the grab.</summary>
    public void OnPopupGrabbed(WaylandWindow popup) => (_grabbingPopups ??= []).Add(popup);

    /// <summary>A grabbing popup is being destroyed.</summary>
    public void OnPopupUngrabbed(WaylandWindow popup) => _grabbingPopups?.Remove(popup);
}
