// Texture instance transport (after Zed's shaders_webgl.wgsl), for WebGL 2, which has no storage buffers.
// Must not contain a storage declaration; the build validates it with naga's empty capability set.
//
// Each texel of an RGBA32UI texture holds four 32-bit words of the scene's arrays, byte for byte as the C#
// structs lay them out: records are back to back, in rows of instance_texture_width texels, left to right
// and top to bottom. Floats travel as their bit patterns. A Quad is 96 bytes (6 texels), a MonoSprite 64
// bytes (4 texels), a ClipRect 128 bytes (8 texels), a Shadow 112 (7), an Underline 64 (4), a PolySprite 96 (6),
// a LayerComposite 80 (5), a PathFill 64 (4). The build copies instance_texture_width into the
// generated C# so that the renderer packs rows of the same width.

const instance_texture_width: u32 = 1024u;

@group(0) @binding(1) var quads: texture_2d<u32>;
@group(0) @binding(2) var sprites: texture_2d<u32>;
@group(0) @binding(3) var clips: texture_2d<u32>;
@group(0) @binding(4) var shadows: texture_2d<u32>;
@group(0) @binding(5) var underlines: texture_2d<u32>;
@group(0) @binding(6) var poly_sprites: texture_2d<u32>;
@group(0) @binding(7) var composites: texture_2d<u32>;
@group(0) @binding(8) var paths: texture_2d<u32>;

fn texel_position(index: u32) -> vec2<i32> {
    return vec2<i32>(i32(index % instance_texture_width), i32(index / instance_texture_width));
}

fn read_quad(index: u32) -> Quad {
    let base = index * 6u;
    let head = textureLoad(quads, texel_position(base), 0);
    var q: Quad;
    q.order = head.x;
    q.clip = head.y;
    q.reserved0 = head.z;
    q.reserved1 = head.w;
    q.bounds = bitcast<vec4<f32>>(textureLoad(quads, texel_position(base + 1u), 0));
    q.background = bitcast<vec4<f32>>(textureLoad(quads, texel_position(base + 2u), 0));
    q.border_color = bitcast<vec4<f32>>(textureLoad(quads, texel_position(base + 3u), 0));
    q.corner_radii = bitcast<vec4<f32>>(textureLoad(quads, texel_position(base + 4u), 0));
    q.border_widths = bitcast<vec4<f32>>(textureLoad(quads, texel_position(base + 5u), 0));
    return q;
}

fn read_sprite(index: u32) -> MonoSprite {
    let base = index * 4u;
    let head = textureLoad(sprites, texel_position(base), 0);
    var s: MonoSprite;
    s.order = head.x;
    s.clip = head.y;
    s.texture_id = head.z;
    s.reserved0 = head.w;
    s.bounds = bitcast<vec4<f32>>(textureLoad(sprites, texel_position(base + 1u), 0));
    s.color = bitcast<vec4<f32>>(textureLoad(sprites, texel_position(base + 2u), 0));
    s.source = bitcast<vec4<f32>>(textureLoad(sprites, texel_position(base + 3u), 0));
    return s;
}

fn read_clip(index: u32) -> ClipRect {
    let base = index * 8u;
    var c: ClipRect;
    c.bounds = bitcast<vec4<f32>>(textureLoad(clips, texel_position(base), 0));
    c.corner_radii = bitcast<vec4<f32>>(textureLoad(clips, texel_position(base + 1u), 0));
    c.transform = bitcast<vec4<f32>>(textureLoad(clips, texel_position(base + 2u), 0));
    c.transform_offset = bitcast<vec4<f32>>(textureLoad(clips, texel_position(base + 3u), 0));
    c.shape = bitcast<vec4<f32>>(textureLoad(clips, texel_position(base + 4u), 0));
    c.frame = bitcast<vec4<f32>>(textureLoad(clips, texel_position(base + 5u), 0));
    c.frame_offset = bitcast<vec4<f32>>(textureLoad(clips, texel_position(base + 6u), 0));
    let tail = textureLoad(clips, texel_position(base + 7u), 0);
    c.outer = tail.x;
    c.reserved0 = tail.y;
    c.reserved1 = tail.z;
    c.reserved2 = tail.w;
    return c;
}

fn read_shadow(index: u32) -> Shadow {
    let base = index * 7u;
    let head = textureLoad(shadows, texel_position(base), 0);
    var s: Shadow;
    s.order = head.x;
    s.clip = head.y;
    s.reserved0 = head.z;
    s.inset = head.w;
    s.bounds = bitcast<vec4<f32>>(textureLoad(shadows, texel_position(base + 1u), 0));
    s.corner_radii = bitcast<vec4<f32>>(textureLoad(shadows, texel_position(base + 2u), 0));
    s.shape_bounds = bitcast<vec4<f32>>(textureLoad(shadows, texel_position(base + 3u), 0));
    s.shape_radii = bitcast<vec4<f32>>(textureLoad(shadows, texel_position(base + 4u), 0));
    s.color = bitcast<vec4<f32>>(textureLoad(shadows, texel_position(base + 5u), 0));
    let tail = bitcast<vec4<f32>>(textureLoad(shadows, texel_position(base + 6u), 0));
    s.sigma = tail.x;
    s.reserved1 = tail.y;
    s.reserved2 = tail.z;
    s.reserved3 = tail.w;
    return s;
}

fn read_underline(index: u32) -> Underline {
    let base = index * 4u;
    let head = textureLoad(underlines, texel_position(base), 0);
    var u: Underline;
    u.order = head.x;
    u.clip = head.y;
    u.wavy = head.z;
    u.reserved0 = head.w;
    u.bounds = bitcast<vec4<f32>>(textureLoad(underlines, texel_position(base + 1u), 0));
    u.color = bitcast<vec4<f32>>(textureLoad(underlines, texel_position(base + 2u), 0));
    let tail = bitcast<vec4<f32>>(textureLoad(underlines, texel_position(base + 3u), 0));
    u.thickness = tail.x;
    u.amplitude = tail.y;
    u.wavelength = tail.z;
    u.reserved1 = tail.w;
    return u;
}

fn read_poly_sprite(index: u32) -> PolySprite {
    let base = index * 6u;
    let head = textureLoad(poly_sprites, texel_position(base), 0);
    var s: PolySprite;
    s.order = head.x;
    s.clip = head.y;
    s.texture_id = head.z;
    s.reserved0 = head.w;
    s.bounds = bitcast<vec4<f32>>(textureLoad(poly_sprites, texel_position(base + 1u), 0));
    s.source = bitcast<vec4<f32>>(textureLoad(poly_sprites, texel_position(base + 2u), 0));
    s.corner_radii = bitcast<vec4<f32>>(textureLoad(poly_sprites, texel_position(base + 3u), 0));
    s.tint = bitcast<vec4<f32>>(textureLoad(poly_sprites, texel_position(base + 4u), 0));
    let tail = textureLoad(poly_sprites, texel_position(base + 5u), 0);
    s.nearest = tail.x;
    s.reserved1 = tail.y;
    s.reserved2 = tail.z;
    s.reserved3 = tail.w;
    return s;
}

fn read_composite(index: u32) -> LayerComposite {
    let base = index * 5u;
    let head = textureLoad(composites, texel_position(base), 0);
    var c: LayerComposite;
    c.order = head.x;
    c.clip = head.y;
    c.reserved0 = head.z;
    c.source = head.w;
    c.bounds = bitcast<vec4<f32>>(textureLoad(composites, texel_position(base + 1u), 0));
    c.corner_radii = bitcast<vec4<f32>>(textureLoad(composites, texel_position(base + 2u), 0));
    c.content_bounds = bitcast<vec4<f32>>(textureLoad(composites, texel_position(base + 3u), 0));
    let tail = textureLoad(composites, texel_position(base + 4u), 0);
    c.opacity = bitcast<f32>(tail.x);
    c.backdrop_sigma = bitcast<f32>(tail.y);
    c.flags = tail.z;
    c.reserved1 = tail.w;
    return c;
}

fn read_path(index: u32) -> PathFill {
    let base = index * 4u;
    let head = textureLoad(paths, texel_position(base), 0);
    var p: PathFill;
    p.order = head.x;
    p.clip = head.y;
    p.piece_count = head.z;
    p.reserved0 = head.w;
    p.bounds = bitcast<vec4<f32>>(textureLoad(paths, texel_position(base + 1u), 0));
    p.color = bitcast<vec4<f32>>(textureLoad(paths, texel_position(base + 2u), 0));
    let tail = textureLoad(paths, texel_position(base + 3u), 0);
    p.is_color = tail.x;
    p.coverage_layer = tail.y;
    p.coverage_offset = bitcast<vec2<f32>>(tail.zw);
    return p;
}
