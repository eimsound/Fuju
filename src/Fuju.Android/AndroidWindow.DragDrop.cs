using Android.Content;
using Android.Graphics;
using Android.Views;
using Fuju.Input;
using Fuju.Platform;
using AndroidUri = Android.Net.Uri;
using FujuPoint = Fuju.Point;

namespace Fuju.Android;

/// <summary>
/// Android drag and drop for the window, on its view: an <c>OnDragListener</c> when the core's first drop target or
/// drag source mounts, and drags started with <c>startDragAndDrop</c>. Nothing of it is set up before then.
/// </summary>
/// <remarks>
/// <para>
/// <b>Dropping.</b> A drag's formats are read from its description's media types: text for <c>text/plain</c> and
/// <c>text/html</c>, a URL for <c>text/uri-list</c>, files for any other content type. Android gives the data only on
/// the drop: text and URLs from the items, and files as the items' <c>content://</c> URIs, which the drop's permissions
/// (<c>requestDragAndDropPermissions</c>) open for reading, and for writing when the source allowed it. A drag this
/// application started is recognised by its local state. Android has no move or link between applications, and
/// reports only whether a drop was taken; within the application a drop has the effect the target chose.
/// </para>
/// <para>
/// <b>Dragging.</b> Android starts drags as its applications do: a long press of a finger or a pen lifts the drag
/// source pressed, and so does a press of the mouse that moves past the touch slop; a move of a finger scrolls as it
/// would without the drag source. The drag carries its text and URL to other applications; custom formats and files
/// stay within the application, which receives the drag's own objects.
/// </para>
/// </remarks>
internal sealed partial class AndroidWindow : IPlatformDragDrop
{
    private IDropEvents? _dropEvents;
    private DragListener? _dragListener;
    private DragGesture? _dragGesture;
    private AndroidDragData? _dragOver; // The data of the drag over the window, from its first position to its drop or exit.
    private bool _dragInside;
    private bool _dropped; // The drag over the window was dropped: positions the system had queued before are stale.

    /// <inheritdoc/>
    /// <remarks>The system's touch slop (<c>ViewConfiguration.getScaledTouchSlop</c>), in logical pixels.</remarks>
    public float DragThreshold => (ViewConfiguration.Get(_view?.Context ?? global::Android.App.Application.Context)?.ScaledTouchSlop ?? 8 * _scale) / _scale;

    /// <summary>The device's and the user's limits of a tap and a double tap.</summary>
    private TapLimits TapSettings()
    {
        ViewConfiguration? touch = ViewConfiguration.Get(_view?.Context ?? global::Android.App.Application.Context);
        return new TapLimits
        {
            DoubleTapTimeout = TimeSpan.FromMilliseconds(ViewConfiguration.DoubleTapTimeout),
            TapTimeout = TimeSpan.FromMilliseconds(ViewConfiguration.LongPressTimeout),
            TouchSlop = (touch?.ScaledTouchSlop ?? 0) / _scale,
            DoubleTapSlop = (touch?.ScaledDoubleTapSlop ?? 0) / _scale,
        };
    }

    /// <inheritdoc/>
    public void EnableDrop(IDropEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (_dropEvents is not null || _closed)
            return;
        _dropEvents = events;
        ListenToDrags();
    }

    /// <inheritdoc/>
    public bool EnableDragGesture(Action<FujuPoint> start)
    {
        ArgumentNullException.ThrowIfNull(start);
        if (_dragGesture is null && !_closed)
        {
            _dragGesture = new DragGesture(this, start);
            ListenToDrags(); // The view hears of the end of its own drags through its listener.
        }

        return _dragGesture is not null;
    }

    private void ListenToDrags()
    {
        if (_dragListener is not null)
            return;
        _dragListener = new DragListener(this);
        _view?.SetOnDragListener(_dragListener); // A window that has no view yet gets it with the view (AttachDragListener).
    }

    /// <inheritdoc/>
    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_closed || _view is not { } view)
        {
            source.Ended(DragEffects.None);
            return;
        }

        ClipData? clip = ClipFor(source);
        var marker = new DragMarker(source);
        // Without data the drag is the application's own; with it, other applications can take its text and URL.
        int flags = clip is null ? 0 : (int)DragFlags.Global;
        bool started;
        using (var shadow = new ImageShadow(image))
            started = view.StartDragAndDrop(clip, shadow, marker, flags);
        if (!started)
            marker.End(DragEffects.None);
        else
            _dragGesture?.Started();
    }

    /// <summary>The drag's text and URL as clip data, provided now since Android takes it up front; null when it has neither.</summary>
    private static ClipData? ClipFor(IPlatformDragSource source)
    {
        string? text = null, url = null;
        foreach (DataFormat format in source.Formats)
        {
            if (format.Kind == DataFormatKind.Text)
                text ??= source.Provide(format) as string;
            else if (format.Kind == DataFormatKind.Url)
                url ??= source.Provide(format) as string;
        }

        if (url is not null && AndroidUri.Parse(url) is { } uri)
        {
            string[] types = text is null ? [ClipDescription.MimetypeTextUrilist] : [ClipDescription.MimetypeTextPlain, ClipDescription.MimetypeTextUrilist];
            return new ClipData("", types, new ClipData.Item(text ?? url, null, uri));
        }

        return text is null ? null : ClipData.NewPlainText("", text);
    }

    /// <summary>A drag event on the view; the listener's answer.</summary>
    internal bool OnDrag(DragEvent e)
    {
        var marker = e.LocalState as DragMarker;
        switch (e.Action)
        {
            case DragAction.Started:
                _dropped = false;
                // Taking part now is what brings this view the drag's later events, its end among them.
                return !_closed && (_dropEvents is not null || marker is not null);

            case DragAction.Location:
                if (_closed || _dropEvents is not { } events)
                    return false;
                if (_dropped)
                    return true;
                FujuPoint at = DragPosition(e);
                if (!_dragInside)
                {
                    // Entering carries no position; the drag enters the core at its first one.
                    _dragInside = true;
                    _dragOver = new AndroidDragData(e.ClipDescription, marker?.Source);
                    events.DragEnter(_dragOver, at, Allowed(marker), KeyModifiers.None);
                }
                else
                {
                    events.DragOver(at, Allowed(marker), KeyModifiers.None);
                }

                return true;

            case DragAction.Exited:
                LeaveDrag();
                return true;

            case DragAction.Drop:
                return Drop(e, marker);

            case DragAction.Ended:
                _dropped = false;
                LeaveDrag();
                marker?.End(e.Result ? marker.DropEffect ?? DragEffects.Copy : DragEffects.None);
                return true;

            default:
                return true;
        }
    }

    private bool Drop(DragEvent e, DragMarker? marker)
    {
        if (_closed || _dropEvents is not { } events)
            return false;
        FujuPoint at = DragPosition(e);
        if (!_dragInside)
        {
            _dragOver = new AndroidDragData(e.ClipDescription, marker?.Source);
            events.DragEnter(_dragOver, at, Allowed(marker), KeyModifiers.None);
        }

        _dragInside = false;
        _dropped = true;
        AndroidDragData? data = _dragOver;
        _dragOver = null;
        if (marker is null && data is not null)
        {
            // The grants to the items' URIs, for reading, and for writing where the source allowed it; they last as long as the activity.
            _activity?.RequestDragAndDropPermissions(e);
            data.Dropped(e.ClipData);
        }

        DragEffects effect = events.Drop(at, Allowed(marker), KeyModifiers.None);
        if (marker is not null)
            marker.DropEffect = effect;
        return effect != DragEffects.None;
    }

    private void LeaveDrag()
    {
        if (!_dragInside)
            return;
        _dragInside = false;
        _dragOver = null;
        if (!_closed)
            _dropEvents?.DragLeave();
    }

    private FujuPoint DragPosition(DragEvent e) => new(e.GetX() / _scale, e.GetY() / _scale);

    /// <summary>What the source allows: its own effects within the application; a copy from another application.</summary>
    private static DragEffects Allowed(DragMarker? marker) => marker?.Source.AllowedEffects ?? DragEffects.Copy;

    /// <summary>The scale of the view's window, for the drag's shadow.</summary>
    internal float DragScale => _scale;

    internal View? DragView => _view;

    /// <summary>A view the window shows in from now on listens to drags, if the window does.</summary>
    private void AttachDragListener(FujuSurfaceView view)
    {
        if (_dragListener is not null)
            view.SetOnDragListener(_dragListener);
    }

    private sealed class DragListener(AndroidWindow window) : Java.Lang.Object, View.IOnDragListener
    {
        public bool OnDrag(View? v, DragEvent? e) => e is not null && window.OnDrag(e);
    }

    /// <summary>
    /// Android's way of starting a drag: a long press of a finger or pen (<c>ViewConfiguration.getLongPressTimeout</c>)
    /// that stays within the touch slop, or a press of the mouse's primary button that moves past it.
    /// </summary>
    private sealed class DragGesture(AndroidWindow window, Action<FujuPoint> start)
    {
        private Java.Lang.Runnable? _longPress;
        private float _downX, _downY;
        private bool _armed;
        private bool _mouse;
        private bool _started;

        /// <summary>Follows the window's touch events.</summary>
        public void Observe(MotionEvent ev)
        {
            switch (ev.ActionMasked)
            {
                case MotionEventActions.Down:
                    Disarm();
                    _mouse = ev.GetToolType(0) == MotionEventToolType.Mouse;
                    // Only the primary button lifts (a press without a button state is one, as the window takes it).
                    if (_mouse && (ev.ButtonState & (MotionEventButtonState.Secondary | MotionEventButtonState.Tertiary)) != 0 &&
                        (ev.ButtonState & MotionEventButtonState.Primary) == 0)
                        return;
                    _armed = true;
                    _downX = ev.GetX();
                    _downY = ev.GetY();
                    if (!_mouse)
                    {
                        _longPress ??= new Java.Lang.Runnable(LongPressed);
                        window.DragView?.PostDelayed(_longPress, ViewConfiguration.LongPressTimeout);
                    }

                    break;

                case MotionEventActions.Move when _armed:
                    float dx = ev.GetX() - _downX, dy = ev.GetY() - _downY;
                    int slop = ViewConfiguration.Get(window.DragView?.Context ?? global::Android.App.Application.Context)?.ScaledTouchSlop ?? 16;
                    if ((dx * dx) + (dy * dy) <= slop * slop)
                        break;
                    Disarm();
                    if (_mouse)
                        Start(ev.GetX(), ev.GetY());
                    break;

                case MotionEventActions.PointerDown:
                case MotionEventActions.Up:
                case MotionEventActions.Cancel:
                    Disarm();
                    break;
            }
        }

        /// <summary>A drag started from the gesture.</summary>
        public void Started() => _started = true;

        private void LongPressed()
        {
            if (!_armed)
                return;
            _armed = false;
            Start(_downX, _downY);
            if (_started)
                window.DragView?.PerformHapticFeedback(FeedbackConstants.LongPress); // As a long press that lifts something does.
        }

        private void Start(float x, float y)
        {
            if (window.IsClosed)
                return;
            _started = false;
            start(new FujuPoint(x / window.DragScale, y / window.DragScale));
        }

        private void Disarm()
        {
            _armed = false;
            if (_longPress is not null)
                window.DragView?.RemoveCallbacks(_longPress);
        }
    }
}

/// <summary>
/// A drag this application started, as its local state: how a drop recognises it, and how its end reaches the source
/// once.
/// </summary>
internal sealed class DragMarker(IPlatformDragSource source) : Java.Lang.Object
{
    private bool _ended;

    public IPlatformDragSource Source { get; } = source;

    /// <summary>The effect the application's own drop target chose, when the drag was dropped on one.</summary>
    public DragEffects? DropEffect { get; set; }

    public void End(DragEffects effect)
    {
        if (_ended)
            return;
        _ended = true;
        Source.Ended(effect);
    }
}

/// <summary>The drag's picture: the rendered node, with the point pressed under the finger.</summary>
internal sealed class ImageShadow : View.DragShadowBuilder
{
    private readonly Bitmap _bitmap;
    private readonly int _touchX, _touchY;

    public ImageShadow(in DragImage image)
    {
        if (image.IsEmpty)
        {
            _bitmap = Bitmap.CreateBitmap(1, 1, Bitmap.Config.Argb8888!)!; // Android refuses an empty shadow.
            return;
        }

        // ARGB_8888 is laid out as premultiplied RGBA bytes, as the image is.
        _bitmap = Bitmap.CreateBitmap(image.Size.Width, image.Size.Height, Bitmap.Config.Argb8888!)!;
        using var pixels = Java.Nio.ByteBuffer.Wrap(image.Pixels)!;
        _bitmap.CopyPixelsFromBuffer(pixels);
        _touchX = Math.Clamp((int)(image.Hotspot.X * image.Scale), 0, image.Size.Width - 1);
        _touchY = Math.Clamp((int)(image.Hotspot.Y * image.Scale), 0, image.Size.Height - 1);
    }

    public override void OnProvideShadowMetrics(global::Android.Graphics.Point? outShadowSize, global::Android.Graphics.Point? outShadowTouchPoint)
    {
        outShadowSize?.Set(_bitmap.Width, _bitmap.Height);
        outShadowTouchPoint?.Set(_touchX, _touchY);
    }

    public override void OnDrawShadow(Canvas? canvas) => canvas?.DrawBitmap(_bitmap, 0, 0, null);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _bitmap.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// The data of a drag over the window: its formats from the description's media types, its items given on the drop.
/// </summary>
internal sealed class AndroidDragData(ClipDescription? description, IPlatformDragSource? localSource) : IPlatformDragData
{
    private ClipData? _clip;
    private bool _disposed;

    public DataFormat[] Formats { get; } = localSource?.Formats ?? ReadFormats(description);

    public IPlatformDragSource? LocalSource { get; } = localSource;

    /// <summary>The drop's items, readable from now on.</summary>
    public void Dropped(ClipData? clip) => _clip = clip;

    public void Dispose()
    {
        _disposed = true;
        _clip = null;
    }

    private static DataFormat[] ReadFormats(ClipDescription? description)
    {
        bool files = false, url = false, text = false;
        for (int i = 0; i < (description?.MimeTypeCount ?? 0); i++)
        {
            switch (description!.GetMimeType(i))
            {
                case null:
                    break;
                case ClipDescription.MimetypeTextUrilist:
                    url = true;
                    break;
                case ClipDescription.MimetypeTextPlain or ClipDescription.MimetypeTextHtml:
                    text = true;
                    break;
                case ClipDescription.MimetypeTextIntent:
                    break;
                case string type when type.StartsWith("application/vnd.android.", StringComparison.Ordinal):
                    break; // The system's own: an activity, a shortcut, a task.
                default:
                    files = true;
                    break;
            }
        }

        var formats = new List<DataFormat>(3);
        if (files)
            formats.Add(DataFormat.Files);
        if (url)
            formats.Add(DataFormat.Url);
        if (text)
            formats.Add(DataFormat.Text);
        return [.. formats];
    }

    public ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return ValueTask.FromCanceled<object?>(cancellationToken);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_clip is not { } clip)
            return new ValueTask<object?>((object?)null);
        return format.Kind switch
        {
            DataFormatKind.Text => new ValueTask<object?>(Text(clip)),
            DataFormatKind.Url => new ValueTask<object?>(Url(clip)),
            DataFormatKind.Files => new ValueTask<object?>(DroppedFiles(clip)),
            _ => new ValueTask<object?>((object?)null),
        };
    }

    /// <summary>The first item's text that is not a file's.</summary>
    private static string? Text(ClipData clip)
    {
        for (int i = 0; i < clip.ItemCount; i++)
        {
            if (clip.GetItemAt(i) is not { } item)
                continue;
            if (item.Text is { } text)
                return text;
            if (item.HtmlText is not null)
                return item.CoerceToText(AndroidStorage.Context);
        }

        return null;
    }

    /// <summary>The first item's URI that is not a file's, or the first item's text that is an absolute URL.</summary>
    private static string? Url(ClipData clip)
    {
        for (int i = 0; i < clip.ItemCount; i++)
        {
            if (clip.GetItemAt(i) is not { } item)
                continue;
            if (item.Uri is { Scheme: { } scheme } uri && scheme != ContentResolver.SchemeContent && scheme != ContentResolver.SchemeFile)
                return uri.ToString();
            if (item.Text is { } text && Uri.TryCreate(text.Trim(), UriKind.Absolute, out Uri? parsed) && !parsed.IsFile)
                return parsed.AbsoluteUri;
        }

        return null;
    }

    private static async Task<object?> DroppedFiles(ClipData clip) => await Files(clip).ConfigureAwait(true);

    /// <summary>Every item's <c>content://</c> URI, as a file or a folder; null when there is none.</summary>
    internal static async Task<StorageItem[]?> Files(ClipData clip)
    {
        var uris = new List<AndroidUri>();
        for (int i = 0; i < clip.ItemCount; i++)
        {
            if (clip.GetItemAt(i)?.Uri is { Scheme: ContentResolver.SchemeContent } uri)
                uris.Add(uri);
        }

        if (uris.Count == 0)
            return null;
        // Each item asks its provider for its name; the drop's or the clip's grant decides whether it can be written.
        return await Task.Run(() => uris.ConvertAll(AndroidStorage.ItemFor).ToArray()).ConfigureAwait(true);
    }
}
