// Converts 8-bit NV12 planes (R8 luma + RG8 chroma) or YUY2 pairs (one RGBA8 texel a pair, in luma_texture) to opaque
// RGBA in one fullscreen pass.
// Colorimetry.ToRgbMatrix writes three rows (row0, row1, row2) taking (Y', Cb, Cr, 1) to RGB.

struct YuvUniforms {
    inverse_size: vec2<f32>,
    format: u32,       // VideoPixelFormat: 0 NV12, 1 YUY2
    reserved1: f32,
    row0: vec4<f32>,
    row1: vec4<f32>,
    row2: vec4<f32>,
}

@group(0) @binding(0) var<uniform> yuv: YuvUniforms;
@group(0) @binding(1) var luma_texture: texture_2d<f32>;
@group(0) @binding(2) var chroma_texture: texture_2d<f32>;
@group(0) @binding(3) var yuv_sampler: sampler;

// Corner of the unit square for vertex 0..3 of a triangle strip: (0,0) (1,0) (0,1) (1,1).
@vertex
fn yuv_vertex(@builtin(vertex_index) vertex_id: u32) -> @builtin(position) vec4<f32> {
    let corner = vec2<f32>(f32(vertex_id & 1u), f32((vertex_id >> 1u) & 1u));
    return vec4<f32>(corner * vec2<f32>(2.0, -2.0) + vec2<f32>(-1.0, 1.0), 0.0, 1.0);
}

// A YUY2 frame's samples at a pixel, from rows of pixel pairs, one texel a pair (Y'0, Cb, Y'1, Cr) in luma_texture: the
// pixel's luma, and its pair's chroma for the pair's first pixel, halfway to the next pair's (the last pair's own at the
// right edge) for its second. Fetched, not filtered. Fuju.wgsl's yuy2_sample.
fn yuy2_sample(pixel: vec2<f32>) -> vec3<f32> {
    let p = vec2<i32>(floor(pixel));
    let pair = p.x / 2;
    let last = i32(textureDimensions(luma_texture, 0).x) - 1;
    let here = textureLoad(luma_texture, vec2<i32>(pair, p.y), 0);
    let next = textureLoad(luma_texture, vec2<i32>(min(pair + 1, last), p.y), 0);
    let second = (p.x & 1) == 1;
    return vec3<f32>(select(here.r, here.b, second), select(here.ga, (here.ga + next.ga) * 0.5, second));
}

@fragment
fn yuv_fragment(@builtin(position) position: vec4<f32>) -> @location(0) vec4<f32> {
    let uv = position.xy * yuv.inverse_size;
    let luma = textureSampleLevel(luma_texture, yuv_sampler, uv, 0.0).r;
    let chroma = textureSampleLevel(chroma_texture, yuv_sampler, uv, 0.0).rg;
    let packed = yuy2_sample(position.xy);
    let ycbcr = select(vec4<f32>(luma, chroma, 1.0), vec4<f32>(packed, 1.0), yuv.format == 1u);
    let rgb = vec3<f32>(dot(yuv.row0, ycbcr), dot(yuv.row1, ycbcr), dot(yuv.row2, ycbcr));
    return vec4<f32>(clamp(rgb, vec3<f32>(0.0), vec3<f32>(1.0)), 1.0);
}
