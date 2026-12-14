using System.Numerics;

namespace Fuju.Graphics;

/// <summary>
/// The shader and the cached parameters that blend a layer with what is behind it by a <see cref="BlendMode"/>. A
/// blend layer is a one-pass effect chain: the shader reads the layer's own content and the backdrop (both
/// premultiplied), takes the mode from the first parameter, and outputs <c>cs·(1−αb) + αs·αb·B(Cb, Cs)</c> with
/// alpha <c>αs</c> (premultiplied). The renderer draws it source-over, which gives the W3C result
/// <c>cs·(1−αb) + cb·(1−αs) + αs·αb·B(Cb, Cs)</c>.
/// Applications blend a layer with <see cref="PaintContext.PushLayer(Rect, BlendMode, float)"/>; the shader is public so
/// that a renderer that does not run effect shaders (as the software renderer of <c>Fuju.Testing</c> does not) can
/// recognise it by reference and compute the same result itself.
/// </summary>
public static class BlendModes
{
    /// <summary>The shader, the same on every renderer that runs effect shaders.</summary>
    public static readonly EffectShader Shader = new(
        EffectShader.CurrentContract,
        """
        fn fuju_lum(c: vec3<f32>) -> f32 {
            return dot(c, vec3<f32>(0.3, 0.59, 0.11));
        }

        fn fuju_clip_color(c: vec3<f32>) -> vec3<f32> {
            let l = fuju_lum(c);
            let n = min(min(c.r, c.g), c.b);
            let x = max(max(c.r, c.g), c.b);
            var r = c;
            if (n < 0.0) {
                r = vec3<f32>(l) + (r - vec3<f32>(l)) * l / (l - n);
            }
            if (x > 1.0) {
                r = vec3<f32>(l) + (r - vec3<f32>(l)) * (1.0 - l) / (x - l);
            }
            return r;
        }

        fn fuju_set_lum(c: vec3<f32>, l: f32) -> vec3<f32> {
            return fuju_clip_color(c + vec3<f32>(l - fuju_lum(c)));
        }

        fn fuju_sat(c: vec3<f32>) -> f32 {
            return max(max(c.r, c.g), c.b) - min(min(c.r, c.g), c.b);
        }

        fn fuju_set_sat(c: vec3<f32>, s: f32) -> vec3<f32> {
            let mx = max(max(c.r, c.g), c.b);
            let mn = min(min(c.r, c.g), c.b);
            if (mx > mn) {
                return (c - vec3<f32>(mn)) * s / (mx - mn);
            }
            return vec3<f32>(0.0);
        }

        fn fuju_soft_d(x: f32) -> f32 {
            if (x <= 0.25) {
                return ((16.0 * x - 12.0) * x + 4.0) * x;
            }
            return sqrt(x);
        }

        fn fuju_dodge(cb: f32, cs: f32) -> f32 {
            if (cb <= 0.0) { return 0.0; }
            if (cs >= 1.0) { return 1.0; }
            return min(1.0, cb / (1.0 - cs));
        }

        fn fuju_burn(cb: f32, cs: f32) -> f32 {
            if (cb >= 1.0) { return 1.0; }
            if (cs <= 0.0) { return 0.0; }
            return 1.0 - min(1.0, (1.0 - cb) / cs);
        }

        fn fuju_hard_light(cb: f32, cs: f32) -> f32 {
            if (cs <= 0.5) { return cb * 2.0 * cs; }
            let s = 2.0 * cs - 1.0;
            return cb + s - cb * s;
        }

        fn fuju_soft_light(cb: f32, cs: f32) -> f32 {
            if (cs <= 0.5) {
                return cb - (1.0 - 2.0 * cs) * cb * (1.0 - cb);
            }
            return cb + (2.0 * cs - 1.0) * (fuju_soft_d(cb) - cb);
        }

        fn fuju_blend(cb: vec3<f32>, cs: vec3<f32>, mode: u32) -> vec3<f32> {
            switch (mode) {
                case 1u: { return cb * cs; }
                case 2u: { return cb + cs - cb * cs; }
                case 3u: {
                    return vec3<f32>(fuju_hard_light(cs.r, cb.r), fuju_hard_light(cs.g, cb.g), fuju_hard_light(cs.b, cb.b));
                }
                case 4u: { return min(cb, cs); }
                case 5u: { return max(cb, cs); }
                case 6u: { return vec3<f32>(fuju_dodge(cb.r, cs.r), fuju_dodge(cb.g, cs.g), fuju_dodge(cb.b, cs.b)); }
                case 7u: { return vec3<f32>(fuju_burn(cb.r, cs.r), fuju_burn(cb.g, cs.g), fuju_burn(cb.b, cs.b)); }
                case 8u: {
                    return vec3<f32>(fuju_hard_light(cb.r, cs.r), fuju_hard_light(cb.g, cs.g), fuju_hard_light(cb.b, cs.b));
                }
                case 9u: {
                    return vec3<f32>(fuju_soft_light(cb.r, cs.r), fuju_soft_light(cb.g, cs.g), fuju_soft_light(cb.b, cs.b));
                }
                case 10u: { return abs(cb - cs); }
                case 11u: { return cb + cs - 2.0 * cb * cs; }
                case 12u: { return fuju_set_lum(fuju_set_sat(cs, fuju_sat(cb)), fuju_lum(cb)); }
                case 13u: { return fuju_set_lum(fuju_set_sat(cb, fuju_sat(cs)), fuju_lum(cb)); }
                case 14u: { return fuju_set_lum(cs, fuju_lum(cb)); }
                case 15u: { return fuju_set_lum(cb, fuju_lum(cs)); }
                case 17u: { return step(vec3<f32>(1.0), cb + cs); }
                default: { return cs; }
            }
        }

        fn fuju_effect(input: EffectInput) -> vec4<f32> {
            let src = fuju_input0(input.position);
            let back = fuju_input1(input.position);
            var cs = vec3<f32>(0.0);
            if (src.a > 0.0) { cs = clamp(src.rgb / src.a, vec3<f32>(0.0), vec3<f32>(1.0)); }
            var cb = vec3<f32>(0.0);
            if (back.a > 0.0) { cb = clamp(back.rgb / back.a, vec3<f32>(0.0), vec3<f32>(1.0)); }
            let mode = u32(fuju_param(0u).x + 0.5);
            let b = fuju_blend(cb, cs, mode);
            return vec4<f32>(cs * src.a * (1.0 - back.a) + src.a * back.a * b, src.a);
        }
        """u8,
        """
        float fuju_lum(float3 c) {
            return dot(c, float3(0.3f, 0.59f, 0.11f));
        }

        float3 fuju_clip_color(float3 c) {
            float l = fuju_lum(c);
            float n = min(min(c.r, c.g), c.b);
            float x = max(max(c.r, c.g), c.b);
            float3 r = c;
            if (n < 0.0f) {
                r = float3(l) + (r - float3(l)) * l / (l - n);
            }
            if (x > 1.0f) {
                r = float3(l) + (r - float3(l)) * (1.0f - l) / (x - l);
            }
            return r;
        }

        float3 fuju_set_lum(float3 c, float l) {
            return fuju_clip_color(c + float3(l - fuju_lum(c)));
        }

        float fuju_sat(float3 c) {
            return max(max(c.r, c.g), c.b) - min(min(c.r, c.g), c.b);
        }

        float3 fuju_set_sat(float3 c, float s) {
            float mx = max(max(c.r, c.g), c.b);
            float mn = min(min(c.r, c.g), c.b);
            if (mx > mn) {
                return (c - float3(mn)) * s / (mx - mn);
            }
            return float3(0.0f);
        }

        float fuju_soft_d(float x) {
            if (x <= 0.25f) {
                return ((16.0f * x - 12.0f) * x + 4.0f) * x;
            }
            return sqrt(x);
        }

        float fuju_dodge(float cb, float cs) {
            if (cb <= 0.0f) { return 0.0f; }
            if (cs >= 1.0f) { return 1.0f; }
            return min(1.0f, cb / (1.0f - cs));
        }

        float fuju_burn(float cb, float cs) {
            if (cb >= 1.0f) { return 1.0f; }
            if (cs <= 0.0f) { return 0.0f; }
            return 1.0f - min(1.0f, (1.0f - cb) / cs);
        }

        float fuju_hard_light(float cb, float cs) {
            if (cs <= 0.5f) { return cb * 2.0f * cs; }
            float s = 2.0f * cs - 1.0f;
            return cb + s - cb * s;
        }

        float fuju_soft_light(float cb, float cs) {
            if (cs <= 0.5f) {
                return cb - (1.0f - 2.0f * cs) * cb * (1.0f - cb);
            }
            return cb + (2.0f * cs - 1.0f) * (fuju_soft_d(cb) - cb);
        }

        float3 fuju_blend(float3 cb, float3 cs, uint mode) {
            switch (mode) {
                case 1u: return cb * cs;
                case 2u: return cb + cs - cb * cs;
                case 3u: return float3(fuju_hard_light(cs.r, cb.r), fuju_hard_light(cs.g, cb.g), fuju_hard_light(cs.b, cb.b));
                case 4u: return min(cb, cs);
                case 5u: return max(cb, cs);
                case 6u: return float3(fuju_dodge(cb.r, cs.r), fuju_dodge(cb.g, cs.g), fuju_dodge(cb.b, cs.b));
                case 7u: return float3(fuju_burn(cb.r, cs.r), fuju_burn(cb.g, cs.g), fuju_burn(cb.b, cs.b));
                case 8u: return float3(fuju_hard_light(cb.r, cs.r), fuju_hard_light(cb.g, cs.g), fuju_hard_light(cb.b, cs.b));
                case 9u: return float3(fuju_soft_light(cb.r, cs.r), fuju_soft_light(cb.g, cs.g), fuju_soft_light(cb.b, cs.b));
                case 10u: return abs(cb - cs);
                case 11u: return cb + cs - 2.0f * cb * cs;
                case 12u: return fuju_set_lum(fuju_set_sat(cs, fuju_sat(cb)), fuju_lum(cb));
                case 13u: return fuju_set_lum(fuju_set_sat(cb, fuju_sat(cs)), fuju_lum(cb));
                case 14u: return fuju_set_lum(cs, fuju_lum(cb));
                case 15u: return fuju_set_lum(cb, fuju_lum(cs));
                case 17u: return step(float3(1.0f), cb + cs);
                default: return cs;
            }
        }

        float4 fuju_effect(EffectInput input) {
            float4 src = fuju_input0(input.position);
            float4 back = fuju_input1(input.position);
            float3 cs = float3(0.0f);
            if (src.a > 0.0f) { cs = clamp(src.rgb / src.a, float3(0.0f), float3(1.0f)); }
            float3 cb = float3(0.0f);
            if (back.a > 0.0f) { cb = clamp(back.rgb / back.a, float3(0.0f), float3(1.0f)); }
            uint mode = uint(fuju_param(0u).x + 0.5f);
            float3 b = fuju_blend(cb, cs, mode);
            return float4(cs * src.a * (1.0f - back.a) + src.a * back.a * b, src.a);
        }
        """u8,
        """
        float fuju_lum(float3 c)
        {
            return dot(c, float3(0.3, 0.59, 0.11));
        }

        float3 fuju_clip_color(float3 c)
        {
            float l = fuju_lum(c);
            float n = min(min(c.r, c.g), c.b);
            float x = max(max(c.r, c.g), c.b);
            float3 r = c;
            if (n < 0.0)
                r = float3(l, l, l) + (r - float3(l, l, l)) * l / (l - n);
            if (x > 1.0)
                r = float3(l, l, l) + (r - float3(l, l, l)) * (1.0 - l) / (x - l);
            return r;
        }

        float3 fuju_set_lum(float3 c, float l)
        {
            float d = l - fuju_lum(c);
            return fuju_clip_color(c + float3(d, d, d));
        }

        float fuju_sat(float3 c)
        {
            return max(max(c.r, c.g), c.b) - min(min(c.r, c.g), c.b);
        }

        float3 fuju_set_sat(float3 c, float s)
        {
            float mx = max(max(c.r, c.g), c.b);
            float mn = min(min(c.r, c.g), c.b);
            float3 r = float3(0.0, 0.0, 0.0);
            if (mx > mn)
                r = (c - float3(mn, mn, mn)) * s / (mx - mn);
            return r;
        }

        float fuju_soft_d(float x)
        {
            float r = sqrt(x);
            if (x <= 0.25)
                r = ((16.0 * x - 12.0) * x + 4.0) * x;
            return r;
        }

        float fuju_dodge(float cb, float cs)
        {
            float r = min(1.0, cb / max(1.0 - cs, 1e-6));
            if (cs >= 1.0)
                r = 1.0;
            if (cb <= 0.0)
                r = 0.0;
            return r;
        }

        float fuju_burn(float cb, float cs)
        {
            float r = 1.0 - min(1.0, (1.0 - cb) / max(cs, 1e-6));
            if (cs <= 0.0)
                r = 0.0;
            if (cb >= 1.0)
                r = 1.0;
            return r;
        }

        float fuju_hard_light(float cb, float cs)
        {
            float s = 2.0 * cs - 1.0;
            float r = cb + s - cb * s;
            if (cs <= 0.5)
                r = cb * 2.0 * cs;
            return r;
        }

        float fuju_soft_light(float cb, float cs)
        {
            float r = cb + (2.0 * cs - 1.0) * (fuju_soft_d(cb) - cb);
            if (cs <= 0.5)
                r = cb - (1.0 - 2.0 * cs) * cb * (1.0 - cb);
            return r;
        }

        float3 fuju_blend(float3 cb, float3 cs, uint mode)
        {
            float3 r = cs;
            if (mode == 1u)
                r = cb * cs;
            else if (mode == 2u)
                r = cb + cs - cb * cs;
            else if (mode == 3u)
                r = float3(fuju_hard_light(cs.r, cb.r), fuju_hard_light(cs.g, cb.g), fuju_hard_light(cs.b, cb.b));
            else if (mode == 4u)
                r = min(cb, cs);
            else if (mode == 5u)
                r = max(cb, cs);
            else if (mode == 6u)
                r = float3(fuju_dodge(cb.r, cs.r), fuju_dodge(cb.g, cs.g), fuju_dodge(cb.b, cs.b));
            else if (mode == 7u)
                r = float3(fuju_burn(cb.r, cs.r), fuju_burn(cb.g, cs.g), fuju_burn(cb.b, cs.b));
            else if (mode == 8u)
                r = float3(fuju_hard_light(cb.r, cs.r), fuju_hard_light(cb.g, cs.g), fuju_hard_light(cb.b, cs.b));
            else if (mode == 9u)
                r = float3(fuju_soft_light(cb.r, cs.r), fuju_soft_light(cb.g, cs.g), fuju_soft_light(cb.b, cs.b));
            else if (mode == 10u)
                r = abs(cb - cs);
            else if (mode == 11u)
                r = cb + cs - 2.0 * cb * cs;
            else if (mode == 12u)
                r = fuju_set_lum(fuju_set_sat(cs, fuju_sat(cb)), fuju_lum(cb));
            else if (mode == 13u)
                r = fuju_set_lum(fuju_set_sat(cb, fuju_sat(cs)), fuju_lum(cb));
            else if (mode == 14u)
                r = fuju_set_lum(cs, fuju_lum(cb));
            else if (mode == 15u)
                r = fuju_set_lum(cb, fuju_lum(cs));
            else if (mode == 17u)
                r = step(float3(1.0, 1.0, 1.0), cb + cs);
            return r;
        }

        float4 fuju_effect(EffectInput input)
        {
            float4 src = fuju_input0(input.position);
            float4 back = fuju_input1(input.position);
            float3 cs = float3(0.0, 0.0, 0.0);
            if (src.a > 0.0)
                cs = saturate(src.rgb / src.a);
            float3 cb = float3(0.0, 0.0, 0.0);
            if (back.a > 0.0)
                cb = saturate(back.rgb / back.a);
            uint mode = (uint)(fuju_param(0u).x + 0.5);
            float3 b = fuju_blend(cb, cs, mode);
            return float4(cs * src.a * (1.0 - back.a) + src.a * back.a * b, src.a);
        }
        """u8);

    /// <summary>The one pass of a blend layer: the layer's content as input 0, the backdrop as input 1.</summary>
    internal static readonly EffectPass[] Passes =
    [
        EffectPass.Shader(Shader, paramOffset: 0, paramCount: 1, input0: EffectSource.Content, input1: EffectSource.Backdrop),
    ];

    /// <summary>One parameter per mode, indexed by the mode's value: its number in <c>x</c>.</summary>
    internal static readonly Vector4[] Parameters = CreateParameters();

    private static Vector4[] CreateParameters()
    {
        var parameters = new Vector4[(int)BlendMode.HardMix + 1];
        for (int i = 0; i < parameters.Length; i++)
            parameters[i] = new Vector4(i, 0, 0, 0);
        return parameters;
    }

    /// <summary>Whether <paramref name="mode"/> is one of the defined modes (<see cref="BlendMode.PlusLighter"/> is drawn as a <see cref="LayerOperator.Plus"/> layer, not by this shader).</summary>
    internal static bool IsDefined(BlendMode mode) => (int)mode <= (int)BlendMode.HardMix;
}
