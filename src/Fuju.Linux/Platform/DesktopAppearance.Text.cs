using Fuju.Linux.DBus;

namespace Fuju.Linux.Platform;

/// <summary>The desktop's interface font and text scale (<see cref="Fuju.Platform.SystemAppearance.TextScale"/>).</summary>
/// <remarks>
/// <para>
/// <b>GNOME</b> (through the settings portal's <c>org.gnome.desktop.interface</c>): <c>font-name</c>, a Pango font
/// description ("Cantarell 11", "Noto Sans Bold Italic 12"), and <c>text-scaling-factor</c>, which GNOME applies to all
/// text. <b>KDE</b> (the portal's <c>org.kde.kdeglobals.General</c>, which xdg-desktop-portal-kde reads from
/// <c>kdeglobals</c>): <c>font</c>, a Qt font string ("Noto Sans,10,-1,5,400,0,0,0,0,0"). Both are read with the
/// appearance and followed through <c>SettingChanged</c>; KDE's wins when both are present (a KDE session can have
/// GNOME's schema installed with its defaults).
/// </para>
/// <para>
/// <b>The scale.</b> Fluent's type ramp is designed for the desktop's default interface text, so text is scaled by the
/// desktop font's size relative to that desktop's default (GNOME's 11 points, KDE's 10), times GNOME's text scaling
/// factor: a default desktop scales by exactly 1, and a user who asked for larger interface text gets it in the same
/// proportion. On X11, GNOME already folds its text scaling factor into <c>Xft/DPI</c>, which is the X11 window scale
/// (<see cref="X11.X11Display"/>), so there the factor is left out and applied once; the font size still counts.
/// </para>
/// </remarks>
internal sealed partial class DesktopAppearance
{
    private const string KdeGeneralNamespace = "org.kde.kdeglobals.General";
    private const string GnomeMouseNamespace = "org.gnome.desktop.peripherals.mouse";
    private const float GnomeDefaultPoints = 11; // org.gnome.desktop.interface font-name default, "Cantarell 11" (Adwaita Sans 11 since GNOME 48)
    private const float KdeDefaultPoints = 10;   // Plasma's default general font, "Noto Sans,10"

    private string? _gnomeFamily;
    private float _gnomePoints;
    private double _gnomeTextScaling = 1;
    private string? _kdeFamily;
    private float _kdePoints;
    private int _gnomeDragThreshold; // org.gnome.desktop.peripherals.mouse drag-threshold, 0 until read
    private int _kdeDragThreshold;   // org.kde.kdeglobals.KDE StartDragDist, 0 until read
    private int _gnomeDoubleClick;   // org.gnome.desktop.peripherals.mouse double-click, in ms, 0 until read
    private int _kdeDoubleClick;     // org.kde.kdeglobals.KDE DoubleClickInterval, in ms, 0 until read

    /// <summary>Whether the window scale already includes GNOME's text scaling factor (X11, through <c>Xft/DPI</c>).</summary>
    public bool ScaleIncludesTextScaling { get; set; }

    /// <summary>The desktop's interface font family, or null when the desktop reports none.</summary>
    public string? InterfaceFontFamily => _kdeFamily ?? _gnomeFamily;

    /// <summary>The text scale, 0 for none; see the remarks of this part.</summary>
    public float TextScale
    {
        get
        {
            float points = _kdeFamily is not null ? _kdePoints / KdeDefaultPoints : _gnomePoints > 0 ? _gnomePoints / GnomeDefaultPoints : 1;
            if (!(points > 0) || !float.IsFinite(points))
                points = 1;
            double factor = ScaleIncludesTextScaling || _kdeFamily is not null ? 1 : _gnomeTextScaling;
            float scale = Math.Clamp((float)(points * (factor is > 0 and < 10 ? factor : 1)), 0.5f, 4f);
            return scale == 1 ? 0 : scale; // 0 is the contract's "as designed", which a desktop at its defaults reports.
        }
    }

    /// <summary>
    /// The desktop's drag threshold in logical pixels (KDE's <c>StartDragDist</c>, else GNOME's mouse
    /// <c>drag-threshold</c>), or null when it reports none. Starts reading the portal.
    /// </summary>
    public float? DragThreshold
    {
        get
        {
            Start();
            int pixels = _kdeDragThreshold > 0 ? _kdeDragThreshold : _gnomeDragThreshold;
            return pixels > 0 ? pixels : null;
        }
    }

    /// <summary>
    /// The desktop's double-click time in milliseconds (KDE's <c>DoubleClickInterval</c>, else GNOME's mouse
    /// <c>double-click</c>), or null when it reports none. Starts reading the portal.
    /// </summary>
    public int? DoubleClickTime
    {
        get
        {
            Start();
            int time = _kdeDoubleClick > 0 ? _kdeDoubleClick : _gnomeDoubleClick;
            return time > 0 ? time : null;
        }
    }

    /// <summary>
    /// Applies a text or input setting whose variant the reader is at; returns whether it was one, and in
    /// <paramref name="followed"/> whether it is reported as a change of the appearance.
    /// </summary>
    private bool ApplyText(string ns, string key, string type, ref DBusReader reader, out bool followed)
    {
        followed = true;
        switch (ns, key, type)
        {
            case (GnomeNamespace, "font-name", "s"):
                (_gnomeFamily, _gnomePoints) = ParsePango(reader.String());
                return true;
            case (GnomeNamespace, "text-scaling-factor", "d"):
                _gnomeTextScaling = reader.Double();
                return true;
            case (KdeGeneralNamespace, "font", "s"):
                (_kdeFamily, _kdePoints) = ParseQt(reader.String());
                return true;
            case (GnomeMouseNamespace, "drag-threshold", "i"):
                _gnomeDragThreshold = reader.Int32();
                return true;
            case (GnomeMouseNamespace, "double-click", "i"):
                _gnomeDoubleClick = reader.Int32();
                followed = false; // Read at each press: nothing to report.
                return true;
            case (KdeNamespace, "StartDragDist", "i"):
                _kdeDragThreshold = reader.Int32();
                return true;
            case (KdeNamespace, "StartDragDist", "s"):
                // xdg-desktop-portal-kde may serve kdeglobals entries as the strings KConfig stores.
                _kdeDragThreshold = Number(reader.String()) is float d ? (int)d : 0;
                return true;
            case (KdeNamespace, "DoubleClickInterval", "i"):
                _kdeDoubleClick = reader.Int32();
                followed = false;
                return true;
            case (KdeNamespace, "DoubleClickInterval", "s"):
                _kdeDoubleClick = Number(reader.String()) is float ms ? (int)ms : 0;
                followed = false;
                return true;
            case (KdeNamespace, "AnimationDurationFactor", "s"):
                _kdeNoAnimations = Number(reader.String()) == 0;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// The family and size (points; 0 if none) of a Pango font description: the first family of a comma-separated
    /// list, without the size, the variations (<c>@wght=500</c>) and the style words Pango recognises at its end.
    /// </summary>
    /// <remarks>
    /// Read on spans, without splitting, culture-aware parsing or case mapping, which would add about 10 KB to every
    /// Linux application for a setting read once.
    /// </remarks>
    internal static (string? Family, float Points) ParsePango(string description)
    {
        ReadOnlySpan<char> rest = description.AsSpan().Trim();
        int comma = rest.IndexOf(',');
        bool list = comma >= 0;
        float points = 0;
        // From the end: variations, then the size, then style words, as long as a family is left before them.
        while (LastWord(rest, out ReadOnlySpan<char> word, out ReadOnlySpan<char> before) && before.Length > 0)
        {
            if (word[0] == '@')
            {
                rest = before;
                continue;
            }
            if (points == 0 && Number(word.EndsWith("px") ? word[..^2] : word) is float size and > 0)
            {
                points = word.EndsWith("px") ? size * 72 / 96 : size;
                rest = before;
                continue;
            }
            if (!IsPangoStyleWord(word))
                break;
            rest = before;
        }
        if (list)
        {
            int first = rest.IndexOf(',');
            if (first >= 0)
                rest = rest[..first];
        }
        rest = rest.Trim().TrimEnd(',');
        return (rest.Length > 0 ? rest.ToString() : null, points);
    }

    /// <summary>The family and size (points; 0 if given in pixels or missing) of a Qt font string (<c>QFont::toString</c>).</summary>
    internal static (string? Family, float Points) ParseQt(string description)
    {
        ReadOnlySpan<char> text = description.AsSpan();
        int comma = text.IndexOf(',');
        ReadOnlySpan<char> family = (comma < 0 ? text : text[..comma]).Trim();
        float points = 0;
        if (comma >= 0)
        {
            ReadOnlySpan<char> size = text[(comma + 1)..];
            int next = size.IndexOf(',');
            points = Number((next < 0 ? size : size[..next]).Trim()) is float p and > 0 ? p : 0;
        }
        return (family.Length > 0 ? family.ToString() : null, points);
    }

    /// <summary>The last space-separated word of <paramref name="text"/>, and what comes before it (trimmed).</summary>
    private static bool LastWord(ReadOnlySpan<char> text, out ReadOnlySpan<char> word, out ReadOnlySpan<char> before)
    {
        text = text.TrimEnd();
        int space = text.LastIndexOf(' ');
        word = text[(space + 1)..];
        before = space < 0 ? default : text[..space].TrimEnd();
        return word.Length > 0;
    }

    /// <summary>A plain decimal number (digits with at most one '.'), or null.</summary>
    private static float? Number(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
            return null;
        float value = 0, scale = 0;
        foreach (char c in text)
        {
            if (c == '.' && scale == 0)
                scale = 1;
            else if (c is >= '0' and <= '9')
            {
                if (scale > 0)
                    value += (c - '0') * (scale /= 10);
                else
                    value = value * 10 + (c - '0');
            }
            else
                return null;
        }
        return value;
    }

    // pango_font_description_from_string's style, variant, weight, stretch and gravity words, compared ignoring ASCII case.
    private const string PangoStyleWords =
        " normal roman oblique italic small-caps all-small-caps petite-caps all-petite-caps unicase title-caps thin" +
        " ultra-light ultralight extra-light extralight light semi-light semilight demi-light demilight book regular medium" +
        " semi-bold semibold demi-bold demibold bold ultra-bold ultrabold extra-bold extrabold heavy black ultra-heavy" +
        " ultraheavy extra-heavy extraheavy ultra-condensed ultracondensed extra-condensed extracondensed condensed" +
        " semi-condensed semicondensed semi-expanded semiexpanded expanded extra-expanded extraexpanded ultra-expanded" +
        " ultraexpanded not-rotated south upside-down north rotated-left east rotated-right west ";

    private static bool IsPangoStyleWord(ReadOnlySpan<char> word)
    {
        ReadOnlySpan<char> words = PangoStyleWords;
        for (int i = 0; i + word.Length + 1 < words.Length; i++)
        {
            if (words[i] != ' ' || words[i + word.Length + 1] != ' ')
                continue;
            int k = 0;
            while (k < word.Length && (word[k] | 0x20) == words[i + 1 + k])
                k++;
            if (k == word.Length)
                return true;
        }
        return false;
    }
}
