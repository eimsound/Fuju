using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Fuju.Graphics;
using Fuju.Interop.WebGpu;
using static Fuju.Interop.WebGpu.WebGpuApi;

namespace Fuju.Web.Graphics.WebGpu;

/// <summary>
/// Per-pass uniform block for custom <see cref="EffectShader"/> passes (1,232 bytes = 13 header <c>vec4</c>s plus
/// up to 64 <c>vec4</c> user parameters). Matches <c>FujuEffectUniforms</c> in the WGSL wrapper.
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
/// Compiles and caches custom <see cref="EffectShader"/> modules and render pipelines on a
/// <see cref="WebGpuDevice"/> using non-blocking WebGPU validation error scopes.
/// </summary>
internal sealed unsafe class WebGpuEffectCache
{
    private static readonly byte[] WgslPrefix = Encoding.UTF8.GetBytes("""
struct FujuEffectUniforms {
    target_rect: vec4<f32>,
    quad_rect: vec4<f32>,
    bounds: vec4<f32>,
    corner_radii: vec4<f32>,
    clip_chain: vec4<f32>,
    reserved_clip: vec4<f32>,
    layer_meta: vec4<f32>,
    in0_origin: vec4<f32>,
    in0_size: vec4<f32>,
    in1_origin: vec4<f32>,
    in1_size: vec4<f32>,
    param_info: vec4<f32>,
    reserved: vec4<f32>,
    params: array<vec4<f32>, 64>,
}

struct FujuClipRect {
    bounds: vec4<f32>,
    corner_radii: vec4<f32>,
    transform: vec4<f32>,
    transform_offset: vec4<f32>,
    shape: vec4<f32>,
    frame: vec4<f32>,
    frame_offset: vec4<f32>,
    outer: u32,
    reserved0: u32,
    reserved1: u32,
    reserved2: u32,
}

struct EffectInput {
    position: vec2<f32>,
    bounds: vec4<f32>,
    corner_radii: vec4<f32>,
    scale: f32,
    opacity: f32,
}

@group(0) @binding(0) var<uniform> fuju_u: FujuEffectUniforms;
@group(1) @binding(0) var fuju_tex0: texture_2d<f32>;
@group(1) @binding(1) var fuju_sampler0: sampler;
@group(2) @binding(0) var fuju_tex1: texture_2d<f32>;
@group(2) @binding(1) var fuju_sampler1: sampler;

fn fuju_pick_corner_radius(center_to_point: vec2<f32>, radii: vec4<f32>) -> f32 {
    if (center_to_point.x < 0.0) {
        return select(radii.w, radii.x, center_to_point.y < 0.0);
    }
    return select(radii.z, radii.y, center_to_point.y < 0.0);
}

fn fuju_rounded_rect_sdf(pt: vec2<f32>, bounds: vec4<f32>, radii: vec4<f32>) -> f32 {
    let half_size = bounds.zw * 0.5;
    let p = pt - (bounds.xy + half_size);
    let r = fuju_pick_corner_radius(p, radii);
    let q = abs(p) - half_size + vec2<f32>(r);
    return length(max(q, vec2<f32>(0.0))) + min(max(q.x, q.y), 0.0) - r;
}

fn fuju_param(index: u32) -> vec4<f32> {
    let count = u32(fuju_u.param_info.x);
    if (index >= count || index >= 64u) {
        return vec4<f32>(0.0);
    }
    return fuju_u.params[index];
}

fn fuju_sample_input(tex: texture_2d<f32>, samp: sampler, origin: vec4<f32>, size: vec4<f32>, pt: vec2<f32>) -> vec4<f32> {
    if (origin.w < 0.5) {
        return vec4<f32>(0.0);
    }
    let texel = (pt - origin.xy) / origin.z;
    let max_valid = max(size.xy - vec2<f32>(0.5), vec2<f32>(0.5));
    let clamped = clamp(texel, vec2<f32>(0.5), max_valid);
    let sampled = textureSampleLevel(tex, samp, clamped * size.zw, 0.0);
    if (origin.w > 1.5) {
        let inside = all(texel >= vec2<f32>(0.0)) && all(texel < size.xy);
        return select(vec4<f32>(0.0), sampled, inside);
    }
    return sampled;
}

fn fuju_input0(pt: vec2<f32>) -> vec4<f32> {
    return fuju_sample_input(fuju_tex0, fuju_sampler0, fuju_u.in0_origin, fuju_u.in0_size, pt);
}

fn fuju_input1(pt: vec2<f32>) -> vec4<f32> {
    return fuju_sample_input(fuju_tex1, fuju_sampler1, fuju_u.in1_origin, fuju_u.in1_size, pt);
}

""");

    private static readonly byte[] WgslSuffix = Encoding.UTF8.GetBytes("""

// The clip table, bound to bind group 0 as the scene's shaders bind it, for the final pass's coverage.
@group(0) @binding(1) var<storage, read> fuju_clips: array<FujuClipRect>;

fn fuju_clip_sdf(point: vec2<f32>, bounds: vec4<f32>, radii: vec4<f32>) -> f32 {
    let half_size = bounds.zw * 0.5;
    let center_to_point = point - (bounds.xy + half_size);
    let r = fuju_pick_corner_radius(center_to_point, radii);
    let k = abs(center_to_point) - half_size + vec2<f32>(r);
    if (r == 0.0) {
        return max(k.x, k.y);
    }
    return length(max(vec2<f32>(0.0), k)) + min(0.0, max(k.x, k.y)) - r;
}

fn fuju_clip_normal(point: vec2<f32>, bounds: vec4<f32>, radii: vec4<f32>) -> vec2<f32> {
    let half_size = bounds.zw * 0.5;
    let center_to_point = point - (bounds.xy + half_size);
    let r = fuju_pick_corner_radius(center_to_point, radii);
    let k = abs(center_to_point) - half_size + vec2<f32>(r);
    let side = vec2<f32>(select(1.0, -1.0, center_to_point.x < 0.0), select(1.0, -1.0, center_to_point.y < 0.0));
    if (r > 0.0 && k.x > 0.0 && k.y > 0.0) {
        return side * k / length(k);
    }
    return select(vec2<f32>(0.0, side.y), vec2<f32>(side.x, 0.0), k.x > k.y);
}

fn fuju_shape_coverage(point: vec2<f32>, clip: FujuClipRect) -> f32 {
    if (all(clip.frame == vec4<f32>(1.0, 0.0, 0.0, 1.0)) && all(clip.frame_offset.xy == vec2<f32>(0.0))) {
        return saturate(0.5 - fuju_clip_sdf(point, clip.shape, clip.corner_radii));
    }
    let q = vec2<f32>(clip.frame.x * point.x + clip.frame.z * point.y, clip.frame.y * point.x + clip.frame.w * point.y) +
        clip.frame_offset.xy;
    let n = fuju_clip_normal(q, clip.shape, clip.corner_radii);
    let w = length(vec2<f32>(n.x * clip.frame.x + n.y * clip.frame.y, n.x * clip.frame.z + n.y * clip.frame.w));
    return saturate(0.5 - fuju_clip_sdf(q, clip.shape, clip.corner_radii) / w);
}

// The product of the coverages of an entry's shape and of the entries it chains to, as clip_coverage in fuju_common.wgsl.
fn fuju_clip_coverage(point: vec2<f32>, index_in: u32, count: u32) -> f32 {
    var coverage = 1.0;
    var index = index_in;
    for (var i = 0u; i < count; i++) {
        if (index == 0u || index >= count) {
            break;
        }
        let clip = fuju_clips[index];
        coverage *= fuju_shape_coverage(point, clip);
        index = select(0u, clip.outer, clip.outer < index);
    }
    return coverage;
}

struct FujuEffectVaryings {
    @builtin(position) position: vec4<f32>,
}

@vertex
fn fuju_effect_vertex(@builtin(vertex_index) vertex_id: u32) -> FujuEffectVaryings {
    let corner = vec2<f32>(f32(vertex_id & 1u), f32((vertex_id >> 1u) & 1u));
    let pt = mix(fuju_u.quad_rect.xy, fuju_u.quad_rect.zw, corner);
    let texel = (pt - fuju_u.target_rect.xy) / fuju_u.layer_meta.z;
    let clip = texel / fuju_u.target_rect.zw * vec2<f32>(2.0, -2.0) + vec2<f32>(-1.0, 1.0);
    var output: FujuEffectVaryings;
    output.position = vec4<f32>(clip, 0.0, 1.0);
    return output;
}

@fragment
fn fuju_effect_fragment(@builtin(position) frag_position: vec4<f32>) -> @location(0) vec4<f32> {
    let pt = fuju_u.target_rect.xy + frag_position.xy * fuju_u.layer_meta.z;
    var input: EffectInput;
    input.position = pt;
    input.bounds = fuju_u.bounds;
    input.corner_radii = fuju_u.corner_radii;
    input.scale = fuju_u.layer_meta.x;
    input.opacity = fuju_u.layer_meta.y;
    var color = fuju_effect(input);
    let flags = u32(fuju_u.layer_meta.w);
    if ((flags & 1u) != 0u) {
        var coverage = fuju_u.layer_meta.y;
        if ((flags & 2u) != 0u) {
            coverage *= clamp(0.5 - fuju_rounded_rect_sdf(pt, fuju_u.bounds, fuju_u.corner_radii), 0.0, 1.0);
        }
        if ((flags & 4u) != 0u) {
            coverage *= fuju_clip_coverage(pt, u32(fuju_u.clip_chain.x), u32(fuju_u.clip_chain.y));
        }
        if ((flags & 8u) != 0u) {
            color = mix(fuju_input1(pt), color, coverage);
        } else {
            color *= coverage;
        }
    }
    return color;
}
""");

    internal sealed class ShaderEntry
    {
        public WebGpuEffectCache Cache = null!;
        public bool Supported;
        public bool Failed;
        public bool Disposed;
        public WGPUShaderModule Module;
        public WGPURenderPipeline BlendedPipeline;
        public WGPURenderPipeline UnblendedPipeline;
    }

    private readonly Dictionary<ulong, ShaderEntry> _entries = [];

    /// <summary>Invoked when an asynchronous validation scope marks a previously supported shader as failed.</summary>
    internal Action? ValidationFailed { get; set; }

    /// <summary>The most recent validation message reported by WebGPU for a custom shader, for diagnostics.</summary>
    internal string? LastError { get; private set; }

    /// <summary>Wraps a Contract v1 WGSL fragment snippet into complete WGSL source bytes.</summary>
    internal static byte[] WrapSource(ReadOnlySpan<byte> wgslBody)
    {
        byte[] full = new byte[WgslPrefix.Length + wgslBody.Length + WgslSuffix.Length];
        WgslPrefix.CopyTo(full.AsSpan());
        wgslBody.CopyTo(full.AsSpan(WgslPrefix.Length));
        WgslSuffix.CopyTo(full.AsSpan(WgslPrefix.Length + wgslBody.Length));
        return full;
    }

    public bool TryPrepare(WebGpuDevice device, EffectShader shader)
    {
        if (shader.Contract != EffectShader.CurrentContract || shader.Wgsl.IsEmpty)
            return false;
        if (device.Device.IsNull || device.EffectPipelineLayout.IsNull || device.Lost)
            return false;

        if (_entries.TryGetValue(shader.Id, out ShaderEntry? cached))
            return cached.Supported && !cached.Failed;

        var entry = new ShaderEntry { Cache = this };
        _entries[shader.Id] = entry;

        byte[] source = WrapSource(shader.Wgsl);
        wgpuDevicePushErrorScope(device.Device, WGPUErrorFilter.Validation);

        WGPUShaderSourceWGSL wgslSource = default;
        wgslSource.Chain.SType = WGPUSType.ShaderSourceWGSL;
        WGPUShaderModule module;
        fixed (byte* ptr = source)
        {
            wgslSource.Code = new WGPUStringView { Data = ptr, Length = (nuint)source.Length };
            WGPUShaderModuleDescriptor descriptor = default;
            descriptor.NextInChain = &wgslSource.Chain;
            module = wgpuDeviceCreateShaderModule(device.Device, &descriptor);
        }

        WGPURenderPipeline pipeline = default;
        if (!module.IsNull)
            pipeline = CreateEffectPipeline(device.Device, module, device.EffectPipelineLayout, device.Format, blend: true);

        PopErrorScope(device.Device, entry);

        if (!module.IsNull && !pipeline.IsNull && !entry.Failed)
        {
            entry.Module = module;
            entry.BlendedPipeline = pipeline;
            entry.Supported = true;
            return true;
        }

        if (!pipeline.IsNull) wgpuRenderPipelineRelease(pipeline);
        if (!module.IsNull) wgpuShaderModuleRelease(module);
        entry.Failed = true;
        entry.Supported = false;
        return false;
    }

    public bool TryGetPipeline(WebGpuDevice device, EffectShader shader, bool blend, out WGPURenderPipeline pipeline)
    {
        pipeline = default;
        if (!TryPrepare(device, shader))
            return false;

        ShaderEntry entry = _entries[shader.Id];
        if (blend)
        {
            pipeline = entry.BlendedPipeline;
            return !entry.Failed && !pipeline.IsNull;
        }

        if (entry.UnblendedPipeline.IsNull)
        {
            wgpuDevicePushErrorScope(device.Device, WGPUErrorFilter.Validation);
            WGPURenderPipeline created = CreateEffectPipeline(device.Device, entry.Module, device.EffectPipelineLayout, device.Format, blend: false);
            PopErrorScope(device.Device, entry);
            if (created.IsNull || entry.Failed)
            {
                if (!created.IsNull) wgpuRenderPipelineRelease(created);
                entry.Failed = true;
                entry.Supported = false;
                return false;
            }
            entry.UnblendedPipeline = created;
        }

        pipeline = entry.UnblendedPipeline;
        return !entry.Failed && !pipeline.IsNull;
    }

    public void Clear()
    {
        foreach (ShaderEntry entry in _entries.Values)
        {
            entry.Disposed = true;
            if (!entry.UnblendedPipeline.IsNull) wgpuRenderPipelineRelease(entry.UnblendedPipeline);
            if (!entry.BlendedPipeline.IsNull) wgpuRenderPipelineRelease(entry.BlendedPipeline);
            if (!entry.Module.IsNull) wgpuShaderModuleRelease(entry.Module);
        }
        _entries.Clear();
    }

    private static WGPURenderPipeline CreateEffectPipeline(WGPUDevice device, WGPUShaderModule module,
        WGPUPipelineLayout layout, WGPUTextureFormat format, bool blend)
    {
        WGPUBlendState blendState = default;
        blendState.Color.Operation = WGPUBlendOperation.Add;
        blendState.Color.SrcFactor = WGPUBlendFactor.One;
        blendState.Color.DstFactor = WGPUBlendFactor.OneMinusSrcAlpha;
        blendState.Alpha = blendState.Color;

        WGPUColorTargetState target = default;
        target.Format = format;
        target.Blend = blend ? &blendState : null;
        target.WriteMask = WGPUColorWriteMask.All;

        WGPUFragmentState fragmentState = default;
        fragmentState.Module = module;
        fragmentState.EntryPoint = WGPUStringView.Literal("fuju_effect_fragment"u8);
        fragmentState.TargetCount = 1;
        fragmentState.Targets = &target;

        WGPURenderPipelineDescriptor descriptor = default;
        descriptor.Layout = layout;
        descriptor.Vertex.Module = module;
        descriptor.Vertex.EntryPoint = WGPUStringView.Literal("fuju_effect_vertex"u8);
        descriptor.Primitive.Topology = WGPUPrimitiveTopology.TriangleStrip;
        descriptor.Primitive.FrontFace = WGPUFrontFace.CCW;
        descriptor.Primitive.CullMode = WGPUCullMode.None;
        descriptor.Multisample.Count = 1;
        descriptor.Multisample.Mask = 0xFFFFFFFF;
        descriptor.Fragment = &fragmentState;
        return wgpuDeviceCreateRenderPipeline(device, &descriptor);
    }

    private static void PopErrorScope(WGPUDevice device, ShaderEntry entry)
    {
        GCHandle handle = GCHandle.Alloc(entry);
        var info = new WGPUPopErrorScopeCallbackInfo
        {
            Mode = WGPUCallbackMode.AllowSpontaneous,
            Callback = &OnPopErrorScope,
            Userdata1 = (void*)GCHandle.ToIntPtr(handle),
        };
        wgpuDevicePopErrorScope(device, info);
    }

    internal ShaderEntry RegisterPendingForTest(ulong shaderId, bool supported)
    {
        var entry = new ShaderEntry { Cache = this, Supported = supported };
        _entries[shaderId] = entry;
        return entry;
    }

    internal bool IsSupported(ulong shaderId) =>
        _entries.TryGetValue(shaderId, out ShaderEntry? entry) && entry.Supported && !entry.Failed && !entry.Disposed;

    internal void MarkValidationFailed(ShaderEntry entry, string? message)
    {
        if (entry.Disposed)
            return;
        bool notify = entry.Supported && !entry.Failed;
        entry.Failed = true;
        entry.Supported = false;
        if (!string.IsNullOrEmpty(message))
            LastError = message;
        if (notify)
            ValidationFailed?.Invoke();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnPopErrorScope(WGPUPopErrorScopeStatus status, WGPUErrorType type,
        WGPUCallbackStringView message, void* userdata1, void* userdata2)
    {
        if (userdata1 == null)
            return;
        GCHandle handle = GCHandle.FromIntPtr((nint)userdata1);
        var entry = (ShaderEntry?)handle.Target;
        handle.Free();
        if (entry is null || entry.Disposed)
            return;

        if (status != WGPUPopErrorScopeStatus.Success || type != WGPUErrorType.NoError)
        {
            try
            {
                string text = message != null ? Encoding.UTF8.GetString(message->AsSpan()).Trim() : string.Empty;
                entry.Cache.MarkValidationFailed(entry, text);
            }
            catch (Exception e)
            {
                WebPlatform.ReportCallbackError(e);
            }
        }
    }
}
