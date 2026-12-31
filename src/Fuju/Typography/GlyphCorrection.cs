using System.Numerics;
using Fuju.Graphics;

namespace Fuju.Typography;

/// <summary>
/// What a renderer does to the coverage of a glyph's mask before it blends the glyph's colour, so that text of every colour
/// has the weight the platform's own text stack gives it: a contrast enhancement and an alpha correction that depend on the
/// colour the glyph is drawn in.
/// </summary>
/// <remarks>
/// <para>
/// A glyph's coverage is linear in area and the framework blends in gamma space, where the same coverage makes dark text on a
/// light background look heavier or lighter than light text on a dark one. The correction is DirectWrite's for grayscale text, as
/// Windows Terminal publishes it (<c>dwrite_helpers.hlsl</c> and <c>dwrite_helpers.cpp</c>): the coverage is raised by the
/// enhanced contrast, less the lighter the colour, and then corrected by a polynomial for the text gamma and the colour's
/// intensity. It never depends on the background.
/// </para>
/// <para>
/// <c>default</c> leaves the coverage as it is: for a text system whose masks already are what the platform blends
/// (<see cref="ITextSystem.GetGlyphTone"/>).
/// </para>
/// </remarks>
public readonly struct GlyphCorrection
{
    private GlyphCorrection(float contrast, Vector4 gammaRatios)
    {
        Contrast = contrast;
        GammaRatios = gammaRatios;
    }

    /// <summary>The grayscale enhanced contrast, applied in full to dark text and not at all to light text; 0 for none.</summary>
    public float Contrast { get; }

    /// <summary>The four coefficients of the alpha correction for the text gamma; zeros for none.</summary>
    public Vector4 GammaRatios { get; }

    /// <summary>The correction for a text gamma and an enhanced contrast.</summary>
    /// <param name="gamma">The text gamma, from 1.0 to 2.2 in steps of 0.1; a value between is rounded, one outside is clamped.</param>
    /// <param name="contrast">The grayscale enhanced contrast; a negative value counts as 0.</param>
    public static GlyphCorrection Create(float gamma, float contrast)
    {
        // DWrite_GetGammaRatios: the ratios for gamma 1.0 to 2.2 in steps of 0.1, each to be divided by 4.
        ReadOnlySpan<float> ratios =
        [
            0.0000f, 0.0000f, 0.0000f, 0.0000f,
            0.0166f, -0.0807f, 0.2227f, -0.0751f,
            0.0350f, -0.1760f, 0.4325f, -0.1370f,
            0.0543f, -0.2821f, 0.6302f, -0.1876f,
            0.0739f, -0.3963f, 0.8167f, -0.2287f,
            0.0933f, -0.5161f, 0.9926f, -0.2616f,
            0.1121f, -0.6395f, 1.1588f, -0.2877f,
            0.1300f, -0.7649f, 1.3159f, -0.3080f,
            0.1469f, -0.8911f, 1.4644f, -0.3234f,
            0.1627f, -1.0170f, 1.6051f, -0.3347f,
            0.1773f, -1.1420f, 1.7385f, -0.3426f,
            0.1908f, -1.2652f, 1.8650f, -0.3476f,
            0.2031f, -1.3864f, 1.9851f, -0.3501f,
        ];
        int i = (Math.Clamp((int)((gamma * 10.0f) + 0.5f), 10, 22) - 10) * 4;
        const float Norm13 = (float)(0x10000 / (255.0 * 255)); // The table's division by 4 and the norm's factor of 4 cancel.
        const float Norm24 = (float)(0x100 / 255.0);
        return new GlyphCorrection(MathF.Max(0, contrast),
            new Vector4(Norm13 * ratios[i], Norm24 * ratios[i + 1], Norm13 * ratios[i + 2], Norm24 * ratios[i + 3]));
    }

    /// <summary>The coverage to blend for a mask's coverage in a colour, as the renderers' shaders compute it.</summary>
    /// <param name="coverage">The mask's coverage, from 0 to 1.</param>
    /// <param name="foreground">The colour the glyph is drawn in; its alpha does not matter.</param>
    public float Apply(float coverage, Color foreground)
    {
        float k = Contrast * Math.Clamp(3 - 4 * (0.30f * foreground.R + 0.59f * foreground.G + 0.11f * foreground.B), 0, 1);
        float f = 0.25f * foreground.R + 0.5f * foreground.G + 0.25f * foreground.B;
        float a = coverage * (k + 1) / (coverage * k + 1);
        Vector4 g = GammaRatios;
        return a + a * (1 - a) * ((g.X * f + g.Y) * a + (g.Z * f + g.W));
    }
}
