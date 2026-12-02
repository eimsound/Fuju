# WGSL shaders

`Fuju.wgsl` is a line-for-line port of `../metal/Fuju.metal` for the wgpu renderer (`src/Fuju.Linux/Wgpu/`). Every
function, every constant and every branch of the coverage and border math is the Metal one; names follow the Metal
file except where `Fuju.hlsl` already renamed them. `src/Fuju.Linux/Wgpu/Shaders.targets` embeds the three files
without their comments; the renderer joins `Fuju.wgsl` with one data access file into one module.

## What differs from Fuju.metal, and why

| Metal | WGSL | Why |
|---|---|---|
| `quads[instance_id]`, `sprites[...]`, `clips[...]` | `load_quad(i)`, `load_sprite(i)`, `load_clip(i)` | The arrays are reached through one of two data access files (below), so the same entry points serve both. |
| Buffers and the texture are arguments of each entry point (`[[buffer(n)]]`, `[[texture(0)]]`) | Module-scope bindings: group 0 holds the uniforms (binding 0), the batch kind's array and the clips (below), group 1 the texture and sampler | WebGPU binds resources in groups; a sprite batch only changes group 1. |
| `constant Uniforms &uniforms` passed to `checked_clip` and `to_clip_space` | `uniforms` is a module-scope uniform; `checked_clip(clip)` reads it, `to_clip_space` still takes the viewport | WGSL entry points cannot pass a uniform by reference; the call sites are otherwise the same. |
| `[[flat]]` | `@interpolate(flat, either)` | Integer varyings must be flat in WGSL. `either` lets any vertex provide the value (all four vertices of an instance carry the same one), which is what Metal's `[[flat]]` means in practice and what GL ES needs (`flat` alone asks for the first vertex, which GL ES cannot select). |
| `a ? b : c` | `select(c, b, a)` | WGSL has no conditional operator. Both operands are evaluated; each one here is a plain value. |
| Function parameters assigned in place (`lo = max(lo, ...)` in `clamp_corner`, `q.bounds = ...` in `map_quad` and the other `map_*`) | Copies into `let`/`var` locals (`lo_in` → `lo`, `q_in` → `q`) | WGSL parameters are immutable. |
| `out` (the varyings being written) | `output` | As in `Fuju.hlsl`. |
| `uint texture` in `MonoSprite` | `texture_id: u32` | As in `Fuju.hlsl`. |
| `mask.read(uint2)`, also the four reads of `sample_mask` | `textureLoad(bound_texture, vec2<i32>, 0)` (`vec2<u32>` in `sample_mask`) | WGSL's fetch without a sampler. The texture is bound as a filterable float texture, because colour sprites sample the same binding. |
| `static_assert` on every offset | None; `tests/Fuju.Linux.Tests/Wgpu/LayoutTests.cs` lays the declarations out by WGSL's rules and compares them with the C# structs | WGSL has no static assertions and wgpu's C interface no shader reflection. |
| `[[instance_id]]` with the draw's base instance | `@builtin(instance_index)` | Both include the base instance, so each indexes the scene's array directly (Direct3D 11 needs an extra per-instance buffer for this). wgpu emulates it on GL. |

### The shadow, underline, colour sprite and layer shaders (shaders/metal/PORTING.md)

Everything in PORTING.md is ported: the four structs, `Uniforms.origin` with `to_clip_space` subtracting it and
`window_point` adding it back, `CompositeUniforms`, `BlurUniforms`, and the entry points `shadow_*`, `underline_*`,
`poly_sprite_*`, `composite_*`, `fullscreen_vertex`, `blur_fragment` and `downsample_fragment`. `erf_approx`, the
six angle-spaced corner parts of `blurred_rounded_rect`, the wavy line's distance and the blur taps are Metal's
constants and formulas. What differs:

| Metal | WGSL | Why |
|---|---|---|
| `to_clip_space(position, uniforms)` | `to_clip_space(position)`; `window_point(frag_position)` | Module-scope `uniforms`, as before; the viewport and origin both come from it. |
| Uniforms passed per encoder with `setVertexBytes` / `setFragmentBytes` | One uniform buffer per frame; `Uniforms` (binding 0), `CompositeUniforms` (binding 8 of the composites' group) and `BlurUniforms` (binding 9 of the passes' group 0) are bound with dynamic offsets, one 256-byte-aligned slot per pass, composite and blur pass | A queue write lands before every pass of the frame it belongs to, so values that differ between passes cannot share one buffer range. |
| Every array in the argument table at once | Bind group 0 of each kind holds the uniforms, that kind's array and the clips (quads 1, mono sprites 2, clips 3, shadows 4, underlines 5, colour sprites 6, composites 7) | A pipeline then needs two storage buffers (or data textures) per stage, not seven; distinct binding numbers keep one module valid for every entry point. |
| `constexpr sampler` declared in the shader; textures as `texture(0)` / `texture(1)` | `linear_sampler` (bilinear, linear between mipmaps, clamp to edge, LOD up to 32) in group 1 with `bound_texture`; the backdrop in group 2 | WebGPU has no samplers in shader source. The one sampler serves every sampled read; textures that Metal reads with `read` are fetched with `textureLoad`. |
| `image.sample` inside the `else` of `nearest` | `textureSample` taken first, before any branch, and replaced by `textureLoad` when `nearest` | WGSL requires uniform control flow for implicit derivatives (naga and browsers reject the Metal form). |
| `backdrop.sample`, `source.sample` | `textureSampleLevel(..., 0.0)` | No derivatives needed: the backdrop may be sampled inside the flag test, and each pass reads a single-level view. |
| Nested `?:` for the sharp shadow shape | `if` / `else if` | `select` would evaluate the blurred integral for every sharp shadow too. |
| `for (uint i = 1; i < blur.tap_count; ...)` | `i < min(blur.tap_count, max_blur_taps)` | WGSL arrays are bounds-checked anyway; the explicit bound keeps the loop's trip count visibly finite. The renderer never passes more. |
| `float taps[max_blur_taps]` with `max_blur_taps` | `taps: array<vec4<f32>, 32>` | Same layout (uniform arrays need a 16-byte stride, which `vec4` has); `LayoutTests` checks the literal against `max_blur_taps` and `WgpuRenderer.MaxBlurTaps`. |
| `texture` member of `PolySprite` | `texture_id` | As in `MonoSprite`. |
| BGRA8 layer and blur textures | RGBA8Unorm, whatever the surface's format | Pipelines are made per target format; one fixed format for pooled targets keeps that to the surface's format plus one. |
| `generateMipmapsForTexture` | `downsample_fragment` with scale 2 and one tap, one render pass per level | wgpu has no built-in mipmap generation. The 2 x 2 box ignores the last row or column of an odd-sized level. |
| Load action DontCare for the blur and downsampling targets | Clear | WebGPU has no "don't care" load operation; every texel is written anyway. |
| None | `yuv_fragment`, `chroma_texture` (group 1, binding 2) and `WgpuPipeline.Yuv` | Video textures (`VideoTexture`) exist only on this renderer: macOS and Windows show video through their own GPU surfaces. NV12 planes become RGB in one full-screen pass per frame, the matrix in `BlurUniforms.taps`. |
| `fill_fragment` reads one `float4` at buffer 3 | `fill_fragment` returns `blur.taps[0]`, with the blur passes' bind groups (`WgpuPipeline.Fill`) | No bind group layout of its own for one colour; the fill is a full-screen pass like theirs. |

The renderer side follows `MetalRenderer`: layer rectangles, pooled targets in steps of 64, the downsampling factors
and reduced sigma of a backdrop blur, `BlurTaps`, resuming a pass with Load after a backdrop, and the intermediate
target plus copy when layer zero blurs a backdrop and the target is a surface (whose images are never assumed to be
readable; `RenderToPixels` targets are).

Apart from the data access files (the last section), nothing else differs: the structs have the same members in the same order at the same offsets (storage-buffer layout
in WGSL equals the C# layout because every `vec4<f32>` already starts at a multiple of 16), the blend state is
(One, OneMinusSrcAlpha) on a non-sRGB 8-bit target, and coordinates are device pixels with the origin at the top left.

## Transforms

As in `Fuju.metal`, a `ClipRect` is 48 bytes: `bounds`, `corner_radii`, then `transform` (scale, offset x, offset y,
reserved), the map `target = scale * p + offset` from the coordinates of the primitives that reference the entry to the
target's pixels; the clip's own bounds and radii are already in the target's. Each vertex stage maps its instance
after loading it (`map_quad`, `map_shadow`, `map_underline`, `map_poly_sprite`, the bounds alone for a monochrome
sprite), and a fragment stage that loads the instance again maps it again through the entry its `transform_clip`
varying names (0 for the identity). A monochrome sprite whose transform is not a whole-pixel translation sets
`filtered` and reads its mask with `sample_mask`: four `textureLoad`s blended bilinearly, the position clamped to the
centres of the source's edge texels, as on Metal.

## The two data access files

- `Fuju.storage.wgsl`: the seven arrays as read-only storage buffers, holding the scene's arrays exactly as the C#
  structs lay them out (Metal, Direct3D and Vulkan read them the same way).
- `Fuju.texels.wgsl`: the same bytes in RGBA32Uint textures of 2048 columns, one 16-byte texel per row of a struct
  (a quad is 6 texels, a sprite 4, a clip 3, a shadow 7, an underline 4, a colour sprite 6, a composite 5), floats
  recovered with `bitcast`, per component where a row mixes `u32` and `f32` members. For GL ES 3.0, whose vertex stage has
  no storage buffers; wgpu reports that as `maxStorageBuffersPerShaderStage` below 2 (each pipeline reads its own
  array and the clips). The WebGL 2 renderer of the web
  platform packs its data the same way.

The renderer uploads both kinds with `wgpuQueueWriteBuffer` / `wgpuQueueWriteTexture` from the scene's arrays without
conversion. Both paths produce identical images (`ScaleConsistencyTests.TheConfigurationsAgree`).
