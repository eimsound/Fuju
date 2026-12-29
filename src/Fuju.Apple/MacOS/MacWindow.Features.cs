using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>Size, position, state, backdrops, custom title bars and remembered placements of a <see cref="MacWindow"/>.</summary>
/// <remarks>
/// <para>
/// <b>Opening.</b> A window opens as the key window of the activated application (<c>makeKeyAndOrderFront:</c>, then
/// <c>NSApplication.activate</c>), so that a window the user has just opened is the one they type into. With
/// <see cref="WindowOptions.ShowInactive"/> it is only ordered to the front (<c>orderFrontRegardless</c>): it neither
/// becomes key nor activates the application. Tests set <see cref="MacApplication.OpensWindowsInactive"/>, which keeps
/// the application from activating.
/// </para>
/// <para>
/// <b>Coordinates.</b> <see cref="IPlatformWindow.Position"/> is the content's top-left corner in points from the
/// top-left corner of the primary screen's visible frame (below the menu bar), y downwards; one point is one logical
/// pixel. A window is centred (<c>center</c>) unless a position or a remembered placement is given.
/// </para>
/// <para>
/// <b>State.</b> Maximised is AppKit's zoomed state (<c>zoom:</c>, <c>isZoomed</c>); minimised is
/// <c>miniaturize:</c>; full screen is <c>toggleFullScreen:</c>, a space of its own. Changes are read again on the
/// delegate's resize, move, miniaturise and full-screen notifications and reported when they differ. Always on top is
/// the floating window level.
/// </para>
/// <para>
/// <b>Remembered placement.</b> <see cref="WindowOptions.PlacementKey"/> becomes the window's frame autosave name, so
/// AppKit keeps the frame in the application's user defaults (<c>NSWindow Frame &lt;key&gt;</c>, in
/// <c>~/Library/Preferences/&lt;bundle id&gt;.plist</c>) and restores it; the state (zoomed or full screen) goes beside
/// it, under <c>Fuju Window State &lt;key&gt;</c>, written when it changes.
/// </para>
/// <para>
/// <b>Backdrops.</b> The window reads only <see cref="Backdrop.MacOS"/>: a backdrop with nothing stated for macOS leaves it
/// opaque with its background colour. <see cref="Backdrop.Transparent"/> or a macOS material makes the window non-opaque
/// with a clear background and the Metal layer transparent. A vibrancy material puts an <c>NSVisualEffectView</c> with
/// the stated material, blending mode and state behind the Metal view; Liquid Glass makes an <c>NSGlassEffectView</c>
/// (macOS 26) the content view, with the Metal view as its <c>contentView</c>, the stated style and tint.
/// </para>
/// <para>
/// <b>Custom title bar.</b> The window gets a full-size content view, a transparent title bar and a hidden title; the
/// traffic lights stay, and <see cref="IPlatformWindow.SystemTitleBarControls"/> is the rectangle around them. A
/// primary press where <see cref="IWindowEvents.HitTestFrame"/> answers <see cref="FrameHit.Caption"/> drags the window
/// (<c>performWindowDragWithEvent:</c>); a double click there does what the user chose in Desktop &amp; Dock
/// (<c>AppleActionOnDoubleClick</c>: zoom by default, minimise, or nothing). A release over the window button the press
/// began on performs it (minimise, zoom, close request). Presses on the drag area are not reported to the core.
/// <see cref="WindowOptions.WindowButtonsOffset"/> moves the traffic lights (<c>MacWindow.WindowButtons.cs</c>), and the
/// rectangle follows them.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacWindow : IWindowFeatureTarget
{
    private const nuint StyleMaskFullSizeContentView = 1 << 15;
    private const long FloatingWindowLevel = 3;
    private const long NormalWindowLevel = 0;
    private const long TitleVisibilityHidden = 1;
    private const nuint AutoresizingWidthAndHeight = 2 | 16;
    private const nuint CloseButton = 0, MiniaturizeButton = 1, ZoomButton = 2;

    /// <summary>The selectors every window uses to read its state; the rest are only reached by the features that use them.</summary>
    private static class StateSel
    {
        internal static readonly nint IsZoomed = ObjC.Sel("isZoomed"u8);
        internal static readonly nint IsMiniaturized = ObjC.Sel("isMiniaturized"u8);
        internal static readonly nint StyleMask = ObjC.Sel("styleMask"u8);
        internal static readonly nint Activate = ObjC.Sel("activate"u8);
    }

    private static class FeatureSel
    {
        internal static readonly nint SetContentMinSize = ObjC.Sel("setContentMinSize:"u8);
        internal static readonly nint SetContentMaxSize = ObjC.Sel("setContentMaxSize:"u8);
        internal static readonly nint SetLevel = ObjC.Sel("setLevel:"u8);
        internal static readonly nint Zoom = ObjC.Sel("zoom:"u8);
        internal static readonly nint IsZoomed = ObjC.Sel("isZoomed"u8);
        internal static readonly nint Miniaturize = ObjC.Sel("miniaturize:"u8);
        internal static readonly nint Deminiaturize = ObjC.Sel("deminiaturize:"u8);
        internal static readonly nint IsMiniaturized = ObjC.Sel("isMiniaturized"u8);
        internal static readonly nint ToggleFullScreen = ObjC.Sel("toggleFullScreen:"u8);
        internal static readonly nint StyleMask = ObjC.Sel("styleMask"u8);
        internal static readonly nint SetFrameAutosaveName = ObjC.Sel("setFrameAutosaveName:"u8);
        internal static readonly nint SetFrameTopLeftPoint = ObjC.Sel("setFrameTopLeftPoint:"u8);
        internal static readonly nint FrameRectForContentRect = ObjC.Sel("frameRectForContentRect:"u8);
        internal static readonly nint ContentRectForFrameRect = ObjC.Sel("contentRectForFrameRect:"u8);
        internal static readonly nint SetTitlebarAppearsTransparent = ObjC.Sel("setTitlebarAppearsTransparent:"u8);
        internal static readonly nint SetTitleVisibility = ObjC.Sel("setTitleVisibility:"u8);
        internal static readonly nint StandardWindowButton = ObjC.Sel("standardWindowButton:"u8);
        internal static readonly nint PerformWindowDragWithEvent = ObjC.Sel("performWindowDragWithEvent:"u8);
        internal static readonly nint PerformClose = ObjC.Sel("performClose:"u8);
        internal static readonly nint Frame = ObjC.Sel("frame"u8);
        internal static readonly nint SetAutoresizingMask = ObjC.Sel("setAutoresizingMask:"u8);
        internal static readonly nint AddSubview = ObjC.Sel("addSubview:"u8);
        internal static readonly nint RemoveFromSuperview = ObjC.Sel("removeFromSuperview"u8);
        internal static readonly nint SetMaterial = ObjC.Sel("setMaterial:"u8);
        internal static readonly nint SetBlendingMode = ObjC.Sel("setBlendingMode:"u8);
        internal static readonly nint SetState = ObjC.Sel("setState:"u8);
        internal static readonly nint SetStyle = ObjC.Sel("setStyle:"u8);
        internal static readonly nint SetTintColor = ObjC.Sel("setTintColor:"u8);
        internal static readonly nint SetContentView = ObjC.Sel("setContentView:"u8);
        internal static readonly nint ColorWithSrgb = ObjC.Sel("colorWithSRGBRed:green:blue:alpha:"u8);
        internal static readonly nint SetOpaque = ObjC.Sel("setOpaque:"u8);
        internal static readonly nint SetBackgroundColor = ObjC.Sel("setBackgroundColor:"u8);
        internal static readonly nint WindowBackgroundColor = ObjC.Sel("windowBackgroundColor"u8);
        internal static readonly nint ClearColor = ObjC.Sel("clearColor"u8);
        internal static readonly nint StandardUserDefaults = ObjC.Sel("standardUserDefaults"u8);
        internal static readonly nint SetIntegerForKey = ObjC.Sel("setInteger:forKey:"u8);
        internal static readonly nint IntegerForKey = ObjC.Sel("integerForKey:"u8);
        internal static readonly nint StringForKey = ObjC.Sel("stringForKey:"u8);
        internal static readonly nint Activate = ObjC.Sel("activate"u8);
        internal static readonly nint Screens = ObjC.Sel("screens"u8);
        internal static readonly nint ObjectAtIndex = ObjC.Sel("objectAtIndex:"u8);
        internal static readonly nint Count = ObjC.Sel("count"u8);
        internal static readonly nint VisibleFrame = ObjC.Sel("visibleFrame"u8);
    }

    private WindowOptions _options;
    private WindowState _state;
    private nint _effectView;
    private bool _effectIsGlass;
    private FrameHit _frameButton;
    private bool _dragPressed;

    /// <inheritdoc />
    public WindowState State => _state;

    /// <inheritdoc />
    public Point Position => ReadPosition();

    /// <inheritdoc />
    public Rect SystemTitleBarControls
    {
        get
        {
            if (_options.TitleBar != TitleBarStyle.Custom || _window == 0)
                return default;
            KeepButtons();
            CGRect close = ButtonFrame(CloseButton), zoom = ButtonFrame(ZoomButton);
            if (close.Size.Width <= 0)
                return default;
            // In window coordinates (bottom-left origin); the content view covers the whole window. The rectangle runs from
            // the edge the buttons sit at to past them by the margin AppKit leaves before them, and below them by the margin
            // it leaves above them; moved buttons (MacWindow.WindowButtons.cs) take it with them. The close button is the
            // one nearest that edge.
            Point moved = _buttons?.Applied ?? default;
            CGRect bounds = Msg.Rect(_view, AppKit.Sel.Bounds);
            double width = bounds.Size.Width, height = bounds.Size.Height;
            double top = height - (close.Origin.Y + close.Size.Height);
            float tall = (float)(top * 2 - moved.Y + close.Size.Height);
            if (close.Origin.X <= zoom.Origin.X)
                return new Rect(0, 0, (float)(zoom.Origin.X + zoom.Size.Width + close.Origin.X - moved.X), tall);
            double margin = width - (close.Origin.X + close.Size.Width) - moved.X;
            float extent = (float)(width - zoom.Origin.X + margin);
            return new Rect((float)width - extent, 0, extent, tall);
        }
    }

    private static nuint StyleMaskFor(in WindowOptions options)
    {
        nuint mask = AppKit.WindowStyleMaskTitled | AppKit.WindowStyleMaskClosable | AppKit.WindowStyleMaskMiniaturizable | AppKit.WindowStyleMaskResizable;
        if (options.TitleBar == TitleBarStyle.Custom)
            mask |= StyleMaskFullSizeContentView;
        return mask;
    }

    /// <summary>Everything the options say that must be in place before the window is shown.</summary>
    private void ApplyOptions(in WindowOptions options)
    {
        _options = options;
        options.ApplyFeatures(this);
        if (!_positioned)
            Msg.Void(_window, AppKit.Sel.Center);
    }

    /// <summary>Shows the window as the options say, then puts it in its initial (or remembered) state.</summary>
    private void Show(in WindowOptions options)
    {
        if (_openedHidden)
        {
            _state = ReadState(); // Shown later, by MacWindow.Visibility.cs.
            return;
        }

        if (options.ShowInactive)
        {
            Msg.Void(_window, AppKit.Sel.OrderFrontRegardless);
        }
        else
        {
            Msg.Void(_window, AppKit.Sel.MakeKeyAndOrderFront, 0);
            Msg.Void(_window, AppKit.Sel.OrderFrontRegardless);
            if (!MacApplication.OpensWindowsInactive)
                Msg.Void(_application.NativeApplication, StateSel.Activate);
        }

        _startup?.AfterShow();
        _state = ReadState();
        KeepButtons();
    }

    // ---- The features, applied only when the options ask (see WindowOptions.ApplyFeatures) ----

    private bool _positioned;
    private FramePart? _frame;          // A custom title bar's behaviour.
    private PlacementPart? _remembered; // A remembered placement's state.
    private StartupPart? _startup;      // A state to open in, or a remembered one.

    void IWindowFeatureTarget.UseCustomTitleBar()
    {
        Msg.Void(_window, FeatureSel.SetTitlebarAppearsTransparent, (byte)1);
        Msg.Void(_window, FeatureSel.SetTitleVisibility, TitleVisibilityHidden);
        _frame = new CustomFrame(this);
    }

    void IWindowFeatureTarget.UseBackdrop(in Backdrop backdrop) => ApplyBackdrop(backdrop);

    void IWindowFeatureTarget.UseSizeLimits(Size minimum, Size maximum) => SetSizeLimits(minimum, maximum);

    void IWindowFeatureTarget.UsePosition(Point position)
    {
        if (_positioned)
            return;
        SetPosition(position);
        _positioned = true;
    }

    void IWindowFeatureTarget.UseAlwaysOnTop() => SetAlwaysOnTop(true);

    void IWindowFeatureTarget.UsePlacementKey(string key)
    {
        nint name = Foundation.NewString(key);
        bool restored = Msg.Bool(_window, FeatureSel.SetFrameAutosaveName, name) != 0 && HasSavedFrame(key);
        ObjC.Release(name);
        _positioned |= restored;
        _remembered = new RememberedPlacement(key);
        _startup = new Startup(this);
    }

    void IWindowFeatureTarget.UseState(WindowState state) => _startup ??= new Startup(this);

    private abstract class FramePart
    {
        public abstract bool Handle(nint ev, PointerEventKind kind, PointerButton button, Point point);
    }

    private sealed class CustomFrame(MacWindow window) : FramePart
    {
        public override bool Handle(nint ev, PointerEventKind kind, PointerButton button, Point point) =>
            window.HandleFrameEvent(ev, kind, button, point);
    }

    private abstract class PlacementPart
    {
        public abstract WindowState? Saved();

        public abstract void Save(WindowState state);
    }

    private sealed class RememberedPlacement(string key) : PlacementPart
    {
        public override WindowState? Saved() => SavedState(key);

        public override void Save(WindowState state) => SaveState(key, state);
    }

    private abstract class StartupPart
    {
        public abstract void AfterShow();
    }

    private sealed class Startup(MacWindow window) : StartupPart
    {
        public override void AfterShow()
        {
            WindowOptions options = window._options;
            WindowState state = options.State;
            if (window._remembered?.Saved() is { } saved)
                state = saved;
            if (state == WindowState.Minimized && options.PlacementKey is not null && options.State != WindowState.Minimized)
                state = WindowState.Normal;
            if (state != WindowState.Normal)
                window.SetState(state);
        }
    }

    /// <inheritdoc />
    public void SetState(WindowState state)
    {
        if (_closed || _popupOwner is not null)
            return;
        WindowState current = ReadState();
        if (state == current)
            return;
        if (current == WindowState.Minimized)
            Msg.Void(_window, FeatureSel.Deminiaturize, 0);
        if (current == WindowState.FullScreen && state != WindowState.FullScreen)
            Msg.Void(_window, FeatureSel.ToggleFullScreen, 0);
        switch (state)
        {
            case WindowState.Minimized:
                Msg.Void(_window, FeatureSel.Miniaturize, 0);
                break;
            case WindowState.FullScreen:
                Msg.Void(_window, FeatureSel.ToggleFullScreen, 0);
                break;
            case WindowState.Maximized:
                if (Msg.Bool(_window, FeatureSel.IsZoomed) == 0)
                    Msg.Void(_window, FeatureSel.Zoom, 0);
                break;
            default:
                if (Msg.Bool(_window, FeatureSel.IsZoomed) != 0)
                    Msg.Void(_window, FeatureSel.Zoom, 0);
                break;
        }

        OnStateMayHaveChanged();
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop)
    {
        if (!_closed)
            Msg.Void(_window, FeatureSel.SetLevel, alwaysOnTop ? FloatingWindowLevel : NormalWindowLevel);
    }

    private Size _minimumSize;
    private Size _maximumSize;

    /// <inheritdoc />
    public void SetSizeLimits(Size minimum, Size maximum)
    {
        if (_closed)
            return;
        _minimumSize = minimum;
        _maximumSize = maximum;
        Msg.Void(_window, FeatureSel.SetContentMinSize, new CGSize(Math.Max(1, minimum.Width), Math.Max(1, minimum.Height)));
        Msg.Void(_window, FeatureSel.SetContentMaxSize, new CGSize(
            maximum.Width > 0 ? maximum.Width : float.MaxValue, maximum.Height > 0 ? maximum.Height : float.MaxValue));
        Size size = _size;
        Size clamped = new(Clamp(size.Width, minimum.Width, maximum.Width), Clamp(size.Height, minimum.Height, maximum.Height));
        if (_constructed && clamped != size)
            SetContentSize(clamped);
    }

    private static float Clamp(float value, float min, float max)
    {
        if (max > 0)
            value = Math.Min(value, max);
        return min > 0 ? Math.Max(value, min) : value;
    }

    /// <inheritdoc />
    public void SetContentSize(Size size)
    {
        if (_closed || _popupOwner is not null)
            return;
        if (ReadState() != WindowState.Normal)
            SetState(WindowState.Normal);
        // Within the limits here: not every system's AppKit holds setContentSize: to the content's minimum and maximum.
        size = new(
            Clamp(size.Width, _minimumSize.Width, _maximumSize.Width),
            Clamp(size.Height, _minimumSize.Height, _maximumSize.Height));
        Point position = ReadPosition();
        Msg.Void(_window, AppKit.Sel.SetContentSize, new CGSize(Math.Max(1, size.Width), Math.Max(1, size.Height)));
        SetPosition(position); // setContentSize: keeps the bottom-left corner; the contract keeps the top-left.
        OnGeometryChanged();
    }

    /// <inheritdoc />
    public void SetPosition(Point position)
    {
        if (_closed || _popupOwner is not null)
            return;
        Rect area = PrimaryVisibleFrame(out double top);
        CGRect content = Msg.Rect(_window, FeatureSel.ContentRectForFrameRect, Msg.Rect(_window, FeatureSel.Frame));
        CGRect frame = Msg.Rect(_window, FeatureSel.FrameRectForContentRect,
            new CGRect(area.X + position.X, top - (area.Y + position.Y) - content.Size.Height, content.Size.Width, content.Size.Height));
        Msg.Void(_window, FeatureSel.SetFrameTopLeftPoint, new CGPoint(frame.Origin.X, frame.Origin.Y + frame.Size.Height));
    }

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        if (_closed)
            return;
        nint text = Foundation.NewString(title ?? string.Empty);
        Msg.Void(_window, AppKit.Sel.SetTitle, text);
        ObjC.Release(text);
        KeepButtons();
    }

    /// <inheritdoc />
    public void SetBackdrop(in Backdrop backdrop)
    {
        if (_closed || _popupOwner is not null || backdrop == _options.Backdrop)
            return;
        _options = _options with { Backdrop = backdrop };
        ApplyBackdrop(backdrop);
        _events.OnMaterialSupportChanged(); // The core clears to transparent or to the background colour accordingly.
    }

    /// <inheritdoc />
    /// <remarks>
    /// The window's <c>NSAppearance</c>: none (the application's, so the system's with its increased-contrast variants)
    /// where the theme is as dark as the system, else Aqua or Dark Aqua. Its vibrancy or glass, its title bar and its
    /// traffic lights follow it, while the application's appearance (<c>NSApp.effectiveAppearance</c>, which the core
    /// reads as the system's) stays the system's.
    /// </remarks>
    public void SetAppearance(bool isDark)
    {
        if (_closed || _popupOwner is not null)
            return;
        if (isDark == MacAppearance.Read().IsDark)
        {
            Msg.Void(_window, AppearanceSel.SetAppearance, 0);
        }
        else
        {
            nint name = Foundation.NewString(isDark ? "NSAppearanceNameDarkAqua" : "NSAppearanceNameAqua");
            Msg.Void(_window, AppearanceSel.SetAppearance, Msg.Id(ObjC.Class("NSAppearance"u8), AppearanceSel.AppearanceNamed, name));
            ObjC.Release(name);
        }

        KeepButtons();
    }

    /// <summary>The two selectors <see cref="SetAppearance"/> needs, apart from the materials' (which every window would otherwise keep).</summary>
    private static class AppearanceSel
    {
        internal static readonly nint SetAppearance = ObjC.Sel("setAppearance:"u8);
        internal static readonly nint AppearanceNamed = ObjC.Sel("appearanceNamed:"u8);
    }

    /// <summary>Whether the window shows what is behind it: transparent, or a material stated for macOS.</summary>
    private static bool ShowsBehind(in Backdrop backdrop) => backdrop.IsTransparent || backdrop.MacOS.Kind != MacBackdropKind.None;

    private void ApplyBackdrop(in Backdrop backdrop)
    {
        bool transparent = ShowsBehind(backdrop);
        Msg.Void(_window, FeatureSel.SetOpaque, transparent ? (byte)0 : (byte)1);
        nint color = transparent
            ? Msg.Id(ObjC.Class("NSColor"u8), FeatureSel.ClearColor)
            : Msg.Id(ObjC.Class("NSColor"u8), FeatureSel.WindowBackgroundColor);
        Msg.Void(_window, FeatureSel.SetBackgroundColor, color);
        _renderer.SetTransparent(transparent);

        MacBackdrop mac = backdrop.MacOS;
        bool glass = mac.Kind == MacBackdropKind.Glass;
        if (mac.Kind == MacBackdropKind.None || (_effectView != 0 && glass != _effectIsGlass))
        {
            if (_effectView != 0)
            {
                // The Metal view becomes the content view again.
                if (_effectIsGlass)
                    Msg.Void(_effectView, FeatureSel.SetContentView, 0);
                Msg.Void(_view, FeatureSel.RemoveFromSuperview);
                Msg.Void(_window, AppKit.Sel.SetContentView, _view);
                ObjC.Release(_effectView);
                _effectView = 0;
            }

            if (mac.Kind == MacBackdropKind.None)
                return;
        }

        if (_effectView == 0)
        {
            CGRect bounds = Msg.Rect(_view, AppKit.Sel.Bounds);
            _effectIsGlass = glass;
            _effectView = Msg.Id(Msg.Id(ObjC.Class(glass ? "NSGlassEffectView"u8 : "NSVisualEffectView"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithFrame, bounds);
            ObjC.Retain(_view);
            Msg.Void(_window, AppKit.Sel.SetContentView, _effectView);
            Msg.Void(_view, FeatureSel.SetAutoresizingMask, AutoresizingWidthAndHeight);
            if (glass)
                Msg.Void(_effectView, FeatureSel.SetContentView, _view); // NSGlassEffectView embeds its content view in the glass.
            else
                Msg.Void(_effectView, FeatureSel.AddSubview, _view);
            ObjC.Release(_view);
            Msg.Bool(_window, AppKit.Sel.MakeFirstResponder, _view);
        }

        if (glass)
        {
            Msg.Void(_effectView, FeatureSel.SetStyle, (long)mac.GlassStyle);
            Msg.Void(_effectView, FeatureSel.SetTintColor, mac.GlassTint is { } tint ? MacColor(tint) : 0);
        }
        else
        {
            Msg.Void(_effectView, FeatureSel.SetMaterial, (long)mac.Material);
            Msg.Void(_effectView, FeatureSel.SetBlendingMode, (long)mac.Blending);
            Msg.Void(_effectView, FeatureSel.SetState, (long)mac.State);
        }
    }

    /// <summary>An autoreleased <c>NSColor</c> in sRGB.</summary>
    internal static nint MacColor(Color color) =>
        Msg.Id(ObjC.Class("NSColor"u8), FeatureSel.ColorWithSrgb, (double)color.R, (double)color.G, (double)color.B, (double)color.A);

    // ---- State ----

    private WindowState ReadState()
    {
        if (_window == 0)
            return _state;
        if (Msg.Bool(_window, StateSel.IsMiniaturized) != 0)
            return WindowState.Minimized;
        if ((Msg.UInt(_window, StateSel.StyleMask) & (1 << 14)) != 0) // NSWindowStyleMaskFullScreen
            return WindowState.FullScreen;
        return Msg.Bool(_window, StateSel.IsZoomed) != 0 ? WindowState.Maximized : WindowState.Normal;
    }

    /// <summary>A delegate notification that may have changed the state: reported, and remembered, when it did.</summary>
    internal void OnStateMayHaveChanged()
    {
        if (_closed || !_constructed || _popupOwner is not null)
            return;
        KeepButtons(); // A resize or a restored window has its title bar laid out again.
        WindowState state = ReadState();
        if (state == _state)
            return;
        _state = state;
        if (state != WindowState.Minimized)
            _remembered?.Save(state);
        _events.OnStateChanged(state);
    }

    /// <summary><c>windowDidMove:</c>.</summary>
    internal void OnMoved()
    {
        if (_closed || !_constructed || _popupOwner is not null)
            return;
        _events.OnMoved();
    }

    private Point ReadPosition()
    {
        if (_window == 0)
            return default;
        Rect area = PrimaryVisibleFrame(out double top);
        CGRect content = Msg.Rect(_window, FeatureSel.ContentRectForFrameRect, Msg.Rect(_window, FeatureSel.Frame));
        float y = (float)(top - (content.Origin.Y + content.Size.Height));
        return new Point((float)content.Origin.X - area.X, y - area.Y);
    }

    /// <summary>The primary screen's visible frame, top-down, and the primary screen's height (where top-down y starts).</summary>
    private static Rect PrimaryVisibleFrame(out double top)
    {
        nint screens = Msg.Id(ObjC.Class("NSScreen"u8), FeatureSel.Screens);
        if (Msg.UInt(screens, FeatureSel.Count) == 0)
        {
            top = 0;
            return default;
        }

        nint primary = Msg.Id(screens, FeatureSel.ObjectAtIndex, (nuint)0);
        CGRect frame = Msg.Rect(primary, FeatureSel.Frame);
        CGRect visible = Msg.Rect(primary, FeatureSel.VisibleFrame);
        top = frame.Origin.Y + frame.Size.Height;
        return new Rect((float)visible.Origin.X, (float)(top - (visible.Origin.Y + visible.Size.Height)), (float)visible.Size.Width, (float)visible.Size.Height);
    }

    // ---- Remembered placement ----

    private static nint Defaults => Msg.Id(ObjC.Class("NSUserDefaults"u8), FeatureSel.StandardUserDefaults);

    private static bool HasSavedFrame(string key)
    {
        nint name = Foundation.NewString("NSWindow Frame " + key);
        bool saved = Msg.Id(Defaults, FeatureSel.StringForKey, name) != 0;
        ObjC.Release(name);
        return saved;
    }

    private static WindowState? SavedState(string key)
    {
        nint name = Foundation.NewString("Fuju Window State " + key);
        long value = Msg.Int(Defaults, FeatureSel.IntegerForKey, name);
        ObjC.Release(name);
        return value is > 0 and <= (long)WindowState.FullScreen ? (WindowState)(value - 1) : null;
    }

    private static void SaveState(string key, WindowState state)
    {
        nint name = Foundation.NewString("Fuju Window State " + key);
        Msg.Void(Defaults, FeatureSel.SetIntegerForKey, (long)state + 1, name);
        ObjC.Release(name);
    }

    // ---- Custom title bar ----

    private CGRect ButtonFrame(nuint kind)
    {
        nint button = Msg.Id(_window, FeatureSel.StandardWindowButton, kind);
        if (button == 0)
            return default;
        CGRect inSuperview = Msg.Rect(button, FeatureSel.Frame);
        return Msg.Rect(button, AppKit.Sel.ConvertRectToView, new CGRect(0, 0, inSuperview.Size.Width, inSuperview.Size.Height), 0);
    }

    /// <summary>
    /// A press or release on the content of a window with a custom title bar. Returns whether the window handled it
    /// as the title bar's (a drag, a double click), in which case it is not reported.
    /// </summary>
    private bool HandleFrameEvent(nint ev, PointerEventKind kind, PointerButton button, Point point)
    {
        if (_options.TitleBar != TitleBarStyle.Custom || button != PointerButton.Primary)
            return false;
        if (kind == PointerEventKind.Down)
        {
            FrameHit hit = _events.HitTestFrame(point);
            _frameButton = hit is FrameHit.MinimizeButton or FrameHit.MaximizeButton or FrameHit.CloseButton ? hit : FrameHit.Client;
            if (hit != FrameHit.Caption)
                return false;
            _dragPressed = true;
            if (Msg.Int(ev, AppKit.Sel.ClickCount) == 2)
                DoubleClickTitleBar();
            else
                Msg.Void(_window, FeatureSel.PerformWindowDragWithEvent, ev);
            return true;
        }

        if (kind == PointerEventKind.Up)
        {
            if (_dragPressed)
            {
                _dragPressed = false;
                return true;
            }

            FrameHit pressed = _frameButton;
            _frameButton = FrameHit.Client;
            if (pressed != FrameHit.Client && _events.HitTestFrame(point) == pressed)
            {
                switch (pressed)
                {
                    case FrameHit.MinimizeButton:
                        Msg.Void(_window, FeatureSel.Miniaturize, 0);
                        break;
                    case FrameHit.MaximizeButton:
                        Msg.Void(_window, FeatureSel.Zoom, 0);
                        break;
                    default:
                        Msg.Void(_window, FeatureSel.PerformClose, 0);
                        break;
                }

                OnStateMayHaveChanged();
            }
        }

        return false;
    }

    // ---- Moving with a press ----

    /// <summary>The mouse event being reported to the core, while it is; 0 otherwise.</summary>
    private nint _pointerEvent;

    /// <summary>Whether the window server took a press to move the window, until that press's release or the next press.</summary>
    private bool _windowDragged;

    /// <inheritdoc />
    /// <remarks>
    /// From a handler of a mouse press or of a move with a button held: the event being reported is given to
    /// <c>performWindowDragWithEvent:</c>, as for a press on a drag area, and the window server moves the window
    /// until the button is released. A pen draws through mouse events, so it moves the window too. Called at any
    /// other time it does nothing. A release that still reaches the view is not reported.
    /// </remarks>
    public bool BeginWindowDrag()
    {
        if (_closed || _popupRole is not null || _pointerEvent == 0)
            return false;
        nuint type = Msg.UInt(_pointerEvent, MacClasses.Sel.Type);
        if (type is not (AppKit.EventTypeLeftMouseDown or AppKit.EventTypeRightMouseDown or AppKit.EventTypeOtherMouseDown
            or AppKit.EventTypeLeftMouseDragged or AppKit.EventTypeRightMouseDragged or AppKit.EventTypeOtherMouseDragged))
            return false;
        Msg.Void(_window, FeatureSel.PerformWindowDragWithEvent, _pointerEvent);
        _windowDragged = true;
        return true;
    }

    /// <summary>Whether a mouse event belongs to a move the window server took: its release, which is not reported.</summary>
    private bool TakeWindowDragEvent(PointerEventKind kind)
    {
        if (!_windowDragged)
            return false;
        switch (kind)
        {
            case PointerEventKind.Down:
                _windowDragged = false; // The move ended without a release here.
                return false;
            case PointerEventKind.Up:
                _windowDragged = false;
                return true;
            default:
                return false;
        }
    }

    /// <summary>A double click on the drag area: what the user chose for title bars (zoom unless they chose otherwise).</summary>
    private void DoubleClickTitleBar()
    {
        nint name = Foundation.NewString("AppleActionOnDoubleClick");
        nint value = Msg.Id(Defaults, FeatureSel.StringForKey, name);
        ObjC.Release(name);
        string? action = value == 0 ? null : Foundation.ToManaged(value);
        if (string.Equals(action, "Minimize", StringComparison.Ordinal))
            Msg.Void(_window, FeatureSel.Miniaturize, 0);
        else if (!string.Equals(action, "None", StringComparison.Ordinal))
            Msg.Void(_window, FeatureSel.Zoom, 0);
        OnStateMayHaveChanged();
    }
}
