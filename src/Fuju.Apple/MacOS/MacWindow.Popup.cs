using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.Metal;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>Popups: a <see cref="MacWindow"/> that is a popup of another, and a window's own popups.</summary>
/// <remarks>
/// <para>
/// <b>The window.</b> A popup is a borderless, non-activating <c>NSPanel</c> (<c>NSWindowStyleMaskNonactivatingPanel</c>)
/// added to its owner as a child window (<c>addChildWindow:ordered:</c>), so it stays above the owner, moves with it and
/// goes to the same space. A borderless panel cannot become key, so the owner keeps the keyboard and its active look;
/// the panel does not hide when the application deactivates. Unless the request is opaque the panel, its layer and its
/// background are transparent and it has no system shadow: the core draws the content's shadow in the margin. The
/// panel is ordered in with an alpha of zero, so that its display link runs, and made visible after its first frame.
/// </para>
/// <para>
/// <b>Placement</b> follows <see cref="PopupPositioner"/> in points of the global screen space, turned top-down (from
/// the top of the primary screen) for the rule and back for AppKit; one point is one logical pixel on every screen. The
/// work area is the <c>visibleFrame</c> (without the menu bar and the Dock) of the screen that contains the anchor's
/// centre, or of the nearest one; the popup's scale is that screen's <c>backingScaleFactor</c>, which AppKit reports
/// through the view's backing properties. The frame is in whole points, as AppKit keeps every window's frame, the
/// content's size rounded up to them.
/// </para>
/// <para>
/// <b>Input and dismissal.</b> Mouse events reach the panel's own view. Its text-input state is moved into the owner's
/// view and applied there, since the owner has the keyboard and its input context. The owner asks its popups to close
/// when it starts to move (<c>windowWillMove:</c>), to be resized (<c>windowWillStartLiveResize:</c>), is
/// minimised or is pressed on the system's title bar (<c>sendEvent:</c> of <c>FujuWindow</c>); its loss of key status or the application's deactivation reaches the core as a loss of focus.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacWindow : IPlatformPopup
{
    private const nuint StyleMaskBorderless = 0;
    private const nuint StyleMaskNonactivatingPanel = 1 << 7;
    private const long WindowAbove = 1;

    private static class PopupSel
    {
        internal static readonly nint SetOpaque = ObjC.Sel("setOpaque:"u8);
        internal static readonly nint SetBackgroundColor = ObjC.Sel("setBackgroundColor:"u8);
        internal static readonly nint ClearColor = ObjC.Sel("clearColor"u8);
        internal static readonly nint SetHasShadow = ObjC.Sel("setHasShadow:"u8);
        internal static readonly nint SetHidesOnDeactivate = ObjC.Sel("setHidesOnDeactivate:"u8);
        internal static readonly nint AddChildWindowOrdered = ObjC.Sel("addChildWindow:ordered:"u8);
        internal static readonly nint RemoveChildWindow = ObjC.Sel("removeChildWindow:"u8);
        internal static readonly nint SetFrameDisplay = ObjC.Sel("setFrame:display:"u8);
        internal static readonly nint SetAlphaValue = ObjC.Sel("setAlphaValue:"u8);
        internal static readonly nint Screens = ObjC.Sel("screens"u8);
        internal static readonly nint Count = ObjC.Sel("count"u8);
        internal static readonly nint ObjectAtIndex = ObjC.Sel("objectAtIndex:"u8);
        internal static readonly nint Frame = ObjC.Sel("frame"u8);
        internal static readonly nint VisibleFrame = ObjC.Sel("visibleFrame"u8);
    }

    private readonly MacWindow? _popupOwner;
    private readonly PopupRole? _popupRole; // What only a popup does; reached through it, so that windows without popups do not keep it.
    private List<MacWindow>? _popups;
    private PopupRequest _popupRequest;
    private PopupPlacement _placement;
    private bool _popupShown;

    // Text-input state: what this window's own content asked for, and which popup's state applies instead.
    private TextInputState _ownTextInput;
    private MacWindow? _textInputPopup;

    /// <summary>Creates a popup of <paramref name="owner"/>; see the remarks of this part.</summary>
    internal MacWindow(MacWindow owner, in PopupRequest request, IWindowEvents events)
    {
        _application = owner._application;
        _events = events;
        _popupOwner = owner;
        _popupRequest = request;
        _self = GCHandle.Alloc(this);
        nint handle = GCHandle.ToIntPtr(_self);

        Resolve(request, out CGRect frame, out _placement);
        _window = Msg.Id(Msg.Id(ObjC.Class("NSPanel"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithContentRect, frame,
            StyleMaskBorderless | StyleMaskNonactivatingPanel, AppKit.BackingStoreBuffered, (byte)0);
        if (_window == 0)
            throw new InvalidOperationException("AppKit could not create a popup.");
        Msg.Void(_window, AppKit.Sel.SetReleasedWhenClosed, (byte)0);
        Msg.Void(_window, PopupSel.SetHidesOnDeactivate, (byte)0);
        Msg.Void(_window, PopupSel.SetHasShadow, (byte)0);
        if (!request.Opaque)
        {
            Msg.Void(_window, PopupSel.SetOpaque, (byte)0);
            Msg.Void(_window, PopupSel.SetBackgroundColor, Msg.Id(ObjC.Class("NSColor"u8), PopupSel.ClearColor));
        }

        _delegate = Msg.Id(Msg.Id(MacClasses.WindowDelegate, Foundation.Sel.Alloc), Foundation.Sel.Init);
        MacClasses.SetWindowDelegateOwner(_delegate, handle);
        Msg.Void(_window, AppKit.Sel.SetDelegate, _delegate);

        CGRect bounds = new(0, 0, frame.Size.Width, frame.Size.Height);
        _view = Msg.Id(Msg.Id(MacClasses.View, Foundation.Sel.Alloc), AppKit.Sel.InitWithFrame, bounds);
        MacClasses.SetViewOwner(_view, handle);
        nint layer = Msg.Id(ObjC.Class("CAMetalLayer"u8), AppKit.Sel.Layer);
        Msg.Void(_view, AppKit.Sel.SetLayer, layer);
        Msg.Void(_view, AppKit.Sel.SetWantsLayer, (byte)1);
        Msg.Void(_window, AppKit.Sel.SetContentView, _view);

        nint trackingArea = Msg.Id(Msg.Id(ObjC.Class("NSTrackingArea"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithRectOptionsOwnerUserInfo,
            default(CGRect),
            AppKit.TrackingMouseEnteredAndExited | AppKit.TrackingMouseMoved | AppKit.TrackingActiveAlways | AppKit.TrackingInVisibleRect,
            _view, 0);
        Msg.Void(_view, AppKit.Sel.AddTrackingArea, trackingArea);
        ObjC.Release(trackingArea);

        _renderer = MetalRenderer.ForLayer(layer, transparent: !request.Opaque);
        _renderer.ContentsLost = OnRendererReset;
        _displayLink = Msg.Id(_view, AppKit.Sel.DisplayLinkWithTargetSelector, _view, MacClasses.Sel.FujuDisplayLinkFired);
        Msg.Void(_displayLink, AppKit.Sel.SetPaused, (byte)1);
        _linkPaused = true;
        Msg.Void(_displayLink, AppKit.Sel.AddToRunLoopForMode, Foundation.MainRunLoop, Foundation.RunLoopCommonModes);

        // In, so that the display link runs, but invisible until the first frame has been presented.
        Msg.Void(_window, PopupSel.SetAlphaValue, 0.0);
        Msg.Void(owner._window, PopupSel.AddChildWindowOrdered, _window, WindowAbove);
        ReadGeometry(out _size, out _scale, out _pixelSize);
        Msg.Void(layer, AppKit.Sel.SetContentsScale, (double)_scale);
        _renderer.Resize(_pixelSize);
        (owner._popups ??= []).Add(this);
        _popupRole = new OpenedPopup(this);
        _constructed = true;
    }

    /// <summary>Whether this window is a popup of another.</summary>
    internal bool IsPopup => _popupOwner is not null;

    /// <summary>The window delegate, for tests that send it notifications.</summary>
    internal nint NativeDelegate => _delegate;

    /// <summary>How many popups the window has open, for tests.</summary>
    internal int OpenPopupCount => _popups?.Count ?? 0;

    /// <summary>Whether the popup has been made visible (after its first frame), for tests.</summary>
    internal bool PopupShown => _popupShown;

    /// <inheritdoc />
    public PopupPlacement Placement => _placement;

    /// <inheritdoc />
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (_closed)
            return null;
        using (ObjC.AutoreleasePool())
        {
            MacWindow popup = new(this, request, events);
            _application.AddWindow(popup);
            return popup;
        }
    }

    /// <inheritdoc />
    public void Place(in PopupRequest request)
    {
        if (_closed || _popupOwner is null)
            return;
        _popupRequest = request;
        Resolve(request, out CGRect frame, out _placement);
        Msg.Void(_window, PopupSel.SetFrameDisplay, frame, (byte)0);
        OnGeometryChanged();
    }

    /// <summary>The screen frame (bottom-left origin) of the surface, and where the content goes relative to the owner.</summary>
    private void Resolve(in PopupRequest request, out CGRect frame, out PopupPlacement placement)
    {
        MacWindow owner = _popupOwner!;
        nint screens = Msg.Id(ObjC.Class("NSScreen"u8), PopupSel.Screens);
        nuint count = Msg.UInt(screens, PopupSel.Count);
        double top = count > 0 ? Msg.Rect(Msg.Id(screens, PopupSel.ObjectAtIndex, (nuint)0), PopupSel.Frame).Size.Height : 0;

        // The owner's content in top-down global points.
        CGRect ownerBounds = Msg.Rect(owner._view, AppKit.Sel.Bounds);
        CGRect inWindow = Msg.Rect(owner._view, AppKit.Sel.ConvertRectToView, ownerBounds, 0);
        CGRect onScreen = Msg.Rect(owner._window, AppKit.Sel.ConvertRectToScreen, inWindow);
        float originX = (float)onScreen.Origin.X;
        float originY = (float)(top - (onScreen.Origin.Y + onScreen.Size.Height));
        Rect anchor = new(originX + request.Anchor.X, originY + request.Anchor.Y, request.Anchor.Width, request.Anchor.Height);

        Rect work = new(0, 0, 1e6f, 1e6f);
        float bestDistance = float.MaxValue;
        float cx = anchor.X + anchor.Width / 2, cy = anchor.Y + anchor.Height / 2;
        for (nuint i = 0; i < count; i++)
        {
            nint screen = Msg.Id(screens, PopupSel.ObjectAtIndex, i);
            Rect bounds = TopDown(Msg.Rect(screen, PopupSel.Frame), top);
            float dx = Math.Max(0, Math.Max(bounds.X - cx, cx - bounds.Right));
            float dy = Math.Max(0, Math.Max(bounds.Y - cy, cy - bounds.Bottom));
            float distance = dx * dx + dy * dy;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                work = TopDown(Msg.Rect(screen, PopupSel.VisibleFrame), top);
            }
        }

        PopupPlacement placed = PopupPositioner.Place(request, anchor, work, 1);
        float margin = Math.Max(0, request.Margin);
        double width = placed.Bounds.Width + 2 * margin, height = placed.Bounds.Height + 2 * margin;
        frame = new CGRect(placed.Bounds.X - margin, top - (placed.Bounds.Y - margin) - height, width, height);
        placement = new PopupPlacement(
            new Rect(placed.Bounds.X - originX, placed.Bounds.Y - originY, placed.Bounds.Width, placed.Bounds.Height), placed.Side);
    }

    private static Rect TopDown(CGRect r, double top) =>
        new((float)r.Origin.X, (float)(top - (r.Origin.Y + r.Size.Height)), (float)r.Size.Width, (float)r.Size.Height);

    /// <summary>After a frame: a popup becomes visible once it has something to show.</summary>
    private void ShowPopupAfterFirstFrame()
    {
        if (_popupShown || _closed || _popupOwner is null)
            return;
        _popupShown = true;
        Msg.Void(_window, PopupSel.SetAlphaValue, 1.0);
    }

    /// <summary>The owner starts to move, to be resized, is minimised or is pressed on the system's title bar: its popups are asked to close.</summary>
    internal void RequestPopupsClose()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            if (i < popups.Count && !popups[i]._closed)
                popups[i]._events.OnCloseRequested();
        }
    }

    /// <summary>Closes this window's popups, the last opened first; before the window itself goes.</summary>
    private void ClosePopups()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            if (i < popups.Count)
                popups[i].Close();
        }
    }

    /// <summary>A popup is closing: it leaves its owner, and its text-input state stops applying.</summary>
    private void DetachFromOwner()
    {
        if (_popupOwner is not { } owner)
            return;
        owner._popups?.Remove(this);
        if (owner._window != 0 && _window != 0)
            Msg.Void(owner._window, PopupSel.RemoveChildWindow, _window);
        if (owner._textInputPopup == this)
        {
            owner._textInputPopup = null;
            owner.ApplyTextInput(owner._ownTextInput);
        }
    }

    /// <summary>
    /// A text-input state from this window's content. A popup passes it to its owner, moved into the owner's view; a
    /// window applies its own unless one of its popups' applies.
    /// </summary>
    private bool RouteTextInput(in TextInputState state)
    {
        if (_popupRole is { } role)
        {
            role.ForwardTextInput(state);
            return true;
        }

        _ownTextInput = state;
        return _textInputPopup is not null;
    }

    /// <summary>
    /// Where the content of the popup whose text input this window shows starts, in this window's logical coordinates, to
    /// which the popup's text geometry is moved; zero while the window shows its own.
    /// </summary>
    private Point TextInputOrigin
    {
        get
        {
            if (_textInputPopup is not { } popup)
                return default;
            float margin = Math.Max(0, popup._popupRequest.Margin);
            Rect content = popup._placement.Bounds;
            return new Point(content.X - margin, content.Y - margin);
        }
    }

    private void OnPopupTextInput(MacWindow popup, in TextInputState state)
    {
        if (_closed)
            return;
        if (state.IsActive)
        {
            _textInputPopup = popup;
            Point origin = TextInputOrigin;
            ApplyTextInput(state with { CaretBounds = state.CaretBounds.Offset(origin.X, origin.Y) });
        }
        else if (_textInputPopup == popup)
        {
            _textInputPopup = null;
            ApplyTextInput(_ownTextInput);
        }
    }

    /// <summary>
    /// What only a popup does, called from code every window runs. The calls go through this abstract type, whose one
    /// implementation only a popup creates, so that Native AOT drops the popup code from applications without popups.
    /// </summary>
    private abstract class PopupRole
    {
        public abstract void AfterFirstFrame();

        public abstract void Detach();

        public abstract void ForwardTextInput(in TextInputState state);

        /// <summary>A popup's material support (reached only through here, so that windows without popups keep none of it).</summary>
        public abstract MaterialSupport MaterialSupport();
    }

    private sealed class OpenedPopup(MacWindow popup) : PopupRole
    {
        public override void AfterFirstFrame() => popup.ShowPopupAfterFirstFrame();

        public override void Detach() => popup.DetachFromOwner();

        public override void ForwardTextInput(in TextInputState state) => popup._popupOwner!.OnPopupTextInput(popup, state);

        public override MaterialSupport MaterialSupport() => popup.PopupMaterialSupport();
    }
}
