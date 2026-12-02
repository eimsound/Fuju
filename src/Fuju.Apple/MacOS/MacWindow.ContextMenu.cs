using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>The system's context menu over the window: an <c>NSMenu</c> popped up in the content view.</summary>
internal sealed unsafe partial class MacWindow : IPlatformContextMenu
{
    private static class ContextMenuSel
    {
        internal static readonly nint AddLocalMonitor = ObjC.Sel("addLocalMonitorForEventsMatchingMask:handler:"u8);
        internal static readonly nint RemoveMonitor = ObjC.Sel("removeMonitor:"u8);
        internal static readonly nint ConvertRectFromScreen = ObjC.Sel("convertRectFromScreen:"u8);
    }

    private MenuPointerResync? _menuPointerResync;

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The menu is built during the call and popped up from a posted action
    /// (<c>popUpMenuPositioningItem:atLocation:inView:</c>, at the point of the flipped view; in a right-to-left
    /// direction the menu and its submenus are laid out from right to left),
    /// so that its tracking loop does not run inside the pointer or key callback that asked for it. Frames, posted
    /// work and timers keep running while it is open. When it has closed, the window reports a
    /// <see cref="PointerEventKind.Cancel"/>, because the menu took the release of the press that opened it.
    /// </para>
    /// <para>
    /// After the menu has closed, the moves over the window's popups are taken over for a time
    /// (<see cref="MenuPointerResync"/>), so that a popup that opens under the pointer as the menu closes (a drawn menu
    /// opened by the click that closed the system menu) has them from the first one on, whichever window AppKit gives
    /// them to.
    /// </para>
    /// </remarks>
    public bool ShowContextMenu(MenuEntry[] items, Point position, LayoutDirection direction, Action<MenuEntry> invoke)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(invoke);
        if (_closed)
            return false;
        var menu = new MacMenu(invoke);
        nint nsMenu;
        using (ObjC.AutoreleasePool())
            nsMenu = menu.Build(string.Empty, items, direction == LayoutDirection.RightToLeft);
        MainThreadQueue.Post(() => PopUpContextMenu(menu, nsMenu, position));
        return true;
    }

    private void PopUpContextMenu(MacMenu menu, nint nsMenu, Point position)
    {
        _menuPointerResync?.Stop(); // The menu's tracking loop has the pointer.
        try
        {
            if (!_closed)
            {
                using (ObjC.AutoreleasePool())
                    Msg.Bool(nsMenu, MacMenu.Sel.PopUpMenuPositioningItem, 0, new CGPoint(position.X, position.Y), _view);
            }
        }
        finally
        {
            ObjC.Release(nsMenu);
            menu.Dispose();
        }

        if (_closed)
            return;
        _events.OnPointer(new PointerEvent(PointerEventKind.Cancel, position, PointerButton.Primary));
        if (!_closed)
            (_menuPointerResync ??= new MenuPointerResync(this)).Start();
    }

    /// <summary>Reports a move to <paramref name="screen"/> (global points, bottom-left origin) or a leave, as the view would.</summary>
    private void ReportPointerFromScreen(PointerEventKind kind, CGPoint screen, KeyModifiers modifiers)
    {
        if (_closed)
            return;
        Point at = default;
        if (kind == PointerEventKind.Move)
        {
            CGPoint inWindow = Msg.Rect(_window, ContextMenuSel.ConvertRectFromScreen, new CGRect(screen.X, screen.Y, 0, 0)).Origin;
            CGPoint inView = Msg.Point(_view, AppKit.Sel.ConvertPointFromView, inWindow, 0);
            at = new Point((float)inView.X, (float)inView.Y);
        }
        else
        {
            ShowCursor();
        }

        _events.OnPointer(new PointerEvent(kind, at, PointerButton.None) { Modifiers = modifiers });
    }

    /// <summary>
    /// Takes over the pointer's moves, for a time, after a system menu over a window closed: a move over a shown popup of
    /// the window's chain is reported to that popup and not passed on, as AppKit would have reported it had it seen the
    /// pointer enter.
    /// </summary>
    /// <remarks>
    /// A local event monitor sees every mouse-moved event of the application, whichever window AppKit gives it to. It
    /// reports a move over a shown popup (the last opened first, a popup's own popups before it) to that popup's view,
    /// a leave to the window or the popup the pointer came from, and drops the event. It stops when the pointer leaves
    /// the popups after having been over one (AppKit sees it enter when it comes back), when the popups that opened have
    /// all gone, when none opened within <see cref="WaitForPopupMilliseconds"/>, when the window closes, and when another
    /// system menu opens. Drags, presses and releases are not touched.
    /// <para>
    /// Why: when the click that closes a system menu opens a drawn menu, its popup appears under the pointer while
    /// AppKit ends the menu's tracking, and the popup's tracking area reports no move until the pointer has crossed the
    /// popup's edge. Without this the drawn menu's items would not hover, and its submenus would open only on a click.
    /// </para>
    /// </remarks>
    internal sealed class MenuPointerResync(MacWindow window)
    {
        private const ulong MouseMovedMask = 1 << 5; // NSEventMaskMouseMoved
        // Ours: a popup opened by the click that closed the menu shows within a few frames; a second is ample.
        private const long WaitForPopupMilliseconds = 1000;

        private nint _monitor;
        private bool _active;
        private bool _sawPopup;
        private long _since;
        private MacWindow? _inside; // The popup the last move was reported to.

        /// <summary>Whether moves are being taken over.</summary>
        internal bool IsActive => _active;

        /// <summary>Starts, or starts again, after a system menu closed.</summary>
        public void Start()
        {
            _active = true;
            _sawPopup = false;
            _inside = null;
            _since = Environment.TickCount64;
            if (_monitor != 0)
                return;
            void* block = Blocks.WithObject(this, &OnEvent);
            try
            {
                using (ObjC.AutoreleasePool())
                {
                    _monitor = ObjC.Retain(Msg.Id(ObjC.Class("NSEvent"u8), ContextMenuSel.AddLocalMonitor, (nint)MouseMovedMask, (nint)block));
                }
            }
            finally
            {
                Blocks.Release(block);
            }
        }

        /// <summary>Stops taking moves over; the monitor goes from a posted action, outside its own handler.</summary>
        public void Stop()
        {
            if (!_active)
                return;
            _active = false;
            _inside = null;
            MainThreadQueue.Post(RemoveIfStopped);
        }

        private void RemoveIfStopped()
        {
            if (_active || _monitor == 0)
                return;
            nint monitor = _monitor;
            _monitor = 0;
            Msg.Void(ObjC.Class("NSEvent"u8), ContextMenuSel.RemoveMonitor, monitor);
            ObjC.Release(monitor);
        }

        private static nint OnEvent(object state, nint ev) => ((MenuPointerResync)state).Moved(ev);

        /// <summary>A mouse-moved event, before AppKit dispatches it: the event, or 0 to drop it.</summary>
        internal nint Moved(nint ev)
        {
            if (!_active)
                return ev;
            if (window._closed)
            {
                Stop();
                return ev;
            }

            CGPoint location = Msg.Point(ev, AppKit.Sel.LocationInWindow);
            nint eventWindow = Msg.Id(ev, AppKit.Sel.Window);
            if (eventWindow != 0)
                location = Msg.Rect(eventWindow, AppKit.Sel.ConvertRectToScreen, new CGRect(location.X, location.Y, 0, 0)).Origin;
            return MovedTo(location, MacKeys.Modifiers(Msg.UInt(ev, AppKit.Sel.ModifierFlags))) ? 0 : ev;
        }

        /// <summary>A move to a point of the screen (global points, bottom-left origin); whether it was taken over.</summary>
        internal bool MovedTo(CGPoint screen, KeyModifiers modifiers)
        {
            if (!_active)
                return false;
            MacWindow root = window;
            while (root._popupOwner is { } owner)
                root = owner;
            bool anyShown = false;
            MacWindow? target = PopupAt(root, screen, ref anyShown);
            MacWindow? previous = _inside is { _closed: false } open ? open : null;
            if (target is null)
            {
                previous?.ReportPointerFromScreen(PointerEventKind.Leave, screen, modifiers);
                if (_inside is not null || (_sawPopup ? !anyShown : Environment.TickCount64 - _since > WaitForPopupMilliseconds))
                    Stop();
                return false;
            }

            _sawPopup = true;
            if (target != previous)
                (previous ?? root).ReportPointerFromScreen(PointerEventKind.Leave, screen, modifiers);
            _inside = target;
            target.ReportPointerFromScreen(PointerEventKind.Move, screen, modifiers);
            return true;
        }

        /// <summary>The shown popup of <paramref name="window"/>'s chain at a point of the screen.</summary>
        private static MacWindow? PopupAt(MacWindow window, CGPoint screen, ref bool anyShown)
        {
            if (window._popups is not { } popups)
                return null;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                MacWindow popup = popups[i];
                if (popup._closed)
                    continue;
                if (PopupAt(popup, screen, ref anyShown) is { } inner)
                    return inner;
                if (!popup._popupShown)
                    continue;
                anyShown = true;
                CGRect frame = Msg.Rect(popup._window, PopupSel.Frame);
                if (screen.X >= frame.Origin.X && screen.Y >= frame.Origin.Y &&
                    screen.X < frame.Origin.X + frame.Size.Width && screen.Y < frame.Origin.Y + frame.Size.Height)
                    return popup;
            }

            return null;
        }
    }
}
