using Android.Graphics;
using Android.Views;
using Android.Widget;
using Android.Window;
using Fuju.Platform;
using Fuju.Wgpu;
using Fuju.Wgpu.Interop;

namespace Fuju.Android;

/// <summary>Popups: an <see cref="AndroidWindow"/> that is a popup of another, and a window's own popups.</summary>
/// <remarks>
/// <para>
/// <b>The view.</b> A popup is a <see cref="FujuSurfaceView"/> of its own, added beside the main window's view in the
/// activity's content (every popup of a window, a submenu's too, in the order they open), with its surface over the
/// activity's window: over the main view and over the views an application puts beside it, a web view's. It draws with
/// the main window's device into a renderer of its own, which gets its surface once the view is laid out; until it has
/// drawn, the popup shows nothing. Unless the request is opaque its surface is translucent: the core draws the
/// content's shadow in the margin.
/// </para>
/// <para>
/// <b>Placement</b> follows <see cref="PopupPositioner"/> in the main window's logical pixels, on its device pixel grid. The work area is that
/// window inside its safe area, above the on-screen keyboard: a popup never goes under the system bars, the cutout or
/// the keyboard. The view's frame is the placed rectangle rounded to device pixels.
/// </para>
/// <para>
/// <b>Input and dismissal.</b> Touches on a popup's content reach its own view; a touch outside it, in the margin
/// around the content too, reaches the view beneath (another popup's or the main window's), which the core takes as a
/// press outside the popup; a touch on another view of the application's asks the popups to close, as the activity sees
/// it before the view does. A popup's view never takes focus: keys and the input method stay with the main window's
/// view, the core passes them on, and a popup's text-input state is moved into the main window's and applied there. The
/// back gesture closes the last popup opened. The main window asks its popups to close when its size changes (the
/// device turned).
/// </para>
/// </remarks>
internal sealed unsafe partial class AndroidWindow : IPlatformPopup
{
    private readonly AndroidWindow? _popupOwner;
    private List<AndroidWindow>? _popups;
    private PopupRequest _popupRequest;
    private PopupPlacement _placement;
    private PixelRect _popupFrame;
    private BackCallback? _backCallback;
    private bool _backTaken;

    // Text-input state: what this window's own content asked for, and which popup's state applies instead.
    private TextInputState _ownTextInput;
    private AndroidWindow? _textInputPopup;

    /// <summary>Creates a popup of <paramref name="owner"/>; see the remarks of this part.</summary>
    private AndroidWindow(AndroidWindow owner, in PopupRequest request, IWindowEvents events)
    {
        _platform = owner._platform;
        _events = events;
        _frameCallback = new FrameCallback(this);
        _popupOwner = owner;
        _popupRequest = request;
        _scale = owner._scale;
        _context = owner._context;

        Resolve(request, out _popupFrame, out _placement);
        _pixelSize = new PixelSize(Math.Max(1, _popupFrame.Width), Math.Max(1, _popupFrame.Height));
        _size = new Size(_pixelSize.Width / _scale, _pixelSize.Height / _scale);
        _renderer = WgpuRenderer.ForPendingSurface(_context, _pixelSize, WGPUPresentMode.Fifo, transparent: !request.Opaque);
        _renderer.ContentsLost = () => _events.OnRendererReset();

        FujuSurfaceView main = Root._view!; // A window without its activity yet opens no popup (CreatePopup).
        _view = new FujuSurfaceView(main.Context!)
        {
            Focusable = false,
            FocusableInTouchMode = false,
        };
        _view.SetZOrderOnTop(true);
        if (!request.Opaque)
            _view.Holder?.SetFormat(Format.Translucent);
        _view.AttachWindow(this);
        (main.Parent as ViewGroup)?.AddView(_view, LayoutFor(_popupFrame));
        (owner._popups ??= []).Add(this);
        Root.UpdateBackCallback();
    }

    /// <summary>The main window: this one, or the one its popups go up to.</summary>
    private AndroidWindow Root
    {
        get
        {
            AndroidWindow window = this;
            while (window._popupOwner is { } owner)
                window = owner;
            return window;
        }
    }

    private bool IsPopup => _popupOwner is not null;

    /// <summary>
    /// Whether a touch that starts at (<paramref name="x"/>, <paramref name="y"/>), in the view's pixels, is the window's:
    /// a popup's margin around its content (where the shadow is drawn) lets it through to the view beneath, as if the
    /// popup were only its content.
    /// </summary>
    private bool TakesTouchAt(float x, float y)
    {
        if (_popupOwner is null)
            return true;
        float margin = Math.Max(0, _popupRequest.Margin) * _scale;
        return x >= margin && y >= margin && x < _popupFrame.Width - margin && y < _popupFrame.Height - margin;
    }

    /// <inheritdoc/>
    public PopupPlacement Placement => _placement;

    /// <inheritdoc/>
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        return _closed || Root._view is null ? null : new AndroidWindow(this, request, events);
    }

    /// <inheritdoc/>
    public void Place(in PopupRequest request)
    {
        if (_closed || _popupOwner is null)
            return;
        _popupRequest = request;
        Resolve(request, out _popupFrame, out _placement);
        _view!.LayoutParameters = LayoutFor(_popupFrame);
        UpdateGeometry(_popupFrame.Width, _popupFrame.Height, _scale);
    }

    /// <summary>
    /// The room a popup keeps from the edges of the window where the safe area keeps none, in logical pixels, as the
    /// system's own menus do.
    /// </summary>
    private const float ScreenEdgeGap = 8;

    /// <summary>
    /// The view's frame in device pixels of the main window's view, and where the content goes relative to the owner.
    /// </summary>
    private void Resolve(in PopupRequest request, out PixelRect frame, out PopupPlacement placement)
    {
        AndroidWindow owner = _popupOwner!;
        AndroidWindow root = owner.Root;
        float scale = root._scale;
        Point origin = ReferenceEquals(owner, root)
            ? default
            : new Point(owner._popupFrame.X / scale, owner._popupFrame.Y / scale);
        Rect anchor = new(origin.X + request.Anchor.X, origin.Y + request.Anchor.Y, request.Anchor.Width, request.Anchor.Height);

        // Inside the safe area and above the keyboard, and never flush with the window's edge.
        Edges safe = root._safeAreaInsets;
        float workLeft = Math.Max(safe.Left, ScreenEdgeGap), workTop = Math.Max(safe.Top, ScreenEdgeGap);
        float workRight = Math.Max(safe.Right, ScreenEdgeGap), workBottom = Math.Max(Math.Max(safe.Bottom, root._keyboardInsets.Bottom), ScreenEdgeGap);
        Rect work = new(workLeft, workTop,
            Math.Max(0, root._size.Width - workLeft - workRight),
            Math.Max(0, root._size.Height - workTop - workBottom));

        PopupPlacement placed = PopupPositioner.Place(request, anchor, work, 1, scale);
        float margin = Math.Max(0, request.Margin);
        int left = (int)MathF.Round((placed.Bounds.X - margin) * scale);
        int top = (int)MathF.Round((placed.Bounds.Y - margin) * scale);
        int right = (int)MathF.Round((placed.Bounds.Right + margin) * scale);
        int down = (int)MathF.Round((placed.Bounds.Bottom + margin) * scale);
        frame = new PixelRect(left, top, Math.Max(1, right - left), Math.Max(1, down - top));

        // The content's rectangle in the owner's coordinates, from the frame as rounded.
        float x = (left / scale) + margin, y = (top / scale) + margin;
        placement = new PopupPlacement(
            new Rect(x - origin.X, y - origin.Y, placed.Bounds.Width, placed.Bounds.Height), placed.Side);
    }

    private static FrameLayout.LayoutParams LayoutFor(PixelRect frame) =>
        new(frame.Width, frame.Height) { LeftMargin = frame.X, TopMargin = frame.Y, Gravity = GravityFlags.Left | GravityFlags.Top };

    /// <summary>
    /// The work area changed (the on-screen keyboard came or went): this window's popups are placed again with their
    /// last requests, a popup's own popups after it, and each that moved says so.
    /// </summary>
    private void PlacePopupsAgain()
    {
        if (_popups is not { Count: > 0 } popups)
            return;
        foreach (AndroidWindow popup in popups.ToArray())
        {
            if (popup._closed)
                continue;
            PixelRect frame = popup._popupFrame;
            PopupPlacement placement = popup._placement;
            popup.Resolve(popup._popupRequest, out popup._popupFrame, out popup._placement);
            if (!popup._popupFrame.Equals(frame))
            {
                popup._view!.LayoutParameters = LayoutFor(popup._popupFrame);
                popup.UpdateGeometry(popup._popupFrame.Width, popup._popupFrame.Height, popup._scale);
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
    /// A touch reaching the activity, before any view has it. One that starts on another view of the application's (an
    /// embedded web view, say) rather than on this window or a popup's content is a press outside the popups, which
    /// are asked to close: neither the window's view nor a popup's sees it, so the core cannot take it as one.
    /// </summary>
    internal void OnActivityTouch(MotionEvent ev)
    {
        if (_closed || ev.ActionMasked != MotionEventActions.Down || _popups is not { Count: > 0 } || _view?.Parent is not ViewGroup parent)
            return;
        if (!TouchStartsOnFuju(parent, ev.GetX(), ev.GetY()))
            RequestPopupsClose();
    }

    /// <summary>
    /// Whether a touch at (<paramref name="x"/>, <paramref name="y"/>), in the activity window's pixels, goes to a view
    /// of Fuju's among <paramref name="parent"/>'s children: the topmost child under it that takes it, as the touch is
    /// dispatched, the margin of a popup passing it on.
    /// </summary>
    private static bool TouchStartsOnFuju(ViewGroup parent, float x, float y)
    {
        int[] position = new int[2];
        for (int i = parent.ChildCount - 1; i >= 0; i--)
        {
            if (parent.GetChildAt(i) is not { Visibility: ViewStates.Visible } child)
                continue;
            child.GetLocationInWindow(position);
            float localX = x - position[0], localY = y - position[1];
            if (localX < 0 || localY < 0 || localX >= child.Width || localY >= child.Height)
                continue;
            if (child is not FujuSurfaceView { Window: { } window })
                return false;
            if (window.TakesTouchAt(localX, localY))
                return true;
        }

        return true;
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

    /// <summary>
    /// A popup is closing: its surface goes before its view does, it leaves its owner, and its text-input state stops
    /// applying.
    /// </summary>
    private void ClosePopupView()
    {
        if (_popupOwner is not { } owner)
            return;
        _renderer.ReleaseSurface();
        ReleaseNativeWindow();
        (_view?.Parent as ViewGroup)?.RemoveView(_view);

        owner._popups?.Remove(this);
        if (owner._textInputPopup == this)
        {
            owner._textInputPopup = null;
            owner.ApplyTextInput(owner._ownTextInput);
        }
        Root.UpdateBackCallback();
    }

    /// <summary>The last popup opened, in the whole chain from this window.</summary>
    private AndroidWindow? TopPopup()
    {
        AndroidWindow? top = null;
        for (AndroidWindow window = this; window._popups is { Count: > 0 } popups;)
        {
            AndroidWindow last = popups[^1];
            if (last._closed)
                break;
            top = window = last;
        }
        return top;
    }

    /// <summary>The back gesture or key: the last popup opened is asked to close, else the window leaves full screen. Whether it did either.</summary>
    private bool TakeBack()
    {
        if (_closed)
            return false;
        if (TopPopup() is { } top)
        {
            top._events.OnCloseRequested();
            return true;
        }

        if (!_fullScreen)
            return false;
        SetState(WindowState.Normal);
        return true;
    }

    /// <summary>
    /// While the main window has popups or is full screen, the back gesture closes them and leaves it (Android 13 and later deliver it as a callback,
    /// not as the back key).
    /// </summary>
    private void UpdateBackCallback()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33) || _popupOwner is not null ||
            _activity?.OnBackInvokedDispatcher is not { } dispatcher)
            return;
        bool wanted = !_closed && (_fullScreen || _popups is { Count: > 0 });
        if (wanted && _backCallback is null)
        {
            _backCallback = new BackCallback(this);
            dispatcher.RegisterOnBackInvokedCallback(IOnBackInvokedDispatcher.PriorityDefault, _backCallback);
        }
        else if (!wanted && _backCallback is { } callback)
        {
            _backCallback = null;
            dispatcher.UnregisterOnBackInvokedCallback(callback);
            callback.Dispose();
        }
    }

    /// <summary>The back key before Android 13: does what the back gesture does, and its release goes with it.</summary>
    private bool OnBackKey(KeyEventKind kind)
    {
        if (kind == KeyEventKind.Down)
        {
            _backTaken = TakeBack();
            return _backTaken;
        }
        bool consumed = _backTaken;
        _backTaken = false;
        return consumed;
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

    private void OnPopupTextInput(AndroidWindow popup, in TextInputState state)
    {
        if (_closed)
            return;
        float scale = Root._scale;
        if (_popupOwner is { } owner)
        {
            // A popup of a popup: on to the main window, which holds the keyboard.
            Rect moved = state.CaretBounds;
            float dx = (popup._popupFrame.X - _popupFrame.X) / scale, dy = (popup._popupFrame.Y - _popupFrame.Y) / scale;
            owner.OnPopupTextInput(this, state with { CaretBounds = new Rect(dx + moved.X, dy + moved.Y, moved.Width, moved.Height) });
            return;
        }

        if (state.IsActive)
        {
            Rect caret = state.CaretBounds;
            _textInputPopup = popup;
            ApplyTextInput(state with
            {
                CaretBounds = new Rect((popup._popupFrame.X / scale) + caret.X, (popup._popupFrame.Y / scale) + caret.Y, caret.Width, caret.Height),
            });
        }
        else if (_textInputPopup == popup)
        {
            _textInputPopup = null;
            ApplyTextInput(_ownTextInput);
        }
    }

    private sealed class BackCallback(AndroidWindow window) : Java.Lang.Object, IOnBackInvokedCallback
    {
        public void OnBackInvoked() => window.TakeBack();
    }
}
