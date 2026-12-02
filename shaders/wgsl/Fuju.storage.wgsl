// Data access for Fuju.wgsl through read-only storage buffers: the scene's arrays exactly as the C# structs lay them
// out, as on Metal and Direct3D. Used wherever the vertex stage has storage buffers (Vulkan, desktop GL, GL ES 3.1
// with vertex storage blocks). Each pipeline binds only its own array and the clip table, so two storage buffers per
// stage are enough.

@group(0) @binding(1) var<storage, read> quads: array<Quad>;
@group(0) @binding(2) var<storage, read> sprites: array<MonoSprite>;
@group(0) @binding(3) var<storage, read> clips: array<ClipRect>;
@group(0) @binding(4) var<storage, read> shadows: array<Shadow>;
@group(0) @binding(5) var<storage, read> underlines: array<Underline>;
@group(0) @binding(6) var<storage, read> poly_sprites: array<PolySprite>;
@group(0) @binding(7) var<storage, read> composites: array<LayerComposite>;
@group(0) @binding(10) var<storage, read> paths: array<PathFill>;

fn load_quad(index: u32) -> Quad {
    return quads[index];
}

fn load_sprite(index: u32) -> MonoSprite {
    return sprites[index];
}

fn load_clip(index: u32) -> ClipRect {
    return clips[index];
}

fn load_shadow(index: u32) -> Shadow {
    return shadows[index];
}

fn load_underline(index: u32) -> Underline {
    return underlines[index];
}

fn load_poly_sprite(index: u32) -> PolySprite {
    return poly_sprites[index];
}

fn load_composite(index: u32) -> LayerComposite {
    return composites[index];
}

fn load_path(index: u32) -> PathFill {
    return paths[index];
}
