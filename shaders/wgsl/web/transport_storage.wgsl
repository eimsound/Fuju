// Storage-buffer instance transport (after Zed's shaders_storage.wgsl), for WebGPU.
// The buffers hold the scene's arrays exactly as the C# structs lay them out.

@group(0) @binding(1) var<storage, read> quads: array<Quad>;
@group(0) @binding(2) var<storage, read> sprites: array<MonoSprite>;
@group(0) @binding(3) var<storage, read> clips: array<ClipRect>;
@group(0) @binding(4) var<storage, read> shadows: array<Shadow>;
@group(0) @binding(5) var<storage, read> underlines: array<Underline>;
@group(0) @binding(6) var<storage, read> poly_sprites: array<PolySprite>;
@group(0) @binding(7) var<storage, read> composites: array<LayerComposite>;
@group(0) @binding(8) var<storage, read> paths: array<PathFill>;

fn read_quad(index: u32) -> Quad {
    return quads[index];
}

fn read_sprite(index: u32) -> MonoSprite {
    return sprites[index];
}

fn read_clip(index: u32) -> ClipRect {
    return clips[index];
}

fn read_shadow(index: u32) -> Shadow {
    return shadows[index];
}

fn read_underline(index: u32) -> Underline {
    return underlines[index];
}

fn read_poly_sprite(index: u32) -> PolySprite {
    return poly_sprites[index];
}

fn read_composite(index: u32) -> LayerComposite {
    return composites[index];
}

fn read_path(index: u32) -> PathFill {
    return paths[index];
}
