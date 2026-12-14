using System.Numerics;
using Fuju.Graphics;

namespace Fuju.Testing;

/// <summary>
/// The W3C "Compositing and Blending Level 1" blend functions, as <c>BlendModes.Shader</c> computes them: the layer's
/// premultiplied content and the premultiplied backdrop in, the premultiplied colour to draw source-over out.
/// </summary>
internal static class Blending
{
    /// <summary>Returns <c>cs·(1−αb) + αs·αb·B(Cb, Cs)</c> with alpha <c>αs</c>, in premultiplied terms.</summary>
    internal static Rgba Blend(Rgba source, Rgba backdrop, BlendMode mode)
    {
        Vector3 cs = source.A > 0 ? Clamp01(new Vector3(source.R, source.G, source.B) / source.A) : Vector3.Zero;
        Vector3 cb = backdrop.A > 0 ? Clamp01(new Vector3(backdrop.R, backdrop.G, backdrop.B) / backdrop.A) : Vector3.Zero;
        Vector3 b = Mix(cb, cs, mode);
        Vector3 c = cs * (source.A * (1 - backdrop.A)) + b * (source.A * backdrop.A);
        return new Rgba(c.X, c.Y, c.Z, source.A);
    }

    /// <summary>
    /// The Porter-Duff and luma operators, as <c>LayerOperators.Shader</c> computes them: the layer's premultiplied
    /// content and the premultiplied backdrop in, the premultiplied colour that replaces the backdrop out.
    /// </summary>
    internal static Rgba Operate(Rgba s, Rgba d, LayerOperator op)
    {
        float luma = 0.2126f * d.R + 0.7152f * d.G + 0.0722f * d.B;
        switch (op)
        {
            case LayerOperator.SourceIn: return s * d.A;
            case LayerOperator.SourceOut: return s * (1 - d.A);
            case LayerOperator.SourceAtop: return s * d.A + d * (1 - s.A);
            case LayerOperator.DestinationIn: return d * s.A;
            case LayerOperator.DestinationOut: return d * (1 - s.A);
            case LayerOperator.DestinationAtop: return d * s.A + s * (1 - d.A);
            case LayerOperator.Xor: return s * (1 - d.A) + d * (1 - s.A);
            case LayerOperator.LumaIn: return s * luma;
            case LayerOperator.Maximum: return new Rgba(MathF.Max(s.R, d.R), MathF.Max(s.G, d.G), MathF.Max(s.B, d.B), MathF.Max(s.A, d.A));
            case LayerOperator.Minimum: return new Rgba(MathF.Min(s.R, d.R), MathF.Min(s.G, d.G), MathF.Min(s.B, d.B), MathF.Min(s.A, d.A));
            case LayerOperator.Plus: return new Rgba(MathF.Min(1, s.R + d.R), MathF.Min(1, s.G + d.G), MathF.Min(1, s.B + d.B), MathF.Min(1, s.A + d.A));
            default: return s * (1 - luma);
        }
    }

    private static Vector3 Clamp01(Vector3 v) => Vector3.Clamp(v, Vector3.Zero, Vector3.One);

    private static Vector3 Mix(Vector3 cb, Vector3 cs, BlendMode mode)
    {
        switch (mode)
        {
            case BlendMode.Multiply: return cb * cs;
            case BlendMode.Screen: return cb + cs - cb * cs;
            case BlendMode.Overlay: return PerChannel(cs, cb, HardLight);
            case BlendMode.Darken: return Vector3.Min(cb, cs);
            case BlendMode.Lighten: return Vector3.Max(cb, cs);
            case BlendMode.ColorDodge: return PerChannel(cb, cs, Dodge);
            case BlendMode.ColorBurn: return PerChannel(cb, cs, Burn);
            case BlendMode.HardLight: return PerChannel(cb, cs, HardLight);
            case BlendMode.SoftLight: return PerChannel(cb, cs, SoftLight);
            case BlendMode.Difference: return Vector3.Abs(cb - cs);
            case BlendMode.Exclusion: return cb + cs - 2 * cb * cs;
            case BlendMode.Hue: return SetLum(SetSat(cs, Sat(cb)), Lum(cb));
            case BlendMode.Saturation: return SetLum(SetSat(cb, Sat(cs)), Lum(cb));
            case BlendMode.Color: return SetLum(cs, Lum(cb));
            case BlendMode.Luminosity: return SetLum(cb, Lum(cs));
            case BlendMode.HardMix: return PerChannel(cb, cs, HardMix);
            default: return cs;
        }
    }

    private static Vector3 PerChannel(Vector3 a, Vector3 b, Func<float, float, float> f) =>
        new(f(a.X, b.X), f(a.Y, b.Y), f(a.Z, b.Z));

    private static readonly Func<float, float, float> Dodge = (cb, cs) =>
        cb <= 0 ? 0 : cs >= 1 ? 1 : MathF.Min(1, cb / (1 - cs));

    private static readonly Func<float, float, float> Burn = (cb, cs) =>
        cb >= 1 ? 1 : cs <= 0 ? 0 : 1 - MathF.Min(1, (1 - cb) / cs);

    private static readonly Func<float, float, float> HardLight = (cb, cs) =>
        cs <= 0.5f ? cb * 2 * cs : cb + (2 * cs - 1) - cb * (2 * cs - 1);

    // Source: Skottie's hard mix blender (modules/skottie/src/BlendModes.cpp), min(floor(Cs + Cb), 1).
    private static readonly Func<float, float, float> HardMix = (cb, cs) => cb + cs >= 1 ? 1 : 0;

    private static readonly Func<float, float, float> SoftLight = (cb, cs) =>
    {
        if (cs <= 0.5f)
            return cb - (1 - 2 * cs) * cb * (1 - cb);
        float d = cb <= 0.25f ? ((16 * cb - 12) * cb + 4) * cb : MathF.Sqrt(cb);
        return cb + (2 * cs - 1) * (d - cb);
    };

    private static float Lum(Vector3 c) => 0.3f * c.X + 0.59f * c.Y + 0.11f * c.Z;

    private static float Sat(Vector3 c) => MathF.Max(MathF.Max(c.X, c.Y), c.Z) - MathF.Min(MathF.Min(c.X, c.Y), c.Z);

    private static Vector3 SetLum(Vector3 c, float l)
    {
        c += new Vector3(l - Lum(c));
        float lum = Lum(c);
        float n = MathF.Min(MathF.Min(c.X, c.Y), c.Z);
        float x = MathF.Max(MathF.Max(c.X, c.Y), c.Z);
        if (n < 0)
            c = new Vector3(lum) + (c - new Vector3(lum)) * (lum / (lum - n));
        if (x > 1)
            c = new Vector3(lum) + (c - new Vector3(lum)) * ((1 - lum) / (x - lum));
        return c;
    }

    private static Vector3 SetSat(Vector3 c, float s)
    {
        float mx = MathF.Max(MathF.Max(c.X, c.Y), c.Z);
        float mn = MathF.Min(MathF.Min(c.X, c.Y), c.Z);
        return mx > mn ? (c - new Vector3(mn)) * (s / (mx - mn)) : Vector3.Zero;
    }
}
