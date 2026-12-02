using System.Globalization;
using Fuju.Theming;

namespace Gallery;

/// <summary>
/// The gallery's settings, kept between runs by Fuju's application settings (<see cref="AppSettings"/>): each is a
/// <see cref="Setting{T}"/>, tracked and stored where the system keeps an application's settings. Applying them writes
/// the framework's application-wide settings they stand for (<see cref="AppTheme"/>).
/// </summary>
/// <remarks>
/// The settings are statics, as an application's settings are: one value per user. Enumerations are stored by a name
/// of the gallery's own, so that renaming a member does not lose a stored value. A test reads and writes its test
/// platform's settings (<c>TestOptions.Settings</c>), so tests do not see each other's.
/// </remarks>
public sealed class Settings
{
    private static readonly Setting<string> ThemeSetting = AppSettings.String("theme", "system");
    private static readonly Setting<string> AccentSetting = AppSettings.String("accent", "");
    private static readonly Setting<bool> RightToLeftSetting = AppSettings.Bool("rightToLeft");
    private static readonly Setting<string> MotionSetting = AppSettings.String("motion", "system");
    private static readonly Setting<string> ScrollBarsSetting = AppSettings.String("scrollBars", "system");
    private static readonly Setting<bool> PaneOpenSetting = AppSettings.Bool("paneOpen", true);
    private static readonly Setting<string> LastPageSetting = AppSettings.String("lastPage", "home");
    private static readonly Setting<bool> ShowsSourceSetting = AppSettings.Bool("showsSource", true);
    private static readonly Setting<string> BackdropSetting = AppSettings.String("backdrop", "Default");

    /// <summary>Light, dark, high contrast or the system's.</summary>
    public ThemeMode Theme
    {
        get => ThemeSetting.Value switch { "light" => ThemeMode.Light, "dark" => ThemeMode.Dark, "contrast" => ThemeMode.HighContrast, _ => ThemeMode.System };
        set => ThemeSetting.Value = value switch { ThemeMode.Light => "light", ThemeMode.Dark => "dark", ThemeMode.HighContrast => "contrast", _ => "system" };
    }

    /// <summary>The accent colour, or <see langword="null"/> for the system's.</summary>
    public Color? Accent
    {
        get => uint.TryParse(AccentSetting.Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb) ? Color.Hex(rgb) : null;
        set => AccentSetting.Value = value is { } accent ? Hex(accent) : "";
    }

    /// <summary>The layout direction of the whole gallery.</summary>
    public LayoutDirection Direction
    {
        get => RightToLeftSetting.Value ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight;
        set => RightToLeftSetting.Value = value == LayoutDirection.RightToLeft;
    }

    /// <summary>Whether animations jump to their end, or <see langword="null"/> to follow the system.</summary>
    public bool? ReducesMotion
    {
        get => MotionSetting.Value switch { "reduced" => true, "full" => false, _ => null };
        set => MotionSetting.Value = value switch { true => "reduced", false => "full", null => "system" };
    }

    /// <summary>How scroll bars show, or <see langword="null"/> to follow the system.</summary>
    public ScrollBarMode? ScrollBars
    {
        get => ScrollBarsSetting.Value switch { "auto" => ScrollBarMode.AutoHide, "shown" => ScrollBarMode.AlwaysShown, "beside" => ScrollBarMode.AlwaysBeside, _ => null };
        set => ScrollBarsSetting.Value = value switch { ScrollBarMode.AutoHide => "auto", ScrollBarMode.AlwaysShown => "shown", ScrollBarMode.AlwaysBeside => "beside", _ => "system" };
    }

    /// <summary>Whether the navigation pane is open (else it shows icons only).</summary>
    public bool PaneOpen
    {
        get => PaneOpenSetting.Value;
        set => PaneOpenSetting.Value = value;
    }

    /// <summary>The page shown last.</summary>
    public string LastPage
    {
        get => LastPageSetting.Value;
        set => LastPageSetting.Value = value;
    }

    /// <summary>Whether the source code under each example shows at first.</summary>
    public bool ShowsSource
    {
        get => ShowsSourceSetting.Value;
        set => ShowsSourceSetting.Value = value;
    }

    /// <summary>The main window's backdrop, by name (<see cref="Backdrops"/>); applied to the window at once.</summary>
    public string WindowBackdrop
    {
        get => BackdropSetting.Value;
        set => BackdropSetting.Value = value;
    }

    /// <summary>Writes every setting to the framework; called at start and after a change.</summary>
    public void Apply()
    {
        AppTheme.Mode = Theme;
        AppTheme.Accent = Accent;
        AppTheme.ReducesMotion = ReducesMotion;
        AppTheme.ScrollBars = ScrollBars;
    }

    /// <summary>Restores the defaults.</summary>
    public void Reset()
    {
        ThemeSetting.Reset();
        AccentSetting.Reset();
        RightToLeftSetting.Reset();
        MotionSetting.Reset();
        ScrollBarsSetting.Reset();
        PaneOpenSetting.Reset();
        ShowsSourceSetting.Reset();
        BackdropSetting.Reset();
        Apply();
    }

    /// <summary>A colour as six hexadecimal digits, RRGGBB.</summary>
    public static string Hex(Color color)
    {
        int r = (int)MathF.Round(color.R * 255), g = (int)MathF.Round(color.G * 255), b = (int)MathF.Round(color.B * 255);
        return ((r << 16) | (g << 8) | b).ToString("X6", CultureInfo.InvariantCulture);
    }
}
