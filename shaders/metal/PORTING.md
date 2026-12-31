# Porting the shadow, underline, colour sprite and layer shaders to HLSL and WGSL

`Fuju.metal` is written so that each function ports line by line: no Metal-only built-ins beyond
`[[position]]`, `[[vertex_id]]`, `[[instance_id]]` and `[[flat]]`, loops with constant or uniform
bounds, and samplers declared in the shader (`constexpr sampler`), which become sampler states.
The C# side of every struct is in `src/Fuju/Graphics/Primitives.cs` (instances) and
`src/Fuju.Apple/Metal/MetalRenderer.cs` (uniforms); `tests/Fuju.Apple.Tests/Metal/LayoutTests.cs`
checks both against the compiled Metal library, as `tests/Fuju.Windows.Tests/Direct3D/LayoutTests.cs` and
`tests/Fuju.Linux.Tests/Wgpu/LayoutTests.cs` do for their ports.

Three ports exist and implement everything below: HLSL for Direct3D 11 (`../hlsl/Fuju.hlsl`,
`src/Fuju.Windows/Direct3D/D3D11Renderer.cs`), WGSL for wgpu on Linux and Android (`../wgsl/Fuju.wgsl` with two
data access files, `src/Shared/Wgpu/WgpuRenderer.cs`), and WGSL for the web's WebGPU renderer (`../wgsl/web/`,
`src/Fuju.Web/Graphics/WebGpu/`), which `tools/web/GenerateShaders.cs` also translates to GLSL ES for its WebGL 2
renderer (`src/Fuju.Web/Graphics/WebGl/`). `../wgsl/README.md` lists, line by line, where the wgpu WGSL differs from
this file and why; read it before porting to another target.

## The shared contract

- `PrimitiveKind` has `Quad = 0`, `MonoSprite = 1`, `Shadow = 2`, `Underline = 3`, `PolySprite = 4`, `Layer = 5`
  and `Path = 6` (see "Paths" below). Within one draw order the kinds draw in the order Shadow, Quad, Underline,
  MonoSprite, PolySprite, Layer, Path. A renderer that does not draw a kind may skip its batches; the scene is still
  correct for the kinds it draws.
- `Batch` has a `Layer` property; `Scene.Layers` lists each layer's batch range. A scene without
  layers has exactly one entry, holding every batch, so a renderer that draws `Scene.Batches` in order
  draws such scenes whole.
- The instance arrays besides `Scene.Quads` and `Scene.MonoSprites`: `Scene.Shadows`, `Scene.Underlines`,
  `Scene.PolySprites`, `Scene.LayerComposites`.
- The word at offset 8 of `Quad` and at offset 12 of `MonoSprite` carries the layer index (C# `internal`); shaders
  ignore it.
- `TextureFormat.Rgba8Premultiplied`: stored exactly like `Rgba8` (DXGI `R8G8B8A8_UNORM`).
- `IRenderer.SupportsMipmaps` (default `false`) and `IRenderer.CreateTexture(size, format, mipmapped)`
  (default: throws `NotSupportedException` when `mipmapped`). A renderer that supports them creates a full
  chain and regenerates the smaller levels after updates (D3D11: `GenerateMips` on a texture created with
  `D3D11_RESOURCE_MISC_GENERATE_MIPS` and bound as a render target and shader resource).
- `IRenderer.RenderToPixels` targets must be readable by shaders when the scene's layer zero has a
  backdrop blur (`Scene.Layers[0].HasBackdrop`).

A renderer that does not implement them keeps the core working: images fall back to textures
without mipmaps, and scenes contain shadows, underlines, colour sprites and layers only when an application paints
them. Metal, Direct3D 11, wgpu and the web's renderers implement all of them.

## Structs (byte offsets; every `float4` starts at a multiple of 16)

| Struct | Size | Members |
|---|---:|---|
| `ShadowPrimitive` (shader struct `Shadow`) | 112 | 0 `order` u32, 4 `clip` u32, 8 layer (ignore), 12 `inset` u32, 16 `bounds` f4, 32 `corner_radii` f4, 48 `shape_bounds` f4, 64 `shape_radii` f4, 80 `color` f4, 96 `sigma` f32, 100..111 reserved |
| `Underline` | 64 | 0 `order`, 4 `clip`, 8 `wavy` u32, 12 layer, 16 `bounds` f4, 32 `color` f4, 48 `thickness`, 52 `amplitude`, 56 `wavelength`, 60 reserved |
| `PolySprite` | 96 | 0 `order`, 4 `clip`, 8 `texture` u32, 12 layer, 16 `bounds` f4, 32 `source` f4 (texels), 48 `corner_radii` f4, 64 `tint` f4, 80 `nearest` u32, 84..95 reserved |
| `LayerComposite` | 80 | 0 `order`, 4 `clip`, 8 layer, 12 `source` u32 (layer index), 16 `bounds` f4, 32 `corner_radii` f4, 48 `content_bounds` f4, 64 `opacity`, 68 `backdrop_sigma`, 72 `flags` u32 (1 shape, 2 backdrop, 4 effect, 8 path mask), 76 reserved |
| `Uniforms` | 48 | 0 `viewport` f2, 8 `clip_count` u32, 12 `text_contrast` f32, 16 `origin` f2, 24 reserved f2, 32 `text_gamma` f4 |
| `CompositeUniforms` | 64 | 0 `content_rect` f4, 16 `backdrop_rect` f4 (x, y, texels per pixel scale in z), 32 `backdrop_size` f2, 40 `mask_offset` f2, 48 `mask_layer` u32, 52 `flip_y` u32, 56 reserved |
| `BlurUniforms` | 560 | 0 `source_offset` f2, 8 `source_scale` f2, 16 `inverse_source_size` f2, 24 `direction` f2, 32 `tap_count` u32, 36..47 reserved, 48 `taps` f4[32] (x offset, y weight) |

HLSL constant buffers pack `float2` pairs into 16-byte registers exactly as above; declare the
reserved members explicitly. WGSL uniform arrays need a 16-byte stride, which `taps` already has.

## Entry points

| Vertex | Fragment | Blending | Inputs |
|---|---|---|---|
| `quad_vertex` | `quad_fragment` | One / OneMinusSrcAlpha | quads, clips, uniforms: `to_clip_space` subtracts `uniforms.origin`, and the fragment stage adds it back (`window_point`), so it reads `Uniforms` too |
| `mono_sprite_vertex` | `mono_sprite_fragment` | same | as above |
| `shadow_vertex` | `shadow_fragment` | same | shadows (t0/b0), clips, uniforms |
| `underline_vertex` | `underline_fragment` | same | underlines, clips, uniforms |
| `poly_sprite_vertex` | `poly_sprite_fragment` | same | poly_sprites, clips, uniforms; texture slot 0; linear sampler, clamp, linear mip filter |
| `composite_vertex` | `composite_fragment` | same | composites, clips, uniforms, `CompositeUniforms` at buffer 3; slot 0 the layer's texture (texel loads), slot 1 the blurred backdrop (linear, clamp), slot 2 the path coverage array texture (`texture2d_array`, flag 8) |
| `fullscreen_vertex` | `blur_fragment` | **none** | `BlurUniforms` at buffer 2 (fragment); slot 0 the source; linear, clamp |
| `fullscreen_vertex` | `downsample_fragment` | **none** | same; also the plain copy (`tap_count` 1, scale 1) |
| `fullscreen_vertex` | `fill_fragment` | **none** | one premultiplied `float4` at buffer 3 (fragment); HLSL `FillUniforms` at b3; WGSL the first tap of `BlurUniforms`, with the blur passes' bind groups |

`fullscreen_vertex` draws a four-vertex strip over the whole target from the vertex id alone.

## Shading notes

- `erf_approx` is Abramowitz and Stegun 7.1.26; keep the constants. `blurred_rounded_rect` integrates
  exactly along x and over six angle-spaced parts of each corner band along y (see the comment above
  it); the tests hold it within 1 % (2.6/255) of a dense integral at scales 1 and 2.
- A wavy underline uses `sin`/`cos` of the same phase; HLSL `sincos` is fine.
- Nothing on screen has to lie on whole pixels but glyph masks: where a quad, an underline or a colour sprite has an
  edge inside a pixel (`!is_aligned(bounds)`), the vertex stage grows it by a pixel on each side and the fragment stage
  covers each pixel by its share (`0.5 - rounded_rect_sdf`). On whole pixels the quad is the bounds, as they are.
- `mono_sprite_fragment` corrects the coverage it reads for the sprite's colour before anything multiplies it
  (`correct_coverage`), with `Scene.GlyphCorrection` in the pass's `Uniforms`: `text_contrast` is its `Contrast` and
  `text_gamma` its `GammaRatios`. Zeros leave the coverage as it is.
- `poly_sprite_fragment` clamps the sample position to the source's edge texel centres; keep that, or
  atlas neighbours bleed in.
- `composite_fragment` loads the layer texture with integer coordinates (`Texture2D.Load` /
  `textureLoad`); the layer's texture lies on the target's pixel grid.

## Render passes a renderer must add for layers

1. Compute each layer's rectangle: `cover(ContentBounds) ∩ cover(Bounds) ∩ cover(clip.Bounds) ∩` the
   parent layer's rectangle (layer zero: the surface). Skip layers whose rectangle is empty or whose
   `LayerInfo.Composite` is -1.
2. Draw layers from the last index to the first, each into its own BGRA8 (render target + shader
   resource) texture, cleared to transparent, with `Uniforms.origin` = the rectangle's top-left and
   `viewport` = the texture's size. Pool the textures (Metal rounds sizes up to 64).
3. Draw layer zero into the surface. A `Layer` batch draws one composite: bind the source layer's
   texture and `CompositeUniforms.content_rect` = that layer's rectangle.
4. A composite with flag 2 (backdrop) first ends the pass, then: region = `cover(Bounds)` grown by one
   pixel, ∩ the pass's rectangle and the clip; factor f = 1, 2, 4 or 8 for σ up to 8, 16, 32, beyond;
   extent = region grown by `ceil(3σ) + f`; if f > 1, `downsample_fragment` into a texture of
   extent / f (scale f, `tap_count` f / 2); then `blur_fragment` horizontally and vertically with the
   taps of σ' = sqrt(σ² − f²/4) / f (f = 1: σ) from `MetalRenderer.BlurTaps`; then resume the pass with
   load (not clear) and draw the composite with `backdrop_rect` = (extent.x, extent.y, f) and
   `backdrop_size` = the blurred texture's size.
5. Never sample a surface's image: a Metal drawable, a D3D11 swap chain's back buffer and a wgpu surface
   texture are all treated as unreadable. When `Layers[0].HasBackdrop` and the target is a surface, draw
   layer zero into an intermediate texture and copy it with `downsample_fragment` (scale 1, one tap).
   `RenderToPixels` targets are readable, so they need no copy.

# Paths: a primitive of triangles, filled with four samples per pixel

Paths (`VectorPath` and `PathBuilder`, drawn by `PaintContext.FillPath` and `StrokePath`, `UI.Icon`, `Fuju.Glyphs`,
`CanvasContext`) are the primitive kind `Path = 6`, drawn last within an order (rank 6, after `Layer`), in the scene
array `Scene.PathFills`. The core turns each path into triangles on the CPU (curves flattened to within 1/16 of a
device pixel, each contour a fan from its first point; strokes outlined first) and keeps them with the path, so a path
painted again at the same scale makes nothing new. The renderer decides coverage, and paints the pictures of colour and
gradient paths (see "Colour paths" below).

## What the scene holds

- `PathFill`, 64 bytes: `order` @0, `clip` @4, `piece_count` @8, layer @12 (C# `internal`; shaders ignore it),
  `bounds` @16, `color` @32 (straight alpha), `piece_start` @48, `vertex_start` @52, `paint_start` @56 and a word the
  scene leaves zero @60. A renderer's copy of the array holds, in place of `piece_start`, 1 for a colour path and 0
  otherwise (`is_color`); in place of `vertex_start`, the layer of the texture that holds the path (`coverage_layer`);
  and @56 the offset from a target pixel to its texel there (`coverage_offset`, two floats).
  `PathCoverageLayout.WriteOffsets` writes all three.
- `PathPiece`, 16 bytes (`Scene.PathPieces`): a vertex count, flags (bit 0: even-odd instead of non-zero), an
  alpha and a paint count, which is zero except in a colour path. A path is `piece_count` pieces from `piece_start`, each a run of triangles; their points are consecutive in
  `Scene.PathVertices` from `vertex_start`, three to a triangle, relative to the top-left corner of `bounds`.
- Coverage at a sample: each piece in turn makes it `alpha + coverage · (1 − alpha)` where its triangles fill the
  sample under its rule (layers of an icon composite over one another, as separate SVG paths of one colour do).
  The path's colour is drawn at the mean coverage of the pixel's four samples.

## What a renderer does

`PathCoverageLayout` (in the core, shared by every renderer) does the CPU side: `Build(scene, surface,
maxTextureSize, damage)` gives each path a rectangle of a coverage texture (the whole pixels its mapped bounds
touch within its clip and the surface), packed in rows into the layers of an array texture `Width` texels wide and at
least `Height` tall with `LayerCount` layers, maps every triangle there (`Vertices`, floats in texels: `scale ·
(bounds + point) + offset of the clip's transform + offset of the path`), and lists the `Draws`, one per piece, in
order and layer by layer, each with its `Scissor`, `Layer`, vertex range, rule and alpha. A renderer then:

1. **Coverage pass, once per layer before the frame's other passes** (`MetalRenderer.EncodePaths`): a render pass
   over a 4x multisampled `R8Unorm` colour target with an 8-bit stencil (`Stencil8`, or `D24S8`/`Depth24PlusStencil8`
   where that is what exists), both cleared to zero, resolving into the layer of the coverage texture
   (`R8Unorm`, single sample, an array of `LayerCount` layers or more). For each draw of the layer: set the scissor;
   draw its triangles (`path_coverage_vertex`: position in texels to clip space by the target's size, y down) with no
   colour written, the stencil incremented with wrap by front faces and decremented with wrap by back faces (no
   culling) for the non-zero rule, or inverted for the even-odd rule, compare Always; then a quad over the whole
   target (`path_cover_vertex`, the scissor keeps it to the rectangle) passing where the stencil is not zero
   (compare NotEqual, reference 0) and setting it back to zero (pass op Zero), writing the piece's alpha with blend
   (One, OneMinusSrcColor); the web renderers write 1 and blend with the piece's alpha as the blend constant
   (Constant, OneMinusConstant), which stores the same value without a uniform per piece. The standard sample positions of 4x multisampling are required: (0.375, 0.125),
   (0.875, 0.375), (0.125, 0.625), (0.625, 0.875) — Metal, Direct3D 11, Vulkan and WebGPU use them by default.
2. **The path batches**, in the scene's order like any other kind (`path_vertex`, `path_fragment`): an instance per
   path over every pixel its mapped bounds touch (floor and ceiling, clamped to the clip), reading the coverage texel
   at `position + coverage_offset` in layer `coverage_layer` with an exact fetch (no filtering, clamped to the
   texture), times the colour's alpha and the rounded clip's coverage, premultiplied, blended like a monochrome
   sprite.

## Colour paths

A path whose pieces have paints (`PathPiece.PaintCount`, the paints consecutive in `Scene.PathPaints` from the path's
`paint_start`, gradient stops in `Scene.PathStops`) is a colour path: each piece is a shape, painted with its paints in
turn where its triangles fill a sample. The layout gives it a rectangle like any path, in the same layers, and lists
three more kinds of draw; their fragments read one `PathPaintUniforms` each (432 bytes, `PathCoverageLayout.Uniforms`;
its documentation gives what each kind computes, in texels at the pixel's centre). After the coverage pass, which also
fills at alpha 1 the silhouette of every shape that casts a shadow into a rectangle of its own:

- **Blur pass, once per layer with `BlurDraws`** (`path_blur_fragment`): single-sampled into the layer of an `R8Unorm`
  blur texture of the coverage texture's size, cleared, unblended; for each draw the scissor and a quad
  (`path_cover_vertex`). It blurs the silhouette along its rows, reading the coverage texture.
- **Colour pass, once per layer with `ColorDraws`**: a 4x multisampled `RGBA8Unorm` target with the coverage pass's
  stencil, both cleared, resolved into the layer of an `RGBA8Unorm` colour texture of the same size. In order, with
  the draw's scissor: `Stencil` fills the piece's triangles into the stencil as the coverage pass does, writing no
  colour; `Paint` is a quad (`path_paint_fragment`) passing where the stencil is not zero, blended (One,
  OneMinusSrcAlpha), and zeroing the stencil there when `ZeroStencil` (the piece's last paint), keeping it otherwise;
  `ResetStencil` zeroes the stencil where it is not zero, writing no colour (after the runs of a gradient of more than
  16 stops, each drawn where its `t` falls); `Shadow` is a quad of the same fragment without the stencil test,
  blurring the blurred silhouette along its columns from the blur texture. A fragment is computed once per pixel and
  written to the samples the stencil lets through.

The path batch reads the colour texture as a second array texture: for a colour path, the premultiplied texel at
`position + coverage_offset` in layer `coverage_layer`, times the colour's alpha and the rounded clip's coverage. All
coverage passes come first, then all blur passes, then all colour passes (a shadow's silhouette may lie in a later
layer than its path). When a scene has no colour path the colour texture may be a single texel; it is bound all the
same.

The coverage, blur and colour textures are the renderer's own: grown (by powers of two in height and layers), never
shrunk, recreated empty on a reset. Once a scene has a path the coverage texture exists, so a path batch whose paths were all left out
(outside the damage) still binds a valid texture. Nothing of this allocates once warm.

`src/Fuju.Testing/Rendering/SoftwareRenderer.cs` rasterises the same layout sample by sample (points snapped to
1/256 of a texel, the top-left rule, 8-bit storage per sample and at the resolve).

# Transforms in clip entries

`ClipRect` is 128 bytes:

| Offset | Member | Meaning |
|---:|---|---|
| 0 | `bounds` f4 | A box in the target's pixels holding everything the entry lets through (with the entries it chains to). The vertex stages clamp to it; culling and damage use it. |
| 16 | `corner_radii` f4 | The radii of `shape`. |
| 32 | `transform` f4 | m11, m12, m21, m22 of the map from the coordinates of the primitives that reference the entry to the target's: `target = (m11 x + m21 y, m12 x + m22 y) + offset`. |
| 48 | `transform_offset` f4 | offset x, offset y, two reserved floats. |
| 64 | `shape` f4 | The clip's rounded rectangle (x, y, width, height) in its own frame. |
| 80 | `frame` f4 | m11, m12, m21, m22 of the map from the target to the shape's frame (the identity when the shape is in the target's pixels). |
| 96 | `frame_offset` f4 | offset x, offset y, two reserved floats. |
| 112 | `outer` u32 | Another entry whose shape applies too (and its `outer`, to the end of the chain), or 0; always an earlier entry, so a loop bounded by the clip count follows the whole chain. |
| 116 | 3 × u32 | Reserved. |

The core writes entry 0 as the identity with no shape, normalises a zero `transform` or `frame` to the identity and an
empty `shape` to `bounds`, and never chains to entry 0. A composite always references an entry whose transform is the
identity.

## Coverage of an entry

`needs_shape(clip)`: `outer != 0`, any radius non-zero, a `frame` that is not the identity, or a `shape` that is not
`bounds` (a shape with an edge inside a pixel: its `bounds` are the whole pixels around it). Only then does a fragment
stage multiply in `clip_coverage(point, clips, index)`: the least coverage, at the target point, of the shapes of the
entry and of each entry it chains to (a loop bounded by the clip count, stopping at index 0 or one out of range). The
least and not the product, so that the coinciding edges of nested clips cover a pixel as one edge does. A shape whose frame is
the identity is shaded as before (`saturate(0.5 - rounded_rect_sdf(point, shape, radii))`); one in its own frame at
the point mapped by `frame`, with `edge_coverage` (below) and `frame` as the inverse map. An entry whose frame is the
identity and that chains to nothing is the old rounded clip exactly.

## Two ways of drawing a primitive

`is_scale_translate(clip)`: `m12 = m21 = 0`, `m11 = m22 > 0`. Under such a transform nothing changes from before: the
stage maps the primitive (`map_quad` and the others, with `scale_offset(clip)` = (m11, offset x, offset y, 0)) and
shades it in the target's pixels, with every length scaled; `transform_clip` is 0 when that map is the identity.

Under any other transform (`general`), the vertex stage:

- draws the primitive's rectangle grown by one target pixel in each direction, measured in the primitive's own
  coordinates (`local_margin(inverse_linear(transform))`: the lengths of the inverse's rows), its corners mapped one by
  one with `map_point` and not clamped to `bounds` (a shadow grows its reach by the same margin instead of 1);
- passes the point in the primitive's own coordinates as a varying (`local`; exact, since the map is affine) and a flat
  `general` flag (the clip index for mono sprites, 1 elsewhere, with `transform_clip` set to the entry).

The fragment stage then discards what lies outside the entry's `bounds` (`in_box`), and shades at `local` with every
length divided by `w = antialias_width(inverse, n)` = |inverse^T n|, where n is the normal of the nearest feature of the
primitive's own rounded rectangle (`rounded_rect_normal`): the number of the primitive's units that one target pixel
spans across that edge. A distance divided by it is in target pixels, exact for a straight edge under any affine map,
so the shading functions (`shade_quad`, `blurred_rounded_rect`, the underline's wave) are reused unchanged:

| Stage | Under a general transform |
|---|---|
| quad | `bounds`, `corner_radii`, `border_widths` and the point divided by `w`, then `shade_quad`. |
| mono sprite | Filtered sample at the texel interpolated from `local` (as for a scaled sprite), times `edge_coverage(local, bounds, 0, inverse)`. |
| poly sprite | Sampled at the interpolated texel (no `map_poly_sprite`), times `edge_coverage(local, bounds, corner_radii, inverse)`. |
| shadow | `bounds`, `corner_radii`, `shape_bounds`, `shape_radii`, `sigma` and the point divided by `w` (the normal of `bounds`). |
| underline | `bounds`, `thickness`, `amplitude`, `wavelength` and the point divided by `w`, then the wave. |
| path | The cover quad is `map_bounds(clip, bounds)`, the box of the mapped rectangle; the triangles are already in the target's pixels. |
| composite | Unchanged; only `needs_shape` and the chain. |

`edge_coverage(local, bounds, radii, inverse)` is `saturate(0.5 - rounded_rect_sdf(local, bounds, radii) / w)`. The
clip's coverage (`clip_coverage`) is always taken at the target point (`window_point`), never at `local`.

`shade_quad`'s early exit for points well inside requires `corner_to_point` to be at least half a pixel inside too
(`corner_to_point.x <= -0.5 && corner_to_point.y <= -0.5`), so that a borderless quad's edge is anti-aliased on both
sides; quads on the pixel grid shade as before.

The `LayoutTests` of Metal, Direct3D 11 and wgpu check the struct. The software renderer does the same in C#
(`SoftwareRenderer.Transformed.cs`, `Shading.ClipChainCoverage`). How each renderer draws through a transform is checked
by eye on each system.

# Transparent surfaces (popups, transparent windows, materials)

The shaders are the same. A window or popup whose surface has alpha is cleared with the clear colour the
core passes to `Render` (`Color.Transparent` for popups and for windows with a backdrop), premultiplied
as for every clear, and drawn exactly as an opaque one; what changes is only how the surface is
created, so that the compositor uses its alpha:

- Metal: the `CAMetalLayer` is not opaque (`MetalRenderer.ForLayer(layer, transparent: true)`,
  `SetTransparent`); the window is not opaque with a clear background colour.
- Direct3D 11: a composition swap chain (`CreateSwapChainForComposition`, `DXGI_ALPHA_MODE_PREMULTIPLIED`,
  `DXGI_SCALING_STRETCH`) shown through a DirectComposition visual on a window created with
  `WS_EX_NOREDIRECTIONBITMAP` (`D3D11Renderer.ForTransparentWindow`); re-created with the swap chain
  after a device loss.
- wgpu (Linux): configure the surface with a premultiplied alpha mode (`WGPUCompositeAlphaMode_Premultiplied`
  where the surface offers it) for these surfaces; Wayland composes `wl_surface` alpha, X11 needs a
  32-bit ARGB visual. A surface that offers only opaque composition stays opaque and the backdrop
  degrades to solid.

## System materials behind popups

The shaders are the same here too. A window or popup states, per system, which of that system's materials it wants
(`Backdrop`, with a `Windows`, `MacOS`, `Linux` and `IOS` part; `Window.Backdrop`, `PopupOptions.Backdrop`); each platform reads
only its own part, and one with nothing stated for it shows the solid colour. A popup whose options ask for a material gets, from the platform,
something behind its surface that the renderer never sees, and the core simply does not paint the content root's
background there (`MaterialSupport.Full`), or paints the acrylic tint at its luminosity opacity over a bare blur
(`MaterialSupport.Blur`). What each platform puts behind the surface:

- Metal (macOS): an `NSVisualEffectView` (vibrancy) or an `NSGlassEffectView` (Liquid Glass) below the Metal view in a
  container content view; for a window, the effect view is the content view with the Metal view inside it (as the glass
  view's `contentView` for glass).
- Direct3D 11 (Windows): a `Windows.UI.Composition` sprite visual in a second, non-topmost desktop window target of
  the popup's window, below the renderer's DirectComposition target; it lives in the system compositor and survives a
  device loss untouched.
- wgpu (Linux): nothing in the renderer either; the compositor blurs what is behind the `wl_surface` inside the region
  the platform gives it (`ext_background_effect_surface_v1.set_blur_region`), or behind the X11 window
  (`_KDE_NET_WM_BLUR_BEHIND_REGION`). The surface must keep premultiplied alpha, as for any transparent surface.

# Retained scenes: what the scene guarantees, and what renderers keep between frames

How the core builds a scene (retained per node, with off-screen ranges left out) gives nothing a renderer reads a
meaning of its own:

- **Orders.** Each node's range is placed in a draw-order space of its own and placed in its parent's as a summary
  (see `Scene.BeginSpace`/`EndSpace`); `Finish` adds the spaces' offsets up, so `Order` in the arrays a renderer reads
  is an order within the primitive's layer, and the rule a renderer relies on is: draw each layer's batches in order;
  within a batch, primitives in array order. Orders are not the smallest possible (a child's range is placed as a few
  rectangles, not primitive by primitive), so a scene may have more distinct orders than its primitives need.
- **Off-screen ranges are left out.** A node's range that nothing of can be seen is not in the scene at all (neither
  among the culled primitives), so a renderer sees fewer primitives for long scrolled content.
- **Layers that only fade** and hold nothing overlapping are not layers: their primitives come with their alpha
  multiplied by the group's opacity (in `Scene.Quads` etc.; the colours of a `Quad`'s border and background, a sprite's
  colour or tint). A renderer sees fewer `LayerComposite`s and offscreen passes, nothing else.
- **What stays on the GPU between frames: textures, and the instance arrays of a patched scene.** A full frame's scene is
  built again and copied whole (even an unchanged range moves in the arrays when anything before it changes length). A
  patched frame changes the last scene in place, and only what it wrote is copied: a renderer remembers the
  `Scene.Version` each of its buffers holds (each of the frames in flight on Metal has one) and copies the ranges
  `Scene.GetChanges(version, kind)` and `Scene.GetClipChanges(version)` give, which are all of the array when the version
  is another scene's, too old or zero. A buffer that was grown, replaced or lost holds version zero. The buffers must
  keep their contents: no discarding map on Direct3D 11. The paths go through `PathCoverageLayout.UpdateCopy`, since
  their last words change with the layout; Metal rewrites those words with `WriteOffsets` each frame.

# Partial frames: drawing only what changed, into the surface's own buffers

`IRenderer.Render(Scene, Color, FrameDamage)` hands a frame with what it changes (see "Damage" in
`docs/architecture/graphics.md`). A window renderer that implements it:

1. Draws into the surface's own buffers, never into a frame of its own that it then copies: Metal into the drawable
   (`framebufferOnly` off), Direct3D 11 into a flip-sequential swap chain's back buffer (`DXGI_USAGE_SHADER_INPUT`), so
   that each buffer keeps what was drawn into it and the shaders can read it for a backdrop blur.
2. Remembers which frame (`FrameDamage.Frame`) each buffer holds: Metal by the drawable's texture (retained, forgotten
   when the drawable size changes), Direct3D 11 by counting presents (a flip-sequential swap chain uses its buffers in turn, and Direct3D 11 renames buffer zero, so `GetCurrentBackBufferIndex` does not tell); everything forgotten after a resize, a new
   swap chain or a device loss.
3. For the buffer it draws into, asks `FrameDamage.TryGetSince(held)`: if it answers, draws layers as always (whole,
   into pooled textures), then layer zero in one pass over the buffer with load (not clear): for each rectangle, sets
   the scissor rectangle, draws `fill_fragment` with the clear colour (premultiplied) over the whole target, and draws
   every batch of layer zero. `Uniforms` are those of a full frame (origin 0, viewport the surface): a pass with its own
   origin over a smaller texture rounds sprite sampling and rasterised edges differently by one level now and then, and
   the pixels must be exactly a full frame's. A backdrop blur ends and resumes the pass as in step 4 above, and the
   resumed pass sets the scissor rectangle again; the core puts everything a blur on the surface reads inside the
   rectangle that draws it. If it does not answer, draws the whole frame.
4. Draws and presents nothing for an unchanged frame (its number is the one last presented).

Direct3D 11 also passes what changed since the frame shown (`TryGetSince` of the last presented frame) to
`IDXGISwapChain1::Present1` as dirty rectangles. A backend that cannot know which image it draws into, or that an image
keeps its contents (wgpu), keeps a frame of its own, draws the damage into it the same way and copies it to the image.

# Renderer resets: device loss without copies

`IWindowEvents.OnRendererReset()` (default: nothing) is how a renderer that lost its device tells the core. The renderer
must:

1. Move to a new device by itself, recreating its swap chain or surface configuration, pipelines, buffers and offscreen
   targets as it needs them.
2. Recreate **every texture it handed out under the same `TextureId`**, with the same size, format and mipmaps, and
   **undefined contents**. It keeps no copy of any texture.
3. Have its platform call `IWindowEvents.OnRendererReset()` for each window it serves (once per loss). It may do so from
   inside `Render`; the core only notes it. The frame in which the loss was found may be dropped.

The core then, before its next frame: forgets every glyph and path mask of the window's glyph atlas (their slots are
freed; each is rasterised again when next drawn), writes every bitmap of its image atlas again from the bitmap's pixels
into the same slot or texture (`UpdateTexture`, which regenerates mipmaps), and paints the whole frame afresh (nothing
is replayed: the last scene's sprites point at forgotten slots). A cache that keeps textures of its own beside these
(a colour-glyph cache, say) must do the same on reset.

- Direct3D 11: `D3D11Renderer.ContentsLost`, set by `Win32Window` to call the reset. A frame whose present failed is
  dropped; `RenderToPixels` draws once more on the new device. Simulated in the tests with
  `D3D11Context.SimulateDeviceRemoval`.
- Metal: Apple silicon does not lose its device; nothing is reported. `MetalRenderer.SimulateContentsLoss` replaces
  every texture with an empty one for the tests.
- wgpu: `device.lost` with a reason other than `Destroyed`: request a new adapter and device, reconfigure the surface,
  recreate pipelines, buffers and every texture empty under its identifier, then report the reset
  (`src/Shared/Wgpu/WgpuRenderer.Reset.cs`).
- Fuju.Testing: `TestWindow.SimulateRendererReset` fills every texture with 0xCD and reports the reset.
