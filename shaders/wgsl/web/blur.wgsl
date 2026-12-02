// The passes of backdrop blur and mipmap generation (src/Fuju.Web/Graphics): a separable Gaussian, a box
// downsampling, and the plain copy. A port of the "Blur, downsampling and copies" part of Fuju.metal.
//
// These passes draw one triangle strip over their whole target, without blending. Each destination pixel
// centre p (the position builtin) reads the source around p * source_scale + source_offset, in source texels.
// The position builtin is top-down in WebGPU and bottom-up in GL ES (gl_FragCoord), and WebGL 2's render
// targets store their rows bottom to top as well, so the same arithmetic holds in both: the WebGL 2 renderer
// passes offsets measured from the bottom (see WebGlRenderer.FlipOffset).
//
// Every fetch has an explicit level (0 of the bound view), so no derivative is taken and no pass depends on
// uniform control flow.

// The most taps of one blur pass, mirrored by Shaders.MaxBlurTaps.
const max_blur_taps: u32 = 32u;

// Mirrored by BlurUniforms in src/Fuju.Web/Graphics/Shaders.cs.
struct BlurUniforms {
    source_offset: vec2<f32>,
    source_scale: vec2<f32>,
    inverse_source_size: vec2<f32>, // 1 / source texture size, for normalised sampling
    direction: vec2<f32>,           // (1, 0) or (0, 1): the axis of a blur pass
    tap_count: u32,                 // blur: taps in `taps`; downsampling: bilinear taps per axis
    reserved0: u32,
    reserved1: u32,
    reserved2: u32,
    taps: array<vec4<f32>, 32>,     // x: offset in texels, y: weight; taps[0] is the centre
}

@group(0) @binding(0) var<uniform> blur: BlurUniforms;
@group(0) @binding(1) var source: texture_2d<f32>;
@group(0) @binding(2) var linear_sampler: sampler;

// Corner of the unit square for vertex 0..3 of a triangle strip: (0,0) (1,0) (0,1) (1,1).
@vertex
fn fullscreen_vertex(@builtin(vertex_index) vertex_id: u32) -> @builtin(position) vec4<f32> {
    let corner = vec2<f32>(f32(vertex_id & 1u), f32((vertex_id >> 1u) & 1u));
    return vec4<f32>(corner * vec2<f32>(2.0, -2.0) + vec2<f32>(-1.0, 1.0), 0.0, 1.0);
}

fn fetch(position: vec2<f32>) -> vec4<f32> {
    return textureSampleLevel(source, linear_sampler, position * blur.inverse_source_size, 0.0);
}

// One pass of a separable Gaussian. Taps after the centre each stand for two neighbouring texels: their
// offset lies between the two, weighted so that one bilinear fetch returns the weighted sum.
@fragment
fn blur_fragment(@builtin(position) position: vec4<f32>) -> @location(0) vec4<f32> {
    let centre = position.xy * blur.source_scale + blur.source_offset;
    var sum = fetch(centre) * blur.taps[0].y;
    for (var i = 1u; i < min(blur.tap_count, max_blur_taps); i++) {
        let offset = blur.direction * blur.taps[i].x;
        sum += (fetch(centre + offset) + fetch(centre - offset)) * blur.taps[i].y;
    }
    return sum;
}

// The mean of the factor x factor source texels under a destination pixel, where factor is source_scale (a
// power of two, or one for a plain copy): tap_count bilinear fetches per axis, each on the corner shared by
// four texels.
@fragment
fn downsample_fragment(@builtin(position) position: vec4<f32>) -> @location(0) vec4<f32> {
    let centre = position.xy * blur.source_scale + blur.source_offset;
    let taps = max(blur.tap_count, 1u);
    if (taps == 1u && blur.source_scale.x == 1.0) {
        return fetch(centre);
    }

    var sum = vec4<f32>(0.0);
    let first = 1.0 - f32(taps);
    for (var j = 0u; j < taps; j++) {
        for (var i = 0u; i < taps; i++) {
            sum += fetch(centre + vec2<f32>(first + 2.0 * f32(i), first + 2.0 * f32(j)));
        }
    }
    return sum / f32(taps * taps);
}
