using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>Popups: a <see cref="WaylandWindow"/> that is an <c>xdg_popup</c> of another.</summary>
/// <remarks>
/// <para>
/// <b>Placement.</b> The request goes to the compositor as an <c>xdg_positioner</c>, which places the popup itself:
/// the anchor rectangle (in the owner's window-geometry coordinates, grown by <see cref="PopupRequest.Gap"/> on the
/// side's axis so that the gap survives a flip), the side and alignment as the anchor point and gravity
/// (<see cref="PopupSide.Below"/> with <see cref="PopupAlignment.Leading"/> is anchor <c>bottom_left</c>, gravity
/// <c>bottom_right</c>, and so on), and the adjustments as constraint adjustments: <see cref="PopupAdjustments.Flip"/> is
/// <c>flip_y</c> (or <c>flip_x</c> beside the anchor), <see cref="PopupAdjustments.Slide"/> <c>slide_x | slide_y</c>,
/// <see cref="PopupAdjustments.Shrink"/> <c>resize_x | resize_y</c>. The positioner's size is the content's; the
/// popup's window geometry is its content, so the shadow margin hangs outside the rectangle the compositor keeps on
/// screen. With <c>xdg_wm_base</c> version 3 the positioner is reactive, so the compositor places the popup again when
/// its owner moves. The compositor's own rules decide the details (when to flip, how far to slide), so a popup may land
/// slightly differently than <see cref="PopupPositioner.Place"/> would put it.
/// </para>
/// <para>
/// <b>Asynchronous answers.</b> The compositor answers with a <c>configure</c> after the next round trip. Until the
/// first one the popup draws nothing (its frames wait), and <see cref="Placement"/> is where the request puts the
/// content without adjustments; <see cref="Place"/> sends <c>xdg_popup.reposition</c> (version 3) and applies the
/// requested size at once. When a configure moves or resizes the popup, it is reported through
/// <see cref="IWindowEvents.OnPlacementChanged"/> and <see cref="IWindowEvents.OnResize"/>. On a compositor with only
/// version 1 or 2 (sway 1.9 offers 2), a popup stays where it opened, and <see cref="Placement"/> says so; its size
/// still follows <see cref="Place"/>, growing from where it is. Closing and opening the popup again would move it, but
/// would also hide it for a frame and lose its configured state, so the platform does not do it on its own. The side it ended up on
/// is inferred from where the content lies relative to the anchor.
/// </para>
/// <para>
/// <b>Showing.</b> A Wayland surface appears with its first buffer, so the popup is shown with its first frame.
/// </para>
/// <para>
/// <b>Grab and dismissal.</b> A light-dismissed popup (<see cref="PopupRequest.LightDismiss"/>: a menu, a flyout, a
/// drop-down) grabs (<c>xdg_popup.grab</c>, before its first commit), so that the compositor dismisses it with
/// <c>popup_done</c>, reported as <see cref="IWindowEvents.OnCloseRequested"/>, when the user presses on another client,
/// a panel, the desktop or the compositor's decorations; presses on the application's own surfaces still reach them, and
/// the core dismisses. A popup that is not light-dismissed (a tooltip) never grabs. The grab names the seat's latest
/// pointer press or touch down (<see cref="WaylandSeat.GrabSerial"/>; never a key's, which weston refuses), and is taken only where xdg-shell allows it
/// and the compositor will accept it (<see cref="WaylandSeat.CanGrabOn"/>): the owner is a window while nothing grabs,
/// or the topmost grabbing popup, and the owner's window has the keyboard focus. Otherwise (a popup opened before any
/// input, a light-dismissed popup opened from a tooltip) it opens without a grab, as every popup did before: the
/// compositor then sends <c>popup_done</c> only when it dismisses the popup by itself, and presses on its decorations,
/// panels and the desktop are not seen, except through the owner's loss of focus.
/// </para>
/// <para>
/// <b>Keyboard.</b> The owner keeps the keyboard focus as far as the core can tell, and the core routes keys. Some
/// compositors move the keyboard focus (and text input) into a grabbing popup; the seat reports that as the focus of the
/// window at the root of the popup's chain (<see cref="FocusRoot"/>), and a leave followed by an enter on the same
/// chain as no change at all. In every case the platform also asks the popups to close when it sees what the core
/// cannot: a press on its own window frame or a custom title bar's drag area, and the owner being resized, maximised or
/// made full screen.
/// </para>
/// </remarks>
internal sealed unsafe partial class WaylandWindow : IPlatformPopup
{
    private readonly PopupRole? _popupRole; // What only a popup does; reached through it, so that windows without popups do not keep it.

    /// <summary>Creates a popup of <paramref name="owner"/>; see the remarks of this part.</summary>
    private WaylandWindow(WaylandWindow owner, in PopupRequest request, IWindowEvents events)
        : base(owner.Platform, events)
    {
        _display = owner._display;
        _listener = new Listener(this);
        _scale120 = owner._scale120;
        _bufferScale = owner._bufferScale;
        OpenedPopup role = new(this, owner, request);
        _popupRole = role;

        CreateSurface();
        _xdgSurface = XdgWmBase.GetXdgSurface(_display.WmBase, _surface);
        _listener.Listen(_xdgSurface);
        role.Create();
        WlSurface.Commit(_surface); // Without a buffer: asks for the first configure.
        SetThrottled();             // Frames wait for it.

        PixelSize pixels = ComputePixelSize();
        ApplySurfaceScale();
        InitializeGeometry(new Size(_width, _height), CurrentScale, pixels);
        CreateRenderer(pixels, transparent: !request.Opaque);
        if (!request.Opaque)
            Materials = new BlurRegions(this); // The compositor's blur behind a material, on the surface's alpha.
        AttachToOwner(owner);
        _display.AddWindow(this);
        _display.Flush();
    }

    /// <inheritdoc />
    public PopupPlacement Placement => _popupRole?.Placement ?? default;

    /// <summary>Whether the compositor has configured the popup, for tests.</summary>
    internal bool PopupConfigured => _popupRole?.Configured ?? false;

    /// <summary>How many configures the compositor has sent the popup, for tests.</summary>
    internal int PopupConfigures => _popupRole?.Configures ?? 0;

    /// <summary>The version of the popup's <c>xdg_popup</c>, for tests.</summary>
    internal uint PopupVersion => PopupProxy == 0 ? 0 : WaylandClient.ProxyGetVersion(PopupProxy);

    /// <summary>The popup's <c>xdg_popup</c>, for tests.</summary>
    internal nint PopupProxy => _popupRole?.Proxy ?? 0;

    /// <summary>Whether the popup took a grab (see the remarks of this part).</summary>
    internal bool PopupGrabs => _popupRole?.Grabbing ?? false;

    /// <summary>The window at the root of this window's popup chain: the one that has the keyboard focus for the core.</summary>
    internal WaylandWindow FocusRoot => (WaylandWindow)PopupRoot;

    /// <inheritdoc />
    /// <remarks>See the remarks of <see cref="WaylandWindow"/>'s popup part.</remarks>
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (IsClosed || _xdgSurface == 0)
            return null;
        return new WaylandWindow(this, request, events);
    }

    /// <inheritdoc />
    public void Place(in PopupRequest request)
    {
        if (!IsClosed)
            _popupRole?.Place(request);
    }

    /// <inheritdoc />
    protected override Point SurfaceOriginInOwner => _popupRole?.SurfaceOrigin ?? default;

    /// <summary>
    /// Where this window's xdg window geometry begins, in its content's coordinates: a toplevel's begins at its
    /// platform title bar (if any) above the content, a popup's at its content inside the shadow margin.
    /// </summary>
    private Point GeometryOrigin => _popupRole is { } popup ? new Point(popup.Margin, popup.Margin) : new Point(0, -(_frame?.TitleBarHeight ?? 0));

    /// <summary>What only a popup does, called from code every window runs; see <see cref="_popupRole"/>.</summary>
    private abstract class PopupRole
    {
        public abstract PopupPlacement Placement { get; }

        public abstract bool Configured { get; }

        public abstract int Configures { get; }

        public abstract nint Proxy { get; }

        public abstract bool Grabbing { get; }

        public abstract int Margin { get; }

        public abstract Point SurfaceOrigin { get; }

        public abstract void Place(in PopupRequest request);

        /// <summary>An event of the popup's own proxies; true if it was one.</summary>
        public abstract bool OnEvent(nint proxy, uint opcode, WlArgument* args);

        /// <summary>The <c>xdg_surface.configure</c> that ends a popup configure sequence.</summary>
        public abstract void OnConfigure(uint serial);

        public abstract void Destroy();
    }

    private sealed class OpenedPopup(WaylandWindow window, WaylandWindow owner, PopupRequest request) : PopupRole
    {
        private PopupRequest _request = request;
        private nint _popup;
        private int _margin;
        private int _contentWidth;
        private int _contentHeight;
        private PopupPlacement _placement;
        private bool _configured;
        private uint _token;
        private int _configures;
        private WaylandSeat? _grab; // The seat this popup grabs, if it grabs.
        private int _x, _y, _w, _h; // The pending xdg_popup.configure.

        public override PopupPlacement Placement => _placement;

        public override bool Configured => _configured;

        public override int Configures => _configures;

        public override nint Proxy => _popup;

        public override bool Grabbing => _grab is not null;

        public override int Margin => _margin;

        public override Point SurfaceOrigin => new(_placement.Bounds.X - _margin, _placement.Bounds.Y - _margin);

        /// <summary>The <c>xdg_popup</c>, its geometry and the provisional placement.</summary>
        public void Create()
        {
            Resolve(_request);
            nint positioner = CreatePositioner(_request);
            _popup = XdgSurface.GetPopup(window._xdgSurface, owner._xdgSurface, positioner);
            XdgPositioner.Destroy(positioner);
            window._listener.Listen(_popup);
            XdgSurface.SetWindowGeometry(window._xdgSurface, _margin, _margin, _contentWidth, _contentHeight);
            if (_request.LightDismiss && window._display.Seat is { } seat && seat.CanGrabOn(owner))
            {
                XdgPopup.Grab(_popup, seat.Proxy, seat.GrabSerial);
                seat.OnPopupGrabbed(window);
                _grab = seat;
            }
        }

        public override void Place(in PopupRequest request)
        {
            int width = _contentWidth, height = _contentHeight;
            PopupPlacement before = _placement;
            _request = request;
            Resolve(request);
            if (_popup != 0 && WaylandClient.ProxyGetVersion(_popup) < 3)
            {
                // No reposition: the popup stays where the compositor put it, with the new size.
                if (_configured)
                    _placement = new PopupPlacement(new Rect(before.Bounds.X, before.Bounds.Y, _contentWidth, _contentHeight), before.Side);
            }
            else if (_popup != 0)
            {
                nint positioner = CreatePositioner(request);
                XdgPopup.Reposition(_popup, positioner, ++_token);
                XdgPositioner.Destroy(positioner);
            }
            if (width != _contentWidth || height != _contentHeight)
                ApplySize();
            window._display.Flush();
        }

        public override bool OnEvent(nint proxy, uint opcode, WlArgument* args)
        {
            if (proxy != _popup || _popup == 0)
                return false;
            if (opcode == XdgPopup.Events.Configure)
            {
                _x = args[0].I;
                _y = args[1].I;
                _w = args[2].I;
                _h = args[3].I;
            }
            else if (opcode == XdgPopup.Events.PopupDone)
            {
                window.ReportCloseRequested();
            }
            return true;
        }

        public override void OnConfigure(uint serial)
        {
            XdgSurface.AckConfigure(window._xdgSurface, serial);
            bool first = !_configured;
            _configured = true;
            _configures++;

            // The configure is in the owner's window-geometry coordinates.
            Point origin = owner.GeometryOrigin;
            int width = Math.Max(1, _w), height = Math.Max(1, _h);
            Rect bounds = new(_x + origin.X, _y + origin.Y, width, height);
            PopupPlacement placement = new(bounds, SideOf(bounds));
            bool moved = placement != _placement;
            _placement = placement;
            bool resized = width != _contentWidth || height != _contentHeight;
            _contentWidth = width;
            _contentHeight = height;
            if (resized)
                ApplySize();
            else if ((window.WindowRenderer?.Presents ?? 0) > 0)
                WlSurface.Commit(window._surface); // Mapped: the acknowledgement needs a commit, and nothing is redrawn.

            if (first)
                window.ReleaseThrottle();
            if (moved)
                window.ReportPlacementChanged();
            window._display.Flush();
        }

        public override void Destroy()
        {
            _grab?.OnPopupUngrabbed(window);
            _grab = null;
            if (_popup != 0)
                XdgPopup.Destroy(_popup);
            _popup = 0;
        }

        /// <summary>The surface for the request, and its provisional placement: the content without adjustments.</summary>
        private void Resolve(in PopupRequest request)
        {
            _margin = Math.Max(0, (int)MathF.Ceiling(request.Margin));
            // Whole surface units, rounded up so that the content is never given less room than it was measured to need.
            var units = new PixelGrid(1);
            _contentWidth = Math.Max(1, (int)units.RoundUp(request.Size.Width));
            _contentHeight = Math.Max(1, (int)units.RoundUp(request.Size.Height));
            window._width = _contentWidth + 2 * _margin;
            window._height = _contentHeight + 2 * _margin;
            Rect anywhere = new(-1e6f, -1e6f, 2e6f, 2e6f);
            PopupPlacement unadjusted = PopupPositioner.Place(request with { Adjustments = PopupAdjustments.None }, request.Anchor, anywhere, 1);
            if (!_configured || unadjusted.Bounds.Size != _placement.Bounds.Size)
                _placement = unadjusted;
        }

        private void ApplySize()
        {
            window._width = _contentWidth + 2 * _margin;
            window._height = _contentHeight + 2 * _margin;
            XdgSurface.SetWindowGeometry(window._xdgSurface, _margin, _margin, _contentWidth, _contentHeight);
            PixelSize pixels = window.ComputePixelSize();
            window.ApplySurfaceScale();
            if (!window.UpdateGeometry(new Size(window._width, window._height), window.CurrentScale, pixels) && (window.WindowRenderer?.Presents ?? 0) > 0)
                WlSurface.Commit(window._surface);
        }

        /// <summary>The side of the anchor the content lies on.</summary>
        private PopupSide SideOf(Rect bounds)
        {
            Rect anchor = _request.Anchor;
            if (_request.Side is PopupSide.Below or PopupSide.Above)
                return bounds.Y + bounds.Height / 2 < anchor.Y + anchor.Height / 2 ? PopupSide.Above : PopupSide.Below;
            return bounds.X + bounds.Width / 2 < anchor.X + anchor.Width / 2 ? PopupSide.Left : PopupSide.Right;
        }

        /// <summary>The positioner's anchor point and gravity for a side and an alignment.</summary>
        private static uint AnchorFor(PopupSide side, PopupAlignment alignment, out uint gravity)
        {
            bool leading = alignment == PopupAlignment.Leading, center = alignment == PopupAlignment.Center;
            switch (side)
            {
                case PopupSide.Below:
                    gravity = leading ? XdgPositioner.Gravity.BottomRight : center ? XdgPositioner.Gravity.Bottom : XdgPositioner.Gravity.BottomLeft;
                    return leading ? XdgPositioner.Anchor.BottomLeft : center ? XdgPositioner.Anchor.Bottom : XdgPositioner.Anchor.BottomRight;
                case PopupSide.Above:
                    gravity = leading ? XdgPositioner.Gravity.TopRight : center ? XdgPositioner.Gravity.Top : XdgPositioner.Gravity.TopLeft;
                    return leading ? XdgPositioner.Anchor.TopLeft : center ? XdgPositioner.Anchor.Top : XdgPositioner.Anchor.TopRight;
                case PopupSide.Right:
                    gravity = leading ? XdgPositioner.Gravity.BottomRight : center ? XdgPositioner.Gravity.Right : XdgPositioner.Gravity.TopRight;
                    return leading ? XdgPositioner.Anchor.TopRight : center ? XdgPositioner.Anchor.Right : XdgPositioner.Anchor.BottomRight;
                default:
                    gravity = leading ? XdgPositioner.Gravity.BottomLeft : center ? XdgPositioner.Gravity.Left : XdgPositioner.Gravity.TopLeft;
                    return leading ? XdgPositioner.Anchor.TopLeft : center ? XdgPositioner.Anchor.Left : XdgPositioner.Anchor.BottomLeft;
            }
        }

        /// <summary>The <c>xdg_positioner</c> that says what the request says; see the remarks of this part.</summary>
        private nint CreatePositioner(in PopupRequest request)
        {
            nint positioner = XdgWmBase.CreatePositioner(window._display.WmBase);
            XdgPositioner.SetSize(positioner, _contentWidth, _contentHeight);

            Point origin = owner.GeometryOrigin;
            Rect a = request.Anchor;
            float ax = a.X - origin.X, ay = a.Y - origin.Y;
            int x0 = (int)MathF.Floor(ax), y0 = (int)MathF.Floor(ay);
            int x1 = (int)MathF.Ceiling(ax + Math.Max(0, a.Width)), y1 = (int)MathF.Ceiling(ay + Math.Max(0, a.Height));
            int gap = Math.Max(0, (int)MathF.Round(request.Gap));
            bool vertical = request.Side is PopupSide.Below or PopupSide.Above;
            if (vertical)
            {
                y0 -= gap;
                y1 += gap;
            }
            else
            {
                x0 -= gap;
                x1 += gap;
            }
            // Old compositors refuse an empty anchor: one of no extent grows by a pixel away from the popup's edge on it.
            bool trailing = request.Alignment == PopupAlignment.Trailing;
            if (x1 <= x0)
            {
                if (request.Side == PopupSide.Right || (vertical && trailing))
                    x0 = x1 - 1;
                else
                    x1 = x0 + 1;
            }
            if (y1 <= y0)
            {
                if (request.Side == PopupSide.Below || (!vertical && trailing))
                    y0 = y1 - 1;
                else
                    y1 = y0 + 1;
            }
            XdgPositioner.SetAnchorRect(positioner, x0, y0, x1 - x0, y1 - y0);

            uint anchor = AnchorFor(request.Side, request.Alignment, out uint gravity);
            XdgPositioner.SetAnchor(positioner, anchor);
            XdgPositioner.SetGravity(positioner, gravity);

            // PopupRequest.Offset: moved after alignment and before the compositor's adjustments, as PopupPositioner does.
            if (request.Offset != default)
                XdgPositioner.SetOffset(positioner, (int)MathF.Round(request.Offset.X), (int)MathF.Round(request.Offset.Y));

            uint adjustment = XdgPositioner.ConstraintAdjustment.None;
            if ((request.Adjustments & PopupAdjustments.Flip) != 0)
                adjustment |= vertical ? XdgPositioner.ConstraintAdjustment.FlipY : XdgPositioner.ConstraintAdjustment.FlipX;
            if ((request.Adjustments & PopupAdjustments.Slide) != 0)
                adjustment |= XdgPositioner.ConstraintAdjustment.SlideX | XdgPositioner.ConstraintAdjustment.SlideY;
            if ((request.Adjustments & PopupAdjustments.Shrink) != 0)
                adjustment |= XdgPositioner.ConstraintAdjustment.ResizeX | XdgPositioner.ConstraintAdjustment.ResizeY;
            XdgPositioner.SetConstraintAdjustment(positioner, adjustment);

            if (WaylandClient.ProxyGetVersion(positioner) >= 3)
                XdgPositioner.SetReactive(positioner);
            return positioner;
        }
    }
}
