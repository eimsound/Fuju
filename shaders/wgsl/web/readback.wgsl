// The WebGPU renderer's read-back pass (WebGpuRenderer.RenderToPixels).
//
// A browser cannot wait for a buffer mapping, so a synchronous read-back goes through a canvas: the
// renderer draws the scene into a texture, then this pass copies it into a hidden opaque canvas twice as
// wide, premultiplied colour on the left and alpha (as grey) on the right, and the page reads the canvas
// with getImageData. Because the canvas is opaque, getImageData does not un-premultiply, so every byte
// comes back exactly.

@group(0) @binding(0) var source: texture_2d<f32>;

@vertex
fn readback_vertex(@builtin(vertex_index) vertex_id: u32) -> @builtin(position) vec4<f32> {
    // One triangle that covers the target: (-1,-1) (3,-1) (-1,3).
    let corner = vec2<f32>(f32((vertex_id << 1u) & 2u), f32(vertex_id & 2u));
    return vec4<f32>(corner * 2.0 - 1.0, 0.0, 1.0);
}

@fragment
fn readback_fragment(@builtin(position) position: vec4<f32>) -> @location(0) vec4<f32> {
    let width = i32(textureDimensions(source).x);
    let p = vec2<i32>(floor(position.xy));
    if (p.x < width) {
        return vec4<f32>(textureLoad(source, p, 0).rgb, 1.0);
    }
    let a = textureLoad(source, vec2<i32>(p.x - width, p.y), 0).a;
    return vec4<f32>(a, a, a, 1.0);
}
