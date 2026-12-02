namespace Fuju.Theming;

/// <summary>
/// The seven accent shades Fluent uses: the accent, three darker and three lighter. Windows computes them from
/// the user's accent with an unpublished algorithm; for Windows' default blue WinUI hard-codes them, and for any
/// other accent this derives them in OKLab from the default blue's: each shade keeps the accent's hue, and moves
/// its lightness and scales its chroma as the corresponding default shade does from <c>#0078D4</c>.
/// </summary>
internal static class AccentShades
{
    /// <summary>Windows 11's default accent, <c>#0078D4</c>.</summary>
    public static readonly Color DefaultAccent = Color.Hex(0x0078D4); // Source: Windows 11 default-blue AccentPalette registry exports (see FluentTokens.md).

    // Source: Windows 11 default-blue AccentPalette registry values (#99EBFF #4CC2FF #0091F8 #0078D4 #0067C0 #003E92 #001A68): Dark1, Dark2, Dark3, Light1, Light2, Light3.
    private static ReadOnlySpan<uint> DefaultShades => [0x0067C0, 0x003E92, 0x001A68, 0x0091F8, 0x4CC2FF, 0x99EBFF];

    /// <summary>Fills <paramref name="shades"/> with the accent and its six shades, in <see cref="AccentShade"/> order.</summary>
    public static void Compute(Color accent, Span<Color> shades)
    {
        accent = accent.WithAlpha(1);
        shades[0] = accent;
        ReadOnlySpan<uint> table = DefaultShades;
        if (accent == DefaultAccent)
        {
            for (int i = 0; i < 6; i++)
                shades[i + 1] = Color.Hex(table[i]);
            return;
        }

        (float baseL, float baseC, _) = ToOkLch(DefaultAccent);
        (float l, float c, float h) = ToOkLch(accent);
        for (int i = 0; i < 6; i++)
        {
            (float shadeL, float shadeC, _) = ToOkLch(Color.Hex(table[i]));
            float targetL = Math.Clamp(l + (shadeL - baseL), 0, 1);
            float targetC = baseC > 0 ? c * (shadeC / baseC) : c;
            shades[i + 1] = FromOkLchClipped(targetL, targetC, h);
        }
    }

    private static (float L, float C, float H) ToOkLch(Color color)
    {
        float r = ToLinear(color.R), g = ToLinear(color.G), b = ToLinear(color.B);
        float l = MathF.Cbrt(0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b);
        float m = MathF.Cbrt(0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b);
        float s = MathF.Cbrt(0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b);
        float okL = 0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s;
        float okA = 1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s;
        float okB = 0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s;
        return (okL, MathF.Sqrt(okA * okA + okB * okB), MathF.Atan2(okB, okA));
    }

    private static Color FromOkLchClipped(float l, float c, float h)
    {
        // Reduce chroma until the colour fits in sRGB.
        for (int i = 0; i < 24; i++)
        {
            if (TryFromOkLch(l, c, h, out Color color))
                return color;
            c *= 0.9f;
        }

        TryFromOkLch(l, 0, h, out Color grey);
        return grey;
    }

    private static bool TryFromOkLch(float okL, float c, float h, out Color color)
    {
        float okA = c * MathF.Cos(h), okB = c * MathF.Sin(h);
        float l = okL + 0.3963377774f * okA + 0.2158037573f * okB;
        float m = okL - 0.1055613458f * okA - 0.0638541728f * okB;
        float s = okL - 0.0894841775f * okA - 1.2914855480f * okB;
        l = l * l * l;
        m = m * m * m;
        s = s * s * s;
        float r = 4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s;
        float g = -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s;
        float b = -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s;
        const float e = 1e-4f;
        bool inside = r >= -e && r <= 1 + e && g >= -e && g <= 1 + e && b >= -e && b <= 1 + e;
        color = new Color(Quantize(FromLinear(r)), Quantize(FromLinear(g)), Quantize(FromLinear(b)), 1);
        return inside;
    }

    // Shades are rounded to 8-bit values, as the system's are.
    private static float Quantize(float value) => MathF.Round(Math.Clamp(value, 0, 1) * 255) / 255;

    private static float ToLinear(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);

    private static float FromLinear(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(MathF.Max(v, 0), 1 / 2.4f) - 0.055f;
}
