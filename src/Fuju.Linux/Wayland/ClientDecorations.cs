using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Fuju.Linux.Interop;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;
using Fuju.Typography;
using Fuju.Typography.Unicode;

namespace Fuju.Linux.Wayland;

/// <summary>
/// The window frame the platform draws itself where the compositor does not decorate windows (GNOME's Mutter, weston):
/// a title bar that moves the window and holds the title text and minimise, maximise and close buttons, and an invisible
/// margin around the window whose edges and corners resize it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The visual design is provisional</b>: a flat title bar in the Fluent base shade (light or dark, and a muted shade
/// while the window is inactive), the window title shaped and rasterised on the CPU through <see cref="ITextSystem"/>,
/// and three glyph-less buttons drawn as strokes. It is the minimum that makes a window movable, resizable and closable.
/// </para>
/// <para>
/// <b>How.</b> One subsurface below the window's content surface, of the window's size plus the title bar and the
/// resize margin, drawn on the CPU into a <c>wl_shm</c> buffer at the next integer scale and committed in synchronised
/// mode: its changes appear together with the content's next commit, so a resize never shows a frame of one size around
/// content of another. Changes of its own (hover, focus) commit the content surface as well. The window geometry
/// (<c>xdg_surface.set_window_geometry</c>) covers the title bar and the content but not the margin, which is what
/// compositors use to place and tile windows. Maximised and tiled windows have no margin; full-screen windows no frame.
/// </para>
/// <para>
/// Pointer input on the frame: a press on the title bar starts an interactive move (<c>xdg_toplevel.move</c>), a double
/// click toggles maximisation, a secondary press opens the compositor's window menu; a press in the margin starts an
/// interactive resize from that edge or corner; the buttons act on release inside them.
/// </para>
/// <para>
/// A window with a custom title bar (<see cref="TitleBarStyle.Custom"/>) gets the frame without its title bar: only the
/// invisible resize margin, since the application draws everything else and the compositor draws nothing.
/// </para>
/// </remarks>
internal sealed unsafe class ClientDecorations : WaylandListener, IDisposable
{
    /// <summary>Height of the title bar, in logical pixels.</summary>
    internal const int TitleHeight = 32;

    /// <summary>Width of the resize margin around the window, in logical pixels.</summary>
    internal const int Margin = 8;

    /// <summary>Size of the corner areas that resize on both axes, in logical pixels, measured from the window's corner.</summary>
    internal const int CornerSize = 16;

    /// <summary>Width of each title bar button, in logical pixels.</summary>
    internal const int ButtonWidth = 46;

    /// <summary>Left padding before the window title text, in logical pixels.</summary>
    internal const int TitlePaddingLeft = 12;

    // Source: WinUI caption font size (FluentTextStyles.Caption).
    private const float TitleFontSize = 12f;

    private const string ColorGlyphSwitch = "Fuju.ColorGlyphs.IsSupported";

    [FeatureSwitchDefinition(ColorGlyphSwitch)]
    private static bool ColorGlyphsSupported => !AppContext.TryGetSwitch(ColorGlyphSwitch, out bool enabled) || enabled;

    private const uint BtnLeft = 0x110;
    private const uint BtnRight = 0x111;

    private readonly WaylandDisplay _display;
    private readonly WaylandWindow _window;
    private readonly nint _surface;
    private readonly nint _subsurface;
    private nint _buffer;
    private nint _previousBuffer;
    private int _contentWidth;
    private int _contentHeight;
    private int _scale = 1;
    private bool _maximized;
    private bool _fullscreen;
    private bool _tiled;
    private bool _activated = true;
    private Part _hover;
    private Part _pressed;
    private bool _visible = true;
    private uint _lastTitlePress;
    private readonly bool _titleBar;
    private GlyphBuffer? _glyphBuffer;
    private char[]? _sanitizedTitle;
    private char[]? _ellipsisScratch;

    /// <summary>The areas of the frame.</summary>
    internal enum Part
    {
        None,
        Title,
        Minimize,
        Maximize,
        Close,
        Top,
        Bottom,
        Left,
        Right,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
    }

    /// <param name="display">The connection.</param>
    /// <param name="window">The window it frames.</param>
    /// <param name="parent">The window's content surface.</param>
    /// <param name="titleBar">Whether to draw the title bar; without it, only the resize margin.</param>
    public ClientDecorations(WaylandDisplay display, WaylandWindow window, nint parent, bool titleBar = true)
        : base(display.Platform)
    {
        _titleBar = titleBar;
        _display = display;
        _window = window;
        _surface = WlCompositor.CreateSurface(display.Compositor);
        _subsurface = WlSubcompositor.GetSubsurface(display.Subcompositor, _surface, parent);
        WlSubsurface.PlaceBelow(_subsurface, parent);
        WlSubsurface.SetSync(_subsurface);
    }

    /// <summary>The frame's surface.</summary>
    public nint Surface => _surface;

    /// <summary>Whether the frame is shown (not while full screen).</summary>
    public bool Visible => _visible;

    /// <summary>The height the title bar adds above the content, in logical pixels (zero when hidden).</summary>
    public int TitleBarHeight => _visible && _titleBar ? TitleHeight : 0;

    /// <summary>The margin on each side, in logical pixels.</summary>
    public int CurrentMargin => _visible && !_maximized && !_tiled ? Margin : 0;

    /// <summary>The part under the pointer, for tests.</summary>
    internal Part Hovered => _hover;

    /// <summary>Whether the frame is drawn in its dark shade, as the window's content theme is (see <see cref="IPlatformWindow.SetAppearance"/>).</summary>
    public bool Dark { get; set; }

    /// <summary>The window title drawn in the title bar (see <see cref="IPlatformWindow.SetTitle"/>).</summary>
    public string Title { get; set; } = "";

    /// <summary>Applies the toplevel's states from a configure.</summary>
    public void SetStates(bool maximized, bool fullscreen, bool tiled, bool activated)
    {
        _maximized = maximized;
        _fullscreen = fullscreen;
        _tiled = tiled;
        _activated = activated;
        _visible = !fullscreen;
    }

    /// <summary>
    /// Lays the frame out for content of the given logical size and draws it; the changes apply with the content
    /// surface's next commit. Also sets the window geometry.
    /// </summary>
    public void Update(nint xdgSurface, int contentWidth, int contentHeight, int scale)
    {
        _contentWidth = contentWidth;
        _contentHeight = contentHeight;
        _scale = Math.Max(1, scale);
        int title = TitleBarHeight;
        XdgSurface.SetWindowGeometry(xdgSurface, 0, -title, contentWidth, contentHeight + title);
        int margin = CurrentMargin;
        WlSubsurface.SetPosition(_subsurface, -margin, -title - margin);
        Draw();
    }

    /// <summary>Redraws after a change of the frame's own (hover, press, focus) and shows it at once.</summary>
    public void Refresh(nint contentSurface)
    {
        Draw();
        WlSurface.Commit(contentSurface);
        _display.Flush();
    }

    /// <summary>A pointer event over the frame. Returns the cursor to show.</summary>
    public CursorShape Pointer(Point position, uint button, bool pressed, uint serial, WaylandSeat seat, nint toplevel)
    {
        Part part = HitTest(position);
        if (button == 0)
        {
            if (part != _hover)
            {
                _hover = part;
                if (IsButton(part) || IsButton(_pressed))
                    Refresh(_window.ContentSurface);
            }
            return CursorFor(part);
        }

        if (button == BtnLeft && pressed)
        {
            _pressed = part;
            switch (part)
            {
                case Part.Title:
                {
                    // Two presses within the double-click time toggle maximisation; one starts a move.
                    uint now = (uint)Environment.TickCount;
                    if (now - _lastTitlePress <= WaylandSeat.DoubleClickTime)
                    {
                        _lastTitlePress = 0;
                        ToggleMaximized(toplevel);
                    }
                    else
                    {
                        _lastTitlePress = now;
                        XdgToplevel.Move(toplevel, seat.Proxy, serial);
                    }
                    break;
                }
                case Part.Minimize or Part.Maximize or Part.Close:
                    Refresh(_window.ContentSurface);
                    break;
                case Part.None:
                    break;
                default:
                    XdgToplevel.Resize(toplevel, seat.Proxy, serial, Edge(part));
                    break;
            }
        }
        else if (button == BtnLeft && !pressed)
        {
            Part was = _pressed;
            _pressed = Part.None;
            if (was == part)
            {
                switch (part)
                {
                    case Part.Close:
                        _window.OnDecorationCloseClicked();
                        break;
                    case Part.Maximize:
                        ToggleMaximized(toplevel);
                        break;
                    case Part.Minimize:
                        XdgToplevel.SetMinimized(toplevel);
                        break;
                }
            }
            if (IsButton(was))
                Refresh(_window.ContentSurface);
        }
        else if (button == BtnRight && pressed && part == Part.Title)
        {
            int margin = CurrentMargin;
            XdgToplevel.ShowWindowMenu(toplevel, seat.Proxy, serial, (int)position.X - margin, (int)position.Y - margin - TitleBarHeight);
        }
        return CursorFor(part);
    }

    /// <summary>The pointer left the frame.</summary>
    public void Leave()
    {
        bool redraw = IsButton(_hover) || IsButton(_pressed);
        _hover = Part.None;
        _pressed = Part.None;
        if (redraw)
            Refresh(_window.ContentSurface);
    }

    /// <summary>The part of the frame at a position in the frame surface's coordinates.</summary>
    internal Part HitTest(Point p)
    {
        int margin = CurrentMargin;
        int title = TitleBarHeight;
        float width = _contentWidth + 2 * margin;
        float height = _contentHeight + title + 2 * margin;
        if (margin > 0)
        {
            bool left = p.X < margin + (p.Y < margin + CornerSize || p.Y >= height - margin - CornerSize ? CornerSize - margin : 0) && p.X < margin + CornerSize;
            bool right = p.X >= width - margin - (p.Y < margin + CornerSize || p.Y >= height - margin - CornerSize ? CornerSize - margin : 0) && p.X >= width - margin - CornerSize;
            bool top = p.Y < margin;
            bool bottom = p.Y >= height - margin;
            bool inLeftMargin = p.X < margin;
            bool inRightMargin = p.X >= width - margin;
            if (top || bottom || inLeftMargin || inRightMargin)
            {
                bool nearLeft = p.X < margin + CornerSize;
                bool nearRight = p.X >= width - margin - CornerSize;
                bool nearTop = p.Y < margin + CornerSize;
                bool nearBottom = p.Y >= height - margin - CornerSize;
                if ((top || inLeftMargin) && nearLeft && nearTop)
                    return Part.TopLeft;
                if ((top || inRightMargin) && nearRight && nearTop)
                    return Part.TopRight;
                if ((bottom || inLeftMargin) && nearLeft && nearBottom)
                    return Part.BottomLeft;
                if ((bottom || inRightMargin) && nearRight && nearBottom)
                    return Part.BottomRight;
                if (top)
                    return Part.Top;
                if (bottom)
                    return Part.Bottom;
                return inLeftMargin ? Part.Left : Part.Right;
            }
            _ = left;
            _ = right;
        }
        float x = p.X - margin;
        float y = p.Y - margin;
        if (y >= 0 && y < title && x >= 0 && x < _contentWidth)
        {
            float fromRight = _contentWidth - x;
            if (fromRight <= ButtonWidth)
                return Part.Close;
            if (fromRight <= 2 * ButtonWidth)
                return Part.Maximize;
            if (fromRight <= 3 * ButtonWidth)
                return Part.Minimize;
            return Part.Title;
        }
        return Part.None;
    }

    public void Dispose()
    {
        WlSubsurface.Destroy(_subsurface);
        WlSurface.Destroy(_surface);
        if (_buffer != 0)
            WlBuffer.Destroy(_buffer);
        if (_previousBuffer != 0)
            WlBuffer.Destroy(_previousBuffer);
        _buffer = _previousBuffer = 0;
        ReleaseHandle();
    }

    protected override void OnEvent(nint proxy, uint opcode, WlArgument* args)
    {
        // wl_buffer.release: the compositor no longer reads the old frame image.
        if (opcode == WlBuffer.Events.Release && proxy == _previousBuffer)
        {
            WlBuffer.Destroy(_previousBuffer);
            _previousBuffer = 0;
        }
    }

    private static bool IsButton(Part part) => part is Part.Minimize or Part.Maximize or Part.Close;

    private void ToggleMaximized(nint toplevel)
    {
        if (_maximized)
            XdgToplevel.UnsetMaximized(toplevel);
        else
            XdgToplevel.SetMaximized(toplevel);
    }

    private static uint Edge(Part part) => part switch
    {
        Part.Top => XdgToplevel.ResizeEdge.Top,
        Part.Bottom => XdgToplevel.ResizeEdge.Bottom,
        Part.Left => XdgToplevel.ResizeEdge.Left,
        Part.Right => XdgToplevel.ResizeEdge.Right,
        Part.TopLeft => XdgToplevel.ResizeEdge.TopLeft,
        Part.TopRight => XdgToplevel.ResizeEdge.TopRight,
        Part.BottomLeft => XdgToplevel.ResizeEdge.BottomLeft,
        Part.BottomRight => XdgToplevel.ResizeEdge.BottomRight,
        _ => XdgToplevel.ResizeEdge.None,
    };

    private static CursorShape CursorFor(Part part) => part switch
    {
        Part.Top or Part.Bottom => CursorShape.ResizeUpDown,
        Part.Left or Part.Right => CursorShape.ResizeLeftRight,
        Part.TopLeft or Part.BottomRight => CursorShape.ResizeTopLeftBottomRight,
        Part.TopRight or Part.BottomLeft => CursorShape.ResizeTopRightBottomLeft,
        _ => CursorShape.Arrow,
    };

    // ---- Drawing ----

    private void Draw()
    {
        int margin = CurrentMargin;
        int title = TitleBarHeight;
        int width = (_contentWidth + 2 * margin) * _scale;
        int height = (_contentHeight + title + 2 * margin) * _scale;
        SetInputRegion(margin, title);
        if (!_visible || width <= 0 || height <= 0)
        {
            WlSurface.Attach(_surface, 0, 0, 0);
            WlSurface.Commit(_surface);
            return;
        }

        int stride = width * 4;
        int size = stride * height;
        byte* name = stackalloc byte[] { (byte)'f', (byte)'u', (byte)'j', (byte)'u', (byte)'-', (byte)'f', (byte)'r', (byte)'a', (byte)'m', (byte)'e', 0 };
        int fd = Libc.memfd_create(name, Libc.MFD_CLOEXEC);
        if (fd < 0 || Libc.ftruncate(fd, size) != 0)
        {
            if (fd >= 0)
                Libc.close(fd);
            return;
        }
        nint map = Libc.mmap(null, (nuint)size, Libc.PROT_READ | Libc.PROT_WRITE, Libc.MAP_SHARED, fd, 0);
        if (map == Libc.MAP_FAILED)
        {
            Libc.close(fd);
            return;
        }

        ITextSystem? textSystem = title > 0 && !string.IsNullOrEmpty(Title) ? _display.Platform.TextSystem : null;
        PaintInto(new Span<uint>((void*)map, width * height), width, height, margin * _scale, title * _scale, _scale, textSystem);
        Libc.munmap((void*)map, (nuint)size);

        nint pool = WlShm.CreatePool(_display.Shm, fd, size);
        nint buffer = WlShmPool.CreateBuffer(pool, 0, width, height, stride, WlShm.Format.Argb8888);
        WlShmPool.Destroy(pool);
        Libc.close(fd);
        Listen(buffer);

        if (_previousBuffer != 0)
            WlBuffer.Destroy(_previousBuffer);
        _previousBuffer = _buffer;
        _buffer = buffer;

        WlSurface.SetBufferScale(_surface, _scale);
        WlSurface.Attach(_surface, buffer, 0, 0);
        WlSurface.DamageBuffer(_surface, 0, 0, width, height);
        WlSurface.Commit(_surface);
    }

    /// <summary>
    /// Restricts the frame's input to what it draws as interactive: the title bar and, where the frame shows its
    /// margin, the resize edges. The rest is transparent, and the surface sits over the window, so without this the
    /// frame would receive every pointer event and the content would get none.
    /// </summary>
    private void SetInputRegion(int margin, int title)
    {
        int width = _contentWidth + 2 * margin;
        int height = _contentHeight + title + 2 * margin;
        nint region = WlCompositor.CreateRegion(_display.Compositor);
        if (width > 0 && height > 0)
        {
            if (title > 0)
                WlRegion.Add(region, 0, 0, width, title);
            if (margin > 0)
            {
                WlRegion.Add(region, 0, 0, margin, height);
                WlRegion.Add(region, width - margin, 0, margin, height);
                WlRegion.Add(region, 0, 0, width, margin);
                WlRegion.Add(region, 0, height - margin, width, margin);
            }
        }

        WlSurface.SetInputRegion(_surface, region);
        WlRegion.Destroy(region);
    }

    /// <summary>Fills the frame image: premultiplied ARGB, transparent margin, title bar, title text and buttons.</summary>
    internal void PaintInto(Span<uint> pixels, int width, int height, int margin, int title, int scale, ITextSystem? textSystem)
    {
        pixels.Clear();
        if (title <= 0 || width <= 0 || height <= 0)
            return; // The margin alone: transparent.
        // The dark shade: Fluent's dark base (#202020, SolidBackgroundFillColorBase) and #2B2B2B inactive, white ink.
        bool dark = Dark;
        uint bar = dark ? (_activated ? 0xFF202020u : 0xFF2B2B2Bu) : _activated ? 0xFFEDEDEDu : 0xFFF7F7F7u;
        uint ink = dark ? (_activated ? 0xFFFFFFFFu : 0xFF8A8A8Au) : _activated ? 0xFF1F1F1Fu : 0xFF8A8A8Au;
        int s = Math.Max(1, scale);
        int titleTop = Math.Max(0, margin);
        int titleBottom = Math.Min(height, margin + title);
        int barLeft = Math.Max(0, margin);
        int barRight = Math.Min(width, width - margin);
        int barSpan = Math.Max(0, barRight - barLeft);
        if (barSpan > 0)
        {
            for (int y = titleTop; y < titleBottom; y++)
                pixels.Slice(y * width + barLeft, barSpan).Fill(bar);
        }

        int right = width - margin;
        int buttonWidth = ButtonWidth * s;
        for (int i = 0; i < 3; i++)
        {
            Part part = i == 0 ? Part.Close : i == 1 ? Part.Maximize : Part.Minimize;
            int x1 = Math.Min(width, right - i * buttonWidth);
            int x0 = Math.Max(barLeft, x1 - buttonWidth);
            bool hot = _hover == part || _pressed == part;
            uint background = !hot ? bar : part == Part.Close ? 0xFFC42B1Cu : dark ? (_pressed == part ? 0xFF292929u : 0xFF2D2D2Du) :
                _pressed == part ? 0xFFD0D0D0u : 0xFFDCDCDCu;
            uint stroke = hot && part == Part.Close ? 0xFFFFFFFFu : ink;
            if (hot && x1 > x0)
            {
                for (int y = titleTop; y < titleBottom; y++)
                    pixels.Slice(y * width + x0, x1 - x0).Fill(background);
            }
            float cx = (x0 + x1) * 0.5f;
            float cy = margin + title * 0.5f;
            float r = 5 * s;
            float w = 1 * s;
            if (part == Part.Close)
            {
                Line(pixels, width, cx - r, cy - r, cx + r, cy + r, w, stroke, background);
                Line(pixels, width, cx - r, cy + r, cx + r, cy - r, w, stroke, background);
            }
            else if (part == Part.Maximize)
            {
                Line(pixels, width, cx - r, cy - r, cx + r, cy - r, w, stroke, background);
                Line(pixels, width, cx + r, cy - r, cx + r, cy + r, w, stroke, background);
                Line(pixels, width, cx + r, cy + r, cx - r, cy + r, w, stroke, background);
                Line(pixels, width, cx - r, cy + r, cx - r, cy - r, w, stroke, background);
            }
            else
            {
                Line(pixels, width, cx - r, cy, cx + r, cy, w, stroke, background);
            }
        }

        if (textSystem is not null && !string.IsNullOrEmpty(Title))
        {
            int textLeft = margin + TitlePaddingLeft * s;
            int textRight = right - 3 * buttonWidth - 8 * s;
            int clipLeft = Math.Max(0, textLeft);
            int clipRight = Math.Min(width, textRight);
            int clipBottom = Math.Min(height, margin + title - 1);
            if (clipRight > clipLeft && clipBottom > titleTop && textRight > textLeft)
                DrawTitle(pixels, width, clipLeft, titleTop, clipRight, clipBottom, textLeft, textRight - textLeft, margin, s, ink, textSystem);
        }

        // A hairline under the title bar.
        uint line = dark ? (_activated ? 0xFF3A3A3Au : 0xFF333333u) : _activated ? 0xFFD6D6D6u : 0xFFE5E5E5u;
        int bottom = margin + title - 1;
        if (bottom >= 0 && bottom < height && barSpan > 0)
            pixels.Slice(bottom * width + barLeft, barSpan).Fill(line);
    }

    private void DrawTitle(Span<uint> pixels, int stridePixels, int clipLeft, int clipTop, int clipRight, int clipBottom,
        int textLeft, int availablePx, int margin, int scale, uint ink, ITextSystem textSystem)
    {
        ReadOnlySpan<char> source = SanitizeTitle(Title);
        if (source.IsEmpty)
            return;

        FontId font = textSystem.ResolveFont(new FontDescriptor(null, 400, false));
        FontMetrics metrics = textSystem.GetFontMetrics(font, TitleFontSize);
        float baselineOffset = (TitleHeight - 1 - (metrics.Ascent + metrics.Descent)) * 0.5f + metrics.Ascent;
        float baselineY = margin + baselineOffset * scale;

        GlyphBuffer buffer = _glyphBuffer ??= new GlyphBuffer();
        ShapeTitle(textSystem, font, source, availablePx / (float)scale, buffer);
        ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
        if (glyphs.IsEmpty)
            return;

        Color? colorForeground = null;
        for (int i = 0; i < glyphs.Length; i++)
        {
            ref readonly ShapedGlyph glyph = ref glyphs[i];
            float gx = textLeft + glyph.X * scale;
            float gy = baselineY + glyph.Y * scale;
            int originX = (int)MathF.Floor(gx);
            float subpixelX = gx - originX;
            if (subpixelX >= 1f)
            {
                originX++;
                subpixelX = 0f;
            }
            else if (subpixelX < 0f)
            {
                subpixelX = 0f;
            }
            int originY = (int)MathF.Floor(gy + 0.5f);

            GlyphBitmap bitmap = textSystem.RasterizeGlyph(glyph.Font, glyph.Glyph, TitleFontSize, scale, subpixelX);
            if (!bitmap.IsColor)
            {
                if (bitmap.Width > 0 && bitmap.Height > 0 && bitmap.Coverage.Length >= bitmap.Width * bitmap.Height)
                {
                    BlitMonoGlyph(pixels, stridePixels, clipLeft, clipTop, clipRight, clipBottom,
                        originX + bitmap.Left, originY + bitmap.Top, bitmap.Width, bitmap.Height, bitmap.Coverage, ink);
                }
            }
            else if (ColorGlyphsSupported)
            {
                Color foreground = colorForeground ??= Color.Rgb((byte)(ink >> 16), (byte)(ink >> 8), (byte)ink);
                ColorGlyphBitmap colorBitmap = textSystem.RasterizeColorGlyph(glyph.Font, glyph.Glyph, TitleFontSize, scale, subpixelX, foreground);
                if (colorBitmap.Width > 0 && colorBitmap.Height > 0 && colorBitmap.Pixels is { } srcPixels &&
                    srcPixels.Length >= colorBitmap.Width * colorBitmap.Height * 4)
                {
                    BlitColorGlyph(pixels, stridePixels, clipLeft, clipTop, clipRight, clipBottom,
                        originX + colorBitmap.Left, originY + colorBitmap.Top, colorBitmap.Width, colorBitmap.Height, srcPixels);
                }
            }
        }
    }

    private ReadOnlySpan<char> SanitizeTitle(string title)
    {
        ReadOnlySpan<char> span = title.AsSpan();
        if (span.IndexOfAny('\r', '\n', '\t') < 0)
            return span;
        if (_sanitizedTitle is null || _sanitizedTitle.Length < span.Length)
            _sanitizedTitle = new char[Math.Max(span.Length, 64)];
        int length = 0;
        for (int i = 0; i < span.Length; i++)
        {
            char c = span[i];
            if (c is '\r' or '\n' or '\t')
            {
                if (c == '\r' && i + 1 < span.Length && span[i + 1] == '\n')
                    i++;
                _sanitizedTitle[length++] = ' ';
            }
            else
            {
                _sanitizedTitle[length++] = c;
            }
        }
        return _sanitizedTitle.AsSpan(0, length);
    }

    private void ShapeTitle(ITextSystem textSystem, FontId font, ReadOnlySpan<char> source, float maxLogicalWidth, GlyphBuffer buffer)
    {
        buffer.Clear();
        textSystem.ShapeRun(source, new ShapingRun(0, source.Length, font, TitleFontSize, 0), buffer);
        float fullWidth = buffer.RunCount > 0 ? buffer.RunWidths[0] : 0f;
        if (fullWidth <= maxLogicalWidth || source.IsEmpty)
            return;

        int lo = 0;
        int hi = source.Length - 1;
        while (lo < hi)
        {
            // The cut keeps whole characters (grapheme clusters): no half of an emoji, a flag or an accented letter.
            int mid = lo + ((hi - lo + 1) >> 1);
            if (!GraphemeClusters.IsBoundary(source, mid))
            {
                int before = GraphemeClusters.Previous(source, mid);
                int after = GraphemeClusters.Next(source, mid);
                if (before > lo)
                    mid = before;
                else if (after <= hi)
                    mid = after;
                else
                    break;
            }

            if (ShapeCandidate(textSystem, font, source, mid, buffer) <= maxLogicalWidth)
                lo = mid;
            else
                hi = mid - 1;
        }

        int cut = lo;
        while (cut > 0 && source[cut - 1] == ' ')
            cut--;
        ShapeCandidate(textSystem, font, source, cut, buffer);
    }

    private float ShapeCandidate(ITextSystem textSystem, FontId font, ReadOnlySpan<char> source, int prefixLength, GlyphBuffer buffer)
    {
        int length = prefixLength + 1;
        if (_ellipsisScratch is null || _ellipsisScratch.Length < length)
            _ellipsisScratch = new char[Math.Max(length, 64)];
        source.Slice(0, prefixLength).CopyTo(_ellipsisScratch);
        _ellipsisScratch[prefixLength] = '\u2026';
        buffer.Clear();
        textSystem.ShapeRun(_ellipsisScratch.AsSpan(0, length), new ShapingRun(0, length, font, TitleFontSize, 0), buffer);
        return buffer.RunCount > 0 ? buffer.RunWidths[0] : 0f;
    }

    private static void BlitMonoGlyph(Span<uint> pixels, int stridePixels, int clipLeft, int clipTop, int clipRight, int clipBottom,
        int dstX0, int dstY0, int width, int height, byte[] coverage, uint ink)
    {
        int x0 = Math.Max(clipLeft, dstX0);
        int y0 = Math.Max(clipTop, dstY0);
        int x1 = Math.Min(clipRight, dstX0 + width);
        int y1 = Math.Min(clipBottom, dstY0 + height);
        for (int py = y0; py < y1; py++)
        {
            int srcRow = (py - dstY0) * width;
            int dstRow = py * stridePixels;
            for (int px = x0; px < x1; px++)
            {
                byte cov = coverage[srcRow + (px - dstX0)];
                if (cov == 0)
                    continue;
                int dstIndex = dstRow + px;
                pixels[dstIndex] = cov == 255 ? ink : Blend(ink, pixels[dstIndex], cov / 255f);
            }
        }
    }

    private static void BlitColorGlyph(Span<uint> pixels, int stridePixels, int clipLeft, int clipTop, int clipRight, int clipBottom,
        int dstX0, int dstY0, int width, int height, byte[] srcPixels)
    {
        int x0 = Math.Max(clipLeft, dstX0);
        int y0 = Math.Max(clipTop, dstY0);
        int x1 = Math.Min(clipRight, dstX0 + width);
        int y1 = Math.Min(clipBottom, dstY0 + height);
        for (int py = y0; py < y1; py++)
        {
            int srcRow = (py - dstY0) * width;
            int dstRow = py * stridePixels;
            for (int px = x0; px < x1; px++)
            {
                int srcIndex = (srcRow + (px - dstX0)) * 4;
                byte sa = srcPixels[srcIndex + 3];
                if (sa == 0)
                    continue;
                int dstIndex = dstRow + px;
                uint sr = srcPixels[srcIndex];
                uint sg = srcPixels[srcIndex + 1];
                uint sb = srcPixels[srcIndex + 2];
                if (sa == 255)
                {
                    pixels[dstIndex] = 0xFF000000u | (sr << 16) | (sg << 8) | sb;
                    continue;
                }
                uint dst = pixels[dstIndex];
                float invA = (255 - sa) / 255f;
                uint r = Math.Min(255u, (uint)(sr + ((dst >> 16) & 0xFF) * invA + 0.5f));
                uint g = Math.Min(255u, (uint)(sg + ((dst >> 8) & 0xFF) * invA + 0.5f));
                uint b = Math.Min(255u, (uint)(sb + (dst & 0xFF) * invA + 0.5f));
                pixels[dstIndex] = 0xFF000000u | (r << 16) | (g << 8) | b;
            }
        }
    }

    /// <summary>Draws an anti-aliased line segment of width <paramref name="w"/> over a known opaque background.</summary>
    private static void Line(Span<uint> pixels, int width, float x0, float y0, float x1, float y1, float w, uint color, uint background)
    {
        int height = pixels.Length / width;
        int minX = Math.Max(0, (int)MathF.Floor(MathF.Min(x0, x1) - w - 1));
        int maxX = Math.Min(width - 1, (int)MathF.Ceiling(MathF.Max(x0, x1) + w + 1));
        int minY = Math.Max(0, (int)MathF.Floor(MathF.Min(y0, y1) - w - 1));
        int maxY = Math.Min(height - 1, (int)MathF.Ceiling(MathF.Max(y0, y1) + w + 1));
        float dx = x1 - x0;
        float dy = y1 - y0;
        float lengthSquared = MathF.Max(dx * dx + dy * dy, 1e-6f);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float px = x + 0.5f - x0;
                float py = y + 0.5f - y0;
                float t = Math.Clamp((px * dx + py * dy) / lengthSquared, 0, 1);
                float ex = px - t * dx;
                float ey = py - t * dy;
                float distance = MathF.Sqrt(ex * ex + ey * ey);
                float coverage = Math.Clamp(w * 0.5f + 0.5f - distance, 0, 1);
                if (coverage <= 0)
                    continue;
                pixels[y * width + x] = Blend(color, background, coverage);
            }
        }
    }

    private static uint Blend(uint top, uint bottom, float t)
    {
        uint r = (uint)(((top >> 16) & 0xFF) * t + ((bottom >> 16) & 0xFF) * (1 - t) + 0.5f);
        uint g = (uint)(((top >> 8) & 0xFF) * t + ((bottom >> 8) & 0xFF) * (1 - t) + 0.5f);
        uint b = (uint)((top & 0xFF) * t + (bottom & 0xFF) * (1 - t) + 0.5f);
        return 0xFF000000u | (r << 16) | (g << 8) | b;
    }
}
