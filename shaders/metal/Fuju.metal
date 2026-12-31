// Shaders of the Metal renderer (src/Fuju.Apple/Metal/MetalRenderer.cs).
//
// One instanced pipeline per primitive kind. There is no vertex buffer: each instance is a quad
// drawn as a four-vertex triangle strip whose corners come from the vertex id, and the instance
// data is read straight from the scene's arrays, which the renderer copies into a buffer as is.
//
// Coordinates are device pixels with the origin at the top-left of the target. Colours arrive as
// straight-alpha values in the sRGB transfer curve; the fragment stages output premultiplied
// colour, and the pipelines blend with (One, OneMinusSourceAlpha) on a non-sRGB BGRA8 target, so
// blending happens in gamma space (a project decision).
//
// Clipping: every primitive references an entry of the scene's clip table. The entry's bounds are a
// box in the target's pixels holding all it lets through; the vertex stage clamps the quad's geometry
// to it, which makes rectangular clips on whole pixels free in the fragment stage. When the entry needs
// its shapes (needs_shape: a rounded shape, a shape with an edge inside a pixel, one in a frame of its
// own, or a chain of entries) the fragment stage multiplies in their coverage (clip_coverage).
//
// Transforms: the clip entry also carries the affine transform from the primitive's coordinates to the
// target's. Under a positive uniform scale with an offset (is_scale_translate), every stage that reads
// a primitive's geometry maps it first (map_quad and the like): a uniform scale scales every distance
// alike, so the mapped primitive shades exactly as the original would with its anti-aliasing widths
// scaled; a monochrome sprite that is scaled or moved by a fraction of a pixel is filtered instead of
// fetched texel for texel. Under any other map (a turn, a skew, a mirror, an uneven scale) the stage
// draws the primitive's rectangle grown by one target pixel (local_margin) and mapped corner by
// corner, passes the point in the primitive's own coordinates as a varying (exact: the map is affine),
// and the fragment stage shades there with every length divided by the anti-aliasing width along the
// shape's normal (antialias_width), so that it measures distances in target pixels; the box of the
// clip is then tested per fragment, since the quad is no longer clamped to it.

#include <metal_stdlib>

using namespace metal;

// ---- Layouts shared with src/Fuju/Graphics/Primitives.cs -------------------------------------
//
// These must match the C# structs byte for byte. The static assertions below fail the build when
// a member moves; Fuju.Apple.Tests checks the same offsets from the C# side and, through Metal's
// pipeline reflection, from the compiled library.

struct Quad
{
    uint order;
    uint clip;
    uint reserved0;
    uint reserved1;
    float4 bounds;        // x, y, width, height
    float4 background;    // straight alpha
    float4 border_color;  // straight alpha
    float4 corner_radii;  // top-left, top-right, bottom-right, bottom-left
    float4 border_widths; // left, top, right, bottom
};

struct MonoSprite
{
    uint order;
    uint clip;
    uint texture;
    uint reserved0;
    float4 bounds;        // x, y, width, height
    float4 color;         // straight alpha
    float4 source;        // x, y, width, height, in texels
};

struct ClipRect
{
    float4 bounds;           // x, y, width, height: a box of the target holding all the entry lets through
    float4 corner_radii;     // of the shape: top-left, top-right, bottom-right, bottom-left
    float4 transform;        // m11, m12, m21, m22: target = (m11 x + m21 y, m12 x + m22 y) + offset
    float4 transform_offset; // offset x, offset y, reserved
    float4 shape;            // x, y, width, height, in the frame's coordinates
    float4 frame;            // m11, m12, m21, m22 of the map from the target to the shape's frame
    float4 frame_offset;     // offset x, offset y, reserved
    uint outer;              // another entry whose shape applies too, or 0
    uint reserved0;
    uint reserved1;
    uint reserved2;
};

static_assert(sizeof(Quad) == 96, "Quad must be 96 bytes");
static_assert(__builtin_offsetof(Quad, order) == 0, "Quad.order");
static_assert(__builtin_offsetof(Quad, clip) == 4, "Quad.clip");
static_assert(__builtin_offsetof(Quad, bounds) == 16, "Quad.bounds");
static_assert(__builtin_offsetof(Quad, background) == 32, "Quad.background");
static_assert(__builtin_offsetof(Quad, border_color) == 48, "Quad.border_color");
static_assert(__builtin_offsetof(Quad, corner_radii) == 64, "Quad.corner_radii");
static_assert(__builtin_offsetof(Quad, border_widths) == 80, "Quad.border_widths");

static_assert(sizeof(MonoSprite) == 64, "MonoSprite must be 64 bytes");
static_assert(__builtin_offsetof(MonoSprite, order) == 0, "MonoSprite.order");
static_assert(__builtin_offsetof(MonoSprite, clip) == 4, "MonoSprite.clip");
static_assert(__builtin_offsetof(MonoSprite, texture) == 8, "MonoSprite.texture");
static_assert(__builtin_offsetof(MonoSprite, bounds) == 16, "MonoSprite.bounds");
static_assert(__builtin_offsetof(MonoSprite, color) == 32, "MonoSprite.color");
static_assert(__builtin_offsetof(MonoSprite, source) == 48, "MonoSprite.source");

static_assert(sizeof(ClipRect) == 128, "ClipRect must be 128 bytes");
static_assert(__builtin_offsetof(ClipRect, bounds) == 0, "ClipRect.bounds");
static_assert(__builtin_offsetof(ClipRect, corner_radii) == 16, "ClipRect.corner_radii");
static_assert(__builtin_offsetof(ClipRect, transform) == 32, "ClipRect.transform");
static_assert(__builtin_offsetof(ClipRect, transform_offset) == 48, "ClipRect.transform_offset");
static_assert(__builtin_offsetof(ClipRect, shape) == 64, "ClipRect.shape");
static_assert(__builtin_offsetof(ClipRect, frame) == 80, "ClipRect.frame");
static_assert(__builtin_offsetof(ClipRect, frame_offset) == 96, "ClipRect.frame_offset");
static_assert(__builtin_offsetof(ClipRect, outer) == 112, "ClipRect.outer");

struct Shadow
{
    uint order;
    uint clip;
    uint layer;
    uint inset;           // non-zero: inside the box
    float4 bounds;        // the box that casts the shadow
    float4 corner_radii;
    float4 shape_bounds;  // the blurred shape: the box offset and spread
    float4 shape_radii;
    float4 color;         // straight alpha
    float sigma;          // standard deviation of the blur, device pixels
    float reserved0;
    float reserved1;
    float reserved2;
};

struct Underline
{
    uint order;
    uint clip;
    uint wavy;
    uint layer;
    float4 bounds;
    float4 color;         // straight alpha
    float thickness;
    float amplitude;
    float wavelength;
    float reserved0;
};

struct PolySprite
{
    uint order;
    uint clip;
    uint texture;
    uint layer;
    float4 bounds;
    float4 source;        // texels
    float4 corner_radii;
    float4 tint;          // straight alpha
    uint nearest;
    uint orientation;
    uint alpha;
    uint reserved0;
};

struct LayerComposite
{
    uint order;
    uint clip;
    uint layer;
    uint source;
    float4 bounds;        // the region drawn: the shape, or the content's bounds
    float4 corner_radii;  // the shape's radii
    float4 content_bounds;
    float opacity;
    float backdrop_sigma;
    uint flags;           // 1: bounds and radii are a shape; 2: blur the backdrop
    uint reserved0;
};

static_assert(sizeof(Shadow) == 112, "Shadow must be 112 bytes");
static_assert(__builtin_offsetof(Shadow, inset) == 12, "Shadow.inset");
static_assert(__builtin_offsetof(Shadow, bounds) == 16, "Shadow.bounds");
static_assert(__builtin_offsetof(Shadow, corner_radii) == 32, "Shadow.corner_radii");
static_assert(__builtin_offsetof(Shadow, shape_bounds) == 48, "Shadow.shape_bounds");
static_assert(__builtin_offsetof(Shadow, shape_radii) == 64, "Shadow.shape_radii");
static_assert(__builtin_offsetof(Shadow, color) == 80, "Shadow.color");
static_assert(__builtin_offsetof(Shadow, sigma) == 96, "Shadow.sigma");

static_assert(sizeof(Underline) == 64, "Underline must be 64 bytes");
static_assert(__builtin_offsetof(Underline, wavy) == 8, "Underline.wavy");
static_assert(__builtin_offsetof(Underline, bounds) == 16, "Underline.bounds");
static_assert(__builtin_offsetof(Underline, color) == 32, "Underline.color");
static_assert(__builtin_offsetof(Underline, thickness) == 48, "Underline.thickness");
static_assert(__builtin_offsetof(Underline, amplitude) == 52, "Underline.amplitude");
static_assert(__builtin_offsetof(Underline, wavelength) == 56, "Underline.wavelength");

static_assert(sizeof(PolySprite) == 96, "PolySprite must be 96 bytes");
static_assert(__builtin_offsetof(PolySprite, texture) == 8, "PolySprite.texture");
static_assert(__builtin_offsetof(PolySprite, bounds) == 16, "PolySprite.bounds");
static_assert(__builtin_offsetof(PolySprite, source) == 32, "PolySprite.source");
static_assert(__builtin_offsetof(PolySprite, corner_radii) == 48, "PolySprite.corner_radii");
static_assert(__builtin_offsetof(PolySprite, tint) == 64, "PolySprite.tint");
static_assert(__builtin_offsetof(PolySprite, nearest) == 80, "PolySprite.nearest");
static_assert(__builtin_offsetof(PolySprite, orientation) == 84, "PolySprite.orientation");
static_assert(__builtin_offsetof(PolySprite, alpha) == 88, "PolySprite.alpha");

// A filled path (src/Fuju/Graphics/Primitives.cs). Its triangles never reach a shader: the renderer maps them to its
// coverage texture on the CPU (see "Paths" below). In the renderer's copy, is_color (the scene's piece_start) is 1 for a
// colour path, whose picture the colour texture holds, and 0 for one whose coverage the coverage texture holds;
// coverage_layer (the scene's vertex_start) is the layer of that texture, and coverage_offset (the scene's paint_start
// and the word after it) is from a target pixel to the texel of that layer that holds that pixel.
struct PathFill
{
    uint order;
    uint clip;
    uint piece_count;
    uint layer;
    float4 bounds;          // x, y, width, height: holds every triangle
    float4 color;           // straight alpha
    uint is_color;
    uint coverage_layer;
    float2 coverage_offset;
};

static_assert(sizeof(PathFill) == 64, "PathFill must be 64 bytes");
static_assert(__builtin_offsetof(PathFill, piece_count) == 8, "PathFill.piece_count");
static_assert(__builtin_offsetof(PathFill, bounds) == 16, "PathFill.bounds");
static_assert(__builtin_offsetof(PathFill, color) == 32, "PathFill.color");
static_assert(__builtin_offsetof(PathFill, is_color) == 48, "PathFill.is_color");
static_assert(__builtin_offsetof(PathFill, coverage_layer) == 52, "PathFill.coverage_layer");
static_assert(__builtin_offsetof(PathFill, coverage_offset) == 56, "PathFill.coverage_offset");

static_assert(sizeof(LayerComposite) == 80, "LayerComposite must be 80 bytes");
static_assert(__builtin_offsetof(LayerComposite, source) == 12, "LayerComposite.source");
static_assert(__builtin_offsetof(LayerComposite, bounds) == 16, "LayerComposite.bounds");
static_assert(__builtin_offsetof(LayerComposite, corner_radii) == 32, "LayerComposite.corner_radii");
static_assert(__builtin_offsetof(LayerComposite, content_bounds) == 48, "LayerComposite.content_bounds");
static_assert(__builtin_offsetof(LayerComposite, opacity) == 64, "LayerComposite.opacity");
static_assert(__builtin_offsetof(LayerComposite, backdrop_sigma) == 68, "LayerComposite.backdrop_sigma");
static_assert(__builtin_offsetof(LayerComposite, flags) == 72, "LayerComposite.flags");

// Per-pass values, mirrored by MetalRenderer.Uniforms. A pass draws into a target that covers the
// rectangle (origin, viewport) of window device pixels: the whole surface, or a layer's texture.
struct Uniforms
{
    float2 viewport;      // target size in device pixels
    uint clip_count;      // entries in the clip table
    float text_contrast;  // Scene.GlyphCorrection: the enhanced contrast
    float2 origin;        // window position of the target's top-left pixel
    float2 reserved1;
    float4 text_gamma;    // Scene.GlyphCorrection: the coefficients of the alpha correction
};

static_assert(sizeof(Uniforms) == 48, "Uniforms must be 48 bytes");
static_assert(__builtin_offsetof(Uniforms, text_contrast) == 12, "Uniforms.text_contrast");
static_assert(__builtin_offsetof(Uniforms, text_gamma) == 32, "Uniforms.text_gamma");
static_assert(__builtin_offsetof(Uniforms, origin) == 16, "Uniforms.origin");

// Per-composite values, mirrored by MetalRenderer.CompositeUniforms.
struct CompositeUniforms
{
    float4 content_rect;  // where the layer's texture lies, window pixels (x, y, width, height)
    float4 backdrop_rect; // x, y: window position of the blurred backdrop's texel (0, 0); z: window pixels per texel; w: unused
    float2 backdrop_size; // the backdrop texture's size, in texels
    float2 mask_offset;   // window position + mask_offset = texel in path_coverage
    uint mask_layer;      // the mask's slice in path_coverage
    uint flip_y;          // reserved
    float2 reserved;
};

static_assert(sizeof(CompositeUniforms) == 64, "CompositeUniforms must be 64 bytes");

// The most taps of one blur pass, mirrored by MetalRenderer.MaxBlurTaps.
constant uint max_blur_taps = 32;

// Per-pass values of the blur and downsampling passes, mirrored by MetalRenderer.BlurUniforms.
// A destination pixel centre p maps to the source texel position p * source_scale + source_offset.
struct BlurUniforms
{
    float2 source_offset;
    float2 source_scale;
    float2 inverse_source_size; // 1 / source texture size, for normalised sampling
    float2 direction;           // (1, 0) or (0, 1): the axis of a blur pass
    uint tap_count;             // blur: taps in `taps`; downsampling: bilinear taps per axis
    uint reserved0;
    uint reserved1;
    uint reserved2;
    float4 taps[max_blur_taps]; // x: offset in texels, y: weight; taps[0] is the centre
};

static_assert(sizeof(BlurUniforms) == 48 + 16 * 32, "BlurUniforms must be 560 bytes");

// Argument table indices, mirrored by MetalRenderer.
enum BufferIndex
{
    BufferIndexPrimitives = 0,
    BufferIndexClips = 1,
    BufferIndexUniforms = 2,
    BufferIndexComposite = 3,
};

enum TextureIndex
{
    TextureIndexMask = 0,
    TextureIndexBackdrop = 1,
    TextureIndexPathColor = 2,
};

// A pixel whose centre lies this far inside an edge is fully covered; one this far outside is not
// covered at all. Between the two, coverage is linear in the signed distance, which is exact for a
// straight edge crossing the pixel.
constant float antialias_threshold = 0.5;

// ---- Shared helpers ----------------------------------------------------------------------------

// From window device pixels to the clip space of a target covering (uniforms.origin, uniforms.viewport).
static float4 to_clip_space(float2 position, constant Uniforms &uniforms)
{
    return float4((position - uniforms.origin) / uniforms.viewport * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
}

// The window position of a fragment's pixel centre.
static float2 window_point(float4 frag_position, constant Uniforms &uniforms)
{
    return frag_position.xy + uniforms.origin;
}

// Corner of the unit square for vertex 0..3 of a triangle strip: (0,0) (1,0) (0,1) (1,1).
static float2 unit_corner(uint vertex_id)
{
    return float2(float(vertex_id & 1u), float((vertex_id >> 1) & 1u));
}

// The corner of [lo, hi] for this vertex after clamping the rectangle to a clip's bounds. A
// rectangle that the clip removes entirely collapses to one point, so nothing is rasterised.
static float2 clamp_corner(uint vertex_id, float2 lo, float2 hi, float4 clip_bounds)
{
    lo = max(lo, clip_bounds.xy);
    hi = min(hi, clip_bounds.xy + clip_bounds.zw);
    if (any(hi <= lo))
        return lo;
    return mix(lo, hi, unit_corner(vertex_id));
}

// A primitive's clip index, replaced by the unbounded entry 0 when it lies outside the table, so a
// bad index can never make the GPU read past the end of the buffer.
static uint checked_clip(uint clip, constant Uniforms &uniforms)
{
    return clip < uniforms.clip_count ? clip : 0u;
}

// ---- Transforms (see the top of this file) ---------------------------------------------------

// Whether an entry's transform is a positive uniform scale with an offset, under which a primitive is mapped to the
// target and shaded there.
static bool is_scale_translate(ClipRect clip)
{
    return clip.transform.y == 0.0 && clip.transform.z == 0.0 && clip.transform.x == clip.transform.w && clip.transform.x > 0.0;
}

// Such a transform as (scale, offset x, offset y, 0), the form the map_ functions below take.
static float4 scale_offset(ClipRect clip)
{
    return float4(clip.transform.x, clip.transform_offset.xy, 0.0);
}

static bool is_identity(float4 t)
{
    return t.x == 1.0 && t.y == 0.0 && t.z == 0.0;
}

// The linear part (m11, m12, m21, m22) of the inverse of a linear map.
static float4 inverse_linear(float4 m)
{
    return float4(m.w, -m.y, -m.z, m.x) / (m.x * m.w - m.y * m.z);
}

// A point mapped by an entry's transform.
static float2 map_point(ClipRect clip, float2 p)
{
    return float2(clip.transform.x * p.x + clip.transform.z * p.y, clip.transform.y * p.x + clip.transform.w * p.y) +
        clip.transform_offset.xy;
}

// The smallest axis-aligned rectangle holding a rectangle mapped by an entry's transform.
static float4 map_bounds(ClipRect clip, float4 r)
{
    float2 half_size = r.zw * 0.5;
    float2 centre = map_point(clip, r.xy + half_size);
    float2 extent = float2(abs(clip.transform.x) * half_size.x + abs(clip.transform.z) * half_size.y,
        abs(clip.transform.y) * half_size.x + abs(clip.transform.w) * half_size.y);
    return float4(centre - extent, extent * 2.0);
}

// How far, in a primitive's coordinates, one target pixel reaches across its vertical and its horizontal edges, for
// the inverse linear map: the rows' lengths.
static float2 local_margin(float4 inverse)
{
    return float2(length(float2(inverse.x, inverse.z)), length(float2(inverse.y, inverse.w)));
}

// How many units of a frame one target pixel spans along the frame's direction n, for the inverse (target to frame)
// linear map: the length of the gradient of a distance growing along n. A distance divided by it is in target pixels,
// exact for a straight edge under any affine map.
static float antialias_width(float4 inverse, float2 n)
{
    return length(float2(n.x * inverse.x + n.y * inverse.y, n.x * inverse.z + n.y * inverse.w));
}

// Whether a target point lies in an entry's box, which a primitive drawn under a turn is not clamped to.
static bool in_box(float2 point, float4 box)
{
    return all(point >= box.xy) && all(point < box.xy + box.zw);
}

// Whether a rectangle's edges all lie between pixels, so that it covers each pixel wholly or not at all.
static bool is_aligned(float4 r)
{
    float4 edges = float4(r.xy, r.xy + r.zw);
    return all(floor(edges) == edges);
}

// Whether a scale and offset move by whole pixels only, so that a sprite still lands texel for texel.
static bool keeps_texels(float4 t)
{
    return t.x == 1.0 && all(floor(t.yz) == t.yz);
}

static float4 map_rect(float4 r, float4 t)
{
    return float4(r.xy * t.x + t.yz, r.zw * t.x);
}

// The index of a clip entry whose transform a fragment stage must apply, or 0 for the identity.
static uint transform_clip(uint clip_index, ClipRect clip)
{
    return is_identity(scale_offset(clip)) && is_scale_translate(clip) ? 0u : clip_index;
}

static float4 premultiply(float4 color)
{
    return float4(color.rgb * color.a, color.a);
}

// Radius of the corner in the quadrant of `center_to_point`.
static float pick_corner_radius(float2 center_to_point, float4 radii)
{
    if (center_to_point.x < 0.0)
        return center_to_point.y < 0.0 ? radii.x : radii.w;
    return center_to_point.y < 0.0 ? radii.y : radii.z;
}

// Signed distance to a rounded rectangle, given the point's offset from the centre of the nearest
// corner's circle after mirroring into one quadrant.
static float rounded_rect_sdf_impl(float2 corner_center_to_point, float corner_radius)
{
    if (corner_radius == 0.0)
        return max(corner_center_to_point.x, corner_center_to_point.y);

    float outside = length(max(float2(0.0), corner_center_to_point));
    float inside = min(0.0, max(corner_center_to_point.x, corner_center_to_point.y));
    return outside + inside - corner_radius;
}

// Signed distance from `point` to a rounded rectangle (x, y, width, height); negative inside.
static float rounded_rect_sdf(float2 point, float4 bounds, float4 radii)
{
    float2 half_size = bounds.zw * 0.5;
    float2 center_to_point = point - (bounds.xy + half_size);
    float corner_radius = pick_corner_radius(center_to_point, radii);
    float2 corner_to_point = abs(center_to_point) - half_size;
    return rounded_rect_sdf_impl(corner_to_point + corner_radius, corner_radius);
}

// The direction a rounded rectangle's distance grows in at a point: the outward normal of its nearest edge or corner.
static float2 rounded_rect_normal(float2 point, float4 bounds, float4 radii)
{
    float2 half_size = bounds.zw * 0.5;
    float2 center_to_point = point - (bounds.xy + half_size);
    float corner_radius = pick_corner_radius(center_to_point, radii);
    float2 k = abs(center_to_point) - half_size + corner_radius;
    float2 side = float2(center_to_point.x < 0.0 ? -1.0 : 1.0, center_to_point.y < 0.0 ? -1.0 : 1.0);
    if (corner_radius > 0.0 && k.x > 0.0 && k.y > 0.0)
        return side * k / length(k);
    return k.x > k.y ? float2(side.x, 0.0) : float2(0.0, side.y);
}

// Coverage of a pixel by a rounded rectangle in a primitive's own coordinates, for the inverse of its transform.
static float edge_coverage(float2 local, float4 bounds, float4 radii, float4 inverse)
{
    float w = antialias_width(inverse, rounded_rect_normal(local, bounds, radii));
    return saturate(antialias_threshold - rounded_rect_sdf(local, bounds, radii) / w);
}

static bool is_identity_frame(ClipRect clip)
{
    return all(clip.frame == float4(1.0, 0.0, 0.0, 1.0)) && all(clip.frame_offset.xy == float2(0.0));
}

// Whether an entry's shapes must be evaluated per pixel: a rounded shape, one with an edge inside a pixel (its bounds are
// whole pixels around it), one in a frame of its own, or a chain.
static bool needs_shape(ClipRect clip)
{
    return clip.outer != 0u || any(clip.corner_radii != 0.0) || !is_identity_frame(clip) ||
        any(clip.shape != clip.bounds);
}

// Coverage of a pixel by one entry's shape, in the shape's frame.
static float shape_coverage(float2 point, ClipRect clip)
{
    if (is_identity_frame(clip))
        return saturate(antialias_threshold - rounded_rect_sdf(point, clip.shape, clip.corner_radii));
    float2 q = float2(clip.frame.x * point.x + clip.frame.z * point.y, clip.frame.y * point.x + clip.frame.w * point.y) +
        clip.frame_offset.xy;
    return edge_coverage(q, clip.shape, clip.corner_radii, clip.frame);
}

// Coverage of a pixel by an entry's shape and those of the entries it chains to, to the end of the chain: an entry's
// outer is an earlier entry, so the walk ends within the table. The least of them, so that edges that coincide, as those of
// a clip around content that clips itself to the same rectangle do, cover a pixel as one edge does.
static float clip_coverage(float2 point, device const ClipRect *clips, uint index, constant Uniforms &uniforms)
{
    float coverage = 1.0;
    for (uint i = 0u; i < uniforms.clip_count; i++)
    {
        if (index == 0u || index >= uniforms.clip_count)
            break;
        ClipRect clip = clips[index];
        coverage = min(coverage, shape_coverage(point, clip));
        index = clip.outer < index ? clip.outer : 0u;
    }

    return coverage;
}

// Approximate distance to a quarter ellipse, exact on the axes. Positive inside the ellipse.
static float quarter_ellipse_sdf(float2 point, float2 radii)
{
    float2 circle_vector = point / radii;
    float unit_circle_sdf = length(circle_vector) - 1.0;
    return unit_circle_sdf * (radii.x + radii.y) * -0.5;
}

// Primitives mapped through a clip entry's transform.

static Quad map_quad(Quad q, float4 t)
{
    q.bounds = map_rect(q.bounds, t);
    q.corner_radii *= t.x;
    q.border_widths *= t.x;
    return q;
}

static Shadow map_shadow(Shadow s, float4 t)
{
    s.bounds = map_rect(s.bounds, t);
    s.corner_radii *= t.x;
    s.shape_bounds = map_rect(s.shape_bounds, t);
    s.shape_radii *= t.x;
    s.sigma *= t.x;
    return s;
}

static Underline map_underline(Underline u, float4 t)
{
    u.bounds = map_rect(u.bounds, t);
    u.thickness *= t.x;
    u.amplitude *= t.x;
    u.wavelength *= t.x;
    return u;
}

// The texel a point of a sprite shows: the point's place in the sprite's bounds, turned or mirrored by the sprite's
// orientation (4 swaps the axes, then 1 mirrors across and 2 mirrors down), placed in the source rectangle.
static float2 sprite_texel(float2 p, float4 bounds, float4 source, uint orientation)
{
    float2 uv = (p - bounds.xy) / bounds.zw;
    uv = (orientation & 4u) != 0u ? uv.yx : uv;
    uv.x = (orientation & 1u) != 0u ? 1.0 - uv.x : uv.x;
    uv.y = (orientation & 2u) != 0u ? 1.0 - uv.y : uv.y;
    return source.xy + uv * source.zw;
}

// A sprite's texel as premultiplied colour: its texels are premultiplied (0), straight (1), or opaque, whatever their
// fourth channel holds (2).
static float4 sprite_alpha(float4 texel, uint alpha)
{
    float4 straight = float4(texel.rgb * texel.a, texel.a);
    return alpha == 1u ? straight : alpha == 2u ? float4(texel.rgb, 1.0) : texel;
}

static PolySprite map_poly_sprite(PolySprite p, float4 t)
{
    p.bounds = map_rect(p.bounds, t);
    p.corner_radii *= t.x;
    return p;
}

// ---- Quads -------------------------------------------------------------------------------------

struct QuadVaryings
{
    float4 position [[position]];
    uint quad [[flat]];
    // Index of a rounded clip to evaluate per pixel, or 0 when the clip is rectangular.
    uint rounded_clip [[flat]];
    // Non-zero for a pixel-aligned fill without radii, border or rounded clip: every rasterised
    // pixel is fully covered, so the fragment stage only returns the colour.
    uint simple [[flat]];
    // Index of the clip entry whose transform maps the quad, or 0 for the identity.
    uint transform_clip [[flat]];
    // Non-zero under a transform that is not a scale and an offset: the quad is shaded at `local`.
    uint general [[flat]];
    // The point in the quad's own coordinates, under such a transform.
    float2 local;
};

vertex QuadVaryings quad_vertex(
    uint vertex_id [[vertex_id]],
    uint instance_id [[instance_id]],
    device const Quad *quads [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    Quad quad = quads[instance_id];
    uint clip_index = checked_clip(quad.clip, uniforms);
    ClipRect clip = clips[clip_index];
    bool rounded_clip = needs_shape(clip);
    QuadVaryings out;
    out.quad = instance_id;
    out.rounded_clip = rounded_clip ? clip_index : 0u;
    out.transform_clip = transform_clip(clip_index, clip);
    if (!is_scale_translate(clip))
    {
        float2 margin = local_margin(inverse_linear(clip.transform));
        float2 lo = quad.bounds.xy - margin;
        float2 hi = quad.bounds.xy + quad.bounds.zw + margin;
        out.local = mix(lo, hi, unit_corner(vertex_id));
        out.position = to_clip_space(map_point(clip, out.local), uniforms);
        out.simple = 0u;
        out.general = 1u;
        return out;
    }

    quad = map_quad(quad, scale_offset(clip));
    float2 lo = quad.bounds.xy;
    float2 hi = quad.bounds.xy + quad.bounds.zw;
    bool shaped = any(quad.corner_radii != 0.0) || any(quad.border_widths != 0.0);
    bool aligned = is_aligned(quad.bounds);

    // Edges that are rounded or fall inside a pixel need the pixels just outside them as well, for
    // their partial coverage.
    if (shaped || !aligned)
    {
        lo -= 1.0;
        hi += 1.0;
    }

    out.position = to_clip_space(clamp_corner(vertex_id, lo, hi, clip.bounds), uniforms);
    out.simple = (!shaped && aligned && !rounded_clip) ? 1u : 0u;
    out.general = 0u;
    out.local = float2(0.0);
    return out;
}

// Premultiplied colour of a quad at a pixel centre, including the coverage of its outer edge.
// A port of GPUI's quad shading (crates/gpui_apple/src/shaders.metal at ed8dc1b6), done in
// premultiplied space so that a transparent fill does not darken the inner edge of a border.
static float4 shade_quad(float2 point, Quad quad)
{
    float4 background = premultiply(quad.background);

    float2 half_size = quad.bounds.zw * 0.5;
    float2 center_to_point = point - (quad.bounds.xy + half_size);

    float corner_radius = pick_corner_radius(center_to_point, quad.corner_radii);

    // Widths of the two borders nearest to the point.
    float2 border = float2(
        center_to_point.x < 0.0 ? quad.border_widths.x : quad.border_widths.z,
        center_to_point.y < 0.0 ? quad.border_widths.y : quad.border_widths.w);

    // Zero-width borders are pushed outwards so that no anti-aliasing pixels are drawn for them.
    float2 reduced_border = float2(
        border.x == 0.0 ? -antialias_threshold : border.x,
        border.y == 0.0 ? -antialias_threshold : border.y);

    // From the corner of the bounds to the point, mirrored into the bottom-right quadrant.
    float2 corner_to_point = abs(center_to_point) - half_size;

    // From the centre of the nearest corner's circle to the point, mirrored likewise.
    float2 corner_center_to_point = corner_to_point + corner_radius;

    bool is_near_rounded_corner = corner_center_to_point.x >= 0.0 && corner_center_to_point.y >= 0.0;

    // From the inner corner of the straight borders to the point.
    float2 straight_border_inner_corner_to_point = corner_to_point + reduced_border;

    bool is_beyond_inner_straight_border =
        straight_border_inner_corner_to_point.x > 0.0 || straight_border_inner_corner_to_point.y > 0.0;

    // Half a pixel inside the inner edge and the outer one: a borderless quad's edge is anti-aliased on both sides.
    bool is_within_inner_straight_border =
        straight_border_inner_corner_to_point.x < -antialias_threshold &&
        straight_border_inner_corner_to_point.y < -antialias_threshold &&
        corner_to_point.x <= -antialias_threshold && corner_to_point.y <= -antialias_threshold;

    // Well inside the fill and away from any rounded corner.
    if (is_within_inner_straight_border && !is_near_rounded_corner)
        return background;

    float outer_sdf = rounded_rect_sdf_impl(corner_center_to_point, corner_radius);

    // Approximate signed distance to the inner edge of the border: negative inside the border,
    // positive inside the fill.
    float inner_sdf;
    if (corner_center_to_point.x <= 0.0 || corner_center_to_point.y <= 0.0)
    {
        inner_sdf = -max(straight_border_inner_corner_to_point.x, straight_border_inner_corner_to_point.y);
    }
    else if (is_beyond_inner_straight_border)
    {
        inner_sdf = -1.0;
    }
    else if (reduced_border.x == reduced_border.y)
    {
        // Circular inner edge.
        inner_sdf = -(outer_sdf + reduced_border.x);
    }
    else
    {
        // Elliptical inner edge where the two borders differ in width.
        float2 ellipse_radii = max(float2(0.0), float2(corner_radius) - reduced_border);
        if (ellipse_radii.x <= 0.0 || ellipse_radii.y <= 0.0)
            inner_sdf = -max(straight_border_inner_corner_to_point.x, straight_border_inner_corner_to_point.y);
        else
            inner_sdf = quarter_ellipse_sdf(corner_center_to_point, ellipse_radii);
    }

    float4 color = background;
    float border_sdf = max(inner_sdf, outer_sdf);
    if (border_sdf < antialias_threshold)
    {
        float4 border_color = premultiply(quad.border_color);
        float4 border_over_background = border_color + background * (1.0 - border_color.a);
        color = mix(background, border_over_background, saturate(antialias_threshold - inner_sdf));
    }

    return color * saturate(antialias_threshold - outer_sdf);
}

fragment float4 quad_fragment(
    QuadVaryings in [[stage_in]],
    device const Quad *quads [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    Quad quad = quads[in.quad];
    if (in.simple != 0u)
        return premultiply(quad.background);
    float2 point = window_point(in.position, uniforms);
    float4 color;
    if (in.general != 0u)
    {
        ClipRect clip = clips[in.transform_clip];
        if (!in_box(point, clip.bounds))
            return float4(0.0);
        float4 inverse = inverse_linear(clip.transform);
        float w = antialias_width(inverse, rounded_rect_normal(in.local, quad.bounds, quad.corner_radii));
        quad.bounds /= w;
        quad.corner_radii /= w;
        quad.border_widths /= w;
        color = shade_quad(in.local / w, quad);
    }
    else
    {
        if (in.transform_clip != 0u)
            quad = map_quad(quad, scale_offset(clips[in.transform_clip]));
        color = shade_quad(point, quad);
    }

    if (in.rounded_clip != 0u)
        color *= clip_coverage(point, clips, in.rounded_clip, uniforms);
    return color;
}

// ---- Monochrome sprites ------------------------------------------------------------------------

struct SpriteVaryings
{
    float4 position [[position]];
    // Position inside the texture, in texels.
    float2 texel;
    uint sprite [[flat]];
    uint rounded_clip [[flat]];
    // Non-zero when a transform scales the sprite or moves it by a fraction of a pixel: the mask is filtered.
    uint filtered [[flat]];
    // The clip entry of a sprite drawn under a transform that is not a scale and an offset, or 0.
    uint general [[flat]];
    // The point in the sprite's own coordinates, under such a transform.
    float2 local;
};

vertex SpriteVaryings mono_sprite_vertex(
    uint vertex_id [[vertex_id]],
    uint instance_id [[instance_id]],
    device const MonoSprite *sprites [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    MonoSprite sprite = sprites[instance_id];
    uint clip_index = checked_clip(sprite.clip, uniforms);
    ClipRect clip = clips[clip_index];
    SpriteVaryings out;
    out.sprite = instance_id;
    out.rounded_clip = needs_shape(clip) ? clip_index : 0u;
    if (!is_scale_translate(clip))
    {
        float2 margin = local_margin(inverse_linear(clip.transform));
        float2 lo = sprite.bounds.xy - margin;
        float2 hi = sprite.bounds.xy + sprite.bounds.zw + margin;
        out.local = mix(lo, hi, unit_corner(vertex_id));
        out.position = to_clip_space(map_point(clip, out.local), uniforms);
        out.texel = sprite.source.xy + (out.local - sprite.bounds.xy) * (sprite.source.zw / sprite.bounds.zw);
        out.filtered = 1u;
        out.general = clip_index;
        return out;
    }

    sprite.bounds = map_rect(sprite.bounds, scale_offset(clip));
    float2 lo = sprite.bounds.xy;
    float2 hi = sprite.bounds.xy + sprite.bounds.zw;
    float2 position = clamp_corner(vertex_id, lo, hi, clip.bounds);
    out.position = to_clip_space(position, uniforms);
    out.texel = sprite.source.xy + (position - lo) * (sprite.source.zw / sprite.bounds.zw);
    out.filtered = keeps_texels(scale_offset(clip)) ? 0u : 1u;
    out.general = 0u;
    out.local = float2(0.0);
    return out;
}

// A bilinear sample of a mask at a position in texels, clamped to the centres of the source's edge
// texels so that no neighbour in the atlas is read with any weight.
static float sample_mask(texture2d<float, access::read> mask, float2 texel, float4 source)
{
    float2 lo = source.xy + 0.5;
    float2 hi = max(lo, source.xy + source.zw - 0.5);
    float2 f = clamp(texel, lo, hi) - 0.5;
    float2 base = floor(f);
    float2 t = f - base;
    uint2 limit = uint2(mask.get_width() - 1, mask.get_height() - 1);
    uint2 p0 = min(uint2(base), limit);
    uint2 p1 = min(uint2(base) + 1u, limit);
    float top = mix(mask.read(uint2(p0.x, p0.y)).r, mask.read(uint2(p1.x, p0.y)).r, t.x);
    float bottom = mix(mask.read(uint2(p0.x, p1.y)).r, mask.read(uint2(p1.x, p1.y)).r, t.x);
    return mix(top, bottom, t.y);
}

// The coverage to blend for a mask's coverage in a colour: DirectWrite's grayscale enhanced contrast, less the lighter the
// colour, and its alpha correction (dwrite_helpers.hlsl in Windows Terminal; Fuju.Typography.GlyphCorrection is the C# side).
// Zeros in the uniforms leave the coverage as it is.
static float correct_coverage(float coverage, float3 color, constant Uniforms &uniforms)
{
    float contrast = uniforms.text_contrast * saturate(3.0 - 4.0 * dot(color, float3(0.30, 0.59, 0.11)));
    float intensity = dot(color, float3(0.25, 0.5, 0.25));
    float a = coverage * (contrast + 1.0) / (coverage * contrast + 1.0);
    float4 g = uniforms.text_gamma;
    return a + a * (1.0 - a) * ((g.x * intensity + g.y) * a + (g.z * intensity + g.w));
}

// The mask is fetched without filtering: glyph sprites arrive pixel-aligned with a source the size
// of their bounds, so each pixel centre falls on exactly one texel. A direct fetch is exact there,
// cannot bleed in neighbouring atlas entries, and needs no sampler state. The fetch is clamped to
// the source rectangle for the same reason.
fragment float4 mono_sprite_fragment(
    SpriteVaryings in [[stage_in]],
    device const MonoSprite *sprites [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]],
    texture2d<float, access::read> mask [[texture(TextureIndexMask)]])
{
    MonoSprite sprite = sprites[in.sprite];
    float coverage;
    if (in.filtered != 0u)
    {
        coverage = sample_mask(mask, in.texel, sprite.source);
    }
    else
    {
        float2 first = sprite.source.xy;
        float2 last = sprite.source.xy + sprite.source.zw - 1.0;
        coverage = mask.read(uint2(clamp(floor(in.texel), first, last))).r;
    }

    float alpha = sprite.color.a * correct_coverage(coverage, sprite.color.rgb, uniforms);
    float2 point = window_point(in.position, uniforms);
    if (in.general != 0u)
    {
        ClipRect clip = clips[in.general];
        if (!in_box(point, clip.bounds))
            return float4(0.0);
        alpha *= edge_coverage(in.local, sprite.bounds, float4(0.0), inverse_linear(clip.transform));
    }
    if (in.rounded_clip != 0u)
        alpha *= clip_coverage(point, clips, in.rounded_clip, uniforms);
    return float4(sprite.color.rgb * alpha, alpha);
}

// ---- Paths -------------------------------------------------------------------------------------
//
// A path is drawn in two passes. First the renderer gives each path of the frame a rectangle of its coverage texture
// (where the path can be seen, whole pixels) in a layer of the texture and maps its triangles there on the CPU; a pass
// per layer over a 4x multisampled R8 target with an 8-bit stencil then fills each piece of each path inside its
// rectangle (the scissor): its triangles
// into the stencil, incrementing and decrementing by facing for the non-zero rule or inverting for the even-odd rule,
// with no colour written (path_coverage_vertex, path_stencil_fragment); then a quad over the rectangle where the
// stencil is not zero writes the piece's alpha blended over what the pieces before it wrote, (One,
// OneMinusSourceColor), and zeroes the stencil for the next piece (path_cover_vertex, path_cover_fragment). The pass
// resolves into its layer of the coverage texture: the mean of each pixel's four samples. The same pass fills the
// silhouette of every piece of a colour path that casts a shadow, with an alpha of 1.
//
// A colour path takes two more passes per layer (src/Fuju/Graphics/PathCoverageLayout.cs). The blur pass, single-sampled
// into an R8 array texture, blurs each silhouette along its rows (path_cover_vertex, path_blur_fragment). The colour
// pass, over a 4x multisampled RGBA8 target with the same stencil, resolved into a layer of an RGBA8 array texture,
// draws each piece of each colour path in turn: its triangles into the stencil as above, then each of its paints as a
// quad over the rectangle where the stencil is not zero (path_paint_fragment), blended (One, OneMinusSourceAlpha), the
// last zeroing the stencil; a shadow is a quad without the stencil that blurs the blurred silhouette along its columns.
// A fragment is computed once per pixel, at its centre, and written to the samples the stencil lets through.
//
// Then, in the scene's order, each path is drawn like a sprite over every pixel its bounds touch, its coverage or its
// premultiplied picture fetched texel for texel from coverage_layer at the pixel plus coverage_offset (path_vertex,
// path_fragment); the picture is multiplied by the path's alpha.

// Per-pass values of the coverage pass, mirrored by MetalRenderer.PathUniforms.
struct PathUniforms
{
    float2 target_size;   // the coverage target's size, in texels
    float alpha;          // the piece's alpha (the cover quad)
    float reserved;
};

static_assert(sizeof(PathUniforms) == 16, "PathUniforms must be 16 bytes");

static float4 coverage_clip_space(float2 position, float2 size)
{
    return float4(position / size * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
}

vertex float4 path_coverage_vertex(
    uint vertex_id [[vertex_id]],
    device const float2 *vertices [[buffer(BufferIndexPrimitives)]],
    constant PathUniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    return coverage_clip_space(vertices[vertex_id], uniforms.target_size);
}

// Writes nothing: the pipeline's colour write mask is empty, and only the stencil changes.
fragment float4 path_stencil_fragment()
{
    return float4(0.0);
}

// The whole target; the scissor rectangle keeps the quad to one path's rectangle.
vertex float4 path_cover_vertex(uint vertex_id [[vertex_id]])
{
    return float4(unit_corner(vertex_id) * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
}

fragment float4 path_cover_fragment(constant PathUniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    return float4(uniforms.alpha);
}

// What a draw of the blur and colour passes reads, mirrored by Fuju.Graphics.PathPaintUniforms, which documents it.
struct PathPaintUniforms
{
    uint kind;            // 0 solid, 1 linear gradient, 2 radial gradient, 3 shadow, 4 focal radial gradient, 5 sweep gradient, 6 image, 16 blur
    uint stop_count;
    int radius;
    int layer;
    float4 color;         // straight alpha
    float4 map0;
    float4 map1;          // the last coefficients of a radial map, then the range of t drawn
    int4 region;          // x, y, width, height
    float4 shift;         // a shadow's offset; a focal radial gradient's focal centre and radius, a sweep gradient's start and end angle; an image's wrap, nearest and straight
    float4 blur;          // sigma, the fraction of a texel the kernel is moved by; an image's rectangle of its texture
    float4 stop_offsets[4];
    float4 stop_colors[16];
};

static_assert(sizeof(PathPaintUniforms) == 432, "PathPaintUniforms must be 432 bytes");

constant uint PathPaintSolid = 0u;
constant uint PathPaintLinear = 1u;
constant uint PathPaintShadow = 3u;
constant uint PathPaintFocal = 4u;
constant uint PathPaintSweep = 5u;
constant uint PathPaintImage = 6u;

static bool path_region_contains(constant PathPaintUniforms &u, int2 p)
{
    return p.x >= u.region.x && p.x < u.region.x + u.region.z && p.y >= u.region.y && p.y < u.region.y + u.region.w;
}

// A weight of a blur's kernel before it is divided by their sum.
static float path_blur_weight(int k, float fraction, float sigma)
{
    float d = float(k) - fraction;
    return exp(d * d * (-0.5 / (sigma * sigma)));
}

// The colour of a gradient's stops at t, straight alpha.
static float4 path_stops_at(constant PathPaintUniforms &u, float t)
{
    int last = int(u.stop_count) - 1;
    if (last < 0)
        return float4(0.0);
    if (t <= u.stop_offsets[0][0])
        return u.stop_colors[0];
    if (t >= u.stop_offsets[last / 4][last % 4])
        return u.stop_colors[last];
    int i = 0;
    while (i + 1 <= last && u.stop_offsets[(i + 1) / 4][(i + 1) % 4] <= t)
        i++;
    if (i >= last)
        return u.stop_colors[last];
    float lo = u.stop_offsets[i / 4][i % 4];
    float span = u.stop_offsets[(i + 1) / 4][(i + 1) % 4] - lo;
    if (span <= 1e-6)
        return u.stop_colors[i + 1];
    return mix(u.stop_colors[i], u.stop_colors[i + 1], (t - lo) / span);
}

// The blur pass: a silhouette blurred along its rows.
fragment float4 path_blur_fragment(
    float4 position [[position]],
    constant PathPaintUniforms &u [[buffer(BufferIndexUniforms)]],
    texture2d_array<float, access::read> coverage [[texture(TextureIndexMask)]])
{
    int2 p = int2(floor(position.xy));
    float sum = 0.0, total = 0.0;
    for (int k = -u.radius; k <= u.radius; k++)
    {
        float w = path_blur_weight(k, u.blur.y, u.blur.x);
        total += w;
        int2 q = int2(p.x - k, p.y);
        if (path_region_contains(u, q) && coverage.read(uint2(q), uint(u.layer)).r > 0.0)
            sum += w;
    }

    return float4(total > 0.0 ? sum / total : 0.0);
}

// A texel index wrapped into a picture size texels wide: clamped (0), repeated (1) or mirrored (2).
static float path_image_wrap(float i, float size, int mode)
{
    if (mode == 1)
        return i - floor((i + 0.5) / size) * size;
    if (mode == 2)
    {
        float period = 2.0 * size;
        float m = i - floor((i + 0.5) / period) * period;
        return m >= size ? period - 1.0 - m : m;
    }

    return min(max(i, 0.0), size - 1.0);
}

static float4 path_image_texel(constant PathPaintUniforms &u, texture2d<float, access::read> image, float x, float y)
{
    float4 t = image.read(uint2(uint(x), uint(y)));
    return u.shift.z != 0.0 ? float4(t.rgb * t.a, t.a) : t;
}

// An image paint's fragment at a texel's centre p, premultiplied.
static float4 path_image_fragment(constant PathPaintUniforms &u, texture2d<float, access::read> image, float2 p)
{
    float2 g = float2(u.map0.x * p.x + u.map0.z * p.y + u.map1.x, u.map0.y * p.x + u.map0.w * p.y + u.map1.y);
    int wrap = int(u.shift.x);
    int wrap_x = wrap & 3;
    int wrap_y = (wrap >> 2) & 3;
    float2 origin = u.blur.xy;
    float2 size = u.blur.zw;
    float4 result;
    if (u.shift.y != 0.0)
    {
        result = path_image_texel(u, image, origin.x + path_image_wrap(floor(g.x), size.x, wrap_x),
            origin.y + path_image_wrap(floor(g.y), size.y, wrap_y));
    }
    else
    {
        float2 f = g - 0.5;
        float2 f0 = floor(f);
        float2 t = f - f0;
        float xa = origin.x + path_image_wrap(f0.x, size.x, wrap_x);
        float xb = origin.x + path_image_wrap(f0.x + 1.0, size.x, wrap_x);
        float ya = origin.y + path_image_wrap(f0.y, size.y, wrap_y);
        float yb = origin.y + path_image_wrap(f0.y + 1.0, size.y, wrap_y);
        float4 top = mix(path_image_texel(u, image, xa, ya), path_image_texel(u, image, xb, ya), t.x);
        float4 bottom = mix(path_image_texel(u, image, xa, yb), path_image_texel(u, image, xb, yb), t.x);
        result = mix(top, bottom, t.y);
    }

    return result * u.color.a;
}

// A paint or a shadow of the colour pass, premultiplied.
fragment float4 path_paint_fragment(
    float4 position [[position]],
    constant PathPaintUniforms &u [[buffer(BufferIndexUniforms)]],
    texture2d_array<float, access::read> blurred [[texture(TextureIndexMask)]],
    texture2d<float, access::read> image [[texture(TextureIndexBackdrop)]])
{
    if (u.kind == PathPaintImage)
        return path_image_fragment(u, image, position.xy);

    if (u.kind == PathPaintShadow)
    {
        int2 p = int2(floor(position.xy)) + int2(u.shift.xy);
        float sum = 0.0, total = 0.0;
        for (int k = -u.radius; k <= u.radius; k++)
        {
            float w = path_blur_weight(k, u.blur.y, u.blur.x);
            total += w;
            int2 q = int2(p.x, p.y - k);
            if (path_region_contains(u, q))
                sum += w * blurred.read(uint2(q), uint(u.layer)).r;
        }

        float a = total > 0.0 ? sum / total : 0.0;
        if (a <= 1e-4)
            discard_fragment();
        a = min(a, 1.0) * u.color.a;
        return float4(u.color.rgb * a, a);
    }

    float4 c = u.color;
    if (u.kind != PathPaintSolid)
    {
        float2 p = position.xy;
        float t;
        if (u.kind == PathPaintLinear)
        {
            t = u.map0.x * p.x + u.map0.y * p.y + u.map0.z;
        }
        else
        {
            float2 g = float2(u.map0.x * p.x + u.map0.z * p.y + u.map1.x, u.map0.y * p.x + u.map0.w * p.y + u.map1.y);
            if (u.kind == PathPaintFocal)
            {
                // The largest t whose circle, centred at f (1 - t) with radius fr + t (1 - fr), passes through g.
                float2 f = u.shift.xy;
                float fr = u.shift.z;
                float2 d = g - f;
                float2 cd = -f;
                float dr = 1.0 - fr;
                float qa = dot(cd, cd) - dr * dr;
                float qb = -2.0 * (dot(d, cd) + fr * dr);
                float qc = dot(d, d) - fr * fr;
                bool painted = true;
                t = 0.0;
                if (abs(qa) < 1e-6)
                {
                    if (abs(qb) < 1e-6)
                        painted = false;
                    else
                        t = -qc / qb;
                }
                else
                {
                    float disc = qb * qb - 4.0 * qa * qc;
                    if (disc < 0.0)
                    {
                        painted = false;
                    }
                    else
                    {
                        float root = sqrt(disc);
                        float t1 = (-qb + root) / (2.0 * qa);
                        float t2 = (-qb - root) / (2.0 * qa);
                        float hi = max(t1, t2);
                        float lo = min(t1, t2);
                        if (fr + hi * dr >= 0.0)
                            t = hi;
                        else if (fr + lo * dr >= 0.0)
                            t = lo;
                        else
                            painted = false;
                    }
                }

                if (!painted)
                    discard_fragment();
            }
            else if (u.kind == PathPaintSweep)
            {
                float theta = atan2(g.y, g.x);
                if (theta < 0.0)
                    theta += 6.28318531;
                t = (theta - u.shift.x) / (u.shift.y - u.shift.x);
            }
            else
            {
                t = length(g);
            }
        }

        if (t < u.map1.z || t >= u.map1.w)
            discard_fragment();
        float4 stop = path_stops_at(u, t);
        c = float4(stop.rgb, stop.a * c.a);
    }

    return float4(c.rgb * c.a, c.a);
}

struct PathVaryings
{
    float4 position [[position]];
    // The coverage texel of this position.
    float2 texel;
    uint path [[flat]];
    uint rounded_clip [[flat]];
};

vertex PathVaryings path_vertex(
    uint vertex_id [[vertex_id]],
    uint instance_id [[instance_id]],
    device const PathFill *paths [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    PathFill path = paths[instance_id];
    uint clip_index = checked_clip(path.clip, uniforms);
    ClipRect clip = clips[clip_index];
    float4 bounds = is_scale_translate(clip) ? map_rect(path.bounds, scale_offset(clip)) : map_bounds(clip, path.bounds);

    // Every pixel the bounds touch: a sample of a pixel whose centre lies outside them may still be inside a triangle.
    float2 lo = floor(bounds.xy);
    float2 hi = ceil(bounds.xy + bounds.zw);
    float2 position = clamp_corner(vertex_id, lo, hi, clip.bounds);

    PathVaryings out;
    out.position = to_clip_space(position, uniforms);
    out.texel = position + path.coverage_offset;
    out.path = instance_id;
    out.rounded_clip = needs_shape(clip) ? clip_index : 0u;
    return out;
}

fragment float4 path_fragment(
    PathVaryings in [[stage_in]],
    device const PathFill *paths [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]],
    texture2d_array<float, access::read> coverage [[texture(TextureIndexMask)]],
    texture2d_array<float, access::read> pictures [[texture(TextureIndexPathColor)]])
{
    PathFill path = paths[in.path];
    float alpha = path.color.a;
    if (in.rounded_clip != 0u)
        alpha *= clip_coverage(window_point(in.position, uniforms), clips, in.rounded_clip, uniforms);
    if (path.is_color != 0u)
    {
        float2 last = float2(pictures.get_width() - 1, pictures.get_height() - 1);
        uint layer = min(path.coverage_layer, pictures.get_array_size() - 1);
        return pictures.read(uint2(clamp(floor(in.texel), float2(0.0), last)), layer) * alpha;
    }

    float2 last = float2(coverage.get_width() - 1, coverage.get_height() - 1);
    uint layer = min(path.coverage_layer, coverage.get_array_size() - 1);
    alpha *= coverage.read(uint2(clamp(floor(in.texel), float2(0.0), last)), layer).r;
    return float4(path.color.rgb * alpha, alpha);
}

// ---- Shadows -----------------------------------------------------------------------------------
//
// The coverage of a rounded rectangle blurred by a Gaussian of standard deviation sigma, at a point:
// the integral over the shape of the 2-D Gaussian centred on the point. The Gaussian is separable, so
// for each row y of the shape, whose horizontal extent [x0(y), x1(y)] is known exactly, the integral
// along x is closed-form: (erf((x1 - p.x) k) - erf((x0 - p.x) k)) / 2 with k = 1 / (sigma sqrt 2).
// Along y, rows where the extent is constant (between the corner arcs) integrate in closed form too;
// each corner band is split into six parts, each weighted by its exact Gaussian mass in y and using the
// extent at its middle row. Only the part of a band within three standard deviations of the point is
// integrated (what is left out weighs less than 0.14 % per side), so the result stays smooth for any
// ratio of radius to blur. The corner radii used for a point are those of its half of the shape (left
// or right), as for the sharp distance. Against a dense numerical integral the error is below 1 %.

// erf, Abramowitz and Stegun 7.1.26: absolute error below 1.5e-7.
static float erf_approx(float x)
{
    float a = abs(x);
    float t = 1.0 / (1.0 + 0.3275911 * a);
    float poly = ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t;
    float y = 1.0 - poly * exp(-a * a);
    return x < 0.0 ? -y : y;
}

// Horizontal Gaussian mass of [x0, x1] around px, with k = 1 / (sigma sqrt 2).
static float row_coverage(float x0, float x1, float px, float k)
{
    if (x1 <= x0)
        return 0.0;
    return 0.5 * (erf_approx((x1 - px) * k) - erf_approx((x0 - px) * k));
}

// The coverage of one corner band [band_lo, band_hi] of rows, whose corner circle (radius r) has its
// centre on row `centre_y`, for a shape spanning [x0, x1] where the band is straight. The rows are split
// at equal steps of the angle around the corner circle (row = centre -+ r cos(angle)), which puts more
// parts where the arc is steep, near the shape's edge: six parts keep the error below 1/255 for any
// ratio of radius to blur.
static float band_coverage(float2 p, float band_lo, float band_hi, float centre_y, float r, float x0, float x1, float sigma, float k)
{
    float lo = max(band_lo, p.y - 3.0 * sigma);
    float hi = min(band_hi, p.y + 3.0 * sigma);
    if (hi <= lo || r <= 0.0)
        return 0.0;

    float side = band_lo < centre_y ? -1.0 : 1.0;
    float angle_lo = acos(min(1.0, abs(lo - centre_y) / r));
    float angle_hi = acos(min(1.0, abs(hi - centre_y) / r));
    float step_angle = (angle_hi - angle_lo) / 6.0;
    float previous_y = lo;
    float previous = erf_approx((lo - p.y) * k);
    float total = 0.0;
    for (int i = 1; i <= 6; i++)
    {
        float y = i == 6 ? hi : centre_y + side * r * cos(angle_lo + step_angle * float(i));
        float next = erf_approx((y - p.y) * k);
        float dy = abs(0.5 * (previous_y + y) - centre_y);
        float inset = r - sqrt(max(0.0, r * r - dy * dy));
        total += 0.5 * abs(next - previous) * row_coverage(x0 + inset, x1 - inset, p.x, k);
        previous = next;
        previous_y = y;
    }

    return total;
}

static float blurred_rounded_rect(float2 p, float4 rect, float4 radii, float sigma)
{
    float x0 = rect.x;
    float y0 = rect.y;
    float x1 = rect.x + rect.z;
    float y1 = rect.y + rect.w;
    if (rect.z <= 0.0 || rect.w <= 0.0)
        return 0.0;

    float k = 1.0 / (sigma * 1.41421356);
    bool left = p.x < x0 + rect.z * 0.5;
    float limit = 0.5 * min(rect.z, rect.w);
    float r_top = min(left ? radii.x : radii.y, limit);
    float r_bottom = min(left ? radii.w : radii.z, limit);

    float middle = row_coverage(x0, x1, p.x, k) *
        0.5 * (erf_approx((y1 - r_bottom - p.y) * k) - erf_approx((y0 + r_top - p.y) * k));
    float top = band_coverage(p, y0, y0 + r_top, y0 + r_top, r_top, x0, x1, sigma, k);
    float bottom = band_coverage(p, y1 - r_bottom, y1, y1 - r_bottom, r_bottom, x0, x1, sigma, k);
    return saturate(middle + top + bottom);
}

struct ShadowVaryings
{
    float4 position [[position]];
    uint shadow [[flat]];
    uint rounded_clip [[flat]];
    uint transform_clip [[flat]];
    uint general [[flat]];
    float2 local;
};

vertex ShadowVaryings shadow_vertex(
    uint vertex_id [[vertex_id]],
    uint instance_id [[instance_id]],
    device const Shadow *shadows [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    Shadow shadow = shadows[instance_id];
    uint clip_index = checked_clip(shadow.clip, uniforms);
    ClipRect clip = clips[clip_index];
    bool general = !is_scale_translate(clip);
    if (!general)
        shadow = map_shadow(shadow, scale_offset(clip));

    // A drop shadow reaches three standard deviations past its shape; an inset one stays in its box. The margin is one
    // target pixel: in the shadow's own coordinates under a transform that is not a scale and an offset.
    float2 margin = general ? local_margin(inverse_linear(clip.transform)) : float2(1.0);
    float2 lo;
    float2 hi;
    if (shadow.inset != 0u)
    {
        lo = shadow.bounds.xy - margin;
        hi = shadow.bounds.xy + shadow.bounds.zw + margin;
    }
    else
    {
        float2 reach = 3.0 * shadow.sigma + margin;
        lo = shadow.shape_bounds.xy - reach;
        hi = shadow.shape_bounds.xy + shadow.shape_bounds.zw + reach;
    }

    ShadowVaryings out;
    out.shadow = instance_id;
    out.rounded_clip = needs_shape(clip) ? clip_index : 0u;
    out.transform_clip = transform_clip(clip_index, clip);
    if (general)
    {
        out.local = mix(lo, hi, unit_corner(vertex_id));
        out.position = to_clip_space(map_point(clip, out.local), uniforms);
        out.general = 1u;
        return out;
    }

    out.position = to_clip_space(clamp_corner(vertex_id, lo, hi, clip.bounds), uniforms);
    out.general = 0u;
    out.local = float2(0.0);
    return out;
}

fragment float4 shadow_fragment(
    ShadowVaryings in [[stage_in]],
    device const Shadow *shadows [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    Shadow shadow = shadows[in.shadow];
    float2 window = window_point(in.position, uniforms);
    float2 point = window;
    if (in.general != 0u)
    {
        ClipRect clip = clips[in.transform_clip];
        if (!in_box(window, clip.bounds))
            return float4(0.0);
        float w = antialias_width(inverse_linear(clip.transform), rounded_rect_normal(in.local, shadow.bounds, shadow.corner_radii));
        shadow.bounds /= w;
        shadow.corner_radii /= w;
        shadow.shape_bounds /= w;
        shadow.shape_radii /= w;
        shadow.sigma /= w;
        point = in.local / w;
    }
    else if (in.transform_clip != 0u)
    {
        shadow = map_shadow(shadow, scale_offset(clips[in.transform_clip]));
    }

    float box = saturate(antialias_threshold - rounded_rect_sdf(point, shadow.bounds, shadow.corner_radii));
    float shape = shadow.sigma > 0.0
        ? blurred_rounded_rect(point, shadow.shape_bounds, shadow.shape_radii, shadow.sigma)
        : (shadow.shape_bounds.z > 0.0 && shadow.shape_bounds.w > 0.0
            ? saturate(antialias_threshold - rounded_rect_sdf(point, shadow.shape_bounds, shadow.shape_radii))
            : 0.0);

    // A drop shadow is cut out where its box is; an inset shadow is the box minus the shape.
    float alpha = shadow.inset != 0u ? (1.0 - shape) * box : shape * (1.0 - box);
    alpha *= shadow.color.a;
    if (in.rounded_clip != 0u)
        alpha *= clip_coverage(window, clips, in.rounded_clip, uniforms);
    return float4(shadow.color.rgb * alpha, alpha);
}

// ---- Underlines --------------------------------------------------------------------------------

struct UnderlineVaryings
{
    float4 position [[position]];
    uint underline [[flat]];
    uint rounded_clip [[flat]];
    uint transform_clip [[flat]];
    uint general [[flat]];
    float2 local;
};

vertex UnderlineVaryings underline_vertex(
    uint vertex_id [[vertex_id]],
    uint instance_id [[instance_id]],
    device const Underline *underlines [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    Underline underline = underlines[instance_id];
    uint clip_index = checked_clip(underline.clip, uniforms);
    ClipRect clip = clips[clip_index];
    UnderlineVaryings out;
    out.underline = instance_id;
    out.rounded_clip = needs_shape(clip) ? clip_index : 0u;
    out.transform_clip = transform_clip(clip_index, clip);
    if (!is_scale_translate(clip))
    {
        float2 margin = local_margin(inverse_linear(clip.transform));
        float2 lo = underline.bounds.xy - margin;
        float2 hi = underline.bounds.xy + underline.bounds.zw + margin;
        out.local = mix(lo, hi, unit_corner(vertex_id));
        out.position = to_clip_space(map_point(clip, out.local), uniforms);
        out.general = 1u;
        return out;
    }

    underline = map_underline(underline, scale_offset(clip));
    float2 lo = underline.bounds.xy;
    float2 hi = underline.bounds.xy + underline.bounds.zw;
    // Edges inside a pixel need the pixels just outside them as well, for their partial coverage.
    if (!is_aligned(underline.bounds))
    {
        lo -= 1.0;
        hi += 1.0;
    }

    out.position = to_clip_space(clamp_corner(vertex_id, lo, hi, clip.bounds), uniforms);
    out.general = 0u;
    out.local = float2(0.0);
    return out;
}

// A line is cut at its bounds with anti-aliasing; a straight one fills them. A wavy line is the stroked sine
// y = centre + amplitude sin(2 pi (x - bounds.x) / wavelength); the distance to the curve is
// approximated by the vertical distance divided by the length of the gradient, sqrt(1 + y'^2), which is
// exact at the crests and on the axis and within a few percent between.
fragment float4 underline_fragment(
    UnderlineVaryings in [[stage_in]],
    device const Underline *underlines [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    Underline underline = underlines[in.underline];
    float2 window = window_point(in.position, uniforms);
    float2 point = window;
    float alpha = underline.color.a;
    if (in.general != 0u)
    {
        // Shaded in its own coordinates, in units of one target pixel across it.
        ClipRect clip = clips[in.transform_clip];
        if (!in_box(window, clip.bounds))
            return float4(0.0);
        float w = antialias_width(inverse_linear(clip.transform), rounded_rect_normal(in.local, underline.bounds, float4(0.0)));
        underline.bounds /= w;
        underline.thickness /= w;
        underline.amplitude /= w;
        underline.wavelength /= w;
        point = in.local / w;
    }
    else if (in.transform_clip != 0u)
    {
        underline = map_underline(underline, scale_offset(clips[in.transform_clip]));
    }

    alpha *= saturate(antialias_threshold - rounded_rect_sdf(point, underline.bounds, float4(0.0)));

    if (underline.wavy != 0u)
    {
        float frequency = 6.28318531 / underline.wavelength;
        float phase = (point.x - underline.bounds.x) * frequency;
        float centre = underline.bounds.y + underline.bounds.w * 0.5;
        float curve = centre + underline.amplitude * sin(phase);
        float slope = underline.amplitude * frequency * cos(phase);
        float distance = abs(point.y - curve) / sqrt(1.0 + slope * slope);
        alpha *= saturate(underline.thickness * 0.5 + antialias_threshold - distance);
    }

    if (in.rounded_clip != 0u)
        alpha *= clip_coverage(window, clips, in.rounded_clip, uniforms);
    return float4(underline.color.rgb * alpha, alpha);
}

// ---- Colour sprites ----------------------------------------------------------------------------

struct PolySpriteVaryings
{
    float4 position [[position]];
    float2 texel;
    uint sprite [[flat]];
    uint rounded_clip [[flat]];
    uint transform_clip [[flat]];
    uint general [[flat]];
    float2 local;
};

vertex PolySpriteVaryings poly_sprite_vertex(
    uint vertex_id [[vertex_id]],
    uint instance_id [[instance_id]],
    device const PolySprite *poly_sprites [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    PolySprite sprite = poly_sprites[instance_id];
    uint clip_index = checked_clip(sprite.clip, uniforms);
    ClipRect clip = clips[clip_index];
    PolySpriteVaryings out;
    out.sprite = instance_id;
    out.rounded_clip = needs_shape(clip) ? clip_index : 0u;
    out.transform_clip = transform_clip(clip_index, clip);
    if (!is_scale_translate(clip))
    {
        float2 margin = local_margin(inverse_linear(clip.transform));
        float2 lo = sprite.bounds.xy - margin;
        float2 hi = sprite.bounds.xy + sprite.bounds.zw + margin;
        out.local = mix(lo, hi, unit_corner(vertex_id));
        out.position = to_clip_space(map_point(clip, out.local), uniforms);
        out.texel = sprite_texel(out.local, sprite.bounds, sprite.source, sprite.orientation);
        out.general = 1u;
        return out;
    }

    sprite = map_poly_sprite(sprite, scale_offset(clip));
    float2 lo = sprite.bounds.xy;
    float2 hi = sprite.bounds.xy + sprite.bounds.zw;
    // Edges inside a pixel need the pixels just outside them as well, for their partial coverage.
    if (!is_aligned(sprite.bounds))
    {
        lo -= 1.0;
        hi += 1.0;
    }

    float2 position = clamp_corner(vertex_id, lo, hi, clip.bounds);
    out.position = to_clip_space(position, uniforms);
    out.texel = sprite_texel(position, sprite.bounds, sprite.source, sprite.orientation);
    out.general = 0u;
    out.local = float2(0.0);
    return out;
}

// Bilinear (trilinear where the texture has mipmaps) sampling of premultiplied texels, with the
// sample position clamped to the centres of the source's edge texels so that no neighbour in an atlas
// is ever read; or the nearest texel, fetched directly.
fragment float4 poly_sprite_fragment(
    PolySpriteVaryings in [[stage_in]],
    device const PolySprite *poly_sprites [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]],
    texture2d<float> image [[texture(TextureIndexMask)]])
{
    constexpr sampler linear_sampler(coord::normalized, address::clamp_to_edge, filter::linear, mip_filter::linear);

    PolySprite sprite = poly_sprites[in.sprite];
    if (in.transform_clip != 0u && in.general == 0u)
        sprite = map_poly_sprite(sprite, scale_offset(clips[in.transform_clip]));
    float2 size = float2(image.get_width(), image.get_height());
    float4 texel;
    if (sprite.nearest != 0u)
    {
        float2 first = sprite.source.xy;
        float2 last = sprite.source.xy + sprite.source.zw - 1.0;
        texel = image.read(uint2(clamp(floor(in.texel), first, last)));
    }
    else
    {
        float2 lo = sprite.source.xy + 0.5;
        float2 hi = max(lo, sprite.source.xy + sprite.source.zw - 0.5);
        texel = image.sample(linear_sampler, clamp(in.texel, lo, hi) / size);
    }

    texel = sprite_alpha(texel, sprite.alpha);
    float2 point = window_point(in.position, uniforms);
    float coverage = sprite.tint.a;
    if (in.general != 0u)
    {
        ClipRect clip = clips[in.transform_clip];
        if (!in_box(point, clip.bounds))
            return float4(0.0);
        coverage *= edge_coverage(in.local, sprite.bounds, sprite.corner_radii, inverse_linear(clip.transform));
    }
    else if (any(sprite.corner_radii != 0.0) || !is_aligned(sprite.bounds))
    {
        coverage *= saturate(antialias_threshold - rounded_rect_sdf(point, sprite.bounds, sprite.corner_radii));
    }
    if (in.rounded_clip != 0u)
        coverage *= clip_coverage(point, clips, in.rounded_clip, uniforms);
    return float4(texel.rgb * sprite.tint.rgb, texel.a) * coverage;
}

// ---- Layer composites --------------------------------------------------------------------------

struct CompositeVaryings
{
    float4 position [[position]];
    uint composite [[flat]];
    uint rounded_clip [[flat]];
};

vertex CompositeVaryings composite_vertex(
    uint vertex_id [[vertex_id]],
    uint instance_id [[instance_id]],
    device const LayerComposite *composites [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]])
{
    LayerComposite composite = composites[instance_id];
    uint clip_index = checked_clip(composite.clip, uniforms);
    ClipRect clip = clips[clip_index];

    float2 lo = composite.bounds.xy;
    float2 hi = composite.bounds.xy + composite.bounds.zw;
    if ((composite.flags & 1u) != 0u)
    {
        lo -= 1.0;
        hi += 1.0;
    }
    if ((composite.flags & 8u) != 0u)
    {
        lo = floor(lo);
        hi = ceil(hi);
    }

    CompositeVaryings out;
    out.position = to_clip_space(clamp_corner(vertex_id, lo, hi, clip.bounds), uniforms);
    out.composite = instance_id;
    out.rounded_clip = needs_shape(clip) ? clip_index : 0u;
    return out;
}

// (content + backdrop (1 - content.a)) opacity coverage, premultiplied. The content is fetched texel
// for texel: the layer's texture lies on the target's pixel grid. The blurred backdrop is sampled
// bilinearly, which also upsamples it when it was blurred at a reduced size.
fragment float4 composite_fragment(
    CompositeVaryings in [[stage_in]],
    device const LayerComposite *composites [[buffer(BufferIndexPrimitives)]],
    device const ClipRect *clips [[buffer(BufferIndexClips)]],
    constant Uniforms &uniforms [[buffer(BufferIndexUniforms)]],
    constant CompositeUniforms &layer [[buffer(BufferIndexComposite)]],
    texture2d<float, access::read> content [[texture(TextureIndexMask)]],
    texture2d<float> backdrop [[texture(TextureIndexBackdrop)]],
    texture2d_array<float, access::read> path_coverage [[texture(TextureIndexPathColor)]])
{
    constexpr sampler linear_sampler(coord::normalized, address::clamp_to_edge, filter::linear);

    LayerComposite composite = composites[in.composite];
    float2 point = window_point(in.position, uniforms);

    float4 color = float4(0.0);
    float2 local = point - layer.content_rect.xy;
    if (all(local >= 0.0) && all(local < layer.content_rect.zw))
        color = content.read(uint2(local));

    if ((composite.flags & 2u) != 0u)
    {
        float2 texel = (point - layer.backdrop_rect.xy) / layer.backdrop_rect.z;
        float4 blurred = backdrop.sample(linear_sampler, texel / layer.backdrop_size);
        color += blurred * (1.0 - color.a);
    }

    float coverage = composite.opacity;
    if ((composite.flags & 8u) != 0u)
    {
        float2 last = float2(path_coverage.get_width() - 1, path_coverage.get_height() - 1);
        uint slice = min(layer.mask_layer, path_coverage.get_array_size() - 1);
        coverage *= path_coverage.read(uint2(clamp(floor(point + layer.mask_offset), float2(0.0), last)), slice).r;
    }
    if ((composite.flags & 1u) != 0u)
        coverage *= saturate(antialias_threshold - rounded_rect_sdf(point, composite.bounds, composite.corner_radii));
    if (in.rounded_clip != 0u)
        coverage *= clip_coverage(point, clips, in.rounded_clip, uniforms);
    return color * coverage;
}

// ---- Blur, downsampling and copies ---------------------------------------------------------------
//
// These passes draw one triangle strip over their whole target, without blending. Each destination
// pixel centre p reads the source around p * source_scale + source_offset, in source texels.

struct FullscreenVaryings
{
    float4 position [[position]];
};

vertex FullscreenVaryings fullscreen_vertex(uint vertex_id [[vertex_id]])
{
    float2 corner = unit_corner(vertex_id);
    FullscreenVaryings out;
    out.position = float4(corner * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
    return out;
}

// One pass of a separable Gaussian. Taps after the centre each stand for two neighbouring texels:
// their offset lies between the two, weighted so that one bilinear fetch returns the weighted sum.
fragment float4 blur_fragment(
    FullscreenVaryings in [[stage_in]],
    constant BlurUniforms &blur [[buffer(BufferIndexUniforms)]],
    texture2d<float> source [[texture(TextureIndexMask)]])
{
    constexpr sampler linear_sampler(coord::normalized, address::clamp_to_edge, filter::linear);

    float2 centre = in.position.xy * blur.source_scale + blur.source_offset;
    float4 sum = source.sample(linear_sampler, centre * blur.inverse_source_size) * blur.taps[0].y;
    for (uint i = 1; i < blur.tap_count; i++)
    {
        float2 offset = blur.direction * blur.taps[i].x;
        sum += (source.sample(linear_sampler, (centre + offset) * blur.inverse_source_size) +
                source.sample(linear_sampler, (centre - offset) * blur.inverse_source_size)) * blur.taps[i].y;
    }

    return sum;
}

// One premultiplied colour, without blending: clears the damaged rectangles of a kept frame (the pass's scissor
// rectangle confines it), where a render pass's clear would clear the whole target.
fragment float4 fill_fragment(
    FullscreenVaryings in [[stage_in]],
    constant float4 &color [[buffer(BufferIndexComposite)]])
{
    return color;
}

// The mean of the factor x factor source texels under a destination pixel, where factor is
// source_scale (a power of two, or one for a plain copy): tap_count bilinear fetches per axis, each on
// the corner shared by four texels.
fragment float4 downsample_fragment(
    FullscreenVaryings in [[stage_in]],
    constant BlurUniforms &blur [[buffer(BufferIndexUniforms)]],
    texture2d<float> source [[texture(TextureIndexMask)]])
{
    constexpr sampler linear_sampler(coord::normalized, address::clamp_to_edge, filter::linear);

    float2 centre = in.position.xy * blur.source_scale + blur.source_offset;
    uint taps = max(blur.tap_count, 1u);
    if (taps == 1u && blur.source_scale.x == 1.0)
        return source.sample(linear_sampler, centre * blur.inverse_source_size);

    float4 sum = float4(0.0);
    float first = 1.0 - float(taps);
    for (uint j = 0; j < taps; j++)
    {
        for (uint i = 0; i < taps; i++)
        {
            float2 offset = float2(first + 2.0 * float(i), first + 2.0 * float(j));
            sum += source.sample(linear_sampler, (centre + offset) * blur.inverse_source_size);
        }
    }

    return sum / float(taps * taps);
}

// A YUY2 pixel's Y'CbCr: its pair's texel (Y'0, Cb, Y'1, Cr) in `pairs`, one texel to two pixels; the pixel's own luma,
// and its pair's chroma for the pair's first pixel, halfway to the next pair's (the last pair's own at the right edge)
// for its second, where 4:2:2 chroma is sited. Fetched, not filtered, so that no luma is mixed with its neighbour's.
static float3 yuy2_sample(texture2d<float> pairs, float2 pixel)
{
    int2 p = int2(floor(pixel));
    int pair = p.x / 2;
    int last = int(pairs.get_width()) - 1;
    float4 here = pairs.read(uint2(pair, p.y));
    float4 next = pairs.read(uint2(min(pair + 1, last), p.y));
    bool second = (p.x & 1) == 1;
    return second ? float3(here.b, (here.ga + next.ga) * 0.5) : float3(here.r, here.ga);
}

// A video frame's samples to RGB, one pass per frame into the video texture (MetalRenderer.EncodeVideoConversions),
// with taps[0..2] the rows of the 3 x 4 matrix that takes (Y', Cb, Cr, 1) to R, G and B (VideoColorimetry.ToRgbMatrix)
// and tap_count the frame's VideoPixelFormat. NV12: `luma` is the luma plane and `chroma` the half-size Cb Cr plane,
// both sampled at the destination pixel's position, so the chroma is filtered bilinearly up to the full size. YUY2:
// `luma` holds the pairs (yuy2_sample).
fragment float4 yuv_fragment(
    FullscreenVaryings in [[stage_in]],
    constant BlurUniforms &blur [[buffer(BufferIndexUniforms)]],
    texture2d<float> luma [[texture(TextureIndexMask)]],
    texture2d<float> chroma [[texture(TextureIndexBackdrop)]])
{
    constexpr sampler linear_sampler(coord::normalized, address::clamp_to_edge, filter::linear);

    float4 ycbcr;
    if (blur.tap_count == 1u)
    {
        ycbcr = float4(yuy2_sample(luma, in.position.xy), 1.0);
    }
    else
    {
        float2 position = in.position.xy * blur.inverse_source_size;
        ycbcr = float4(luma.sample(linear_sampler, position).r, chroma.sample(linear_sampler, position).rg, 1.0);
    }
    float3 rgb = float3(dot(blur.taps[0], ycbcr), dot(blur.taps[1], ycbcr), dot(blur.taps[2], ycbcr));
    return float4(clamp(rgb, float3(0.0), float3(1.0)), 1.0);
}
