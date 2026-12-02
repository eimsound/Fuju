namespace Fuju.Theming;

/// <summary>
/// The seven accent shades Fluent draws with: the accent itself, three lighter shades and three darker ones (WinUI's
/// <c>SystemAccentColor</c>, <c>SystemAccentColorLight1</c> to <c>Light3</c> and <c>SystemAccentColorDark1</c> to
/// <c>Dark3</c>). Light themes draw accent fills with <see cref="Dark1"/> and accent text with <see cref="Dark2"/> and
/// <see cref="Dark3"/>; dark themes use <see cref="Light2"/> and <see cref="Light3"/>.
/// </summary>
/// <remarks>
/// <para>
/// Windows publishes the whole palette (<see cref="Platform.SystemAppearance.AccentPalette"/>), and the theme then uses
/// the system's shades as they are, as WinUI does. Where the system reports a single colour (macOS, the Linux desktop
/// portal) or an application sets one, <see cref="Derive"/> computes the shades from it.
/// </para>
/// <para>A plain struct rather than a record struct; see the note in Geometry.cs.</para>
/// </remarks>
public readonly struct AccentPalette : IEquatable<AccentPalette>
{
    /// <summary>Creates a palette from its seven shades, all opaque.</summary>
    public AccentPalette(Color Accent, Color Light1, Color Light2, Color Light3, Color Dark1, Color Dark2, Color Dark3)
    {
        this.Accent = Accent.WithAlpha(1);
        this.Light1 = Light1.WithAlpha(1);
        this.Light2 = Light2.WithAlpha(1);
        this.Light3 = Light3.WithAlpha(1);
        this.Dark1 = Dark1.WithAlpha(1);
        this.Dark2 = Dark2.WithAlpha(1);
        this.Dark3 = Dark3.WithAlpha(1);
    }

    /// <summary>The palette of Windows 11's default accent, <c>#0078D4</c>.</summary>
    /// <remarks>
    /// Windows 11's default-blue shades (Light1 <c>#0091F8</c>, Light2 <c>#4CC2FF</c>, Light3 <c>#99EBFF</c>, Dark1
    /// <c>#0067C0</c>, Dark2 <c>#003E92</c>, Dark3 <c>#001A68</c>; see <c>FluentTokens.md</c>). When the system reports
    /// a full palette on Windows, the theme uses those shades as they are.
    /// </remarks>
    // Source: Windows 11 default-blue AccentPalette registry exports (see FluentTokens.md).
    public static AccentPalette Default => new(
        Color.Hex(0x0078D4), Color.Hex(0x0091F8), Color.Hex(0x4CC2FF), Color.Hex(0x99EBFF),
        Color.Hex(0x0067C0), Color.Hex(0x003E92), Color.Hex(0x001A68));

    /// <summary>The accent colour.</summary>
    public Color Accent { get; init; }

    /// <summary>The lightest but two: <c>SystemAccentColorLight1</c>.</summary>
    public Color Light1 { get; init; }

    /// <summary><c>SystemAccentColorLight2</c>: accent fills in dark themes.</summary>
    public Color Light2 { get; init; }

    /// <summary>The lightest: <c>SystemAccentColorLight3</c>, accent text in dark themes.</summary>
    public Color Light3 { get; init; }

    /// <summary><c>SystemAccentColorDark1</c>: accent fills in light themes.</summary>
    public Color Dark1 { get; init; }

    /// <summary><c>SystemAccentColorDark2</c>: accent text in light themes.</summary>
    public Color Dark2 { get; init; }

    /// <summary>The darkest: <c>SystemAccentColorDark3</c>.</summary>
    public Color Dark3 { get; init; }

    /// <summary>
    /// The palette of an accent colour where the system gives only that colour. For <see cref="Default"/>'s accent it
    /// is <see cref="Default"/>; for any other it moves each of the default palette's shades to the accent's hue in
    /// OKLab, keeping their lightness offsets from the accent and scaling their chroma, as <c>FluentTokens.md</c>
    /// describes and compares with Windows' own palettes.
    /// </summary>
    public static AccentPalette Derive(Color accent)
    {
        Span<Color> shades = stackalloc Color[7];
        AccentShades.Compute(accent, shades);
        return FromShades(shades);
    }

    /// <summary>The palette of shades in <see cref="AccentShade"/> order: accent, Dark1 to Dark3, Light1 to Light3.</summary>
    internal static AccentPalette FromShades(ReadOnlySpan<Color> s) => new(s[0], s[4], s[5], s[6], s[1], s[2], s[3]);

    /// <summary>A shade by its <see cref="AccentShade"/> value.</summary>
    internal Color Shade(int index) => index switch
    {
        0 => Accent,
        1 => Dark1,
        2 => Dark2,
        3 => Dark3,
        4 => Light1,
        5 => Light2,
        _ => Light3,
    };

    /// <inheritdoc/>
    public bool Equals(AccentPalette other) =>
        Accent == other.Accent && Light1 == other.Light1 && Light2 == other.Light2 && Light3 == other.Light3 &&
        Dark1 == other.Dark1 && Dark2 == other.Dark2 && Dark3 == other.Dark3;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is AccentPalette other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Accent, Light2, Dark1); // The shades a theme draws with most; equal palettes hash equally.

    /// <summary>Whether two palettes are equal.</summary>
    public static bool operator ==(AccentPalette left, AccentPalette right) => left.Equals(right);

    /// <summary>Whether two palettes differ.</summary>
    public static bool operator !=(AccentPalette left, AccentPalette right) => !left.Equals(right);
}
