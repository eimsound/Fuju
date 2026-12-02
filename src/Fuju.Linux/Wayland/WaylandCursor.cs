using Fuju.Linux.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>
/// Sets the pointer's cursor: by shape name through <c>wp_cursor_shape_v1</c> where the compositor offers it (it then
/// draws the user's theme at the right scale itself), otherwise from the cursor theme through libwayland-cursor on a
/// surface of the platform's own.
/// </summary>
/// <remarks>
/// The fallback loads the theme named by <c>XCURSOR_THEME</c> (default: the theme's own default) at <c>XCURSOR_SIZE</c>
/// (default 24) times the window's integer scale, and shows the first image of each cursor (animated cursors such as
/// <c>wait</c> do not animate). Names are the CSS names that current themes ship, with the X11 names older themes
/// use as second choice.
/// </remarks>
internal sealed unsafe class WaylandCursor : IDisposable
{
    private readonly WaylandDisplay _display;
    private readonly WaylandSeat _seat;
    private nint _shapeDevice;

    // Theme fallback.
    private nint _theme;
    private int _themeScale;
    private nint _surface;
    private bool _themeUnavailable;

    public WaylandCursor(WaylandDisplay display, WaylandSeat seat)
    {
        _display = display;
        _seat = seat;
        OnPointerCreated();
    }

    /// <summary>Whether cursors are set by shape (cursor-shape-v1) rather than from the theme.</summary>
    public bool UsesShapes => _shapeDevice != 0;

    /// <summary>The shape last set, for tests.</summary>
    public CursorShape Current { get; private set; }

    public void OnPointerCreated()
    {
        if (_shapeDevice == 0 && _display.CursorShapeManager != 0 && _seat.Pointer != 0)
            _shapeDevice = WpCursorShapeManagerV1.GetPointer(_display.CursorShapeManager, _seat.Pointer);
    }

    public void OnPointerDestroyed()
    {
        if (_shapeDevice != 0)
            WpCursorShapeDeviceV1.Destroy(_shapeDevice);
        _shapeDevice = 0;
    }

    /// <summary>Shows <paramref name="shape"/> for the pointer that entered with <paramref name="serial"/>.</summary>
    public void Set(uint serial, CursorShape shape, int scale)
    {
        Current = shape;
        nint pointer = _seat.Pointer;
        if (pointer == 0)
            return;
        if (shape == CursorShape.Hidden)
        {
            WlPointer.SetCursor(pointer, serial, 0, 0, 0);
            return;
        }
        if (_shapeDevice != 0)
        {
            WpCursorShapeDeviceV1.SetShape(_shapeDevice, serial, ShapeOf(shape));
            return;
        }
        SetFromTheme(pointer, serial, shape, Math.Max(1, scale));
    }

    public void Dispose()
    {
        OnPointerDestroyed();
        if (_surface != 0)
            WlSurface.Destroy(_surface);
        _surface = 0;
        if (_theme != 0)
            WaylandCursorLibrary.ThemeDestroy(_theme);
        _theme = 0;
    }

    /// <summary>The cursor-shape-v1 shape of a contract cursor.</summary>
    internal static uint ShapeOf(CursorShape shape) => shape switch
    {
        CursorShape.PointingHand => WpCursorShapeDeviceV1.Shape.Pointer,
        CursorShape.Text => WpCursorShapeDeviceV1.Shape.Text,
        CursorShape.VerticalText => WpCursorShapeDeviceV1.Shape.VerticalText,
        CursorShape.Crosshair => WpCursorShapeDeviceV1.Shape.Crosshair,
        CursorShape.Grab => WpCursorShapeDeviceV1.Shape.Grab,
        CursorShape.Grabbing => WpCursorShapeDeviceV1.Shape.Grabbing,
        CursorShape.NotAllowed => WpCursorShapeDeviceV1.Shape.NotAllowed,
        CursorShape.Copy => WpCursorShapeDeviceV1.Shape.Copy,
        CursorShape.Link => WpCursorShapeDeviceV1.Shape.Alias,
        CursorShape.ContextMenu => WpCursorShapeDeviceV1.Shape.ContextMenu,
        CursorShape.Help => WpCursorShapeDeviceV1.Shape.Help,
        CursorShape.Wait => WpCursorShapeDeviceV1.Shape.Wait,
        CursorShape.Progress => WpCursorShapeDeviceV1.Shape.Progress,
        CursorShape.Move => WpCursorShapeDeviceV1.Shape.Move,
        CursorShape.ResizeLeftRight => WpCursorShapeDeviceV1.Shape.EwResize,
        CursorShape.ResizeUpDown => WpCursorShapeDeviceV1.Shape.NsResize,
        CursorShape.ResizeTopLeftBottomRight => WpCursorShapeDeviceV1.Shape.NwseResize,
        CursorShape.ResizeTopRightBottomLeft => WpCursorShapeDeviceV1.Shape.NeswResize,
        CursorShape.ResizeColumn => WpCursorShapeDeviceV1.Shape.ColResize,
        CursorShape.ResizeRow => WpCursorShapeDeviceV1.Shape.RowResize,
        CursorShape.ZoomIn => WpCursorShapeDeviceV1.Shape.ZoomIn,
        CursorShape.ZoomOut => WpCursorShapeDeviceV1.Shape.ZoomOut,
        _ => WpCursorShapeDeviceV1.Shape.Default,
    };

    /// <summary>Theme names of a cursor: the CSS name, then the X11 name older themes use.</summary>
    internal static (string Css, string X11) ThemeNames(CursorShape shape) => shape switch
    {
        CursorShape.PointingHand => ("pointer", "hand2"),
        CursorShape.Text => ("text", "xterm"),
        CursorShape.VerticalText => ("vertical-text", "xterm"),
        CursorShape.Crosshair => ("crosshair", "crosshair"),
        CursorShape.Grab => ("grab", "hand1"),
        CursorShape.Grabbing => ("grabbing", "fleur"),
        CursorShape.NotAllowed => ("not-allowed", "crossed_circle"),
        CursorShape.Copy => ("copy", "copy"),
        CursorShape.Link => ("alias", "link"),
        CursorShape.ContextMenu => ("context-menu", "left_ptr"),
        CursorShape.Help => ("help", "question_arrow"),
        CursorShape.Wait => ("wait", "watch"),
        CursorShape.Progress => ("progress", "left_ptr_watch"),
        CursorShape.Move => ("move", "fleur"),
        CursorShape.ResizeLeftRight => ("ew-resize", "sb_h_double_arrow"),
        CursorShape.ResizeUpDown => ("ns-resize", "sb_v_double_arrow"),
        CursorShape.ResizeTopLeftBottomRight => ("nwse-resize", "bottom_right_corner"),
        CursorShape.ResizeTopRightBottomLeft => ("nesw-resize", "bottom_left_corner"),
        CursorShape.ResizeColumn => ("col-resize", "sb_h_double_arrow"),
        CursorShape.ResizeRow => ("row-resize", "sb_v_double_arrow"),
        CursorShape.ZoomIn => ("zoom-in", "left_ptr"),
        CursorShape.ZoomOut => ("zoom-out", "left_ptr"),
        _ => ("default", "left_ptr"),
    };

    private void SetFromTheme(nint pointer, uint serial, CursorShape shape, int scale)
    {
        if (_themeUnavailable)
            return;
        if (_theme == 0 || _themeScale != scale)
        {
            if (WaylandCursorLibrary.Load() is not null)
            {
                _themeUnavailable = true;
                return;
            }
            if (_theme != 0)
                WaylandCursorLibrary.ThemeDestroy(_theme);
            int size = 24;
            if (int.TryParse(Environment.GetEnvironmentVariable("XCURSOR_SIZE"), out int requested) && requested > 0)
                size = requested;
            string? themeName = Environment.GetEnvironmentVariable("XCURSOR_THEME");
            if (string.IsNullOrEmpty(themeName))
            {
                _theme = WaylandCursorLibrary.ThemeLoad(null, size * scale, _display.Shm);
            }
            else
            {
                fixed (byte* name = Utf8Z(themeName))
                    _theme = WaylandCursorLibrary.ThemeLoad(name, size * scale, _display.Shm);
            }
            _themeScale = scale;
            if (_theme == 0)
            {
                _themeUnavailable = true;
                return;
            }
        }

        // The names of each shape are converted once and kept: setting a cursor happens on hover.
        int index = (int)shape;
        s_names ??= new byte[(int)CursorShape.Hidden + 1][][];
        if (s_names[index] is null)
        {
            (string css, string x11) = ThemeNames(shape);
            s_names[index] = [Utf8Z(css), Utf8Z(x11)];
        }
        WlCursor* cursor;
        fixed (byte* css = s_names[index][0])
            cursor = WaylandCursorLibrary.ThemeGetCursor(_theme, css);
        if (cursor == null)
        {
            fixed (byte* x11 = s_names[index][1])
                cursor = WaylandCursorLibrary.ThemeGetCursor(_theme, x11);
        }
        if (cursor == null || cursor->ImageCount == 0)
            return;
        WlCursorImage* image = cursor->Images[0];
        nint buffer = WaylandCursorLibrary.ImageGetBuffer(image);
        if (buffer == 0)
            return;

        if (_surface == 0)
            _surface = WlCompositor.CreateSurface(_display.Compositor);
        WlSurface.SetBufferScale(_surface, scale);
        WlSurface.Attach(_surface, buffer, 0, 0);
        WlSurface.DamageBuffer(_surface, 0, 0, (int)image->Width, (int)image->Height);
        WlSurface.Commit(_surface);
        WlPointer.SetCursor(pointer, serial, _surface, (int)(image->HotspotX / scale), (int)(image->HotspotY / scale));
    }

    private static byte[][][]? s_names;

    /// <summary>A NUL-terminated UTF-8 copy of a string.</summary>
    internal static byte[] Utf8Z(string text)
    {
        byte[] bytes = new byte[System.Text.Encoding.UTF8.GetByteCount(text) + 1];
        System.Text.Encoding.UTF8.GetBytes(text, bytes);
        return bytes;
    }
}

/// <summary>struct wl_cursor_image.</summary>
internal struct WlCursorImage
{
    public uint Width;
    public uint Height;
    public uint HotspotX;
    public uint HotspotY;
    public uint Delay;
}

/// <summary>struct wl_cursor.</summary>
internal unsafe struct WlCursor
{
    public uint ImageCount;
    public WlCursorImage** Images;
    public byte* Name;
}

/// <summary>libwayland-cursor, opened when the compositor has no cursor-shape-v1 and a cursor is first set.</summary>
internal static unsafe class WaylandCursorLibrary
{
    public static delegate* unmanaged<byte*, int, nint, nint> ThemeLoad;
    public static delegate* unmanaged<nint, void> ThemeDestroy;
    public static delegate* unmanaged<nint, byte*, WlCursor*> ThemeGetCursor;
    public static delegate* unmanaged<WlCursorImage*, nint> ImageGetBuffer;

    private static bool s_loaded;
    private static string? s_error;

    public static string? Load()
    {
        if (s_loaded)
            return s_error;
        s_loaded = true;
        SharedLibrary lib = SharedLibrary.Open(Libraries.WaylandCursor);
        ThemeLoad = (delegate* unmanaged<byte*, int, nint, nint>)lib.Symbol("wl_cursor_theme_load"u8);
        ThemeDestroy = (delegate* unmanaged<nint, void>)lib.Symbol("wl_cursor_theme_destroy"u8);
        ThemeGetCursor = (delegate* unmanaged<nint, byte*, WlCursor*>)lib.Symbol("wl_cursor_theme_get_cursor"u8);
        ImageGetBuffer = (delegate* unmanaged<WlCursorImage*, nint>)lib.Symbol("wl_cursor_image_get_buffer"u8);
        return s_error = lib.Error;
    }
}
