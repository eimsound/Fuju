using Fuju.Linux.Interop;
using Fuju.Linux.X11.Interop;

namespace Fuju.Linux.X11;

/// <summary>The pointer grab of light-dismissed popups (see <see cref="X11Window"/>'s popup part).</summary>
/// <remarks>
/// The grab is an XInput 2 grab of the master pointer (<c>XIGrabDevice</c>) on the topmost grabbing popup's window, with
/// owner events: a press over any window of this connection is reported to that window as without a grab, so the
/// application's own windows, popups and tooltips work as before; a press anywhere else is reported to the grab window
/// at a position outside it. Such a press (and its release) goes no further: it asks every grabbing popup to close, the
/// topmost first. The grab ends when its window is unmapped or destroyed (the server ends it), and passes to the popup
/// below when a nested one closes. Only button events are selected for the grab, so motion over other windows is not
/// reported. A drag started from a popup takes the pointer for itself (<see cref="X11DragDrop"/>), which ends this grab.
/// </remarks>
internal sealed unsafe partial class X11Display
{
    private PopupGrab? _popupGrab; // Created by the first light-dismissed popup, so that applications without one keep none of it.

    /// <summary>Grabs the pointer for a light-dismissed popup that has just been mapped.</summary>
    internal void GrabForPopup(X11Window popup) => (_popupGrab ??= new PopupGrab(this)).Add(popup);

    /// <summary>Whether <paramref name="popup"/> is one of the grabbing popups, for tests.</summary>
    internal bool IsGrabbingFor(X11Window popup) => _popupGrab is { } grab && grab.Contains(popup);

    private sealed class PopupGrab(X11Display display)
    {
        private readonly List<X11Window> _popups = [];

        public bool Contains(X11Window popup) => _popups.Contains(popup);

        public void Add(X11Window popup)
        {
            _popups.Add(popup);
            Grab(popup);
        }

        public void OnDestroyed(X11Window window)
        {
            int index = _popups.IndexOf(window);
            if (index < 0)
                return;
            _popups.RemoveAt(index);
            if (index != _popups.Count)
                return; // Not the topmost: the grab stays where it is.
            if (_popups.Count > 0)
                Grab(_popups[^1]);
            else if (XcbWindowing.InputXiUngrabDevice != null)
                XcbWindowing.InputXiUngrabDevice(display._connection, Xcb.TimeCurrentTime, Device); // Already over if the window went first.
        }

        /// <summary>
        /// Whether a button event reported to <paramref name="window"/> happened outside every window of the application
        /// (it came to a grabbing popup's window at a position outside it); a press then dismisses the grabbing popups.
        /// </summary>
        public bool TakesOutside(XiDeviceEvent* e, X11Window window)
        {
            if (_popups.Count == 0 || !_popups.Contains(window))
                return false;
            float x = e->EventX / 65536f, y = e->EventY / 65536f;
            PixelSize size = window.PixelSize;
            if (x >= 0 && y >= 0 && x < size.Width && y < size.Height)
                return false;
            if (e->EventType == XcbExt.XiButtonPress)
            {
                for (int i = _popups.Count - 1; i >= 0; i--)
                {
                    if (i < _popups.Count)
                        _popups[i].OnOutsidePress();
                }
            }
            return true;
        }

        private ushort Device => display.LastPressDevice != 0 ? display.LastPressDevice : (ushort)2; // 2: the virtual core pointer.

        private void Grab(X11Window popup)
        {
            if (!XcbWindowing.Load() || XcbWindowing.InputXiGrabDevice == null || XcbWindowing.InputXiGrabDeviceReply == null)
                return;
            uint mask = (1u << XcbExt.XiButtonPress) | (1u << XcbExt.XiButtonRelease);
            XcbGenericError* error = null;
            // Owner events on, no cursor of its own (the cursor of the window under the pointer stays), both devices
            // asynchronous. AlreadyGrabbed (another client holds the pointer) leaves the popup without a grab.
            XiGrabDeviceReply* reply = XcbWindowing.InputXiGrabDeviceReply(display._connection,
                XcbWindowing.InputXiGrabDevice(display._connection, popup.Id, Xcb.TimeCurrentTime, 0, Device, 1, 1, 1, 1, &mask), &error);
            Libc.free(reply);
            Libc.free(error);
        }
    }
}
