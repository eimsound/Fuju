using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.X11.Interop;
using Fuju.Platform;
using Fuju.Wgpu;

namespace Fuju.Linux.X11;

/// <summary>Popups: an <see cref="X11Window"/> that is a popup of another.</summary>
/// <remarks>
/// <para>
/// <b>The window.</b> An override-redirect window (the window manager neither decorates, places nor focuses it) of type
/// <c>_NET_WM_WINDOW_TYPE_POPUP_MENU</c>, transient for its owner's window, with the screen's ARGB visual and a
/// premultiplied surface unless the request is opaque. It never has the keyboard focus. It is mapped, above its
/// siblings, once its first frame has been presented.
/// </para>
/// <para>
/// <b>Placement</b> follows <see cref="PopupPositioner.Place"/> in device pixels of the root window: the anchor is the
/// request's rectangle at the screen's scale from the owner's content origin (read with <c>TranslateCoordinates</c>), the
/// work area is <c>_NET_WORKAREA</c> (the whole screen without a window manager). X11 has one scale and, here, one work
/// area for all monitors: a popup is kept inside the work area as a whole, not inside the monitor of its anchor.
/// </para>
/// <para>
/// <b>Dismissal.</b> A light-dismissed popup (<see cref="PopupRequest.LightDismiss"/>) grabs the pointer while it is
/// shown, as GTK's and Qt's menus do: an XInput 2 grab of the master pointer on the popup's window, with owner events,
/// so that presses on the application's own windows are delivered to them as usual and only presses elsewhere (the
/// window manager's frame, other applications, the desktop) come to the grab. It is taken only while the owner's
/// window has the keyboard focus. Those ask every grabbing popup to close
/// and go no further (see <see cref="X11Display"/>'s popup grab). A nested grabbing popup takes the grab over; when it
/// closes, the grab goes back to the one below. A popup that is not light-dismissed (a tooltip) never grabs. When the
/// grab cannot be had (another client holds one), presses elsewhere are not seen, as before. The owner also asks its
/// popups to close when it is moved, resized, or changes state, and when a press starts a window-manager move or resize
/// of a custom title bar; its loss of focus reaches the core, which dismisses.
/// </para>
/// </remarks>
internal sealed unsafe partial class X11Window : IPlatformPopup
{
    private readonly PopupRole? _popupRole; // What only a popup does; reached through it, so that windows without popups do not keep it.

    /// <summary>Creates a popup of <paramref name="owner"/>; see the remarks of this part.</summary>
    private X11Window(X11Window owner, in PopupRequest request, IWindowEvents events)
        : base(owner.Platform, events)
    {
        _display = owner._display;
        _connection = owner._connection;
        _showInactive = true;
        _pacedByPresent = owner._pacedByPresent;
        OpenedPopup role = new(this, owner, request.LightDismiss);
        _popupRole = role;
        role.Resolve(request, out int x, out int y);

        uint visual = 0, colormap = 0;
        byte depth = 0;
        bool transparent = !request.Opaque && _display.TryArgbVisual(out visual, out depth, out colormap);
        _id = Xcb.GenerateId(_connection);
        CreateNative(x, y, Xcb.EventMaskExposure | Xcb.EventMaskStructureNotify, overrideRedirect: true, visual, depth, colormap);

        X11WindowAtoms atoms = _display.WindowAtoms;
        uint type = atoms.NetWmWindowTypePopupMenu;
        _display.SetProperty(_id, _display.Atoms.NetWmWindowType, Xcb.AtomAtom, 32, 1, &type);
        uint transientFor = owner.RootWindow()._id;
        const uint WmTransientFor = 68;
        _display.SetProperty(_id, WmTransientFor, Xcb.AtomWindow, 32, 1, &transientFor);
        SelectInput();
        if (_pacedByPresent)
            Xcb.PresentSelectInput(_connection, Xcb.GenerateId(_connection), _id, XcbExt.PresentEventMaskCompleteNotify);

        float scale = _display.Scale;
        InitializeGeometry(new Size(_pixels.Width / scale, _pixels.Height / scale), scale, _pixels);
        Fuju.Wgpu.Interop.WGPUSurface gpuSurface = _display.CreateSurface(_id);
        WindowRenderer = WgpuRenderer.ForSurface(_display.Gpu!, gpuSurface, _pixels, PresentModes.For(LinuxBackend.X11, _pacedByPresent), transparent);
        if (transparent)
            Materials = new BlurProperties(this); // KWin's blur behind a material, on the ARGB visual.
        AttachToOwner(owner);
        _display.AddWindow(this);
        _display.Flush();
    }

    /// <inheritdoc />
    public PopupPlacement Placement => _popupRole?.Placement ?? default;

    /// <summary>Whether the popup has been mapped (after its first frame), for tests.</summary>
    internal bool PopupShown => _popupRole?.Shown ?? false;

    /// <summary>Whether this popup holds (or held, until a nested one took it over) the pointer grab, for tests.</summary>
    internal bool PopupGrabs => _display.IsGrabbingFor(this);

    /// <summary>A press outside every window of the application while this popup grabs: the system dismisses it.</summary>
    internal void OnOutsidePress() => ReportCloseRequested();

    /// <inheritdoc />
    /// <remarks>See the remarks of <see cref="X11Window"/>'s popup part.</remarks>
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (IsClosed || _id == 0)
            return null;
        return new X11Window(this, request, events);
    }

    /// <inheritdoc />
    public void Place(in PopupRequest request)
    {
        if (!IsClosed)
            _popupRole?.Place(request);
    }

    /// <inheritdoc />
    protected override Point SurfaceOriginInOwner => _popupRole?.SurfaceOrigin ?? default;

    /// <inheritdoc />
    protected override void AfterFrame(bool presented)
    {
        if (presented)
            _popupRole?.AfterPresent();
    }

    /// <summary>The window at the root of this window's popup chain.</summary>
    private X11Window RootWindow()
    {
        X11Window window = this;
        while (window.PopupOwner is X11Window owner)
            window = owner;
        return window;
    }

    private abstract class PopupRole
    {
        public abstract PopupPlacement Placement { get; }

        public abstract bool Shown { get; }

        public abstract Point SurfaceOrigin { get; }

        public abstract void Place(in PopupRequest request);

        public abstract void AfterPresent();
    }

    private sealed class OpenedPopup(X11Window popup, X11Window owner, bool lightDismiss) : PopupRole
    {
        private PopupPlacement _placement;
        private Point _surfaceOrigin;
        private bool _shown;

        public override PopupPlacement Placement => _placement;

        public override bool Shown => _shown;

        public override Point SurfaceOrigin => _surfaceOrigin;

        /// <summary>Where the request puts the popup: the surface in root coordinates and size, and the content relative to the owner.</summary>
        public void Resolve(in PopupRequest request, out int x, out int y)
        {
            X11Display display = popup._display;
            display.RootPosition(owner._id, out int ox, out int oy);
            float scale = display.Scale;
            Rect a = request.Anchor;
            Rect anchor = new(ox + a.X * scale, oy + a.Y * scale, Math.Max(0, a.Width) * scale, Math.Max(0, a.Height) * scale);
            PopupPlacement placed = PopupPositioner.Place(request, anchor, display.WorkArea(), scale);
            int margin = (int)MathF.Round(Math.Max(0, request.Margin) * scale);
            x = (int)placed.Bounds.X - margin;
            y = (int)placed.Bounds.Y - margin;
            popup._pixels = new PixelSize(Math.Max(1, (int)placed.Bounds.Width + 2 * margin), Math.Max(1, (int)placed.Bounds.Height + 2 * margin));
            _surfaceOrigin = new Point((x - ox) / scale, (y - oy) / scale);
            _placement = new PopupPlacement(
                new Rect((placed.Bounds.X - ox) / scale, (placed.Bounds.Y - oy) / scale, placed.Bounds.Width / scale, placed.Bounds.Height / scale),
                placed.Side);
        }

        public override void Place(in PopupRequest request)
        {
            Resolve(request, out int x, out int y);
            uint* values = stackalloc uint[4];
            values[0] = (uint)x;
            values[1] = (uint)y;
            values[2] = (uint)popup._pixels.Width;
            values[3] = (uint)popup._pixels.Height;
            Xcb.ConfigureWindow(popup._connection, popup._id,
                XcbWindowing.ConfigWindowX | XcbWindowing.ConfigWindowY | Xcb.ConfigWindowWidth | Xcb.ConfigWindowHeight, values);
            popup._display.Flush();
            float scale = popup._display.Scale;
            popup.UpdateGeometry(new Size(popup._pixels.Width / scale, popup._pixels.Height / scale), scale, popup._pixels);
        }

        public override void AfterPresent()
        {
            if (_shown || popup._id == 0)
                return;
            _shown = true;
            Xcb.MapWindow(popup._connection, popup._id);
            uint above = XcbWindowing.StackModeAbove;
            Xcb.ConfigureWindow(popup._connection, popup._id, XcbWindowing.ConfigWindowStackMode, &above);
            // Mapped first: a grab needs a viewable window. Only while the application is the one in use: a grab taken
            // for a window without the focus would swallow the user's next press in another application.
            if (lightDismiss && popup._display.FocusedWindow == popup.RootWindow())
                popup._display.GrabForPopup(popup);
            popup._display.Flush();
        }
    }
}
