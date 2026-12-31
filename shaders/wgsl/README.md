# WGSL shaders

`Fuju.wgsl` is a line-for-line port of `../metal/Fuju.metal` for the wgpu renderer (`src/Shared/Wgpu/`, built into
Fuju.Linux and Fuju.Android). Every function, every constant and every branch of the coverage and border math is the
Metal one; names follow the Metal file except where `Fuju.hlsl` already renamed them. `src/Shared/Wgpu/Shaders.targets`
embeds the three files without their comments; the renderer joins `Fuju.wgsl` with one data access file into one
module.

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
| Every array in the argument table at once | Bind group 0 of each kind holds the uniforms, that kind's array and the clips (quads 1, mono sprites 2, clips 3, shadows 4, underlines 5, colour sprites 6, composites 7, paths 10) | A pipeline then needs two storage buffers (or data textures) per stage, not eight; distinct binding numbers keep one module valid for every entry point. |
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
| None | `yuv_fragment`, `chroma_texture` (group 1, binding 2) and `WgpuPipeline.Yuv` | Video textures (`VideoTexture`) are drawn by this renderer and the web's, not by Metal or Direct3D 11. NV12 planes become RGB in one full-screen pass per frame, the matrix in `BlurUniforms.taps`. |
| `fill_fragment` reads one `float4` at buffer 3 | `fill_fragment` returns `blur.taps[0]`, with the blur passes' bind groups (`WgpuPipeline.Fill`) | No bind group layout of its own for one colour; the fill is a full-screen pass like theirs. |

### Paths (shaders/metal/PORTING.md, "Paths")

`PathFill` (with `is_color`, `coverage_layer` and `coverage_offset`, which the renderer writes into its copy of the
array with `PathCoverageLayout.WriteOffsets`), `load_path`, `PathPaintUniforms`, and the entry points
`path_coverage_vertex`, `path_stencil_fragment`, `path_cover_vertex`, `path_cover_fragment`, `path_blur_fragment`,
`path_paint_fragment`, `path_vertex` and `path_fragment`. The coverage, blur and colour passes, the layout and the
sample positions are Metal's (WebGPU's 4x sample positions are the standard ones). What differs:

| Metal | WGSL | Why |
|---|---|---|
| `coverage.read(uint2, layer)` on a `texture2d_array<float, access::read>` at texture 0 | `textureLoad(path_coverage, vec2<i32>, i32(layer), 0)`; `path_coverage` is a `texture_2d_array<f32>` at group 1, binding 3 (`WgpuContext.PathCoverageLayout`) | `bound_texture` is a 2D texture that sprites share; the coverage texture is an array. |
| The colour texture at `TextureIndexPathColor`; the blur pass's coverage and a shadow's blurred silhouettes at texture 0 | `path_pictures` at group 1, binding 4, next to `path_coverage` in the path batches' group; the blur and colour passes read their one texture through a group of their own at binding 3 (`WgpuContext.PathSourceLayout`) | The batches' group holds the colour texture, which the colour pass renders into, so that pass cannot bind it. |
| `PathPaintUniforms` by `setFragmentBytes` per draw | `paint` at group 0, binding 11: every draw's slot in the frame's uniform buffer, 256-byte aligned, chosen by a dynamic offset; every path pipeline shares that group 0, the coverage pass passing an unused second offset | No storage buffer is added (eight per stage at most), and group 0 stays bound across the passes' pipeline changes. |
| `vertices[vertex_id]` from a `device const float2 *` buffer | `@location(0) position: vec2<f32>` from vertex buffer 0 (two floats per point) | A vertex attribute works on every back end, GL ES 3.0 included, where the vertex stage may have no storage buffers. |
| `PathUniforms` (target size, the piece's alpha) by `setVertexBytes` / `setFragmentBytes` per draw | One `Uniforms` slot for the whole coverage pass (viewport: the target's size; origin zero), so `path_coverage_vertex` maps texels with `to_clip_space`; the alpha is the pass's blend constant, set per draw: the cover pipeline blends (Constant, OneMinusConstant) and `path_cover_fragment` returns one | A uniform slot per piece would need a dynamic offset per draw; the blend constant gives the same `alpha + coverage (1 - alpha)` with nothing to upload. |
| Depth-stencil states set per draw (`PathNonZeroState`, `PathEvenOddState`, `PathCoverState`, `PathPaintKeepState`, `PathShadowState`) | A pipeline per state and target: `WgpuPipeline.PathNonZero`, `PathEvenOdd`, `PathCover`, `PathBlur`, `PathReset`, `PathPaint`, `PathPaintKeep` and `PathShadow` (the stencil fills made at R8 and at RGBA8) | WebGPU fixes the stencil operations in the pipeline. |
| A coverage, blur or colour texture of one layer or more; a 1 by 1 colour texture of one layer without colour paths | Two layers or more | wgpu's GL back end makes a texture of one layer a plain 2D texture, which cannot be viewed as an array. |
| The multisampled colour's store action `MultisampleResolve` (the samples are not kept) | `Discard` on Vulkan, `Store` on GL; the resolve target is a single-layer view of the coverage or colour texture | wgpu's GL back end renders a pass whose samples are not stored straight into its resolve target where the driver has multisampled rendering to a texture, which binds an array layer without samples. |
| A coverage or colour pass ends with the last draw's scissor rectangle | It ends with a scissor rectangle of the whole target | wgpu's GL back end resolves with a framebuffer blit, which the scissor rectangle cuts. |
| `Stencil8` | `Stencil8` | wgpu emulates it with a combined depth and stencil format on a Vulkan device without `S8_UINT`; GL has `STENCIL_INDEX8`. |

The renderer side follows `MetalRenderer`: layer rectangles, pooled targets in steps of 64, the downsampling factors
and reduced sigma of a backdrop blur, `BlurTaps`, resuming a pass with Load after a backdrop, and the intermediate
target plus copy when layer zero blurs a backdrop and the target is a surface (whose images are never assumed to be
readable; `RenderToPixels` targets are).

Apart from the data access files (the last section), nothing else differs: the structs have the same members in the same order at the same offsets (storage-buffer layout
in WGSL equals the C# layout because every `vec4<f32>` already starts at a multiple of 16), the blend state is
(One, OneMinusSrcAlpha) on a non-sRGB 8-bit target, and coordinates are device pixels with the origin at the top left.

## Transforms

As in `Fuju.metal` (and `../metal/PORTING.md`, "Transforms in clip entries"), a `ClipRect` is 128 bytes: `bounds`,
`corner_radii`, `transform` (m11, m12, m21, m22) and `transform_offset`, the affine map from the coordinates of the
primitives that reference the entry to the target's pixels, `shape`, `frame` and `frame_offset` (the clip's rounded
rectangle and the map from the target to its frame), and `outer`, the entry it chains to, then three reserved words.
Under a positive uniform scale with an offset (`is_scale_translate`) each vertex stage maps its instance after loading
it with `scale_offset(clip)` (`map_quad`, `map_shadow`, `map_underline`, `map_poly_sprite`, the bounds alone for a
monochrome sprite), and a fragment stage that loads the instance again maps it again through the entry its
`transform_clip` varying names (0 for the identity). A monochrome sprite whose transform is not a whole-pixel
translation sets `filtered` and reads its mask with `sample_mask`: four `textureLoad`s blended bilinearly, the position
clamped to the centres of the source's edge texels, as on Metal. Under any other transform the stages draw the
primitive's rectangle grown by `local_margin` and mapped corner by corner, pass `local` and the flat `general`, and the
fragment stages test `in_box` and shade at `local` with every length divided by `antialias_width`; `needs_shape`
decides where `clip_coverage` follows the chain of shapes. What differs from Metal:

| Metal | WGSL | Why |
|---|---|---|
| `clip_coverage(point, clips, index, uniforms)` | `clip_coverage(point, index)`, which calls `load_clip` in its loop and reads `uniforms.clip_count` at module scope; the index is copied into a `var` | The arrays are reached through the data access files, and WGSL parameters are immutable. |
| `general ? local_margin(...) : float2(1.0)` (the shadow's margin), `is_scale_translate(clip) ? map_rect(...) : map_bounds(...)` (the path's bounds) | `if` / `else` | `select` evaluates both operands; these call functions. |
| `if (!in_box(...)) return float4(0.0);` in `poly_sprite_fragment` | The same, after `textureSample` | The sample must stay in uniform control flow; the other fragment stages that test `in_box` sample nothing with derivatives. |

## The two data access files

- `Fuju.storage.wgsl`: the eight arrays as read-only storage buffers, holding the scene's arrays exactly as the C#
  structs lay them out (Metal, Direct3D and Vulkan read them the same way).
- `Fuju.texels.wgsl`: the same bytes in RGBA32Uint textures of 2048 columns, one 16-byte texel per row of a struct
  (a quad is 6 texels, a sprite 4, a clip 8, a shadow 7, an underline 4, a colour sprite 6, a composite 5, a path 4), floats
  recovered with `bitcast`, per component where a row mixes `u32` and `f32` members (a clip's `outer` and reserved
  words, its last texel, are read as they are). For GL ES 3.0, whose vertex stage has
  no storage buffers; wgpu reports that as `maxStorageBuffersPerShaderStage` below 2 (each pipeline reads its own
  array and the clips). The WebGL 2 renderer of the web
  platform packs its data the same way.

The renderer uploads both kinds with `wgpuQueueWriteBuffer` / `wgpuQueueWriteTexture` from the scene's arrays without
conversion, of a patched frame only the ranges that changed (the paths from its copy of the array, which holds whether each path is a colour path, its layer and its offset). Both kinds of
access produce identical images (`ScaleConsistencyTests.TheConfigurationsAgree`).
