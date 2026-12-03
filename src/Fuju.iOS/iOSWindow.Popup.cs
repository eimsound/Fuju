extern alias ios;

using ios::CoreAnimation;
using ios::CoreGraphics;
using ios::Foundation;
using Fuju.Apple.Metal;
using Fuju.Platform;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>Popups: an <see cref="iOSWindow"/> that is a popup of another, and a window's own popups.</summary>
/// <remarks>
/// <para>
/// <b>The view.</b> A popup is a <see cref="FujuMetalView"/> of its own, with its own Metal layer, renderer and display
/// link, added above the main window's view (every popup of a window, a submenu's too, is a subview of that one view,
/// in the order they open). It is hidden until it has drawn its first frame. Unless the request is opaque its layer is
/// transparent: the core draws the content's shadow in the margin, and a material may show behind the content
/// (<c>iOSWindow.Material.cs</c>).
/// </para>
/// <para>
/// <b>Placement</b> follows <see cref="PopupPositioner"/> in points of the main window's view (one point is one logical
/// pixel), on the screen's device pixel grid. The work area is that view inside its safe area, above the on-screen keyboard: a popup never goes under the
/// notch, the home indicator or the keyboard, and never past the screen.
/// </para>
/// <para>
/// <b>Input and dismissal.</b> Touches on a popup's content reach its own view; a touch outside it, in the margin
/// around the content too, reaches the view beneath (another popup's or the main window's), which the core takes as a
/// press outside the popup; a touch on another view the application put in the main window's view asks the popups to
/// close, as hit-testing finds it. A popup's text-input state is moved into the main window's view and applied there,
/// since that view holds the keyboard and the input method; the text it types reaches the main window, and the core
/// passes it on. The main window asks its popups to close when its size changes (the device turned).
/// </para>
/// </remarks>
internal sealed partial class iOSWindow : IPlatformPopup
{
    private readonly iOSWindow? _popupOwner;
    private List<iOSWindow>? _popups;
    private PopupRequest _popupRequest;
    private PopupPlacement _placement;

    // Text-input state: what this window's own content asked for, and which popup's state applies instead.
    private TextInputState _ownTextInput;
    private iOSWindow? _textInputPopup;

    // The time of the last touch on another view that asked the popups to close: hit-testing may ask twice per touch.
    private double _otherViewTouchTime = -1;

    /// <summary>Creates a popup of <paramref name="owner"/>; see the remarks of this part.</summary>
    private iOSWindow(iOSWindow owner, in PopupRequest request, IWindowEvents events)
    {
        _platform = owner._platform;
        _uiWindow = owner._uiWindow;
        _viewController = owner._viewController;
        _events = events;
        _popupOwner = owner;
        _popupRequest = request;

        Resolve(request, out CGRect frame, out _placement);
        _view = new FujuMetalView(frame)
        {
            AutoresizingMask = UIViewAutoresizing.None,
            Opaque = request.Opaque,
            BackgroundColor = UIColor.Clear,
            Hidden = true,
        };
        CAMetalLayer layer = _view.MetalLayer;
        layer.Opaque = request.Opaque;
        Root._view.AddSubview(_view);

        ReadGeometry(out _size, out _scale, out _pixelSize);
        layer.ContentsScale = _scale;
        _renderer = MetalRenderer.ForLayer((nint)layer.Handle, transparent: !request.Opaque);
        _renderer.ContentsLost = () => _events.OnRendererReset();
        _renderer.Resize(_pixelSize);

        _highestFrameRate = owner._highestFrameRate;
        _displayLink = CreateDisplayLink(OnDisplayLink);

        _view.AttachWindow(this);
        (owner._popups ??= []).Add(this);
    }

    /// <summary>The main window: this one, or the one its popups go up to.</summary>
    private iOSWindow Root
    {
        get
        {
            iOSWindow window = this;
            while (window._popupOwner is { } owner)
                window = owner;
            return window;
        }
    }

    /// <inheritdoc/>
    public PopupPlacement Placement => _placement;

    /// <summary>
    /// Whether a touch at <paramref name="point"/>, in the view's points, is the window's: a popup's margin around its
    /// content (where the shadow is drawn) lets it through to the view beneath, as if the popup were only its content.
    /// </summary>
    internal bool TakesTouchAt(CGPoint point)
    {
        if (_popupOwner is null)
            return true;
        float margin = Math.Max(0, _popupRequest.Margin);
        CGRect bounds = _view.Bounds;
        return point.X >= margin && point.Y >= margin && point.X < bounds.Width - margin && point.Y < bounds.Height - margin;
    }

    /// <inheritdoc/>
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        return _closed ? null : new iOSWindow(this, request, events);
    }

    /// <inheritdoc/>
    public void Place(in PopupRequest request)
    {
        if (_closed || _popupOwner is null)
            return;
        _popupRequest = request;
        Resolve(request, out CGRect frame, out _placement);
        SetPopupFrame(frame);
        OnGeometryChanged();
    }

    /// <summary>
    /// The room a popup keeps from the edges of the screen where the safe area keeps none, in logical pixels, as the
    /// system's own menus do.
    /// </summary>
    private const float ScreenEdgeGap = 8;

    /// <summary>The view's frame in the main window's view, and where the content goes relative to the owner.</summary>
    private void Resolve(in PopupRequest request, out CGRect frame, out PopupPlacement placement)
    {
        iOSWindow owner = _popupOwner!;
        iOSWindow root = owner.Root;
        CGPoint origin = ReferenceEquals(owner, root) ? CGPoint.Empty : owner._view.Frame.Location;
        Rect anchor = new((float)origin.X + request.Anchor.X, (float)origin.Y + request.Anchor.Y, request.Anchor.Width, request.Anchor.Height);

        CGRect bounds = root._view.Bounds;
        // Inside the safe area and above the keyboard, and never flush with the screen's edge.
        Edges safe = root._safeAreaInsets;
        float left = Math.Max(safe.Left, ScreenEdgeGap), top = Math.Max(safe.Top, ScreenEdgeGap);
        float right = Math.Max(safe.Right, ScreenEdgeGap), bottom = Math.Max(Math.Max(safe.Bottom, root._keyboardInsets.Bottom), ScreenEdgeGap);
        Rect work = new(left, top,
            Math.Max(0, (float)bounds.Width - left - right),
            Math.Max(0, (float)bounds.Height - top - bottom));

        PopupPlacement placed = PopupPositioner.Place(request, anchor, work, 1, root._scale);
        float margin = Math.Max(0, request.Margin);
        frame = new CGRect(placed.Bounds.X - margin, placed.Bounds.Y - margin, placed.Bounds.Width + 2 * margin, placed.Bounds.Height + 2 * margin);
        placement = new PopupPlacement(
            new Rect(placed.Bounds.X - (float)origin.X, placed.Bounds.Y - (float)origin.Y, placed.Bounds.Width, placed.Bounds.Height), placed.Side);
    }

    /// <summary>
    /// The work area changed (the on-screen keyboard came or went, the safe area changed): this window's popups are
    /// placed again with their last requests, a popup's own popups after it, and each that moved says so.
    /// </summary>
    private void PlacePopupsAgain()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        foreach (iOSWindow popup in popups.ToArray())
        {
            if (popup._closed)
                continue;
            CGRect frame = popup._view.Frame;
            PopupPlacement placement = popup._placement;
            popup.Resolve(popup._popupRequest, out CGRect next, out popup._placement);
            if (next != frame)
            {
                popup.SetPopupFrame(next);
                popup.OnGeometryChanged();
            }
            if (!popup._placement.Equals(placement) && !popup._closed)
                popup._events.OnPlacementChanged();
            popup.PlacePopupsAgain();
        }
    }

    /// <summary>The window's size changed: its popups are asked to close.</summary>
    private void RequestPopupsClose()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            if (i < popups.Count && !popups[i]._closed)
                popups[i]._events.OnCloseRequested();
        }
    }

    /// <summary>
    /// A touch starting at <paramref name="timestamp"/> lands on a view the application put in this window's view (an
    /// embedded web view, say) rather than on the window or a popup's content: a press outside the popups, which are
    /// asked to close, once for the touch. Neither the window's view nor a popup's gets the touch, so the core cannot
    /// take it as one.
    /// </summary>
    internal void OnTouchOnOtherView(double timestamp)
    {
        if (_closed || _popupOwner is not null || _popups is not { Count: > 0 } || timestamp == _otherViewTouchTime)
            return;
        _otherViewTouchTime = timestamp;
        RequestPopupsClose();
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
        if (owner._textInputPopup == this)
        {
            owner._textInputPopup = null;
            owner.ApplyTextInput(owner._ownTextInput);
        }
    }

    /// <summary>
    /// A text-input state from this window's content. A popup passes it to its owner, moved into the owner's view; a
    /// window keeps its own and applies it unless one of its popups' applies.
    /// </summary>
    private bool RouteTextInput(in TextInputState state)
    {
        if (_popupOwner is { } owner)
        {
            owner.OnPopupTextInput(this, state);
            return true;
        }

        _ownTextInput = state;
        return _textInputPopup is not null;
    }

    private void OnPopupTextInput(iOSWindow popup, in TextInputState state)
    {
        if (_closed)
            return;
        if (_popupOwner is { } owner)
        {
            // A popup of a popup: on to the main window, which holds the keyboard.
            CGPoint at = popup._view.Frame.Location, mine = _view.Frame.Location;
            Rect moved = state.CaretBounds;
            owner.OnPopupTextInput(this, state with { CaretBounds = new Rect((float)(at.X - mine.X) + moved.X, (float)(at.Y - mine.Y) + moved.Y, moved.Width, moved.Height) });
            return;
        }

        if (state.IsActive)
        {
            CGPoint at = popup._view.Frame.Location;
            Rect caret = state.CaretBounds;
            _textInputPopup = popup;
            ApplyTextInput(state with { CaretBounds = new Rect((float)at.X + caret.X, (float)at.Y + caret.Y, caret.Width, caret.Height) });
        }
        else if (_textInputPopup == popup)
        {
            _textInputPopup = null;
            ApplyTextInput(_ownTextInput);
        }
    }
}
