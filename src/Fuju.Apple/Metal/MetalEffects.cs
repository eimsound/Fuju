using System.Runtime.InteropServices;
using System.Text;
using Fuju.Apple.Interop;
using Fuju.Graphics;

namespace Fuju.Apple.Metal;

/// <summary>
/// Per-pass uniform block for custom <see cref="EffectShader"/> passes (1,232 bytes = 13 header <c>float4</c>s plus
/// up to 64 <c>float4</c> user parameters). Matches <c>FujuEffectUniforms</c> in the MSL wrapper.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 1232)]
internal unsafe struct EffectUniforms
{
    public const int MaxParameters = EffectPass.MaxParameters;

    public const uint FlagFinal = 1;
    public const uint FlagShape = 2;
    public const uint FlagRoundedClip = 4;
    public const uint FlagReplace = 8;

    public const float SourceNone = 0;
    public const float SourceClamp = 1;
    public const float SourceZeroOutside = 2;

    [FieldOffset(0)] public float TargetOriginX;
    [FieldOffset(4)] public float TargetOriginY;
    [FieldOffset(8)] public float TargetWidth;
    [FieldOffset(12)] public float TargetHeight;

    [FieldOffset(16)] public float QuadMinX;
    [FieldOffset(20)] public float QuadMinY;
    [FieldOffset(24)] public float QuadMaxX;
    [FieldOffset(28)] public float QuadMaxY;

    [FieldOffset(32)] public float BoundsX;
    [FieldOffset(36)] public float BoundsY;
    [FieldOffset(40)] public float BoundsWidth;
    [FieldOffset(44)] public float BoundsHeight;

    [FieldOffset(48)] public float CornerTopLeft;
    [FieldOffset(52)] public float CornerTopRight;
    [FieldOffset(56)] public float CornerBottomRight;
    [FieldOffset(60)] public float CornerBottomLeft;

    // The composite's clip entry, whose chain the final pass is clipped by (0 when it needs no shape), and the entries
    // in the clip table: the walk's bound.
    [FieldOffset(64)] public float ClipIndex;
    [FieldOffset(68)] public float ClipCount;

    [FieldOffset(96)] public float LogicalScale;
    [FieldOffset(100)] public float Opacity;
    [FieldOffset(104)] public float PixelScale;
    [FieldOffset(108)] public float Flags;

    [FieldOffset(112)] public float In0OriginX;
    [FieldOffset(116)] public float In0OriginY;
    [FieldOffset(120)] public float In0Scale;
    [FieldOffset(124)] public float In0Mode;

    [FieldOffset(128)] public float In0ValidWidth;
    [FieldOffset(132)] public float In0ValidHeight;
    [FieldOffset(136)] public float In0InvTexWidth;
    [FieldOffset(140)] public float In0InvTexHeight;

    [FieldOffset(144)] public float In1OriginX;
    [FieldOffset(148)] public float In1OriginY;
    [FieldOffset(152)] public float In1Scale;
    [FieldOffset(156)] public float In1Mode;

    [FieldOffset(160)] public float In1ValidWidth;
    [FieldOffset(164)] public float In1ValidHeight;
    [FieldOffset(168)] public float In1InvTexWidth;
    [FieldOffset(172)] public float In1InvTexHeight;

    [FieldOffset(176)] public float ParamCount;
    [FieldOffset(180)] public float ParamReserved1;
    [FieldOffset(184)] public float ParamReserved2;
    [FieldOffset(188)] public float ParamReserved3;

    [FieldOffset(208)] public fixed float Params[MaxParameters * 4];
}

/// <summary>
/// Compiles and caches custom <see cref="EffectShader"/> MSL libraries and render pipeline states on a
/// <see cref="MetalContext"/>, returning <see langword="false"/> safely when compilation fails.
/// </summary>
internal sealed class MetalEffectCache
{
    private const string MslPrefix = """
#include <metal_stdlib>
using namespace metal;

struct FujuEffectUniforms {
    float4 target_rect;
    float4 quad_rect;
    float4 bounds;
    float4 corner_radii;
    float4 clip_chain;
    float4 reserved_clip;
    float4 layer_meta;
    float4 in0_origin;
    float4 in0_size;
    float4 in1_origin;
    float4 in1_size;
    float4 param_info;
    float4 reserved;
    float4 params[64];
};

struct FujuClipRect {
    float4 bounds;
    float4 corner_radii;
    float4 transform;
    float4 transform_offset;
    float4 shape;
    float4 frame;
    float4 frame_offset;
    uint outer;
    uint reserved0;
    uint reserved1;
    uint reserved2;
};

struct EffectInput {
    float2 position;
    float4 bounds;
    float4 corner_radii;
    float scale;
    float opacity;
};

inline float fuju_pick_corner_radius(float2 center_to_point, float4 radii) {
    if (center_to_point.x < 0.0f) {
        return center_to_point.y < 0.0f ? radii.x : radii.w;
    }
    return center_to_point.y < 0.0f ? radii.y : radii.z;
}

inline float fuju_rounded_rect_sdf(float2 pt, float4 bounds, float4 radii) {
    float2 half_size = bounds.zw * 0.5f;
    float2 p = pt - (bounds.xy + half_size);
    float r = fuju_pick_corner_radius(p, radii);
    float2 q = abs(p) - half_size + float2(r);
    return length(max(q, float2(0.0f))) + min(max(q.x, q.y), 0.0f) - r;
}

inline float fuju_clip_sdf(float2 pt, float4 bounds, float4 radii) {
    float2 half_size = bounds.zw * 0.5f;
    float2 center_to_point = pt - (bounds.xy + half_size);
    float r = fuju_pick_corner_radius(center_to_point, radii);
    float2 k = abs(center_to_point) - half_size + float2(r);
    if (r == 0.0f) {
        return max(k.x, k.y);
    }
    return length(max(float2(0.0f), k)) + min(0.0f, max(k.x, k.y)) - r;
}

inline float2 fuju_clip_normal(float2 pt, float4 bounds, float4 radii) {
    float2 half_size = bounds.zw * 0.5f;
    float2 center_to_point = pt - (bounds.xy + half_size);
    float r = fuju_pick_corner_radius(center_to_point, radii);
    float2 k = abs(center_to_point) - half_size + float2(r);
    float2 side = float2(center_to_point.x < 0.0f ? -1.0f : 1.0f, center_to_point.y < 0.0f ? -1.0f : 1.0f);
    if (r > 0.0f && k.x > 0.0f && k.y > 0.0f) {
        return side * k / length(k);
    }
    return k.x > k.y ? float2(side.x, 0.0f) : float2(0.0f, side.y);
}

inline float fuju_shape_coverage(float2 pt, FujuClipRect clip) {
    if (all(clip.frame == float4(1.0f, 0.0f, 0.0f, 1.0f)) && all(clip.frame_offset.xy == float2(0.0f))) {
        return saturate(0.5f - fuju_clip_sdf(pt, clip.shape, clip.corner_radii));
    }
    float2 q = float2(clip.frame.x * pt.x + clip.frame.z * pt.y, clip.frame.y * pt.x + clip.frame.w * pt.y) +
        clip.frame_offset.xy;
    float2 n = fuju_clip_normal(q, clip.shape, clip.corner_radii);
    float w = length(float2(n.x * clip.frame.x + n.y * clip.frame.y, n.x * clip.frame.z + n.y * clip.frame.w));
    return saturate(0.5f - fuju_clip_sdf(q, clip.shape, clip.corner_radii) / w);
}

// The least of the coverages of an entry's shape and of the entries it chains to, as clip_coverage in Fuju.metal.
inline float fuju_clip_coverage(float2 pt, device const FujuClipRect *clips, uint index, uint count) {
    float coverage = 1.0f;
    for (uint i = 0u; i < count; i++) {
        if (index == 0u || index >= count) {
            break;
        }
        FujuClipRect clip = clips[index];
        coverage = min(coverage, fuju_shape_coverage(pt, clip));
        index = clip.outer < index ? clip.outer : 0u;
    }
    return coverage;
}

inline float4 _fuju_param(constant FujuEffectUniforms& u, uint index) {
    uint count = uint(u.param_info.x);
    if (index >= count || index >= 64u) {
        return float4(0.0f);
    }
    return u.params[index];
}

inline float4 _fuju_sample_input(texture2d<float> tex, float4 origin, float4 size, float2 pt) {
    if (origin.w < 0.5f) {
        return float4(0.0f);
    }
    constexpr sampler fuju_linear_sampler(coord::normalized, address::clamp_to_edge, filter::linear);
    float2 texel = (pt - origin.xy) / origin.z;
    float2 max_valid = max(size.xy - float2(0.5f), float2(0.5f));
    float2 clamped = clamp(texel, float2(0.5f), max_valid);
    float4 sampled = tex.sample(fuju_linear_sampler, clamped * size.zw, level(0.0f));
    if (origin.w > 1.5f) {
        bool inside = all(texel >= float2(0.0f)) && all(texel < size.xy);
        return inside ? sampled : float4(0.0f);
    }
    return sampled;
}

#define FUJU_EFFECT_PARAMS constant FujuEffectUniforms& _fuju_u, texture2d<float> _fuju_tex0, texture2d<float> _fuju_tex1
#define FUJU_EFFECT_ARGS _fuju_u, _fuju_tex0, _fuju_tex1
#define fuju_param(index) _fuju_param(_fuju_u, (index))
#define fuju_input0(pt) _fuju_sample_input(_fuju_tex0, _fuju_u.in0_origin, _fuju_u.in0_size, (pt))
#define fuju_input1(pt) _fuju_sample_input(_fuju_tex1, _fuju_u.in1_origin, _fuju_u.in1_size, (pt))
#define fuju_effect(IN) fuju_effect(IN, constant FujuEffectUniforms& _fuju_u, texture2d<float> _fuju_tex0, texture2d<float> _fuju_tex1)

""";

    private const string MslSuffix = """

#undef fuju_effect
#undef fuju_input1
#undef fuju_input0
#undef fuju_param
#undef FUJU_EFFECT_ARGS
#undef FUJU_EFFECT_PARAMS

struct FujuEffectVaryings {
    float4 position [[position]];
};

vertex FujuEffectVaryings fuju_effect_vertex(
    uint vertex_id [[vertex_id]],
    constant FujuEffectUniforms &fuju_u [[buffer(2)]])
{
    float2 corner = float2(float(vertex_id & 1u), float((vertex_id >> 1u) & 1u));
    float2 pt = mix(fuju_u.quad_rect.xy, fuju_u.quad_rect.zw, corner);
    float2 texel = (pt - fuju_u.target_rect.xy) / fuju_u.layer_meta.z;
    float2 clip = texel / fuju_u.target_rect.zw * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f);
    FujuEffectVaryings output;
    output.position = float4(clip, 0.0f, 1.0f);
    return output;
}

fragment float4 fuju_effect_fragment(
    FujuEffectVaryings frag_in [[stage_in]],
    constant FujuEffectUniforms &fuju_u [[buffer(2)]],
    device const FujuClipRect *fuju_clips [[buffer(1)]],
    texture2d<float> fuju_tex0 [[texture(0)]],
    texture2d<float> fuju_tex1 [[texture(1)]])
{
    float2 pt = fuju_u.target_rect.xy + frag_in.position.xy * fuju_u.layer_meta.z;
    EffectInput input;
    input.position = pt;
    input.bounds = fuju_u.bounds;
    input.corner_radii = fuju_u.corner_radii;
    input.scale = fuju_u.layer_meta.x;
    input.opacity = fuju_u.layer_meta.y;

    float4 color = fuju_effect(input, fuju_u, fuju_tex0, fuju_tex1);
    uint flags = uint(fuju_u.layer_meta.w);
    if ((flags & 1u) != 0u) {
        float coverage = fuju_u.layer_meta.y;
        if ((flags & 2u) != 0u) {
            coverage *= clamp(0.5f - fuju_rounded_rect_sdf(pt, fuju_u.bounds, fuju_u.corner_radii), 0.0f, 1.0f);
        }
        if ((flags & 4u) != 0u) {
            coverage *= fuju_clip_coverage(pt, fuju_clips, uint(fuju_u.clip_chain.x), uint(fuju_u.clip_chain.y));
        }
        if ((flags & 8u) != 0u) {
            float4 backdrop = _fuju_sample_input(fuju_tex1, fuju_u.in1_origin, fuju_u.in1_size, pt);
            color = mix(backdrop, color, coverage);
        } else {
            color *= coverage;
        }
    }
    return color;
}
""";

    private sealed class ShaderEntry
    {
        public bool Supported;
        public nint Library;
        public nint BlendedPipeline;
        public nint UnblendedPipeline;
    }

    private readonly Dictionary<ulong, ShaderEntry> _entries = [];

    /// <summary>The most recent compiler diagnostic when a shader failed to compile, for tests.</summary>
    internal string? LastError { get; private set; }

    /// <summary>Wraps a Contract v1 MSL fragment snippet into a full Metal library source string.</summary>
    internal static string WrapSource(ReadOnlySpan<byte> mslBody) =>
        MslPrefix + Encoding.UTF8.GetString(mslBody) + MslSuffix;

    /// <summary>Compiles and validates <paramref name="shader"/> (and its blended pipeline) if not already cached.</summary>
    public bool TryPrepare(MetalContext context, EffectShader shader)
    {
        if (shader.Contract != EffectShader.CurrentContract || shader.Msl.IsEmpty || context.Device == 0)
            return false;

        if (_entries.TryGetValue(shader.Id, out ShaderEntry? cached))
            return cached.Supported;

        var entry = new ShaderEntry();
        string source = WrapSource(shader.Msl);
        if (context.TryCompileEffectLibrary(source, out nint library, out string? error))
        {
            if (context.TryCreateEffectPipeline(library, "fuju_effect_vertex\0"u8, "fuju_effect_fragment\0"u8,
                blend: true, out nint blended, out error))
            {
                entry.Supported = true;
                entry.Library = library;
                entry.BlendedPipeline = blended;
            }
            else
            {
                ObjC.Release(library);
            }
        }

        if (!entry.Supported && error is not null)
            LastError = error;

        _entries[shader.Id] = entry;
        return entry.Supported;
    }

    /// <summary>Looks up or creates the render pipeline for <paramref name="shader"/> with the requested blending mode.</summary>
    public bool TryGetPipeline(MetalContext context, EffectShader shader, bool blend, out nint pipeline)
    {
        pipeline = 0;
        if (!TryPrepare(context, shader))
            return false;

        ShaderEntry entry = _entries[shader.Id];
        if (blend)
        {
            pipeline = entry.BlendedPipeline;
            return pipeline != 0;
        }

        if (entry.UnblendedPipeline == 0 &&
            !context.TryCreateEffectPipeline(entry.Library, "fuju_effect_vertex\0"u8, "fuju_effect_fragment\0"u8,
                blend: false, out entry.UnblendedPipeline, out string? error))
        {
            if (error is not null)
                LastError = error;
            return false;
        }

        pipeline = entry.UnblendedPipeline;
        return pipeline != 0;
    }
}
