// Data access for Fuju.wgsl through data textures, for devices whose vertex stage cannot read storage buffers (GL ES
// 3.0, where wgpu's GL back end has no vertex storage blocks). The bytes of each array are those of the storage
// layout, uploaded into an RGBA32Uint texture of texels_per_row columns: element i of a struct of n 16-byte rows
// occupies texels i * n to i * n + n - 1, counted row by row. Floats are reinterpreted with bitcast, so the values are
// exact; rows that mix u32 and f32 members are split
// per component. The WebGL 2 renderer packs its data the same way, in rows of a different width.

@group(0) @binding(1) var quad_texels: texture_2d<u32>;
@group(0) @binding(2) var sprite_texels: texture_2d<u32>;
@group(0) @binding(3) var clip_texels: texture_2d<u32>;
@group(0) @binding(4) var shadow_texels: texture_2d<u32>;
@group(0) @binding(5) var underline_texels: texture_2d<u32>;
@group(0) @binding(6) var poly_sprite_texels: texture_2d<u32>;
@group(0) @binding(7) var composite_texels: texture_2d<u32>;
@group(0) @binding(10) var path_texels: texture_2d<u32>;

// Mirrored by WgpuRenderer.TexelsPerRow; 2048 is the smallest maximum texture size GL ES 3.0 allows.
const texels_per_row: u32 = 2048u;

fn fetch_texel(data: texture_2d<u32>, index: u32) -> vec4<u32> {
    return textureLoad(data, vec2<i32>(i32(index % texels_per_row), i32(index / texels_per_row)), 0);
}

fn load_quad(index: u32) -> Quad {
    let base = index * 6u;
    let header = fetch_texel(quad_texels, base);
    var quad: Quad;
    quad.order = header.x;
    quad.clip = header.y;
    quad.reserved0 = header.z;
    quad.reserved1 = header.w;
    quad.bounds = bitcast<vec4<f32>>(fetch_texel(quad_texels, base + 1u));
    quad.background = bitcast<vec4<f32>>(fetch_texel(quad_texels, base + 2u));
    quad.border_color = bitcast<vec4<f32>>(fetch_texel(quad_texels, base + 3u));
    quad.corner_radii = bitcast<vec4<f32>>(fetch_texel(quad_texels, base + 4u));
    quad.border_widths = bitcast<vec4<f32>>(fetch_texel(quad_texels, base + 5u));
    return quad;
}

fn load_sprite(index: u32) -> MonoSprite {
    let base = index * 4u;
    let header = fetch_texel(sprite_texels, base);
    var sprite: MonoSprite;
    sprite.order = header.x;
    sprite.clip = header.y;
    sprite.texture_id = header.z;
    sprite.reserved0 = header.w;
    sprite.bounds = bitcast<vec4<f32>>(fetch_texel(sprite_texels, base + 1u));
    sprite.color = bitcast<vec4<f32>>(fetch_texel(sprite_texels, base + 2u));
    sprite.source = bitcast<vec4<f32>>(fetch_texel(sprite_texels, base + 3u));
    return sprite;
}

fn load_clip(index: u32) -> ClipRect {
    let base = index * 8u;
    let last = fetch_texel(clip_texels, base + 7u);
    var clip: ClipRect;
    clip.bounds = bitcast<vec4<f32>>(fetch_texel(clip_texels, base));
    clip.corner_radii = bitcast<vec4<f32>>(fetch_texel(clip_texels, base + 1u));
    clip.transform = bitcast<vec4<f32>>(fetch_texel(clip_texels, base + 2u));
    clip.transform_offset = bitcast<vec4<f32>>(fetch_texel(clip_texels, base + 3u));
    clip.shape = bitcast<vec4<f32>>(fetch_texel(clip_texels, base + 4u));
    clip.frame = bitcast<vec4<f32>>(fetch_texel(clip_texels, base + 5u));
    clip.frame_offset = bitcast<vec4<f32>>(fetch_texel(clip_texels, base + 6u));
    clip.outer = last.x;
    clip.reserved0 = last.y;
    clip.reserved1 = last.z;
    clip.reserved2 = last.w;
    return clip;
}

fn load_shadow(index: u32) -> Shadow {
    let base = index * 7u;
    let header = fetch_texel(shadow_texels, base);
    let last = fetch_texel(shadow_texels, base + 6u);
    var shadow: Shadow;
    shadow.order = header.x;
    shadow.clip = header.y;
    shadow.layer = header.z;
    shadow.inset = header.w;
    shadow.bounds = bitcast<vec4<f32>>(fetch_texel(shadow_texels, base + 1u));
    shadow.corner_radii = bitcast<vec4<f32>>(fetch_texel(shadow_texels, base + 2u));
    shadow.shape_bounds = bitcast<vec4<f32>>(fetch_texel(shadow_texels, base + 3u));
    shadow.shape_radii = bitcast<vec4<f32>>(fetch_texel(shadow_texels, base + 4u));
    shadow.color = bitcast<vec4<f32>>(fetch_texel(shadow_texels, base + 5u));
    shadow.sigma = bitcast<f32>(last.x);
    shadow.reserved0 = bitcast<f32>(last.y);
    shadow.reserved1 = bitcast<f32>(last.z);
    shadow.reserved2 = bitcast<f32>(last.w);
    return shadow;
}

fn load_underline(index: u32) -> Underline {
    let base = index * 4u;
    let header = fetch_texel(underline_texels, base);
    let last = bitcast<vec4<f32>>(fetch_texel(underline_texels, base + 3u));
    var underline: Underline;
    underline.order = header.x;
    underline.clip = header.y;
    underline.wavy = header.z;
    underline.layer = header.w;
    underline.bounds = bitcast<vec4<f32>>(fetch_texel(underline_texels, base + 1u));
    underline.color = bitcast<vec4<f32>>(fetch_texel(underline_texels, base + 2u));
    underline.thickness = last.x;
    underline.amplitude = last.y;
    underline.wavelength = last.z;
    underline.reserved0 = last.w;
    return underline;
}

fn load_poly_sprite(index: u32) -> PolySprite {
    let base = index * 6u;
    let header = fetch_texel(poly_sprite_texels, base);
    let last = fetch_texel(poly_sprite_texels, base + 5u);
    var sprite: PolySprite;
    sprite.order = header.x;
    sprite.clip = header.y;
    sprite.texture_id = header.z;
    sprite.layer = header.w;
    sprite.bounds = bitcast<vec4<f32>>(fetch_texel(poly_sprite_texels, base + 1u));
    sprite.source = bitcast<vec4<f32>>(fetch_texel(poly_sprite_texels, base + 2u));
    sprite.corner_radii = bitcast<vec4<f32>>(fetch_texel(poly_sprite_texels, base + 3u));
    sprite.tint = bitcast<vec4<f32>>(fetch_texel(poly_sprite_texels, base + 4u));
    sprite.nearest = last.x;
    sprite.reserved0 = last.y;
    sprite.reserved1 = last.z;
    sprite.reserved2 = last.w;
    return sprite;
}

fn load_composite(index: u32) -> LayerComposite {
    let base = index * 5u;
    let header = fetch_texel(composite_texels, base);
    let last = fetch_texel(composite_texels, base + 4u);
    var composite: LayerComposite;
    composite.order = header.x;
    composite.clip = header.y;
    composite.layer = header.z;
    composite.source = header.w;
    composite.bounds = bitcast<vec4<f32>>(fetch_texel(composite_texels, base + 1u));
    composite.corner_radii = bitcast<vec4<f32>>(fetch_texel(composite_texels, base + 2u));
    composite.content_bounds = bitcast<vec4<f32>>(fetch_texel(composite_texels, base + 3u));
    composite.opacity = bitcast<f32>(last.x);
    composite.backdrop_sigma = bitcast<f32>(last.y);
    composite.flags = last.z;
    composite.reserved0 = last.w;
    return composite;
}

fn load_path(index: u32) -> PathFill {
    let base = index * 4u;
    let header = fetch_texel(path_texels, base);
    let last = fetch_texel(path_texels, base + 3u);
    var path: PathFill;
    path.order = header.x;
    path.clip = header.y;
    path.piece_count = header.z;
    path.layer = header.w;
    path.bounds = bitcast<vec4<f32>>(fetch_texel(path_texels, base + 1u));
    path.color = bitcast<vec4<f32>>(fetch_texel(path_texels, base + 2u));
    path.is_color = last.x;
    path.coverage_layer = last.y;
    path.coverage_offset = bitcast<vec2<f32>>(last.zw);
    return path;
}
