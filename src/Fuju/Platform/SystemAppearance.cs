using Fuju.Theming;

namespace Fuju.Platform;

/// <summary>
/// The user's appearance settings as the system reports them: light or dark, high contrast and its colours, the accent
/// colour and its palette, whether to reduce motion and transparency, how scroll bars show, and the hover, menu and
/// caret blink times. Read through <see cref="IPlatform.Appearance"/>; the default theme follows it.
/// </summary>
#pragma warning disable CS0282 // The fields' order across the partial declarations does not matter: the struct is never marshalled.
public readonly partial struct SystemAppearance : IEquatable<SystemAppearance>
#pragma warning restore CS0282
{
    /// <summary>Creates a description of the system's appearance.</summary>
    /// <param name="IsDark">Whether the system uses a dark appearance.</param>
    /// <param name="IsHighContrast">Whether a high-contrast (or increased-contrast) mode is on.</param>
    /// <param name="ReducesMotion">Whether the user asked for less motion.</param>
    /// <param name="AccentColor">The accent colour, or <see langword="null"/> if the system has none.</param>
    /// <param name="HighContrastColors">The high-contrast colours, or <see langword="null"/> if the system does not report them.</param>
    public SystemAppearance(bool IsDark, bool IsHighContrast = false, bool ReducesMotion = false, Color? AccentColor = null, HighContrastColors? HighContrastColors = null)
    {
        this.IsDark = IsDark;
        this.IsHighContrast = IsHighContrast;
        this.ReducesMotion = ReducesMotion;
        this.AccentColor = AccentColor;
        this.HighContrastColors = HighContrastColors;
    }

    /// <summary>Whether the system uses a dark appearance.</summary>
    public bool IsDark { get; init; }

    /// <summary>Whether a high-contrast (or increased-contrast) mode is on.</summary>
    public bool IsHighContrast { get; init; }

    /// <summary>Whether the user asked for less motion. Animations then jump to their end.</summary>
    public bool ReducesMotion { get; init; }

    /// <summary>The accent colour, or <see langword="null"/> if the system has none.</summary>
    public Color? AccentColor { get; init; }

    /// <summary>The high-contrast colours, or <see langword="null"/> if the system does not report them.</summary>
    public HighContrastColors? HighContrastColors { get; init; }

    /// <inheritdoc/>
    public bool Equals(SystemAppearance other) =>
        IsDark == other.IsDark && IsHighContrast == other.IsHighContrast && ReducesMotion == other.ReducesMotion &&
        Nullable.Equals(AccentColor, other.AccentColor) && Nullable.Equals(HighContrastColors, other.HighContrastColors) &&
        SettingsEqual(other) &&
        PaletteEqual(other) &&
        ScrollBarsEqual(other) &&
        TransparencyEqual(other) &&
        TextEqual(other);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SystemAppearance other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(IsDark, IsHighContrast, ReducesMotion, AccentColor, HighContrastColors, SettingsHash());

    /// <summary>Whether two descriptions are equal.</summary>
    public static bool operator ==(SystemAppearance left, SystemAppearance right) => left.Equals(right);

    /// <summary>Whether two descriptions differ.</summary>
    public static bool operator !=(SystemAppearance left, SystemAppearance right) => !left.Equals(right);
}
