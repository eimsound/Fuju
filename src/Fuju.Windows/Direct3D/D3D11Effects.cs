using System.Runtime.InteropServices;
using System.Text;
using Fuju.Graphics;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Direct3D;

/// <summary>
/// Per-pass uniform block for custom <see cref="EffectShader"/> passes (1,232 bytes = 13 header <c>float4</c>s plus
/// up to 64 <c>float4</c> user parameters). Matches <c>FujuEffectUniforms</c> in the HLSL wrapper.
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
/// Compiles and caches custom <see cref="EffectShader"/> HLSL shader pairs on a <see cref="D3D11Context"/> using
/// <c>d3dcompiler_47.dll</c> loaded on demand, returning <see langword="false"/> safely if compilation fails or
/// the compiler is unavailable.
/// </summary>
internal sealed unsafe class D3D11EffectCache
{
    private const uint D3DCompileOptimizationLevel1 = 1u << 11;

    private static readonly byte[] HlslPrefix = Encoding.UTF8.GetBytes("""
cbuffer FujuEffectUniforms : register(b6)
{
    float4 fuju_target_rect;
    float4 fuju_quad_rect;
    float4 fuju_bounds;
    float4 fuju_corner_radii;
    float4 fuju_clip_chain;
    float4 fuju_reserved_clip;
    float4 fuju_layer_meta;
    float4 fuju_in0_origin;
    float4 fuju_in0_size;
    float4 fuju_in1_origin;
    float4 fuju_in1_size;
    float4 fuju_param_info;
    float4 fuju_reserved;
    float4 fuju_params[64];
};

struct EffectInput
{
    float2 position;
    float4 bounds;
    float4 corner_radii;
    float scale;
    float opacity;
};

struct FujuClipRect
{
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

StructuredBuffer<FujuClipRect> fuju_clips : register(t2);
Texture2D<float4> fuju_tex0 : register(t8);
Texture2D<float4> fuju_tex1 : register(t9);
SamplerState fuju_linear_sampler : register(s0);

float fuju_pick_corner_radius(float2 center_to_point, float4 radii)
{
    if (center_to_point.x < 0.0)
        return center_to_point.y < 0.0 ? radii.x : radii.w;
    return center_to_point.y < 0.0 ? radii.y : radii.z;
}

float fuju_rounded_rect_sdf(float2 pt, float4 bounds, float4 radii)
{
    float2 half_size = bounds.zw * 0.5;
    float2 p = pt - (bounds.xy + half_size);
    float r = fuju_pick_corner_radius(p, radii);
    float2 q = abs(p) - half_size + float2(r, r);
    return length(max(q, float2(0.0, 0.0))) + min(max(q.x, q.y), 0.0) - r;
}

float fuju_clip_sdf(float2 pt, float4 bounds, float4 radii)
{
    float2 half_size = bounds.zw * 0.5;
    float2 center_to_point = pt - (bounds.xy + half_size);
    float r = fuju_pick_corner_radius(center_to_point, radii);
    float2 k = abs(center_to_point) - half_size + float2(r, r);
    float square = max(k.x, k.y);
    float outside = length(max(float2(0.0, 0.0), k));
    float inside = min(0.0, square);
    return r == 0.0 ? square : outside + inside - r;
}

float2 fuju_clip_normal(float2 pt, float4 bounds, float4 radii)
{
    float2 half_size = bounds.zw * 0.5;
    float2 center_to_point = pt - (bounds.xy + half_size);
    float r = fuju_pick_corner_radius(center_to_point, radii);
    float2 k = abs(center_to_point) - half_size + float2(r, r);
    float2 side = float2(center_to_point.x < 0.0 ? -1.0 : 1.0, center_to_point.y < 0.0 ? -1.0 : 1.0);
    float2 normal = k.x > k.y ? float2(side.x, 0.0) : float2(0.0, side.y);
    if (r > 0.0 && k.x > 0.0 && k.y > 0.0)
        normal = side * k / length(k);
    return normal;
}

float fuju_shape_coverage(float2 pt, FujuClipRect clip)
{
    float coverage;
    if (all(clip.frame == float4(1.0, 0.0, 0.0, 1.0)) && all(clip.frame_offset.xy == float2(0.0, 0.0)))
    {
        coverage = saturate(0.5 - fuju_clip_sdf(pt, clip.shape, clip.corner_radii));
    }
    else
    {
        float2 q = float2(clip.frame.x * pt.x + clip.frame.z * pt.y, clip.frame.y * pt.x + clip.frame.w * pt.y) +
            clip.frame_offset.xy;
        float2 n = fuju_clip_normal(q, clip.shape, clip.corner_radii);
        float w = length(float2(n.x * clip.frame.x + n.y * clip.frame.y, n.x * clip.frame.z + n.y * clip.frame.w));
        coverage = saturate(0.5 - fuju_clip_sdf(q, clip.shape, clip.corner_radii) / w);
    }
    return coverage;
}

// The least of the coverages of an entry's shape and of the entries it chains to, as clip_coverage in Fuju.hlsl.
float fuju_clip_coverage(float2 pt, uint index, uint count)
{
    float coverage = 1.0;
    [loop]
    for (uint i = 0u; i < count; i++)
    {
        if (index == 0u || index >= count)
            break;
        FujuClipRect clip = fuju_clips[index];
        coverage = min(coverage, fuju_shape_coverage(pt, clip));
        index = clip.outer < index ? clip.outer : 0u;
    }
    return coverage;
}

float4 fuju_param(uint index)
{
    uint count = (uint)fuju_param_info.x;
    if (index >= count || index >= 64u)
        return float4(0.0, 0.0, 0.0, 0.0);
    return fuju_params[index];
}

float4 fuju_sample_input(Texture2D<float4> tex, float4 origin, float4 size, float2 pt)
{
    if (origin.w < 0.5)
        return float4(0.0, 0.0, 0.0, 0.0);
    float2 texel = (pt - origin.xy) / origin.z;
    float2 max_valid = max(size.xy - float2(0.5, 0.5), float2(0.5, 0.5));
    float2 clamped = clamp(texel, float2(0.5, 0.5), max_valid);
    float4 sampled = tex.SampleLevel(fuju_linear_sampler, clamped * size.zw, 0.0);
    if (origin.w > 1.5)
    {
        bool inside = all(texel >= float2(0.0, 0.0)) && all(texel < size.xy);
        return inside ? sampled : float4(0.0, 0.0, 0.0, 0.0);
    }
    return sampled;
}

float4 fuju_input0(float2 pt)
{
    return fuju_sample_input(fuju_tex0, fuju_in0_origin, fuju_in0_size, pt);
}

float4 fuju_input1(float2 pt)
{
    return fuju_sample_input(fuju_tex1, fuju_in1_origin, fuju_in1_size, pt);
}


""");

    private static readonly byte[] HlslSuffix = Encoding.UTF8.GetBytes("""

struct FujuEffectVaryings
{
    float4 position : SV_Position;
};

FujuEffectVaryings fuju_effect_vertex(uint vertex_id : SV_VertexID)
{
    float2 corner = float2(float(vertex_id & 1u), float((vertex_id >> 1u) & 1u));
    float2 pt = lerp(fuju_quad_rect.xy, fuju_quad_rect.zw, corner);
    float2 texel = (pt - fuju_target_rect.xy) / fuju_layer_meta.z;
    float2 clip = texel / fuju_target_rect.zw * float2(2.0, -2.0) + float2(-1.0, 1.0);
    FujuEffectVaryings output;
    output.position = float4(clip, 0.0, 1.0);
    return output;
}

float4 fuju_effect_fragment(FujuEffectVaryings frag_in) : SV_Target
{
    float2 pt = fuju_target_rect.xy + frag_in.position.xy * fuju_layer_meta.z;
    EffectInput input;
    input.position = pt;
    input.bounds = fuju_bounds;
    input.corner_radii = fuju_corner_radii;
    input.scale = fuju_layer_meta.x;
    input.opacity = fuju_layer_meta.y;
    float4 color = fuju_effect(input);
    uint flags = (uint)fuju_layer_meta.w;
    if ((flags & 1u) != 0u)
    {
        float coverage = fuju_layer_meta.y;
        if ((flags & 2u) != 0u)
            coverage *= saturate(0.5 - fuju_rounded_rect_sdf(pt, fuju_bounds, fuju_corner_radii));
        if ((flags & 4u) != 0u)
            coverage *= fuju_clip_coverage(pt, (uint)fuju_clip_chain.x, (uint)fuju_clip_chain.y);
        if ((flags & 8u) != 0u)
            color = lerp(fuju_input1(pt), color, coverage);
        else
            color *= coverage;
    }
    return color;
}
""");

    private sealed class ShaderEntry
    {
        public bool Supported;
        public void* VertexShader;
        public void* PixelShader;
    }

    private readonly Dictionary<ulong, ShaderEntry> _entries = [];
    private static delegate* unmanaged[Stdcall]<void*, nuint, byte*, void*, void*, byte*, byte*, uint, uint, void**, void**, int> s_compile;
    private static bool s_compilerChecked;

    /// <summary>The most recent HLSL compiler or shader-creation diagnostic, for tests.</summary>
    internal string? LastError { get; private set; }

    /// <summary>Wraps a Contract v1 HLSL fragment snippet into complete HLSL source bytes.</summary>
    internal static byte[] WrapSource(ReadOnlySpan<byte> hlslBody)
    {
        byte[] full = new byte[HlslPrefix.Length + hlslBody.Length + HlslSuffix.Length];
        HlslPrefix.CopyTo(full.AsSpan());
        hlslBody.CopyTo(full.AsSpan(HlslPrefix.Length));
        HlslSuffix.CopyTo(full.AsSpan(HlslPrefix.Length + hlslBody.Length));
        return full;
    }

    public bool TryPrepare(D3D11Context context, EffectShader shader)
    {
        if (shader.Contract != EffectShader.CurrentContract || shader.Hlsl.IsEmpty || context.Device == null)
            return false;

        if (_entries.TryGetValue(shader.Id, out ShaderEntry? cached))
            return cached.Supported;

        var entry = new ShaderEntry();
        if (TryCompileProgram(context, shader.Hlsl, out void* vs, out void* ps, out string? error))
        {
            entry.Supported = true;
            entry.VertexShader = vs;
            entry.PixelShader = ps;
        }

        if (!entry.Supported && error is not null)
            LastError = error;

        _entries[shader.Id] = entry;
        return entry.Supported;
    }

    public bool TryGetShaders(D3D11Context context, EffectShader shader, out void* vertexShader, out void* pixelShader)
    {
        vertexShader = null;
        pixelShader = null;
        if (!TryPrepare(context, shader))
            return false;

        ShaderEntry entry = _entries[shader.Id];
        vertexShader = entry.VertexShader;
        pixelShader = entry.PixelShader;
        return vertexShader != null && pixelShader != null;
    }

    public void Clear()
    {
        foreach (ShaderEntry entry in _entries.Values)
        {
            Com.Release(ref entry.PixelShader);
            Com.Release(ref entry.VertexShader);
        }
        _entries.Clear();
    }

    private static bool TryGetCompiler(out delegate* unmanaged[Stdcall]<void*, nuint, byte*, void*, void*, byte*, byte*, uint, uint, void**, void**, int> compile)
    {
        if (!s_compilerChecked)
        {
            if (NativeLibrary.TryLoad("d3dcompiler_47.dll", typeof(D3D11EffectCache).Assembly, DllImportSearchPath.System32, out nint module) &&
                NativeLibrary.TryGetExport(module, "D3DCompile", out nint proc))
            {
                s_compile = (delegate* unmanaged[Stdcall]<void*, nuint, byte*, void*, void*, byte*, byte*, uint, uint, void**, void**, int>)proc;
            }
            s_compilerChecked = true;
        }

        compile = s_compile;
        return compile != null;
    }

    private static bool TryCompileProgram(D3D11Context context, ReadOnlySpan<byte> hlslBody,
        out void* vertexShader, out void* pixelShader, out string? error)
    {
        vertexShader = null;
        pixelShader = null;
        error = null;

        if (!TryGetCompiler(out var compile))
        {
            error = "d3dcompiler_47.dll is unavailable.";
            return false;
        }

        byte[] source = WrapSource(hlslBody);
        void* vsBlob = null;
        void* psBlob = null;
        try
        {
            if (!CompileStage(compile, source, "fuju_effect_vertex\0"u8, "vs_5_0\0"u8, out vsBlob, out error))
                return false;
            if (!CompileStage(compile, source, "fuju_effect_fragment\0"u8, "ps_5_0\0"u8, out psBlob, out error))
                return false;

            void* vsCode = BlobPointer(vsBlob);
            nuint vsLen = BlobSize(vsBlob);
            void* createdVs = null;
            int hr = context.Device->CreateVertexShader(vsCode, vsLen, null, &createdVs);
            if (hr < 0 || createdVs == null)
            {
                error = $"CreateVertexShader failed (0x{hr:X8}).";
                return false;
            }

            void* psCode = BlobPointer(psBlob);
            nuint psLen = BlobSize(psBlob);
            void* createdPs = null;
            hr = context.Device->CreatePixelShader(psCode, psLen, null, &createdPs);
            if (hr < 0 || createdPs == null)
            {
                Com.Release(ref createdVs);
                error = $"CreatePixelShader failed (0x{hr:X8}).";
                return false;
            }

            vertexShader = createdVs;
            pixelShader = createdPs;
            return true;
        }
        finally
        {
            Com.Release(ref vsBlob);
            Com.Release(ref psBlob);
        }
    }

    private static bool CompileStage(
        delegate* unmanaged[Stdcall]<void*, nuint, byte*, void*, void*, byte*, byte*, uint, uint, void**, void**, int> compile,
        byte[] source, ReadOnlySpan<byte> entryPoint, ReadOnlySpan<byte> profile, out void* blob, out string? error)
    {
        blob = null;
        error = null;
        void* code = null;
        void* errors = null;
        fixed (byte* src = source)
        fixed (byte* name = "FujuEffect.hlsl\0"u8)
        fixed (byte* entry = entryPoint)
        fixed (byte* target = profile)
        {
            int hr = compile(src, (nuint)source.Length, name, null, null, entry, target, D3DCompileOptimizationLevel1, 0, &code, &errors);
            if (hr >= 0 && code != null)
            {
                Com.Release(ref errors);
                blob = code;
                return true;
            }

            if (errors != null)
            {
                void* msgPtr = BlobPointer(errors);
                nuint msgLen = BlobSize(errors);
                if (msgPtr != null && msgLen > 0)
                    error = Encoding.UTF8.GetString(new ReadOnlySpan<byte>((byte*)msgPtr, (int)Math.Min(msgLen, 4096))).Trim();
                Com.Release(ref errors);
            }

            Com.Release(ref code);
            error ??= $"D3DCompile failed (0x{hr:X8}).";
            return false;
        }
    }

    private static void* BlobPointer(void* blob) =>
        ((delegate* unmanaged[Stdcall]<void*, void*>)(*(void***)blob)[3])(blob);

    private static nuint BlobSize(void* blob) =>
        ((delegate* unmanaged[Stdcall]<void*, nuint>)(*(void***)blob)[4])(blob);
}
