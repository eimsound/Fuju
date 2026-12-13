using System.Numerics;

namespace Fuju.Graphics;

/// <summary>
/// The shader and the cached passes and parameters that composite a layer with what is behind it by a
/// <see cref="LayerOperator"/>. An operator layer is a one-pass effect chain: the shader reads the layer's own content
/// as input 0 and the backdrop as input 1 (both premultiplied), takes the operator from the first parameter and
/// outputs <c>op(S, D)</c>. The pass is marked as replacing the backdrop: a renderer draws it without blending and
/// writes <c>mix(D, op(S, D), k)</c>, where <c>k</c> is the layer's opacity times its shape and clip coverage.
/// Applications use <see cref="PaintContext.PushLayer(Rect, LayerOperator, float)"/>; the shader is public so that a
/// renderer that does not run effect shaders (as the software renderer of <c>Fuju.Testing</c> does not) can recognise
/// it by reference and compute the same result itself.
/// </summary>
public static class LayerOperators
{
    /// <summary>The shader, the same on every renderer that runs effect shaders.</summary>
    public static readonly EffectShader Shader = new(
        EffectShader.CurrentContract,
        """
        fn fuju_effect(input: EffectInput) -> vec4<f32> {
            let s = fuju_input0(input.position);
            let d = fuju_input1(input.position);
            let op = u32(fuju_param(0u).x + 0.5);
            let luma = dot(d.rgb, vec3<f32>(0.2126, 0.7152, 0.0722));
            switch (op) {
                case 0u: { return s * d.a; }
                case 1u: { return s * (1.0 - d.a); }
                case 2u: { return s * d.a + d * (1.0 - s.a); }
                case 3u: { return d * s.a; }
                case 4u: { return d * (1.0 - s.a); }
                case 5u: { return d * s.a + s * (1.0 - d.a); }
                case 6u: { return s * (1.0 - d.a) + d * (1.0 - s.a); }
                case 7u: { return s * luma; }
                case 9u: { return max(s, d); }
                case 10u: { return min(s, d); }
                case 11u: { return min(s + d, vec4<f32>(1.0)); }
                default: { return s * (1.0 - luma); }
            }
        }
        """u8,
        """
        float4 fuju_effect(EffectInput input)
        {
            float4 s = fuju_input0(input.position);
            float4 d = fuju_input1(input.position);
            uint op = (uint)(fuju_param(0u).x + 0.5);
            float luma = dot(d.rgb, float3(0.2126, 0.7152, 0.0722));
            float4 r = s * (1.0 - luma);
            if (op == 0u)
                r = s * d.a;
            else if (op == 1u)
                r = s * (1.0 - d.a);
            else if (op == 2u)
                r = s * d.a + d * (1.0 - s.a);
            else if (op == 3u)
                r = d * s.a;
            else if (op == 4u)
                r = d * (1.0 - s.a);
            else if (op == 5u)
                r = d * s.a + s * (1.0 - d.a);
            else if (op == 6u)
                r = s * (1.0 - d.a) + d * (1.0 - s.a);
            else if (op == 7u)
                r = s * luma;
            else if (op == 9u)
                r = max(s, d);
            else if (op == 10u)
                r = min(s, d);
            else if (op == 11u)
                r = min(s + d, float4(1.0, 1.0, 1.0, 1.0));
            return r;
        }
        """u8,
        """
        float4 fuju_effect(EffectInput input)
        {
            float4 s = fuju_input0(input.position);
            float4 d = fuju_input1(input.position);
            uint op = (uint)(fuju_param(0u).x + 0.5);
            float luma = dot(d.rgb, float3(0.2126, 0.7152, 0.0722));
            float4 r = s * (1.0 - luma);
            if (op == 0u)
                r = s * d.a;
            else if (op == 1u)
                r = s * (1.0 - d.a);
            else if (op == 2u)
                r = s * d.a + d * (1.0 - s.a);
            else if (op == 3u)
                r = d * s.a;
            else if (op == 4u)
                r = d * (1.0 - s.a);
            else if (op == 5u)
                r = d * s.a + s * (1.0 - d.a);
            else if (op == 6u)
                r = s * (1.0 - d.a) + d * (1.0 - s.a);
            else if (op == 7u)
                r = s * luma;
            else if (op == 9u)
                r = max(s, d);
            else if (op == 10u)
                r = min(s, d);
            else if (op == 11u)
                r = min(s + d, float4(1.0, 1.0, 1.0, 1.0));
            return r;
        }
        """u8);

    /// <summary>The one pass of an operator layer: the layer's content as input 0, the backdrop as input 1.</summary>
    internal static readonly EffectPass[] Passes =
    [
        EffectPass.ReplacingShader(Shader, paramOffset: 0, paramCount: 1, input0: EffectSource.Content, input1: EffectSource.Backdrop),
    ];

    /// <summary>One parameter per operator, indexed by the operator's value: its number in <c>x</c>.</summary>
    internal static readonly Vector4[] Parameters = CreateParameters();

    private static Vector4[] CreateParameters()
    {
        var parameters = new Vector4[(int)LayerOperator.Plus + 1];
        for (int i = 0; i < parameters.Length; i++)
            parameters[i] = new Vector4(i, 0, 0, 0);
        return parameters;
    }

    /// <summary>Whether <paramref name="op"/> is one of the defined operators.</summary>
    internal static bool IsDefined(LayerOperator op) => (int)op <= (int)LayerOperator.Plus;
}
