using Fuju.Platform;

namespace Fuju.Theming;

/// <summary>Which variant the application's windows use.</summary>
public enum ThemeMode : byte
{
    /// <summary>Follow the system: high contrast when it is on, else dark or light as the system is. The default.</summary>
    System,

    /// <summary>Always <see cref="AppTheme.Light"/>.</summary>
    Light,

    /// <summary>Always <see cref="AppTheme.Dark"/>.</summary>
    Dark,

    /// <summary>Always <see cref="AppTheme.HighContrast"/>.</summary>
    HighContrast,
}

/// <summary>
/// The themes of the application's windows and how they follow the system. Every window follows these settings,
/// and changing one repaints every window without rebuilding anything (and lays out again only where a length or
/// the type ramp differs). A subtree can use another theme with the <c>.Theme(...)</c> modifier.
/// </summary>
/// <remarks>Settings belong to the UI thread.</remarks>
public static class AppTheme
{
    private static readonly Animation.Motion DefaultTransition = Animation.Motion.Milliseconds(250, Animation.Easing.FastOutSlowIn); // Ours: default theme cross-fade (ControlNormal 250 ms FastOutSlowIn) so switching variants blends smoothly without reading a theme token.

    private static ThemeMode s_mode;
    private static Design? s_design;
    private static Theme? s_light;
    private static Theme? s_dark;
    private static Theme? s_highContrast;
    private static Color? s_accent;
    private static bool? s_reducesMotion;
    private static bool? s_reducesTransparency;
    private static ScrollBarMode? s_scrollBars;
    private static Animation.Motion s_transition = DefaultTransition;

    /// <summary>Raised when a setting changes.</summary>
    internal static event Action? Changed;

    /// <summary>Which variant windows use. <see cref="ThemeMode.System"/>, the default, follows the system.</summary>
    public static ThemeMode Mode
    {
        get => s_mode;
        set => Update(ref s_mode, value);
    }

    /// <summary>
    /// The design the application's themes start from and the core draws its own parts in (menus, flyouts, tooltips, text
    /// fields): <see cref="Design.Plain"/> unless a design package installed its own, as Fuju.Fluent does before the
    /// application starts. Set it at start-up, before a window opens; changing it later makes the themes again and repaints
    /// every window.
    /// </summary>
    public static Design Design
    {
        get => s_design ?? Design.Plain;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(s_design, value))
                return;
            s_design = value;
            Theme.ForgetBuiltIn();
            Changed?.Invoke();
        }
    }

    /// <summary>The light theme; the design's (<see cref="Theme.Light"/>) by default, and again when that is set.</summary>
    public static Theme Light
    {
        get => s_light ?? Theme.Light;
        set => UpdateTheme(ref s_light, ThemeVariant.Light, value);
    }

    /// <summary>The dark theme; the design's (<see cref="Theme.Dark"/>) by default, and again when that is set.</summary>
    public static Theme Dark
    {
        get => s_dark ?? Theme.Dark;
        set => UpdateTheme(ref s_dark, ThemeVariant.Dark, value);
    }

    /// <summary>
    /// The high-contrast theme; the design's (<see cref="Theme.HighContrast"/>) by default, and again when that is set, with
    /// the system's high-contrast colours when it reports them.
    /// </summary>
    public static Theme HighContrast
    {
        get => s_highContrast ?? Theme.HighContrast;
        set => UpdateTheme(ref s_highContrast, ThemeVariant.HighContrast, value);
    }

    /// <summary>
    /// The accent colour, whose shades the theme derives, or <see langword="null"/> (the default) for the system's accent
    /// (its whole palette where the system publishes one), falling back to the theme's own
    /// (Windows' default blue for the Fluent themes) where the system has none.
    /// </summary>
    public static Color? Accent
    {
        get => s_accent;
        set
        {
            if (Nullable.Equals(s_accent, value))
                return;
            s_accent = value;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Whether animations jump to their end, or <see langword="null"/> (the default) to follow the system's
    /// reduced-motion setting.
    /// </summary>
    public static bool? ReducesMotion
    {
        get => s_reducesMotion;
        set
        {
            if (s_reducesMotion == value)
                return;
            s_reducesMotion = value;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Whether translucent surfaces fall back to solid fills, or <see langword="null"/> (the default) to follow the
    /// system's reduced-transparency setting (<see cref="SystemAppearance.ReducesTransparency"/>).
    /// </summary>
    public static bool? ReducesTransparency
    {
        get => s_reducesTransparency;
        set
        {
            if (s_reducesTransparency == value)
                return;
            s_reducesTransparency = value;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// How scroll bars are shown, or <see langword="null"/> (the default) to follow the system's setting
    /// (<see cref="SystemAppearance.ScrollBars"/>): an application that wants bars that never hide sets
    /// <see cref="ScrollBarMode.AlwaysShown"/> or <see cref="ScrollBarMode.AlwaysBeside"/>.
    /// </summary>
    public static ScrollBarMode? ScrollBars
    {
        get => s_scrollBars;
        set
        {
            if (s_scrollBars == value)
                return;
            s_scrollBars = value;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// How open windows animate when the theme changes (light, dark, or accent). Defaults to 250 ms
    /// <see cref="Animation.Easing.FastOutSlowIn"/>; set to <see langword="default"/> (zero duration) to change at
    /// once. Changes involving high contrast or reduced motion always change at once.
    /// </summary>
    public static Animation.Motion Transition
    {
        get => s_transition;
        set => s_transition = value;
    }

    /// <summary>Restores every setting to its default; for tests.</summary>
    internal static void Reset()
    {
        s_mode = ThemeMode.System;
        s_light = s_dark = s_highContrast = null;
        s_accent = null;
        s_reducesMotion = null;
        s_reducesTransparency = null;
        s_scrollBars = null;
        s_transition = DefaultTransition;
        Changed?.Invoke();
    }

    /// <summary>The theme a window uses under a system appearance.</summary>
    internal static Theme Resolve(in SystemAppearance appearance)
    {
        ThemeMode mode = s_mode;
        if (mode == ThemeMode.System)
            mode = appearance.IsHighContrast ? ThemeMode.HighContrast : appearance.IsDark ? ThemeMode.Dark : ThemeMode.Light;

        Theme theme = mode switch
        {
            ThemeMode.Dark => Dark,
            ThemeMode.HighContrast => HighContrast,
            _ => Light,
        };

        if (theme.Variant == ThemeVariant.HighContrast && s_highContrast is null && appearance.HighContrastColors is { } colors)
            theme = theme.WithHighContrastColors(colors);

        // The application's accent wins; then the system's palette as it is, or the shades of its single colour.
        if (s_accent is { } own)
            return theme.WithAccent(own);
        if (appearance.AccentPalette is { } palette)
            return theme.WithAccent(palette);
        return appearance.AccentColor is { } a ? theme.WithAccent(a) : theme;
    }

    /// <summary>How scroll bars are shown under a system appearance.</summary>
    internal static ScrollBarMode ResolveScrollBars(in SystemAppearance appearance) => s_scrollBars ?? appearance.ScrollBars;

    /// <summary>Whether animations jump to their end under a system appearance.</summary>
    internal static bool ResolveReducesMotion(in SystemAppearance appearance) => s_reducesMotion ?? appearance.ReducesMotion;

    /// <summary>Whether translucent surfaces fall back to solid fills under a system appearance.</summary>
    internal static bool ResolveReducesTransparency(in SystemAppearance appearance) => s_reducesTransparency ?? appearance.ReducesTransparency;

    private static void Update(ref ThemeMode field, ThemeMode value)
    {
        if (field == value)
            return;
        field = value;
        Changed?.Invoke();
    }

    private static void UpdateTheme(ref Theme? field, ThemeVariant variant, Theme value)
    {
        ArgumentNullException.ThrowIfNull(value);
        // A design's own theme is the default, also one of the design before: giving back what was read leaves nothing set.
        Theme? own = value.IsBuiltIn && value.Variant == variant ? null : value;
        if (ReferenceEquals(field, own))
            return;
        field = own;
        Changed?.Invoke();
    }
}

/// <summary>Reads each platform's appearance once and passes its changes to the windows open on it.</summary>
internal sealed class AppearanceMonitor
{
    private static AppearanceMonitor[] s_monitors = [];
    private static int s_count;

    private readonly IPlatform _platform;
    private readonly List<WindowHost> _hosts = [];
    private bool _watchingScrollBars;

    private AppearanceMonitor(IPlatform platform)
    {
        _platform = platform;
        Appearance = platform.Appearance;
    }

    /// <summary>The platform's appearance as last read.</summary>
    public SystemAppearance Appearance { get; private set; }

    /// <summary>
    /// Asks the platform to start reading and watching its scroll-bar setting once for this platform; reached only
    /// through <see cref="WindowHost.ScrollBars"/>, so applications without scroll bars pay none of it.
    /// </summary>
    public void WatchScrollBars()
    {
        if (_watchingScrollBars)
            return;
        _watchingScrollBars = true;
        (_platform as IPlatformScrollBarWatch)?.WatchScrollBars();
    }

    /// <summary>Starts passing the platform's appearance changes to a window.</summary>
    public static AppearanceMonitor Attach(IPlatform platform, WindowHost host)
    {
        AppearanceMonitor? monitor = null;
        for (int i = 0; i < s_count; i++)
        {
            if (ReferenceEquals(s_monitors[i]._platform, platform))
                monitor = s_monitors[i];
        }

        if (monitor is null)
        {
            monitor = new AppearanceMonitor(platform);
            if (s_count == s_monitors.Length)
                Array.Resize(ref s_monitors, Math.Max(4, s_count * 2));
            s_monitors[s_count++] = monitor;
            platform.ObserveAppearance(monitor.OnChanged);
        }

        monitor._hosts.Add(host);
        return monitor;
    }

    /// <summary>Stops passing changes to a window; the last window stops observing the platform.</summary>
    public void Detach(WindowHost host)
    {
        _hosts.Remove(host);
        if (_hosts.Count > 0)
            return;
        _platform.ObserveAppearance(null);
        for (int i = 0; i < s_count; i++)
        {
            if (s_monitors[i] != this)
                continue;
            s_monitors[i] = s_monitors[--s_count];
            s_monitors[s_count] = null!;
            break;
        }
    }

    private void OnChanged()
    {
        SystemAppearance appearance = _platform.Appearance;
        bool changed = appearance != Appearance;
        Appearance = appearance;
        for (int i = _hosts.Count - 1; i >= 0; i--)
        {
            if (i >= _hosts.Count)
                continue;
            if (changed)
                _hosts[i].OnAppearanceChanged();
            else
                _hosts[i].OnLocaleChanged();
        }
    }
}
