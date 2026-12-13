using Fuju.Typography;

namespace Fuju.Theming;

/// <summary>Which of a theme's variants a theme is: what system setting it answers.</summary>
public enum ThemeVariant : byte
{
    /// <summary>Dark content on a light background.</summary>
    Light = 0,

    /// <summary>Light content on a dark background.</summary>
    Dark = 1,

    /// <summary>The system's high-contrast colours.</summary>
    HighContrast = 2,
}

/// <summary>Which edge of a <see cref="Stroke"/> is drawn in its edge colour.</summary>
public enum StrokeEdge : byte
{
    /// <summary>No edge: the stroke is one colour.</summary>
    None = 0,

    /// <summary>The top edge.</summary>
    Top = 1,

    /// <summary>The bottom edge.</summary>
    Bottom = 2,
}

/// <summary>
/// A border brush: one colour on every side except one edge, which has its own. Fluent's elevation borders
/// are vertical gradients a few pixels tall; with a one-pixel border they reduce to this.
/// </summary>
public readonly struct Stroke : IEquatable<Stroke>
{
    /// <summary>Creates a stroke.</summary>
    /// <param name="Main">The colour of every side but the edge.</param>
    /// <param name="EdgeColor">The colour of the edge.</param>
    /// <param name="Edge">Which side is the edge; <see cref="StrokeEdge.None"/> for a one-colour stroke.</param>
    public Stroke(Color Main, Color EdgeColor, StrokeEdge Edge)
    {
        this.Main = Main;
        this.EdgeColor = EdgeColor;
        this.Edge = Edge;
    }

    /// <summary>A one-colour stroke.</summary>
    public Stroke(Color color)
        : this(color, color, StrokeEdge.None)
    {
    }

    /// <summary>The colour of every side but the edge.</summary>
    public Color Main { get; init; }

    /// <summary>The colour of the edge.</summary>
    public Color EdgeColor { get; init; }

    /// <summary>Which side is the edge.</summary>
    public StrokeEdge Edge { get; init; }

    /// <summary>Whether the edge is drawn differently from the other sides.</summary>
    public bool HasEdge => Edge != StrokeEdge.None && EdgeColor != Main;

    /// <inheritdoc/>
    public bool Equals(Stroke other) => Main == other.Main && EdgeColor == other.EdgeColor && Edge == other.Edge;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Stroke other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Main, EdgeColor, (int)Edge);

    /// <summary>Whether two strokes are equal.</summary>
    public static bool operator ==(Stroke left, Stroke right) => left.Equals(right);

    /// <summary>Whether two strokes differ.</summary>
    public static bool operator !=(Stroke left, Stroke right) => !left.Equals(right);
}

/// <summary>
/// A list of font family names tried in order, ending in the platform's interface font. Resolved through
/// <see cref="Typography.ITextSystem.ResolveFont"/>: a name the text system does not have resolves to the same
/// face as no name, which is how a missing family is recognised.
/// </summary>
public sealed class FontFamily
{
    /// <summary>The platform's interface font and nothing else.</summary>
    public static readonly FontFamily System = new();

    /// <summary>
    /// The system's own sans-serif family (the generic name <c>sans-serif</c>): on most systems the interface font
    /// itself, on Linux and Android what their font configuration names.
    /// </summary>
    public static FontFamily SansSerif => field ??= new("sans-serif");

    /// <summary>
    /// The system's own serif family (the generic name <c>serif</c>): New York on Apple systems, Times New Roman on
    /// Windows, what the font configuration names on Linux and Android, and on the web a serif font the application
    /// bundled.
    /// </summary>
    public static FontFamily Serif => field ??= new("serif");

    /// <summary>
    /// The system's own monospaced family (the generic name <c>monospace</c>), for code and for text set in columns: SF
    /// Mono on Apple systems, Cascadia Mono (else Consolas) on Windows, what the font configuration names on Linux and
    /// Android, and on the web a monospaced font the application bundled. Put it last in a list of preferred families,
    /// <c>new FontFamily("JetBrains Mono", "monospace")</c>, so that text stays monospaced where none of them is found.
    /// </summary>
    public static FontFamily Monospace => field ??= new("monospace");

    /// <summary>Creates a family list.</summary>
    /// <param name="names">The names, most preferred first. The interface font follows them implicitly.</param>
    public FontFamily(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        NameArray = (string[])names.Clone();
    }

    private FontFamily(string[] names, bool _) => NameArray = names;

    /// <summary>The names, most preferred first.</summary>
    public IReadOnlyList<string> Names => NameArray;

    /// <summary>
    /// Loads a font of the application's own, an OpenType or TrueType file (<c>.otf</c>, <c>.ttf</c>) or a collection
    /// (<c>.ttc</c>, <c>.otc</c>), and returns its family, ready for <c>.Font(...)</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The font is available to this application only, on every system, for as long as it runs; nothing is installed.
    /// After loading, its family can also be named in any list (<c>new FontFamily("Inter", "Segoe UI Variable Text")</c>)
    /// by the names in <see cref="Names"/>. Load a font before the text that uses it is laid out, which a static field
    /// does naturally: <c>static readonly FontFamily Brand = FontFamily.FromResource(typeof(App).Assembly, "Brand.ttf");</c>.
    /// Text laid out with a family before it was loaded keeps the face it had until it is laid out again.
    /// </para>
    /// <para>
    /// The returned list holds the family names the file gives (the typographic name and, where it differs, the older
    /// four-style name), so that every system finds the family by one of them; the interface font follows implicitly,
    /// as for any list, and characters the font lacks come from the system's fallback. Loading the same data again
    /// returns the same names and loads nothing. Within the family the face nearest the weight and slant asked for is
    /// used; a variable font is set to the weight. Compressed web fonts (WOFF, WOFF2) are not supported.
    /// </para>
    /// </remarks>
    /// <param name="data">The whole font file. It is copied.</param>
    /// <exception cref="ArgumentException">The data is not a font that can be loaded.</exception>
    public static FontFamily FromBytes(ReadOnlySpan<byte> data)
    {
        FontFaceInfo[] faces = FontFaceInfo.Read(data);
        var names = new List<string>(2);
        foreach (FontFaceInfo face in faces)
        {
            AddName(names, face.Family);
            AddName(names, face.LegacyFamily);
        }

        LoadedFonts.Add(data);
        return new FontFamily(names.ToArray(), false);
    }

    /// <summary>Loads a font embedded in an assembly as a manifest resource (see <see cref="FromBytes"/>).</summary>
    /// <param name="assembly">The assembly that holds it, such as <c>typeof(App).Assembly</c>.</param>
    /// <param name="name">The resource's name, such as <c>"MyApp.Fonts.Inter.ttf"</c> (an <c>EmbeddedResource</c>'s <c>LogicalName</c>).</param>
    /// <exception cref="ArgumentException">The assembly has no such resource, or it is not a font that can be loaded.</exception>
    public static FontFamily FromResource(System.Reflection.Assembly assembly, string name)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(name);
        using Stream stream = assembly.GetManifestResourceStream(name)
            ?? throw new ArgumentException("The assembly " + assembly.GetName().Name + " has no resource named " + name + ".", nameof(name));
        var buffer = new MemoryStream(stream.CanSeek ? (int)stream.Length : 0);
        stream.CopyTo(buffer);
        return FromBytes(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    /// <summary>Loads a font from a file (see <see cref="FromBytes"/>). Systems without files (the web) have none to read.</summary>
    /// <param name="path">The font file's path.</param>
    /// <exception cref="ArgumentException">The file is not a font that can be loaded.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static FontFamily FromFile(string path) => FromBytes(File.ReadAllBytes(path));

    private static void AddName(List<string> names, string name)
    {
        foreach (string existing in names)
        {
            if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase))
                return;
        }

        names.Add(name);
    }

    // Read as an array where fonts are resolved: going through the interface would keep the array's interface
    // implementations for strings in every application.
    internal string[] NameArray { get; }
}

/// <summary>
/// An entry of a type ramp: a font, a size and a line height, and optionally the letter spacing, OpenType features,
/// variable axes and optical sizing the entry is set with.
/// </summary>
/// <remarks>
/// Text with the style takes each of its properties unless the text or a nearer ancestor sets that property itself. Its
/// features and axes join those of the text's ancestors per feature and axis, as everywhere.
/// </remarks>
public readonly struct TextStyle : IEquatable<TextStyle>
{
    /// <summary>Creates a text style.</summary>
    /// <param name="Family">The family list; <see langword="null"/> for the platform's interface font.</param>
    /// <param name="Size">The font size, in logical pixels.</param>
    /// <param name="LineHeight">The height of a line, in logical pixels; <see cref="float.NaN"/> for the font's own.</param>
    /// <param name="Weight">The weight, 100 to 900; 400 is regular.</param>
    /// <param name="Italic">Whether the style is italic.</param>
    /// <param name="LetterSpacing">The space added after each character, in ems; zero for none.</param>
    /// <param name="Features">OpenType feature settings, or <see langword="null"/> for none.</param>
    /// <param name="Variations">Variable font axis settings, or <see langword="null"/> for none.</param>
    /// <param name="OpticalSizing">Whether the optical size follows the size, or <see langword="null"/> to leave it to the text.</param>
    public TextStyle(FontFamily? Family, float Size, float LineHeight = float.NaN, int Weight = 400, bool Italic = false, float LetterSpacing = 0,
        FontFeatures? Features = null, FontVariations? Variations = null, OpticalSizing? OpticalSizing = null)
    {
        this.Family = Family;
        this.Size = Size;
        this.LineHeight = LineHeight;
        this.Weight = Weight;
        this.Italic = Italic;
        this.LetterSpacing = LetterSpacing;
        this.Features = Features;
        this.Variations = Variations;
        this.OpticalSizing = OpticalSizing;
    }

    /// <summary>The family list; <see langword="null"/> for the platform's interface font.</summary>
    public FontFamily? Family { get; init; }

    /// <summary>The font size, in logical pixels.</summary>
    public float Size { get; init; }

    /// <summary>The height of a line, in logical pixels; <see cref="float.NaN"/> for the font's own.</summary>
    public float LineHeight { get; init; }

    /// <summary>The weight, 100 to 900; 400 is regular.</summary>
    public int Weight { get; init; }

    /// <summary>Whether the style is italic.</summary>
    public bool Italic { get; init; }

    /// <summary>The space added after each character, in ems (fractions of the font size); zero for none.</summary>
    public float LetterSpacing { get; init; }

    /// <summary>OpenType feature settings the style adds, or <see langword="null"/> for none.</summary>
    public FontFeatures? Features { get; init; }

    /// <summary>Variable font axis settings the style adds, or <see langword="null"/> for none.</summary>
    public FontVariations? Variations { get; init; }

    /// <summary>
    /// Whether a variable font's optical size follows the size, or <see langword="null"/> to leave it to the text (where
    /// nothing sets it, it follows). A ramp whose families name fixed optical sizes sets <see cref="Typography.OpticalSizing.None"/>.
    /// </summary>
    public OpticalSizing? OpticalSizing { get; init; }

    /// <inheritdoc/>
    public bool Equals(TextStyle other) =>
        ReferenceEquals(Family, other.Family) && Size.Equals(other.Size) && LineHeight.Equals(other.LineHeight) &&
        Weight == other.Weight && Italic == other.Italic && LetterSpacing.Equals(other.LetterSpacing) &&
        FontFeatures.Same(Features, other.Features) && FontVariations.Same(Variations, other.Variations) && OpticalSizing == other.OpticalSizing;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextStyle other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Family, Size, LineHeight, Weight, Italic, LetterSpacing, FontVariations.HashOf(Variations));

    /// <summary>Whether two styles are equal.</summary>
    public static bool operator ==(TextStyle left, TextStyle right) => left.Equals(right);

    /// <summary>Whether two styles differ.</summary>
    public static bool operator !=(TextStyle left, TextStyle right) => !left.Equals(right);
}

/// <summary>
/// One blurred shadow: an offset copy of a shape's outline in a translucent colour, as a theme's elevations describe it.
/// The scene primitive that draws it is a different type, <see cref="Graphics.ShadowPrimitive"/>.
/// </summary>
public readonly struct Shadow : IEquatable<Shadow>
{
    /// <summary>Creates a shadow.</summary>
    /// <param name="OffsetY">How far down the shadow is moved, in logical pixels.</param>
    /// <param name="Blur">
    /// The blur radius, in logical pixels, as composition's <c>DropShadow.BlurRadius</c> (and so WinUI's shadow recipe) gives
    /// it: three standard deviations of the Gaussian, as Windows renders composition shadows.
    /// </param>
    /// <param name="Color">The colour at the shadow's centre.</param>
    public Shadow(float OffsetY, float Blur, Color Color)
    {
        this.OffsetY = OffsetY;
        this.Blur = Blur;
        this.Color = Color;
    }

    /// <summary>How far down the shadow is moved, in logical pixels.</summary>
    public float OffsetY { get; init; }

    /// <summary>The blur radius, in logical pixels: three standard deviations of the Gaussian, as composition's <c>DropShadow.BlurRadius</c>.</summary>
    public float Blur { get; init; }

    /// <summary>The colour at the shadow's centre.</summary>
    public Color Color { get; init; }

    /// <summary>Whether the shadow draws anything.</summary>
    public bool IsVisible => Color.A > 0;

    /// <inheritdoc/>
    public bool Equals(Shadow other) => OffsetY.Equals(other.OffsetY) && Blur.Equals(other.Blur) && Color == other.Color;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Shadow other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(OffsetY, Blur, Color);

    /// <summary>Whether two shadows are equal.</summary>
    public static bool operator ==(Shadow left, Shadow right) => left.Equals(right);

    /// <summary>Whether two shadows differ.</summary>
    public static bool operator !=(Shadow left, Shadow right) => !left.Equals(right);
}

/// <summary>The shadows of one depth: an ambient one close to the shape and a directional one cast downwards.</summary>
public readonly struct Elevation : IEquatable<Elevation>
{
    /// <summary>Creates an elevation.</summary>
    /// <param name="Ambient">The ambient shadow.</param>
    /// <param name="Directional">The directional shadow.</param>
    public Elevation(Shadow Ambient, Shadow Directional)
    {
        this.Ambient = Ambient;
        this.Directional = Directional;
    }

    /// <summary>The ambient shadow.</summary>
    public Shadow Ambient { get; init; }

    /// <summary>The directional shadow.</summary>
    public Shadow Directional { get; init; }

    /// <summary>Whether either shadow draws anything.</summary>
    public bool IsVisible => Ambient.IsVisible || Directional.IsVisible;

    /// <summary>
    /// The shadows WinUI casts at a depth (<c>DropShadowRecipe.h</c>, <c>GetDropShadowRecipe</c>): with
    /// <c>e = min(64, depth / 2)</c>, nothing below 2, a directional shadow up to 16 and both above. The blur is the
    /// recipe's plus 1, as <c>HWCompNodeWinRT.cpp</c> (1703, 1715) hands it to the composition drop shadow, and the
    /// opacity is the recipe's rounded down to a byte (<c>wu::Color{uint8_t(opacity * 255)}</c>, recipe lines 150, 153).
    /// </summary>
    /// <param name="depth">The depth (WinUI's Z translation), in logical pixels.</param>
    /// <param name="dark">Whether the theme is dark, which deepens the shadows.</param>
    public static Elevation ForDepth(float depth, bool dark)
    {
        float e = MathF.Min(64, depth / 2);
        if (e < 2)
            return default;
        if (e <= 16)
        {
            float alpha = dark ? 0.26f : MathF.Min(e / 100 + 0.06f, 0.14f);
            return new Elevation(default, new Shadow(e * 0.5f, e + 1, Black(alpha)));
        }

        return new Elevation(
            new Shadow(2, (e / 3) + 1, Black(dark ? 0.37f : 0.15f)),
            new Shadow(e * 0.5f, e + 1, Black(dark ? 0.37f : 0.19f)));
    }

    private static Color Black(float opacity) => new(0, 0, 0, (int)(opacity * 255) / 255f);

    /// <inheritdoc/>
    public bool Equals(Elevation other) => Ambient == other.Ambient && Directional == other.Directional;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Elevation other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Ambient, Directional);

    /// <summary>Whether two elevations are equal.</summary>
    public static bool operator ==(Elevation left, Elevation right) => left.Equals(right);

    /// <summary>Whether two elevations differ.</summary>
    public static bool operator !=(Elevation left, Elevation right) => !left.Equals(right);
}

/// <summary>
/// The colours of the system's high-contrast theme, as the platform reports them (Windows' system colours).
/// High-contrast Fluent tokens each take one of these.
/// </summary>
public readonly struct HighContrastColors : IEquatable<HighContrastColors>
{
    /// <summary>Creates a set of high-contrast colours.</summary>
    public HighContrastColors(Color Window, Color WindowText, Color ButtonFace, Color ButtonText, Color Highlight, Color HighlightText, Color GrayText, Color Hotlight)
    {
        this.Window = Window;
        this.WindowText = WindowText;
        this.ButtonFace = ButtonFace;
        this.ButtonText = ButtonText;
        this.Highlight = Highlight;
        this.HighlightText = HighlightText;
        this.GrayText = GrayText;
        this.Hotlight = Hotlight;
    }

    /// <summary>
    /// Windows 11's default high-contrast theme ("Aquatic"), used where the platform reports none.
    /// </summary>
    // Source: Windows 11's default contrast theme, Aquatic (its system colours; FluentTokens.md, high contrast).
    public static HighContrastColors Default => new(
        Color.Hex(0x202020), Color.Hex(0xFFFFFF), Color.Hex(0x202020), Color.Hex(0xFFFFFF),
        Color.Hex(0x8EE3F0), Color.Hex(0x263B50), Color.Hex(0xA6A6A6), Color.Hex(0x75E9FC));

    /// <summary>The background of windows.</summary>
    public Color Window { get; init; }

    /// <summary>Text on <see cref="Window"/>.</summary>
    public Color WindowText { get; init; }

    /// <summary>The background of controls.</summary>
    public Color ButtonFace { get; init; }

    /// <summary>Text and strokes on <see cref="ButtonFace"/>.</summary>
    public Color ButtonText { get; init; }

    /// <summary>The background of selected and hovered items.</summary>
    public Color Highlight { get; init; }

    /// <summary>Text on <see cref="Highlight"/>.</summary>
    public Color HighlightText { get; init; }

    /// <summary>Disabled text.</summary>
    public Color GrayText { get; init; }

    /// <summary>Links.</summary>
    public Color Hotlight { get; init; }

    /// <inheritdoc/>
    public bool Equals(HighContrastColors other) =>
        Window == other.Window && WindowText == other.WindowText && ButtonFace == other.ButtonFace && ButtonText == other.ButtonText &&
        Highlight == other.Highlight && HighlightText == other.HighlightText && GrayText == other.GrayText && Hotlight == other.Hotlight;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is HighContrastColors other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Window, WindowText, ButtonFace, ButtonText, Highlight, HighlightText, GrayText, Hotlight);

    /// <summary>Whether two sets are equal.</summary>
    public static bool operator ==(HighContrastColors left, HighContrastColors right) => left.Equals(right);

    /// <summary>Whether two sets differ.</summary>
    public static bool operator !=(HighContrastColors left, HighContrastColors right) => !left.Equals(right);
}
