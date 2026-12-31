// Shaders of the web renderers (src/Fuju.Web/Graphics): the common part.
//
// A port of shaders/hlsl/Fuju.hlsl and shaders/metal/Fuju.metal: the same structs, the same coverage and
// border math, the same clipping strategy. This file never says how instance data reaches the shader. It
// calls read_quad, read_sprite and read_clip, which one of two transport files provides, after the design
// of Zed's GPUI web backend:
//
//   transport_storage.wgsl  read-only storage buffers holding the scene's arrays as they are (WebGPU)
//   transport_texture.wgsl  RGBA32UI textures holding the same bytes, read with textureLoad (WebGL 2,
//                           which has no storage buffers)
//
// The build concatenates this file and one transport file (tools/web/GenerateShaders.cs): the storage
// variant is handed to WebGPU as WGSL, the texture variant is translated to GLSL ES 3.00 by naga.
//
// One instanced pipeline per primitive kind. There is no vertex buffer: each instance is a quad drawn as a
// four-vertex triangle strip whose corners come from the vertex index. instance_index already includes the
// draw's first instance (WebGPU adds it; naga's GLSL adds the uniform naga_vs_first_instance), so it is the
// primitive's index in the scene's array. Only the coverage pass of paths reads a vertex buffer: the points of
// their triangles.
//
// Coordinates are device pixels with the origin at the top-left of the target. Colours arrive as
// straight-alpha values in the sRGB transfer curve; the fragment stages output premultiplied colour and
// the pipelines blend with (One, OneMinusSrcAlpha) on a non-sRGB 8-bit target, so blending happens in
// gamma space (a project decision).
//
// One difference from the HLSL and Metal shaders: the fragment stages take the pixel position from an
// interpolated varying (`pixel`), not from the position builtin. naga translates the builtin to
// gl_FragCoord, whose origin is the bottom-left corner, and the WebGL 2 renderer draws straight into the
// canvas without naga's Y flip; a varying computed in the vertex stage means the same in both APIs. At a
// pixel centre it equals the builtin's value up to interpolation rounding.
//
// Clipping: every primitive references an entry of the scene's clip table. The entry's bounds are a box in
// the target's pixels holding all it lets through; the vertex stage clamps the quad's geometry to it, which
// makes rectangular clips on whole pixels free in the fragment stage. When the entry needs its shapes
// (needs_shape: a rounded shape, a shape with an edge inside a pixel, one in a frame of its own, or a chain
// of entries) the fragment stage multiplies in their coverage (clip_coverage).
//
// Transforms: the clip entry also carries the affine transform from the primitive's coordinates to the
// target's. Under a positive uniform scale with an offset (is_scale_translate), every stage that reads a
// primitive's geometry maps it first (map_quad and the like): a uniform scale scales every distance alike,
// so the mapped primitive shades exactly as the original would with its anti-aliasing widths scaled; a
// monochrome sprite that is scaled or moved by a fraction of a pixel is filtered instead of fetched texel
// for texel. Under any other map (a turn, a skew, a mirror, an uneven scale) the stage draws the
// primitive's rectangle grown by one target pixel (local_margin) and mapped corner by corner, passes the
// point in the primitive's own coordinates as a varying (exact: the map is affine), and the fragment stage
// shades there with every length divided by the anti-aliasing width along the shape's normal
// (antialias_width), so that it measures distances in target pixels; the box of the clip is then tested per
// fragment, since the quad is no longer clamped to it.

// ---- Layouts shared with src/Fuju/Graphics/Primitives.cs -------------------------------------------
//
// WGSL lays out storage-buffer structs by its own alignment rules; with every vec4 at a multiple of 16
// bytes these match the C# structs byte for byte.

struct Quad {
    order: u32,
    clip: u32,
    reserved0: u32,           // the layer index in C# (internal); ignored here
    reserved1: u32,
    bounds: vec4<f32>,        // x, y, width, height
    background: vec4<f32>,    // straight alpha
    border_color: vec4<f32>,  // straight alpha
    corner_radii: vec4<f32>,  // top-left, top-right, bottom-right, bottom-left
    border_widths: vec4<f32>, // left, top, right, bottom
}

struct MonoSprite {
    order: u32,
    clip: u32,
    texture_id: u32,          // "texture" in Fuju.metal; reserved in WGSL
    reserved0: u32,           // the layer index in C# (internal); ignored here
    bounds: vec4<f32>,        // x, y, width, height
    color: vec4<f32>,         // straight alpha
    source: vec4<f32>,        // x, y, width, height, in texels
}

struct ClipRect {
    bounds: vec4<f32>,        // x, y, width, height: a box of the target holding all the entry lets through
    corner_radii: vec4<f32>,  // of the shape: top-left, top-right, bottom-right, bottom-left
    transform: vec4<f32>,     // m11, m12, m21, m22: target = (m11 x + m21 y, m12 x + m22 y) + offset
    transform_offset: vec4<f32>, // offset x, offset y, reserved
    shape: vec4<f32>,         // x, y, width, height, in the frame's coordinates
    frame: vec4<f32>,         // m11, m12, m21, m22 of the map from the target to the shape's frame
    frame_offset: vec4<f32>,  // offset x, offset y, reserved
    outer: u32,               // another entry whose shape applies too, or 0
    reserved0: u32,
    reserved1: u32,
    reserved2: u32,
}

struct Shadow {
    order: u32,
    clip: u32,
    reserved0: u32,           // the layer index in C#
    inset: u32,               // non-zero: inside the box
    bounds: vec4<f32>,        // the box that casts the shadow
    corner_radii: vec4<f32>,
    shape_bounds: vec4<f32>,  // the blurred shape: the box offset and spread
    shape_radii: vec4<f32>,
    color: vec4<f32>,         // straight alpha
    sigma: f32,               // standard deviation of the blur, device pixels
    reserved1: f32,
    reserved2: f32,
    reserved3: f32,
}

struct Underline {
    order: u32,
    clip: u32,
    wavy: u32,
    reserved0: u32,           // the layer index in C#
    bounds: vec4<f32>,
    color: vec4<f32>,         // straight alpha
    thickness: f32,
    amplitude: f32,
    wavelength: f32,
    reserved1: f32,
}

struct PolySprite {
    order: u32,
    clip: u32,
    texture_id: u32,
    reserved0: u32,           // the layer index in C#
    bounds: vec4<f32>,
    source: vec4<f32>,        // texels
    corner_radii: vec4<f32>,
    tint: vec4<f32>,          // straight alpha
    nearest: u32,
    orientation: u32,
    alpha: u32,
    reserved1: u32,
}

struct LayerComposite {
    order: u32,
    clip: u32,
    reserved0: u32,           // the layer index in C#
    source: u32,              // the composited layer's index
    bounds: vec4<f32>,        // the region drawn: the shape, or the content's bounds
    corner_radii: vec4<f32>,  // the shape's radii
    content_bounds: vec4<f32>,
    opacity: f32,
    backdrop_sigma: f32,
    flags: u32,               // 1: bounds and radii are a shape; 2: blur the backdrop
    reserved1: u32,
}

// A path (see "Paths" below). The scene holds piece_start where is_color is, vertex_start where coverage_layer is, and
// paint_start and the word after it where coverage_offset is; the renderer's copy holds what
// PathCoverageLayout.WriteOffsets writes there.
struct PathFill {
    order: u32,
    clip: u32,
    piece_count: u32,
    reserved0: u32,           // the layer index in C#
    bounds: vec4<f32>,        // x, y, width, height: holds every triangle
    color: vec4<f32>,         // straight alpha
    is_color: u32,            // 1: a colour path, whose picture the colour texture holds; 0: its coverage texture does
    coverage_layer: u32,      // the layer of that texture holding the path
    coverage_offset: vec2<f32>, // from a target pixel to the texel of that layer holding it
}

// Per-pass values, mirrored by Uniforms in src/Fuju.Web/Graphics/Shaders.cs. A pass draws into a target that
// covers the rectangle (origin, viewport) of window device pixels: the whole surface, or a layer's texture.
struct Uniforms {
    viewport: vec2<f32>,      // target size in device pixels
    clip_count: u32,          // entries in the clip table
    text_contrast: f32,       // Scene.GlyphCorrection: the enhanced contrast
    origin: vec2<f32>,        // window position of the target's top-left pixel
    reserved1: vec2<f32>,
    text_gamma: vec4<f32>,    // Scene.GlyphCorrection: the coefficients of the alpha correction
}

// Per-composite values, mirrored by CompositeUniforms in Shaders.cs.
struct CompositeUniforms {
    content_rect: vec4<f32>,  // where the layer's texture lies, window pixels (x, y, width, height)
    backdrop_rect: vec4<f32>, // x, y: window position of the blurred backdrop's texel (0, 0); z: window pixels per texel
    backdrop_size: vec2<f32>, // the backdrop texture's size, in texels
    mask_offset: vec2<f32>,   // window position + mask_offset = texel in coverage
    mask_layer: u32,          // the mask's slice in coverage
    // Non-zero where render targets store their rows bottom to top (WebGL 2): the layer's texture and the
    // backdrop are then read upside down. Reserved in Fuju.metal.
    flip_y: u32,
    reserved: vec2<f32>,
}

// What a draw of the paths' blur and colour passes reads, mirrored by Fuju.Graphics.PathPaintUniforms, which documents
// it. Laid out as std140 lays it out too (scalars, then vectors and arrays of vectors), for the WebGL 2 uniform block.
struct PathPaintUniforms {
    kind: u32,                // 0 solid, 1 linear gradient, 2 radial gradient, 3 shadow, 4 focal radial gradient, 5 sweep gradient, 6 image, 16 blur
    stop_count: u32,
    radius: i32,
    layer: i32,
    color: vec4<f32>,         // straight alpha
    map0: vec4<f32>,
    map1: vec4<f32>,          // the last coefficients of a radial map, then the range of t drawn
    region: vec4<i32>,        // x, y, width, height
    shift: vec4<f32>,         // a shadow's offset; a focal radial gradient's focal centre and radius, a sweep gradient's start and end angle; an image's wrap, nearest and straight
    blur: vec4<f32>,          // sigma, the fraction of a texel the kernel is moved by; an image's rectangle of its texture
    stop_offsets: array<vec4<f32>, 4>,
    stop_colors: array<vec4<f32>, 16>,
}

@group(0) @binding(0) var<uniform> uniforms: Uniforms;

// Group 1: what one batch reads besides the scene. Each pipeline's layout holds the bindings its entry points
// use; the bindings differ so that one module can declare them all.

// The coverage mask of monochrome sprites. For an Rgba8 texture the red channel is the coverage.
@group(1) @binding(0) var mask: texture_2d<f32>;
// The image of colour sprites: premultiplied, filtered, mipmapped where the texture has mipmaps.
@group(1) @binding(1) var image: texture_2d<f32>;
// Bilinear, clamped to the edge, linear between mipmap levels.
@group(1) @binding(2) var linear_sampler: sampler;
// A composite's layer texture (read texel for texel) and the blurred backdrop (sampled).
@group(1) @binding(3) var layer_content: texture_2d<f32>;
@group(1) @binding(4) var backdrop: texture_2d<f32>;
@group(1) @binding(5) var<uniform> composite_uniforms: CompositeUniforms;
// The coverage of a frame's paths, one rectangle per path, in the layers of an array texture (see "Paths").
@group(1) @binding(6) var coverage: texture_2d_array<f32>;
// What a draw of the paths' blur and colour passes reads (one slot per draw), and the blurred silhouettes a shadow reads.
@group(1) @binding(7) var<uniform> path_paint: PathPaintUniforms;
@group(1) @binding(8) var blurred: texture_2d_array<f32>;
// The premultiplied pictures of a frame's colour paths, laid out as the coverage is.
@group(1) @binding(9) var path_colors: texture_2d_array<f32>;
// Group 2: the texture an image paint of a colour path reads (the colour pass only), read texel for texel.
@group(2) @binding(1) var path_image: texture_2d<f32>;

// A pixel whose centre lies this far inside an edge is fully covered; one this far outside is not covered
// at all. Between the two, coverage is linear in the signed distance, which is exact for a straight edge
// crossing the pixel.
const antialias_threshold: f32 = 0.5;

// ---- Shared helpers --------------------------------------------------------------------------------

// From window device pixels to the clip space of a target covering (uniforms.origin, uniforms.viewport).
fn to_clip_space(position: vec2<f32>) -> vec4<f32> {
    return vec4<f32>((position - uniforms.origin) / uniforms.viewport * vec2<f32>(2.0, -2.0) + vec2<f32>(-1.0, 1.0), 0.0, 1.0);
}

// Corner of the unit square for vertex 0..3 of a triangle strip: (0,0) (1,0) (0,1) (1,1).
fn unit_corner(vertex_id: u32) -> vec2<f32> {
    return vec2<f32>(f32(vertex_id & 1u), f32((vertex_id >> 1u) & 1u));
}

// The corner of [lo, hi] for this vertex after clamping the rectangle to a clip's bounds. A rectangle that
// the clip removes entirely collapses to one point, so nothing is rasterised.
fn clamp_corner(vertex_id: u32, lo_in: vec2<f32>, hi_in: vec2<f32>, clip_bounds: vec4<f32>) -> vec2<f32> {
    let lo = max(lo_in, clip_bounds.xy);
    let hi = min(hi_in, clip_bounds.xy + clip_bounds.zw);
    if (any(hi <= lo)) {
        return lo;
    }
    return mix(lo, hi, unit_corner(vertex_id));
}

// A primitive's clip index, replaced by the unbounded entry 0 when it lies outside the table, so a bad
// index can never make the GPU read past the end of the table.
fn checked_clip(clip: u32) -> u32 {
    return select(0u, clip, clip < uniforms.clip_count);
}

// ---- Transforms (see the header) -------------------------------------------------------------------

// Whether an entry's transform is a positive uniform scale with an offset, under which a primitive is mapped
// to the target and shaded there.
fn is_scale_translate(clip: ClipRect) -> bool {
    return clip.transform.y == 0.0 && clip.transform.z == 0.0 && clip.transform.x == clip.transform.w && clip.transform.x > 0.0;
}

// Such a transform as (scale, offset x, offset y, 0), the form the map_ functions below take.
fn scale_offset(clip: ClipRect) -> vec4<f32> {
    return vec4<f32>(clip.transform.x, clip.transform_offset.xy, 0.0);
}

fn is_identity(t: vec4<f32>) -> bool {
    return t.x == 1.0 && t.y == 0.0 && t.z == 0.0;
}

// The linear part (m11, m12, m21, m22) of the inverse of a linear map.
fn inverse_linear(m: vec4<f32>) -> vec4<f32> {
    return vec4<f32>(m.w, -m.y, -m.z, m.x) / (m.x * m.w - m.y * m.z);
}

// A point mapped by an entry's transform.
fn map_point(clip: ClipRect, p: vec2<f32>) -> vec2<f32> {
    return vec2<f32>(clip.transform.x * p.x + clip.transform.z * p.y, clip.transform.y * p.x + clip.transform.w * p.y) +
        clip.transform_offset.xy;
}

// The smallest axis-aligned rectangle holding a rectangle mapped by an entry's transform.
fn map_bounds(clip: ClipRect, r: vec4<f32>) -> vec4<f32> {
    let half_size = r.zw * 0.5;
    let centre = map_point(clip, r.xy + half_size);
    let extent = vec2<f32>(abs(clip.transform.x) * half_size.x + abs(clip.transform.z) * half_size.y,
        abs(clip.transform.y) * half_size.x + abs(clip.transform.w) * half_size.y);
    return vec4<f32>(centre - extent, extent * 2.0);
}

// How far, in a primitive's coordinates, one target pixel reaches across its vertical and its horizontal
// edges, for the inverse linear map: the rows' lengths.
fn local_margin(inverse: vec4<f32>) -> vec2<f32> {
    return vec2<f32>(length(vec2<f32>(inverse.x, inverse.z)), length(vec2<f32>(inverse.y, inverse.w)));
}

// How many units of a frame one target pixel spans along the frame's direction n, for the inverse (target to
// frame) linear map: the length of the gradient of a distance growing along n. A distance divided by it is in
// target pixels, exact for a straight edge under any affine map.
fn antialias_width(inverse: vec4<f32>, n: vec2<f32>) -> f32 {
    return length(vec2<f32>(n.x * inverse.x + n.y * inverse.y, n.x * inverse.z + n.y * inverse.w));
}

// Whether a target point lies in an entry's box, which a primitive drawn under a turn is not clamped to.
fn in_box(p: vec2<f32>, box: vec4<f32>) -> bool {
    return all(p >= box.xy) && all(p < box.xy + box.zw);
}

// Whether a rectangle's edges all lie between pixels, so that it covers each pixel wholly or not at all.
fn is_aligned(r: vec4<f32>) -> bool {
    let edges = vec4<f32>(r.xy, r.xy + r.zw);
    return all(floor(edges) == edges);
}

// Whether a scale and offset move by whole pixels only, so that a sprite still lands texel for texel.
fn keeps_texels(t: vec4<f32>) -> bool {
    return t.x == 1.0 && all(floor(t.yz) == t.yz);
}

fn map_rect(r: vec4<f32>, t: vec4<f32>) -> vec4<f32> {
    return vec4<f32>(r.xy * t.x + t.yz, r.zw * t.x);
}

// The index of a clip entry whose transform a fragment stage must apply, or 0 for the identity.
fn transform_clip(clip_index: u32, clip: ClipRect) -> u32 {
    return select(clip_index, 0u, is_identity(scale_offset(clip)) && is_scale_translate(clip));
}

fn premultiply(color: vec4<f32>) -> vec4<f32> {
    return vec4<f32>(color.rgb * color.a, color.a);
}

// Radius of the corner in the quadrant of `center_to_point`.
fn pick_corner_radius(center_to_point: vec2<f32>, radii: vec4<f32>) -> f32 {
    if (center_to_point.x < 0.0) {
        return select(radii.w, radii.x, center_to_point.y < 0.0);
    }
    return select(radii.z, radii.y, center_to_point.y < 0.0);
}

// Signed distance to a rounded rectangle, given the point's offset from the centre of the nearest corner's
// circle after mirroring into one quadrant.
fn rounded_rect_sdf_impl(corner_center_to_point: vec2<f32>, corner_radius: f32) -> f32 {
    if (corner_radius == 0.0) {
        return max(corner_center_to_point.x, corner_center_to_point.y);
    }
    let outside = length(max(vec2<f32>(0.0), corner_center_to_point));
    let inside = min(0.0, max(corner_center_to_point.x, corner_center_to_point.y));
    return outside + inside - corner_radius;
}

// Signed distance from `p` to a rounded rectangle (x, y, width, height); negative inside.
fn rounded_rect_sdf(p: vec2<f32>, bounds: vec4<f32>, radii: vec4<f32>) -> f32 {
    let half_size = bounds.zw * 0.5;
    let center_to_point = p - (bounds.xy + half_size);
    let corner_radius = pick_corner_radius(center_to_point, radii);
    let corner_to_point = abs(center_to_point) - half_size;
    return rounded_rect_sdf_impl(corner_to_point + corner_radius, corner_radius);
}

// The direction a rounded rectangle's distance grows in at a point: the outward normal of its nearest edge or
// corner.
fn rounded_rect_normal(p: vec2<f32>, bounds: vec4<f32>, radii: vec4<f32>) -> vec2<f32> {
    let half_size = bounds.zw * 0.5;
    let center_to_point = p - (bounds.xy + half_size);
    let corner_radius = pick_corner_radius(center_to_point, radii);
    let k = abs(center_to_point) - half_size + corner_radius;
    let side = select(vec2<f32>(1.0), vec2<f32>(-1.0), center_to_point < vec2<f32>(0.0));
    if (corner_radius > 0.0 && k.x > 0.0 && k.y > 0.0) {
        return side * k / length(k);
    }
    return select(vec2<f32>(0.0, side.y), vec2<f32>(side.x, 0.0), k.x > k.y);
}

// Coverage of a pixel by a rounded rectangle in a primitive's own coordinates, for the inverse of its
// transform.
fn edge_coverage(local: vec2<f32>, bounds: vec4<f32>, radii: vec4<f32>, inverse: vec4<f32>) -> f32 {
    let w = antialias_width(inverse, rounded_rect_normal(local, bounds, radii));
    return saturate(antialias_threshold - rounded_rect_sdf(local, bounds, radii) / w);
}

fn is_identity_frame(clip: ClipRect) -> bool {
    return all(clip.frame == vec4<f32>(1.0, 0.0, 0.0, 1.0)) && all(clip.frame_offset.xy == vec2<f32>(0.0));
}

// Whether an entry's shapes must be evaluated per pixel: a rounded shape, one with an edge inside a pixel (its bounds are
// whole pixels around it), one in a frame of its own, or a chain.
fn needs_shape(clip: ClipRect) -> bool {
    return clip.outer != 0u || any(clip.corner_radii != vec4<f32>(0.0)) || !is_identity_frame(clip) ||
        any(clip.shape != clip.bounds);
}

// Coverage of a pixel by one entry's shape, in the shape's frame.
fn shape_coverage(p: vec2<f32>, clip: ClipRect) -> f32 {
    if (is_identity_frame(clip)) {
        return saturate(antialias_threshold - rounded_rect_sdf(p, clip.shape, clip.corner_radii));
    }
    let q = vec2<f32>(clip.frame.x * p.x + clip.frame.z * p.y, clip.frame.y * p.x + clip.frame.w * p.y) +
        clip.frame_offset.xy;
    return edge_coverage(q, clip.shape, clip.corner_radii, clip.frame);
}

// Coverage of a pixel by an entry's shape and those of the entries it chains to, to the end of the chain: an entry's
// outer is an earlier entry, so the walk ends within the table. The least of them, so that edges that coincide, as those of
// a clip around content that clips itself to the same rectangle do, cover a pixel as one edge does.
fn clip_coverage(p: vec2<f32>, clip_index: u32) -> f32 {
    var coverage = 1.0;
    var index = clip_index;
    for (var i = 0u; i < uniforms.clip_count; i++) {
        if (index == 0u || index >= uniforms.clip_count) {
            break;
        }
        let clip = read_clip(index);
        coverage = min(coverage, shape_coverage(p, clip));
        index = select(0u, clip.outer, clip.outer < index);
    }
    return coverage;
}

// Approximate distance to a quarter ellipse, exact on the axes. Positive inside the ellipse.
fn quarter_ellipse_sdf(p: vec2<f32>, radii: vec2<f32>) -> f32 {
    let circle_vector = p / radii;
    let unit_circle_sdf = length(circle_vector) - 1.0;
    return unit_circle_sdf * (radii.x + radii.y) * -0.5;
}

// Primitives mapped through a clip entry's transform.

fn map_quad(q_in: Quad, t: vec4<f32>) -> Quad {
    var q = q_in;
    q.bounds = map_rect(q.bounds, t);
    q.corner_radii *= t.x;
    q.border_widths *= t.x;
    return q;
}

fn map_shadow(s_in: Shadow, t: vec4<f32>) -> Shadow {
    var s = s_in;
    s.bounds = map_rect(s.bounds, t);
    s.corner_radii *= t.x;
    s.shape_bounds = map_rect(s.shape_bounds, t);
    s.shape_radii *= t.x;
    s.sigma *= t.x;
    return s;
}

fn map_underline(u_in: Underline, t: vec4<f32>) -> Underline {
    var u = u_in;
    u.bounds = map_rect(u.bounds, t);
    u.thickness *= t.x;
    u.amplitude *= t.x;
    u.wavelength *= t.x;
    return u;
}

// The texel a point of a sprite shows: the point's place in the sprite's bounds, turned or mirrored by the sprite's
// orientation (4 swaps the axes, then 1 mirrors across and 2 mirrors down), placed in the source rectangle.
fn sprite_texel(p: vec2<f32>, bounds: vec4<f32>, source: vec4<f32>, orientation: u32) -> vec2<f32> {
    var uv = (p - bounds.xy) / bounds.zw;
    uv = select(uv, uv.yx, (orientation & 4u) != 0u);
    uv.x = select(uv.x, 1.0 - uv.x, (orientation & 1u) != 0u);
    uv.y = select(uv.y, 1.0 - uv.y, (orientation & 2u) != 0u);
    return source.xy + uv * source.zw;
}

// A sprite's texel as premultiplied colour: its texels are premultiplied (0), straight (1), or opaque, whatever their
// fourth channel holds (2).
fn sprite_alpha(texel: vec4<f32>, alpha: u32) -> vec4<f32> {
    let straight = vec4<f32>(texel.rgb * texel.a, texel.a);
    return select(select(texel, vec4<f32>(texel.rgb, 1.0), alpha == 2u), straight, alpha == 1u);
}

fn map_poly_sprite(p_in: PolySprite, t: vec4<f32>) -> PolySprite {
    var p = p_in;
    p.bounds = map_rect(p.bounds, t);
    p.corner_radii *= t.x;
    return p;
}

// ---- Quads -----------------------------------------------------------------------------------------

struct QuadVaryings {
    @builtin(position) position: vec4<f32>,
    // The window position in device pixels, origin top-left (see the header).
    @location(0) pixel: vec2<f32>,
    @location(1) @interpolate(flat) quad: u32,
    // Index of a rounded clip to evaluate per pixel, or 0 when the clip is rectangular.
    @location(2) @interpolate(flat) rounded_clip: u32,
    // Non-zero for a pixel-aligned fill without radii, border or rounded clip: every rasterised pixel is
    // fully covered, so the fragment stage only returns the colour.
    @location(3) @interpolate(flat) simple: u32,
    // Index of the clip entry whose transform maps the quad, or 0 for the identity.
    @location(4) @interpolate(flat) transform_clip: u32,
    // Non-zero under a transform that is not a scale and an offset: the quad is shaded at `local`.
    @location(5) @interpolate(flat) general: u32,
    // The point in the quad's own coordinates, under such a transform.
    @location(6) local: vec2<f32>,
}

@vertex
fn quad_vertex(@builtin(vertex_index) vertex_id: u32, @builtin(instance_index) instance: u32) -> QuadVaryings {
    var quad = read_quad(instance);
    let clip_index = checked_clip(quad.clip);
    let clip = read_clip(clip_index);
    let rounded_clip = needs_shape(clip);
    var output: QuadVaryings;
    output.quad = instance;
    output.rounded_clip = select(0u, clip_index, rounded_clip);
    output.transform_clip = transform_clip(clip_index, clip);
    if (!is_scale_translate(clip)) {
        let margin = local_margin(inverse_linear(clip.transform));
        let lo = quad.bounds.xy - margin;
        let hi = quad.bounds.xy + quad.bounds.zw + margin;
        output.local = mix(lo, hi, unit_corner(vertex_id));
        let corner = map_point(clip, output.local);
        output.position = to_clip_space(corner);
        output.pixel = corner;
        output.simple = 0u;
        output.general = 1u;
        return output;
    }

    quad = map_quad(quad, scale_offset(clip));
    var lo = quad.bounds.xy;
    var hi = quad.bounds.xy + quad.bounds.zw;
    let shaped = any(quad.corner_radii != vec4<f32>(0.0)) || any(quad.border_widths != vec4<f32>(0.0));
    let aligned = is_aligned(quad.bounds);

    // Edges that are rounded or fall inside a pixel need the pixels just outside them as well, for their
    // partial coverage.
    if (shaped || !aligned) {
        lo -= vec2<f32>(1.0);
        hi += vec2<f32>(1.0);
    }

    let corner = clamp_corner(vertex_id, lo, hi, clip.bounds);
    output.position = to_clip_space(corner);
    output.pixel = corner;
    output.simple = select(0u, 1u, !shaped && aligned && !rounded_clip);
    output.general = 0u;
    output.local = vec2<f32>(0.0);
    return output;
}

// Premultiplied colour of a quad at a pixel centre, including the coverage of its outer edge. A port of
// GPUI's quad shading (crates/gpui_apple/src/shaders.metal at ed8dc1b6), done in premultiplied space so
// that a transparent fill does not darken the inner edge of a border.
fn shade_quad(p: vec2<f32>, quad: Quad) -> vec4<f32> {
    let background = premultiply(quad.background);

    let half_size = quad.bounds.zw * 0.5;
    let center_to_point = p - (quad.bounds.xy + half_size);

    let corner_radius = pick_corner_radius(center_to_point, quad.corner_radii);

    // Widths of the two borders nearest to the point.
    let border = vec2<f32>(
        select(quad.border_widths.z, quad.border_widths.x, center_to_point.x < 0.0),
        select(quad.border_widths.w, quad.border_widths.y, center_to_point.y < 0.0));

    // Zero-width borders are pushed outwards so that no anti-aliasing pixels are drawn for them.
    let reduced_border = vec2<f32>(
        select(border.x, -antialias_threshold, border.x == 0.0),
        select(border.y, -antialias_threshold, border.y == 0.0));

    // From the corner of the bounds to the point, mirrored into the bottom-right quadrant.
    let corner_to_point = abs(center_to_point) - half_size;

    // From the centre of the nearest corner's circle to the point, mirrored likewise.
    let corner_center_to_point = corner_to_point + corner_radius;

    let is_near_rounded_corner = corner_center_to_point.x >= 0.0 && corner_center_to_point.y >= 0.0;

    // From the inner corner of the straight borders to the point.
    let straight_border_inner_corner_to_point = corner_to_point + reduced_border;

    let is_beyond_inner_straight_border =
        straight_border_inner_corner_to_point.x > 0.0 || straight_border_inner_corner_to_point.y > 0.0;

    // Half a pixel inside the inner edge and the outer one: a borderless quad's edge is anti-aliased on both
    // sides.
    let is_within_inner_straight_border =
        straight_border_inner_corner_to_point.x < -antialias_threshold &&
        straight_border_inner_corner_to_point.y < -antialias_threshold &&
        corner_to_point.x <= -antialias_threshold && corner_to_point.y <= -antialias_threshold;

    // Well inside the fill and away from any rounded corner.
    if (is_within_inner_straight_border && !is_near_rounded_corner) {
        return background;
    }

    let outer_sdf = rounded_rect_sdf_impl(corner_center_to_point, corner_radius);

    // Approximate signed distance to the inner edge of the border: negative inside the border, positive
    // inside the fill.
    var inner_sdf: f32;
    if (corner_center_to_point.x <= 0.0 || corner_center_to_point.y <= 0.0) {
        inner_sdf = -max(straight_border_inner_corner_to_point.x, straight_border_inner_corner_to_point.y);
    } else if (is_beyond_inner_straight_border) {
        inner_sdf = -1.0;
    } else if (reduced_border.x == reduced_border.y) {
        // Circular inner edge.
        inner_sdf = -(outer_sdf + reduced_border.x);
    } else {
        // Elliptical inner edge where the two borders differ in width.
        let ellipse_radii = max(vec2<f32>(0.0), vec2<f32>(corner_radius) - reduced_border);
        if (ellipse_radii.x <= 0.0 || ellipse_radii.y <= 0.0) {
            inner_sdf = -max(straight_border_inner_corner_to_point.x, straight_border_inner_corner_to_point.y);
        } else {
            inner_sdf = quarter_ellipse_sdf(corner_center_to_point, ellipse_radii);
        }
    }

    var color = background;
    let border_sdf = max(inner_sdf, outer_sdf);
    if (border_sdf < antialias_threshold) {
        let border_color = premultiply(quad.border_color);
        let border_over_background = border_color + background * (1.0 - border_color.a);
        color = mix(background, border_over_background, saturate(antialias_threshold - inner_sdf));
    }

    return color * saturate(antialias_threshold - outer_sdf);
}

@fragment
fn quad_fragment(input: QuadVaryings) -> @location(0) vec4<f32> {
    var quad = read_quad(input.quad);
    if (input.simple != 0u) {
        return premultiply(quad.background);
    }

    let p = input.pixel;
    var color: vec4<f32>;
    if (input.general != 0u) {
        let clip = read_clip(input.transform_clip);
        if (!in_box(p, clip.bounds)) {
            return vec4<f32>(0.0);
        }
        let inverse = inverse_linear(clip.transform);
        let w = antialias_width(inverse, rounded_rect_normal(input.local, quad.bounds, quad.corner_radii));
        quad.bounds /= w;
        quad.corner_radii /= w;
        quad.border_widths /= w;
        color = shade_quad(input.local / w, quad);
    } else {
        if (input.transform_clip != 0u) {
            quad = map_quad(quad, scale_offset(read_clip(input.transform_clip)));
        }
        color = shade_quad(p, quad);
    }

    if (input.rounded_clip != 0u) {
        color *= clip_coverage(p, input.rounded_clip);
    }
    return color;
}

// ---- Monochrome sprites ----------------------------------------------------------------------------

struct SpriteVaryings {
    @builtin(position) position: vec4<f32>,
    // The position in device pixels, origin top-left (see the header).
    @location(0) pixel: vec2<f32>,
    // Position inside the texture, in texels.
    @location(1) texel: vec2<f32>,
    @location(2) @interpolate(flat) sprite: u32,
    @location(3) @interpolate(flat) rounded_clip: u32,
    // Non-zero when a transform scales the sprite or moves it by a fraction of a pixel: the mask is filtered.
    @location(4) @interpolate(flat) filtered: u32,
    // The clip entry of a sprite drawn under a transform that is not a scale and an offset, or 0.
    @location(5) @interpolate(flat) general: u32,
    // The point in the sprite's own coordinates, under such a transform.
    @location(6) local: vec2<f32>,
}

@vertex
fn mono_sprite_vertex(@builtin(vertex_index) vertex_id: u32, @builtin(instance_index) instance: u32) -> SpriteVaryings {
    var sprite = read_sprite(instance);
    let clip_index = checked_clip(sprite.clip);
    let clip = read_clip(clip_index);
    var output: SpriteVaryings;
    output.sprite = instance;
    output.rounded_clip = select(0u, clip_index, needs_shape(clip));
    if (!is_scale_translate(clip)) {
        let margin = local_margin(inverse_linear(clip.transform));
        let lo = sprite.bounds.xy - margin;
        let hi = sprite.bounds.xy + sprite.bounds.zw + margin;
        output.local = mix(lo, hi, unit_corner(vertex_id));
        let corner = map_point(clip, output.local);
        output.position = to_clip_space(corner);
        output.pixel = corner;
        output.texel = sprite.source.xy + (output.local - sprite.bounds.xy) * (sprite.source.zw / sprite.bounds.zw);
        output.filtered = 1u;
        output.general = clip_index;
        return output;
    }

    sprite.bounds = map_rect(sprite.bounds, scale_offset(clip));
    let lo = sprite.bounds.xy;
    let hi = sprite.bounds.xy + sprite.bounds.zw;
    let position = clamp_corner(vertex_id, lo, hi, clip.bounds);
    output.position = to_clip_space(position);
    output.pixel = position;
    output.texel = sprite.source.xy + (position - lo) * (sprite.source.zw / sprite.bounds.zw);
    output.filtered = select(1u, 0u, keeps_texels(scale_offset(clip)));
    output.general = 0u;
    output.local = vec2<f32>(0.0);
    return output;
}

// A bilinear sample of the mask at a position in texels, clamped to the centres of the source's edge texels
// so that no neighbour in the atlas is read with any weight.
fn sample_mask(texel: vec2<f32>, source: vec4<f32>) -> f32 {
    let lo = source.xy + 0.5;
    let hi = max(lo, source.xy + source.zw - 0.5);
    let f = clamp(texel, lo, hi) - 0.5;
    let base = floor(f);
    let t = f - base;
    let limit = vec2<i32>(textureDimensions(mask, 0)) - 1;
    let p0 = min(vec2<i32>(base), limit);
    let p1 = min(vec2<i32>(base) + 1, limit);
    let top = mix(textureLoad(mask, vec2<i32>(p0.x, p0.y), 0).r, textureLoad(mask, vec2<i32>(p1.x, p0.y), 0).r, t.x);
    let bottom = mix(textureLoad(mask, vec2<i32>(p0.x, p1.y), 0).r, textureLoad(mask, vec2<i32>(p1.x, p1.y), 0).r, t.x);
    return mix(top, bottom, t.y);
}

// The coverage to blend for a mask's coverage in a colour: DirectWrite's grayscale enhanced contrast, less the lighter the
// colour, and its alpha correction (dwrite_helpers.hlsl in Windows Terminal; Fuju.Typography.GlyphCorrection is the C# side).
// Zeros in the uniforms leave the coverage as it is.
fn correct_coverage(coverage: f32, color: vec3<f32>) -> f32 {
    let contrast = uniforms.text_contrast * saturate(3.0 - 4.0 * dot(color, vec3<f32>(0.30, 0.59, 0.11)));
    let intensity = dot(color, vec3<f32>(0.25, 0.5, 0.25));
    let a = coverage * (contrast + 1.0) / (coverage * contrast + 1.0);
    let g = uniforms.text_gamma;
    return a + a * (1.0 - a) * ((g.x * intensity + g.y) * a + (g.z * intensity + g.w));
}

// The mask is fetched without filtering: glyph sprites arrive pixel-aligned with a source the size of their
// bounds, so each pixel centre falls on exactly one texel. A direct fetch is exact there, cannot bleed in
// neighbouring atlas entries, and needs no sampler. The fetch is clamped to the source rectangle for the
// same reason.
@fragment
fn mono_sprite_fragment(input: SpriteVaryings) -> @location(0) vec4<f32> {
    let sprite = read_sprite(input.sprite);
    var coverage: f32;
    if (input.filtered != 0u) {
        coverage = sample_mask(input.texel, sprite.source);
    } else {
        let first = sprite.source.xy;
        let last = sprite.source.xy + sprite.source.zw - 1.0;
        coverage = textureLoad(mask, vec2<i32>(clamp(floor(input.texel), first, last)), 0).r;
    }

    var alpha = sprite.color.a * correct_coverage(coverage, sprite.color.rgb);
    let p = input.pixel;
    if (input.general != 0u) {
        let clip = read_clip(input.general);
        if (!in_box(p, clip.bounds)) {
            return vec4<f32>(0.0);
        }
        alpha *= edge_coverage(input.local, sprite.bounds, vec4<f32>(0.0), inverse_linear(clip.transform));
    }
    if (input.rounded_clip != 0u) {
        alpha *= clip_coverage(p, input.rounded_clip);
    }
    return vec4<f32>(sprite.color.rgb * alpha, alpha);
}

// ---- Shadows ---------------------------------------------------------------------------------------
//
// The coverage of a rounded rectangle blurred by a Gaussian of standard deviation sigma, at a point: the
// integral over the shape of the 2-D Gaussian centred on the point. The Gaussian is separable, so for each row
// y of the shape, whose horizontal extent [x0(y), x1(y)] is known exactly, the integral along x is closed-form:
// (erf((x1 - p.x) k) - erf((x0 - p.x) k)) / 2 with k = 1 / (sigma sqrt 2). Along y, rows where the extent is
// constant (between the corner arcs) integrate in closed form too; each corner band is split into six parts,
// each weighted by its exact Gaussian mass in y and using the extent at its middle row. Only the part of a band
// within three standard deviations of the point is integrated. A line-for-line port of Fuju.metal.

// erf, Abramowitz and Stegun 7.1.26: absolute error below 1.5e-7.
fn erf_approx(x: f32) -> f32 {
    let a = abs(x);
    let t = 1.0 / (1.0 + 0.3275911 * a);
    let poly = ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t;
    let y = 1.0 - poly * exp(-a * a);
    return select(y, -y, x < 0.0);
}

// Horizontal Gaussian mass of [x0, x1] around px, with k = 1 / (sigma sqrt 2).
fn row_coverage(x0: f32, x1: f32, px: f32, k: f32) -> f32 {
    if (x1 <= x0) {
        return 0.0;
    }
    return 0.5 * (erf_approx((x1 - px) * k) - erf_approx((x0 - px) * k));
}

// The coverage of one corner band [band_lo, band_hi] of rows, whose corner circle (radius r) has its centre
// on row centre_y, for a shape spanning [x0, x1] where the band is straight. The rows are split at equal steps
// of the angle around the corner circle.
fn band_coverage(p: vec2<f32>, band_lo: f32, band_hi: f32, centre_y: f32, r: f32, x0: f32, x1: f32, sigma: f32, k: f32) -> f32 {
    let lo = max(band_lo, p.y - 3.0 * sigma);
    let hi = min(band_hi, p.y + 3.0 * sigma);
    if (hi <= lo || r <= 0.0) {
        return 0.0;
    }

    let side = select(1.0, -1.0, band_lo < centre_y);
    let angle_lo = acos(min(1.0, abs(lo - centre_y) / r));
    let angle_hi = acos(min(1.0, abs(hi - centre_y) / r));
    let step_angle = (angle_hi - angle_lo) / 6.0;
    var previous_y = lo;
    var previous = erf_approx((lo - p.y) * k);
    var total = 0.0;
    for (var i = 1; i <= 6; i++) {
        let y = select(centre_y + side * r * cos(angle_lo + step_angle * f32(i)), hi, i == 6);
        let next = erf_approx((y - p.y) * k);
        let dy = abs(0.5 * (previous_y + y) - centre_y);
        let inset = r - sqrt(max(0.0, r * r - dy * dy));
        total += 0.5 * abs(next - previous) * row_coverage(x0 + inset, x1 - inset, p.x, k);
        previous = next;
        previous_y = y;
    }
    return total;
}

fn blurred_rounded_rect(p: vec2<f32>, rect: vec4<f32>, radii: vec4<f32>, sigma: f32) -> f32 {
    let x0 = rect.x;
    let y0 = rect.y;
    let x1 = rect.x + rect.z;
    let y1 = rect.y + rect.w;
    if (rect.z <= 0.0 || rect.w <= 0.0) {
        return 0.0;
    }

    let k = 1.0 / (sigma * 1.41421356);
    let left = p.x < x0 + rect.z * 0.5;
    let limit = 0.5 * min(rect.z, rect.w);
    let r_top = min(select(radii.y, radii.x, left), limit);
    let r_bottom = min(select(radii.z, radii.w, left), limit);

    let middle = row_coverage(x0, x1, p.x, k) *
        0.5 * (erf_approx((y1 - r_bottom - p.y) * k) - erf_approx((y0 + r_top - p.y) * k));
    let top = band_coverage(p, y0, y0 + r_top, y0 + r_top, r_top, x0, x1, sigma, k);
    let bottom = band_coverage(p, y1 - r_bottom, y1, y1 - r_bottom, r_bottom, x0, x1, sigma, k);
    return saturate(middle + top + bottom);
}

struct ShadowVaryings {
    @builtin(position) position: vec4<f32>,
    @location(0) pixel: vec2<f32>,
    @location(1) @interpolate(flat) shadow: u32,
    @location(2) @interpolate(flat) rounded_clip: u32,
    @location(3) @interpolate(flat) transform_clip: u32,
    @location(4) @interpolate(flat) general: u32,
    @location(5) local: vec2<f32>,
}

@vertex
fn shadow_vertex(@builtin(vertex_index) vertex_id: u32, @builtin(instance_index) instance: u32) -> ShadowVaryings {
    var shadow = read_shadow(instance);
    let clip_index = checked_clip(shadow.clip);
    let clip = read_clip(clip_index);
    let general = !is_scale_translate(clip);
    if (!general) {
        shadow = map_shadow(shadow, scale_offset(clip));
    }

    // A drop shadow reaches three standard deviations past its shape; an inset one stays in its box. The margin
    // is one target pixel: in the shadow's own coordinates under a transform that is not a scale and an offset.
    var margin = vec2<f32>(1.0);
    if (general) {
        margin = local_margin(inverse_linear(clip.transform));
    }
    var lo: vec2<f32>;
    var hi: vec2<f32>;
    if (shadow.inset != 0u) {
        lo = shadow.bounds.xy - margin;
        hi = shadow.bounds.xy + shadow.bounds.zw + margin;
    } else {
        let reach = 3.0 * shadow.sigma + margin;
        lo = shadow.shape_bounds.xy - reach;
        hi = shadow.shape_bounds.xy + shadow.shape_bounds.zw + reach;
    }

    var output: ShadowVaryings;
    output.shadow = instance;
    output.rounded_clip = select(0u, clip_index, needs_shape(clip));
    output.transform_clip = transform_clip(clip_index, clip);
    if (general) {
        output.local = mix(lo, hi, unit_corner(vertex_id));
        let corner = map_point(clip, output.local);
        output.position = to_clip_space(corner);
        output.pixel = corner;
        output.general = 1u;
        return output;
    }

    let corner = clamp_corner(vertex_id, lo, hi, clip.bounds);
    output.position = to_clip_space(corner);
    output.pixel = corner;
    output.general = 0u;
    output.local = vec2<f32>(0.0);
    return output;
}

@fragment
fn shadow_fragment(input: ShadowVaryings) -> @location(0) vec4<f32> {
    var shadow = read_shadow(input.shadow);
    let window = input.pixel;
    var p = window;
    if (input.general != 0u) {
        let clip = read_clip(input.transform_clip);
        if (!in_box(window, clip.bounds)) {
            return vec4<f32>(0.0);
        }
        let w = antialias_width(inverse_linear(clip.transform), rounded_rect_normal(input.local, shadow.bounds, shadow.corner_radii));
        shadow.bounds /= w;
        shadow.corner_radii /= w;
        shadow.shape_bounds /= w;
        shadow.shape_radii /= w;
        shadow.sigma /= w;
        p = input.local / w;
    } else if (input.transform_clip != 0u) {
        shadow = map_shadow(shadow, scale_offset(read_clip(input.transform_clip)));
    }

    let box = saturate(antialias_threshold - rounded_rect_sdf(p, shadow.bounds, shadow.corner_radii));
    var shape = 0.0;
    if (shadow.sigma > 0.0) {
        shape = blurred_rounded_rect(p, shadow.shape_bounds, shadow.shape_radii, shadow.sigma);
    } else if (shadow.shape_bounds.z > 0.0 && shadow.shape_bounds.w > 0.0) {
        shape = saturate(antialias_threshold - rounded_rect_sdf(p, shadow.shape_bounds, shadow.shape_radii));
    }

    // A drop shadow is cut out where its box is; an inset shadow is the box minus the shape.
    var alpha = select(shape * (1.0 - box), (1.0 - shape) * box, shadow.inset != 0u);
    alpha *= shadow.color.a;
    if (input.rounded_clip != 0u) {
        alpha *= clip_coverage(window, input.rounded_clip);
    }
    return vec4<f32>(shadow.color.rgb * alpha, alpha);
}

// ---- Underlines ------------------------------------------------------------------------------------

struct UnderlineVaryings {
    @builtin(position) position: vec4<f32>,
    @location(0) pixel: vec2<f32>,
    @location(1) @interpolate(flat) underline: u32,
    @location(2) @interpolate(flat) rounded_clip: u32,
    @location(3) @interpolate(flat) transform_clip: u32,
    @location(4) @interpolate(flat) general: u32,
    @location(5) local: vec2<f32>,
}

@vertex
fn underline_vertex(@builtin(vertex_index) vertex_id: u32, @builtin(instance_index) instance: u32) -> UnderlineVaryings {
    var underline = read_underline(instance);
    let clip_index = checked_clip(underline.clip);
    let clip = read_clip(clip_index);
    var output: UnderlineVaryings;
    output.underline = instance;
    output.rounded_clip = select(0u, clip_index, needs_shape(clip));
    output.transform_clip = transform_clip(clip_index, clip);
    if (!is_scale_translate(clip)) {
        let margin = local_margin(inverse_linear(clip.transform));
        let lo = underline.bounds.xy - margin;
        let hi = underline.bounds.xy + underline.bounds.zw + margin;
        output.local = mix(lo, hi, unit_corner(vertex_id));
        let corner = map_point(clip, output.local);
        output.position = to_clip_space(corner);
        output.pixel = corner;
        output.general = 1u;
        return output;
    }

    underline = map_underline(underline, scale_offset(clip));
    var lo = underline.bounds.xy;
    var hi = underline.bounds.xy + underline.bounds.zw;
    // Edges inside a pixel need the pixels just outside them as well, for their partial coverage.
    if (!is_aligned(underline.bounds)) {
        lo -= vec2<f32>(1.0);
        hi += vec2<f32>(1.0);
    }

    let corner = clamp_corner(vertex_id, lo, hi, clip.bounds);
    output.position = to_clip_space(corner);
    output.pixel = corner;
    output.general = 0u;
    output.local = vec2<f32>(0.0);
    return output;
}

// A line is cut at its bounds with anti-aliasing; a straight one fills them. A wavy line is the stroked sine
// y = centre + amplitude sin(2 pi (x - bounds.x) / wavelength); the distance to the curve is approximated by
// the vertical distance divided by the length of the gradient, sqrt(1 + y'^2).
@fragment
fn underline_fragment(input: UnderlineVaryings) -> @location(0) vec4<f32> {
    var underline = read_underline(input.underline);
    let window = input.pixel;
    var p = window;
    var alpha = underline.color.a;
    if (input.general != 0u) {
        // Shaded in its own coordinates, in units of one target pixel across it.
        let clip = read_clip(input.transform_clip);
        if (!in_box(window, clip.bounds)) {
            return vec4<f32>(0.0);
        }
        let w = antialias_width(inverse_linear(clip.transform), rounded_rect_normal(input.local, underline.bounds, vec4<f32>(0.0)));
        underline.bounds /= w;
        underline.thickness /= w;
        underline.amplitude /= w;
        underline.wavelength /= w;
        p = input.local / w;
    } else if (input.transform_clip != 0u) {
        underline = map_underline(underline, scale_offset(read_clip(input.transform_clip)));
    }

    alpha *= saturate(antialias_threshold - rounded_rect_sdf(p, underline.bounds, vec4<f32>(0.0)));

    if (underline.wavy != 0u) {
        let frequency = 6.28318531 / underline.wavelength;
        let phase = (p.x - underline.bounds.x) * frequency;
        let centre = underline.bounds.y + underline.bounds.w * 0.5;
        let curve = centre + underline.amplitude * sin(phase);
        let slope = underline.amplitude * frequency * cos(phase);
        let distance = abs(p.y - curve) / sqrt(1.0 + slope * slope);
        alpha *= saturate(underline.thickness * 0.5 + antialias_threshold - distance);
    }

    if (input.rounded_clip != 0u) {
        alpha *= clip_coverage(window, input.rounded_clip);
    }
    return vec4<f32>(underline.color.rgb * alpha, alpha);
}

// ---- Colour sprites --------------------------------------------------------------------------------

struct PolySpriteVaryings {
    @builtin(position) position: vec4<f32>,
    @location(0) pixel: vec2<f32>,
    @location(1) texel: vec2<f32>,
    @location(2) @interpolate(flat) sprite: u32,
    @location(3) @interpolate(flat) rounded_clip: u32,
    @location(4) @interpolate(flat) transform_clip: u32,
    @location(5) @interpolate(flat) general: u32,
    @location(6) local: vec2<f32>,
}

@vertex
fn poly_sprite_vertex(@builtin(vertex_index) vertex_id: u32, @builtin(instance_index) instance: u32) -> PolySpriteVaryings {
    var sprite = read_poly_sprite(instance);
    let clip_index = checked_clip(sprite.clip);
    let clip = read_clip(clip_index);
    var output: PolySpriteVaryings;
    output.sprite = instance;
    output.rounded_clip = select(0u, clip_index, needs_shape(clip));
    output.transform_clip = transform_clip(clip_index, clip);
    if (!is_scale_translate(clip)) {
        let margin = local_margin(inverse_linear(clip.transform));
        let lo = sprite.bounds.xy - margin;
        let hi = sprite.bounds.xy + sprite.bounds.zw + margin;
        output.local = mix(lo, hi, unit_corner(vertex_id));
        let corner = map_point(clip, output.local);
        output.position = to_clip_space(corner);
        output.pixel = corner;
        output.texel = sprite_texel(output.local, sprite.bounds, sprite.source, sprite.orientation);
        output.general = 1u;
        return output;
    }

    sprite = map_poly_sprite(sprite, scale_offset(clip));
    var lo = sprite.bounds.xy;
    var hi = sprite.bounds.xy + sprite.bounds.zw;
    // Edges inside a pixel need the pixels just outside them as well, for their partial coverage.
    if (!is_aligned(sprite.bounds)) {
        lo -= vec2<f32>(1.0);
        hi += vec2<f32>(1.0);
    }

    let position = clamp_corner(vertex_id, lo, hi, clip.bounds);
    output.position = to_clip_space(position);
    output.pixel = position;
    output.texel = sprite_texel(position, sprite.bounds, sprite.source, sprite.orientation);
    output.general = 0u;
    output.local = vec2<f32>(0.0);
    return output;
}

// Bilinear (trilinear where the texture has mipmaps) sampling of premultiplied texels, with the sample position
// clamped to the centres of the source's edge texels so that no neighbour in an atlas is ever read; or the
// nearest texel, fetched directly. WGSL samples with implicit derivatives only in uniform control flow, so the
// filtered sample is taken for every pixel, ahead of any return, and the nearest one chosen after.
@fragment
fn poly_sprite_fragment(input: PolySpriteVaryings) -> @location(0) vec4<f32> {
    var sprite = read_poly_sprite(input.sprite);
    if (input.transform_clip != 0u && input.general == 0u) {
        sprite = map_poly_sprite(sprite, scale_offset(read_clip(input.transform_clip)));
    }
    let size = vec2<f32>(textureDimensions(image, 0));
    let lo = sprite.source.xy + 0.5;
    let hi = max(lo, sprite.source.xy + sprite.source.zw - 0.5);
    let filtered = textureSample(image, linear_sampler, clamp(input.texel, lo, hi) / size);

    var texel = filtered;
    if (sprite.nearest != 0u) {
        let first = sprite.source.xy;
        let last = sprite.source.xy + sprite.source.zw - 1.0;
        texel = textureLoad(image, vec2<i32>(clamp(floor(input.texel), first, last)), 0);
    }

    texel = sprite_alpha(texel, sprite.alpha);
    let p = input.pixel;
    var coverage = sprite.tint.a;
    if (input.general != 0u) {
        let clip = read_clip(input.transform_clip);
        if (!in_box(p, clip.bounds)) {
            return vec4<f32>(0.0);
        }
        coverage *= edge_coverage(input.local, sprite.bounds, sprite.corner_radii, inverse_linear(clip.transform));
    } else if (any(sprite.corner_radii != vec4<f32>(0.0)) || !is_aligned(sprite.bounds)) {
        coverage *= saturate(antialias_threshold - rounded_rect_sdf(p, sprite.bounds, sprite.corner_radii));
    }
    if (input.rounded_clip != 0u) {
        coverage *= clip_coverage(p, input.rounded_clip);
    }
    return vec4<f32>(texel.rgb * sprite.tint.rgb, texel.a) * coverage;
}

// ---- Layer composites ------------------------------------------------------------------------------

struct CompositeVaryings {
    @builtin(position) position: vec4<f32>,
    @location(0) pixel: vec2<f32>,
    @location(1) @interpolate(flat) composite: u32,
    @location(2) @interpolate(flat) rounded_clip: u32,
}

@vertex
fn composite_vertex(@builtin(vertex_index) vertex_id: u32, @builtin(instance_index) instance: u32) -> CompositeVaryings {
    let composite = read_composite(instance);
    let clip_index = checked_clip(composite.clip);
    let clip = read_clip(clip_index);

    var lo = composite.bounds.xy;
    var hi = composite.bounds.xy + composite.bounds.zw;
    if ((composite.flags & 1u) != 0u) {
        lo -= vec2<f32>(1.0);
        hi += vec2<f32>(1.0);
    }
    if ((composite.flags & 8u) != 0u) {
        lo = floor(lo);
        hi = ceil(hi);
    }

    let corner = clamp_corner(vertex_id, lo, hi, clip.bounds);
    var output: CompositeVaryings;
    output.position = to_clip_space(corner);
    output.pixel = corner;
    output.composite = instance;
    output.rounded_clip = select(0u, clip_index, needs_shape(clip));
    return output;
}

// (content + backdrop (1 - content.a)) opacity coverage, premultiplied. The content is fetched texel for
// texel: the layer's texture lies on the target's pixel grid. The blurred backdrop is sampled bilinearly,
// which also enlarges it when it was blurred at a reduced size; where the composite has no backdrop the
// renderer binds a transparent texture.
@fragment
fn composite_fragment(input: CompositeVaryings) -> @location(0) vec4<f32> {
    let composite = read_composite(input.composite);
    let layer = composite_uniforms;
    let p = input.pixel;
    let flip = layer.flip_y != 0u;

    var uv = (p - layer.backdrop_rect.xy) / layer.backdrop_rect.z / layer.backdrop_size;
    uv.y = select(uv.y, 1.0 - uv.y, flip);
    let blurred = textureSampleLevel(backdrop, linear_sampler, uv, 0.0);

    var color = vec4<f32>(0.0);
    let local = p - layer.content_rect.xy;
    if (all(local >= vec2<f32>(0.0)) && all(local < layer.content_rect.zw)) {
        var texel = vec2<i32>(local);
        if (flip) {
            texel.y = i32(textureDimensions(layer_content, 0).y) - 1 - texel.y;
        }
        color = textureLoad(layer_content, texel, 0);
    }

    if ((composite.flags & 2u) != 0u) {
        color += blurred * (1.0 - color.a);
    }

    var alpha = composite.opacity;
    if ((composite.flags & 8u) != 0u) {
        let last = vec2<f32>(textureDimensions(coverage, 0)) - 1.0;
        let slice = min(layer.mask_layer, textureNumLayers(coverage) - 1u);
        alpha *= textureLoad(coverage, vec2<i32>(clamp(floor(p + layer.mask_offset), vec2<f32>(0.0), last)), slice, 0).r;
    }
    if ((composite.flags & 1u) != 0u) {
        alpha *= saturate(antialias_threshold - rounded_rect_sdf(p, composite.bounds, composite.corner_radii));
    }
    if (input.rounded_clip != 0u) {
        alpha *= clip_coverage(p, input.rounded_clip);
    }
    return color * alpha;
}

// ---- Paths -----------------------------------------------------------------------------------------
//
// A path is drawn in two passes, as in Fuju.metal. First the renderer gives each path of the frame a rectangle of
// its coverage texture (where the path can be seen, whole pixels) in a layer of the texture and maps its triangles
// there on the CPU (PathCoverageLayout); a pass per layer over a 4x multisampled R8 target with an 8-bit stencil
// then fills each piece of each path inside its rectangle (the scissor): its triangles into the stencil,
// incrementing and decrementing by facing for the non-zero rule or inverting for the even-odd rule, with no colour
// written (path_coverage_vertex, path_stencil_fragment); then a quad over the rectangle where the stencil is not
// zero writes the piece's alpha over what the pieces before it wrote and zeroes the stencil for the next piece
// (path_cover_vertex, path_cover_fragment). The pass resolves into its layer of the coverage texture: the mean of
// each pixel's four samples. The same pass fills the silhouette of every piece of a colour path that casts a shadow,
// with an alpha of 1.
//
// A colour path takes two more passes per layer (src/Fuju/Graphics/PathCoverageLayout.cs). The blur pass,
// single-sampled into a layer of an R8 array texture, blurs each silhouette along its rows (path_cover_vertex,
// path_blur_fragment). The colour pass, over a 4x multisampled RGBA8 target with the same stencil, resolved into a
// layer of an RGBA8 array texture, draws each piece of each colour path in turn: its triangles into the stencil as
// above, then each of its paints as a quad over the rectangle where the stencil is not zero (path_paint_fragment),
// blended (One, OneMinusSrcAlpha), the last zeroing the stencil; a shadow is a quad without the stencil that blurs
// the blurred silhouette along its columns. A fragment is computed once per pixel, at its centre, and written to the
// samples the stencil lets through. Each draw reads its own slot of PathPaintUniforms (path_paint).
//
// Then, in the scene's order, each path is drawn like a sprite over every pixel its bounds touch, its coverage or its
// premultiplied picture fetched texel for texel from coverage_layer at the pixel plus coverage_offset (path_vertex,
// path_fragment); the picture is multiplied by the path's alpha.
//
// Where Fuju.metal passes the piece's alpha in PathUniforms, the web renderers set it as the blend constant:
// path_cover_fragment writes 1 and the pipeline blends with (Constant, OneMinusConstant), which is the same
// alpha + coverage (1 - alpha) without a uniform slot per piece. The target size of the coverage and colour passes
// is the pass's Uniforms.viewport, with origin zero.
//
// The blur and paint fragments take the texel from the position builtin, unlike the fragment stages of the scene:
// the WebGL 2 renderer draws every path pass with its rows stored as WebGPU stores them (see path_coverage_vertex),
// so gl_FragCoord, counted from the first row stored, names the texel of the layout in both APIs.

// The triangles' points, in texels of the coverage or colour target. The WebGL 2 renderer passes a negative viewport
// height and an origin at the bottom (see WebGlRenderer.DrawPaths), so that GL stores the target's rows in the
// order WebGPU does and path_fragment reads both alike.
@vertex
fn path_coverage_vertex(@location(0) position: vec2<f32>) -> @builtin(position) vec4<f32> {
    return to_clip_space(position);
}

// Writes nothing: the pipeline's colour write mask is empty, and only the stencil changes.
@fragment
fn path_stencil_fragment() -> @location(0) vec4<f32> {
    return vec4<f32>(0.0);
}

// The whole target; the scissor rectangle keeps the quad to one path's rectangle.
@vertex
fn path_cover_vertex(@builtin(vertex_index) vertex_id: u32) -> @builtin(position) vec4<f32> {
    return vec4<f32>(unit_corner(vertex_id) * vec2<f32>(2.0, -2.0) + vec2<f32>(-1.0, 1.0), 0.0, 1.0);
}

// One, scaled by the blend constant (the piece's alpha).
@fragment
fn path_cover_fragment() -> @location(0) vec4<f32> {
    return vec4<f32>(1.0);
}

fn path_region_contains(p: vec2<i32>) -> bool {
    let r = path_paint.region;
    return p.x >= r.x && p.x < r.x + r.z && p.y >= r.y && p.y < r.y + r.w;
}

// A weight of a blur's kernel before it is divided by their sum.
fn path_blur_weight(k: i32, fraction: f32, sigma: f32) -> f32 {
    let d = f32(k) - fraction;
    return exp(d * d * (-0.5 / (sigma * sigma)));
}

fn path_stop_offset(i: i32) -> f32 {
    return path_paint.stop_offsets[i / 4][i % 4];
}

// The colour of a gradient's stops at t, straight alpha.
fn path_stops_at(t: f32) -> vec4<f32> {
    let last = i32(path_paint.stop_count) - 1;
    if (last < 0) {
        return vec4<f32>(0.0);
    }
    if (t <= path_stop_offset(0)) {
        return path_paint.stop_colors[0];
    }
    if (t >= path_stop_offset(last)) {
        return path_paint.stop_colors[last];
    }
    var i = 0;
    while (i + 1 <= last && path_stop_offset(i + 1) <= t) {
        i++;
    }
    if (i >= last) {
        return path_paint.stop_colors[last];
    }
    let lo = path_stop_offset(i);
    let span = path_stop_offset(i + 1) - lo;
    if (span <= 1e-6) {
        return path_paint.stop_colors[i + 1];
    }
    return mix(path_paint.stop_colors[i], path_paint.stop_colors[i + 1], (t - lo) / span);
}

// The blur pass: a silhouette blurred along its rows.
@fragment
fn path_blur_fragment(@builtin(position) position: vec4<f32>) -> @location(0) vec4<f32> {
    let p = vec2<i32>(floor(position.xy));
    var sum = 0.0;
    var total = 0.0;
    for (var k = -path_paint.radius; k <= path_paint.radius; k++) {
        let w = path_blur_weight(k, path_paint.blur.y, path_paint.blur.x);
        total += w;
        let q = vec2<i32>(p.x - k, p.y);
        if (path_region_contains(q) && textureLoad(coverage, q, path_paint.layer, 0).r > 0.0) {
            sum += w;
        }
    }
    return vec4<f32>(select(0.0, sum / total, total > 0.0));
}

// A texel index wrapped into a picture size texels wide: clamped (0), repeated (1) or mirrored (2).
fn path_image_wrap(i: f32, size: f32, mode: u32) -> f32 {
    let clamped = min(max(i, 0.0), size - 1.0);
    let period = 2.0 * size;
    let repeated = i - floor((i + 0.5) / size) * size;
    let m = i - floor((i + 0.5) / period) * period;
    let mirrored = select(m, period - 1.0 - m, m >= size);
    return select(select(clamped, mirrored, mode == 2u), repeated, mode == 1u);
}

// A texel of the image paint's texture, premultiplied.
fn path_image_texel(x: f32, y: f32) -> vec4<f32> {
    let t = textureLoad(path_image, vec2<i32>(i32(x), i32(y)), 0);
    return select(t, vec4<f32>(t.rgb * t.a, t.a), path_paint.shift.z != 0.0);
}

// An image paint's fragment at a texel's centre p, premultiplied.
fn path_image_fragment(p: vec2<f32>) -> vec4<f32> {
    let g = vec2<f32>(path_paint.map0.x * p.x + path_paint.map0.z * p.y + path_paint.map1.x,
        path_paint.map0.y * p.x + path_paint.map0.w * p.y + path_paint.map1.y);
    let wrap = u32(path_paint.shift.x);
    let wrap_x = wrap & 3u;
    let wrap_y = (wrap >> 2u) & 3u;
    let origin = path_paint.blur.xy;
    let size = path_paint.blur.zw;
    let f = g - vec2<f32>(0.5);
    let f0 = floor(f);
    let t = f - f0;
    let xa = origin.x + path_image_wrap(f0.x, size.x, wrap_x);
    let xb = origin.x + path_image_wrap(f0.x + 1.0, size.x, wrap_x);
    let ya = origin.y + path_image_wrap(f0.y, size.y, wrap_y);
    let yb = origin.y + path_image_wrap(f0.y + 1.0, size.y, wrap_y);
    let top = mix(path_image_texel(xa, ya), path_image_texel(xb, ya), t.x);
    let bottom = mix(path_image_texel(xa, yb), path_image_texel(xb, yb), t.x);
    let filtered = mix(top, bottom, t.y);
    let nearest = path_image_texel(origin.x + path_image_wrap(floor(g.x), size.x, wrap_x), origin.y + path_image_wrap(floor(g.y), size.y, wrap_y));
    return select(filtered, nearest, path_paint.shift.y != 0.0) * path_paint.color.a;
}

// A paint or a shadow of the colour pass, premultiplied.
@fragment
fn path_paint_fragment(@builtin(position) position: vec4<f32>) -> @location(0) vec4<f32> {
    if (path_paint.kind == 6u) {
        return path_image_fragment(position.xy);
    }

    if (path_paint.kind == 3u) {
        let p = vec2<i32>(floor(position.xy)) + vec2<i32>(path_paint.shift.xy);
        var sum = 0.0;
        var total = 0.0;
        for (var k = -path_paint.radius; k <= path_paint.radius; k++) {
            let w = path_blur_weight(k, path_paint.blur.y, path_paint.blur.x);
            total += w;
            let q = vec2<i32>(p.x, p.y - k);
            if (path_region_contains(q)) {
                sum += w * textureLoad(blurred, q, path_paint.layer, 0).r;
            }
        }
        var a = select(0.0, sum / total, total > 0.0);
        if (a <= 1e-4) {
            discard;
        }
        a = min(a, 1.0) * path_paint.color.a;
        return vec4<f32>(path_paint.color.rgb * a, a);
    }

    var c = path_paint.color;
    if (path_paint.kind != 0u) {
        let p = position.xy;
        var t: f32;
        if (path_paint.kind == 1u) {
            t = path_paint.map0.x * p.x + path_paint.map0.y * p.y + path_paint.map0.z;
        } else {
            let g = vec2<f32>(path_paint.map0.x * p.x + path_paint.map0.z * p.y + path_paint.map1.x,
                path_paint.map0.y * p.x + path_paint.map0.w * p.y + path_paint.map1.y);
            if path_paint.kind == 4u {
                // The largest t whose circle, centred at f (1 - t) with radius fr + t (1 - fr), passes through g.
                let f = path_paint.shift.xy;
                let fr = path_paint.shift.z;
                let d = g - f;
                let cd = -f;
                let dr = 1.0 - fr;
                let qa = dot(cd, cd) - dr * dr;
                let qb = -2.0 * (dot(d, cd) + fr * dr);
                let qc = dot(d, d) - fr * fr;
                var painted = true;
                t = 0.0;
                if (abs(qa) < 1e-6) {
                    if (abs(qb) < 1e-6) {
                        painted = false;
                    } else {
                        t = -qc / qb;
                    }
                } else {
                    let disc = qb * qb - 4.0 * qa * qc;
                    if (disc < 0.0) {
                        painted = false;
                    } else {
                        let root = sqrt(disc);
                        let t1 = (-qb + root) / (2.0 * qa);
                        let t2 = (-qb - root) / (2.0 * qa);
                        let hi = max(t1, t2);
                        let lo = min(t1, t2);
                        if (fr + hi * dr >= 0.0) {
                            t = hi;
                        } else if (fr + lo * dr >= 0.0) {
                            t = lo;
                        } else {
                            painted = false;
                        }
                    }
                }
                if (!painted) {
                    discard;
                }
            } else if path_paint.kind == 5u {
                var theta = atan2(g.y, g.x);
                if (theta < 0.0) {
                    theta += 6.28318531;
                }
                t = (theta - path_paint.shift.x) / (path_paint.shift.y - path_paint.shift.x);
            } else {
                t = length(g);
            }
        }
        if (t < path_paint.map1.z || t >= path_paint.map1.w) {
            discard;
        }
        let stop = path_stops_at(t);
        c = vec4<f32>(stop.rgb, stop.a * c.a);
    }
    return vec4<f32>(c.rgb * c.a, c.a);
}

struct PathVaryings {
    @builtin(position) position: vec4<f32>,
    @location(0) pixel: vec2<f32>,
    // The coverage texel of this position.
    @location(1) texel: vec2<f32>,
    @location(2) @interpolate(flat) path: u32,
    @location(3) @interpolate(flat) rounded_clip: u32,
}

@vertex
fn path_vertex(@builtin(vertex_index) vertex_id: u32, @builtin(instance_index) instance: u32) -> PathVaryings {
    let path = read_path(instance);
    let clip_index = checked_clip(path.clip);
    let clip = read_clip(clip_index);
    var bounds = map_bounds(clip, path.bounds);
    if (is_scale_translate(clip)) {
        bounds = map_rect(path.bounds, scale_offset(clip));
    }

    // Every pixel the bounds touch: a sample of a pixel whose centre lies outside them may still be inside a triangle.
    let lo = floor(bounds.xy);
    let hi = ceil(bounds.xy + bounds.zw);
    let position = clamp_corner(vertex_id, lo, hi, clip.bounds);

    var output: PathVaryings;
    output.position = to_clip_space(position);
    output.pixel = position;
    output.texel = position + path.coverage_offset;
    output.path = instance;
    output.rounded_clip = select(0u, clip_index, needs_shape(clip));
    return output;
}

@fragment
fn path_fragment(input: PathVaryings) -> @location(0) vec4<f32> {
    let path = read_path(input.path);
    var alpha = path.color.a;
    if (input.rounded_clip != 0u) {
        alpha *= clip_coverage(input.pixel, input.rounded_clip);
    }
    if (path.is_color != 0u) {
        let last = vec2<f32>(textureDimensions(path_colors, 0)) - 1.0;
        let layer = min(path.coverage_layer, textureNumLayers(path_colors) - 1u);
        return textureLoad(path_colors, vec2<i32>(clamp(floor(input.texel), vec2<f32>(0.0), last)), layer, 0) * alpha;
    }

    let last = vec2<f32>(textureDimensions(coverage, 0)) - 1.0;
    let layer = min(path.coverage_layer, textureNumLayers(coverage) - 1u);
    alpha *= textureLoad(coverage, vec2<i32>(clamp(floor(input.texel), vec2<f32>(0.0), last)), layer, 0).r;
    return vec4<f32>(path.color.rgb * alpha, alpha);
}
