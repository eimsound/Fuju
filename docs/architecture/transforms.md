# Transforms

This file covers how a node is moved, scaled, turned, mirrored and skewed: the map, a node's own transform, how what it
paints is drawn through it, and how input, bounds and popups follow it. It is part of the architecture document; the
principles, the coding rules and the map of sections are in [`../architecture.md`](../architecture.md). The scene and its
renderers are in [`graphics.md`](graphics.md); the porting note for shaders is
[`shaders/metal/PORTING.md`](../../shaders/metal/PORTING.md), "Transforms in clip entries".

**The boundary is the 2D affine map.** There is no perspective: no 3D transform, no projective matrix. Every map is
`AffineTransform` (`src/Fuju/Graphics/AffineTransform.cs`).

## How other systems do it, and what Fuju takes

| System | The map | Clips under a transform | Input |
|---|---|---|---|
| Skia | `SkMatrix`, 3 × 3 with perspective | a device-space clip stack; a rotated rect or rrect clip analytic, others masks | none (a library) |
| Vello | `Affine` | each clip a layer (`push_layer` with a clip path) | none |
| Impeller | 4 × 4 per entity | the stencil buffer | none (Flutter hit-tests its render tree through each `transform`) |
| Direct2D | `Matrix3x2F` | `PushAxisAlignedClip` only upright; anything else a geometry layer | none |
| Core Graphics | `CGAffineTransform` | a clip path in user space, applied to the gstate | none |
| CSS | `transform`, `translate`, `rotate`, `scale` about `transform-origin` | `overflow` in the element's own space | hit testing and `getBoundingClientRect` follow transforms |

Fuju takes the 2D affine map of Direct2D, Core Graphics and Vello (Skia's and Impeller's perspective is outside the
boundary), the composition and origin of CSS's individual transform properties, and CSS's rule that a node is hit where
it is drawn. Unlike Skia's masks, Vello's clip layers and Impeller's stencil, a clip stays analytic in its own frame: a
clip entry keeps its rectangle and radii in the coordinates it was pushed in, with the map from the target's pixels to
those coordinates, and each fragment evaluates the chain of entries. A turned rounded clip costs no layer, no mask and
no extra pass.

## The map

`AffineTransform` holds `M11`, `M12`, `M21`, `M22`, `OffsetX` and `OffsetY` and maps a point as a row vector, as
`System.Numerics.Matrix3x2`, Direct2D and Core Graphics do: `x' = M11·x + M21·y + OffsetX`, `y' = M12·x + M22·y +
OffsetY`. `a * b` (`a.Then(b)`) applies `a` and then `b`. Turns (`CreateRotation`, `CreateRotationDegrees`, clockwise on
screen for a positive angle) give exact quarter turns (`SinCos`), so a quarter turn or a mirror draws exactly what the
same geometry turned on the CPU draws. `IsRectilinear` (upright rectangles stay upright: scales, mirrors, quarter
turns), `MaxScale` (the larger singular value), `TryInvert` and `MapBounds` are what the scene and input use.
`DrawTransform` (32 bytes) is its form in clip entries.

## A node's transform

`Style` and the modifiers of the same names set a node's transform: `.Translate(x, y)`, `.Scale(s)` and `.Scale(x, y)`
(a negative scale mirrors), `.Rotate(degrees)`, `.Transform(AffineTransform)` and `.TransformOrigin(x, y)`, a fraction
of the node's box (the centre, `(0.5, 0.5)`, by default). Whatever order they are set in, they compose as CSS's
individual properties do: about the origin `o`, the matrix first, then the scale, then the turn, then the translation:
`q ↦ o + t + R·S·M·(q − o)` (`ResolvedStyle.MapIn`). Each is a property of its own (`StyleProperties.Translation`,
`Scale`, `Rotation`, `Matrix`, `TransformOrigin`; `Transform` is all five), set in state styles and transitioned: a turn
by its angle (0 to 360 turns once), a matrix by its components. A transform takes no part in layout.

## Painting through a transform

A node with a transform paints its subtree in one of two ways (`Node.PaintStyledTree`):

- **A translation with one positive scale**, as shown and as its transitions end, is painted at the scale its transitions
  end at, into the target's pixels: text is rasterised at that scale and edges are snapped there. While it animates, the
  renderer shows what was painted moved and scaled through a transform of the scene's; settled, there is none.
- **Any other map** (a turn, a skew, a mirror, uneven scales) is painted upright at `σ` times the current scale, where `σ`
  is the map's largest scale, doubled when the map is not rectilinear (`PaintContext.PaintedScaleOf`), and drawn through
  the scene's transform `R(y) = O + (L / σ)·(y − O) + s·m` about the node's origin `O` for the map `q ↦ L·q + m`
  (`PaintContext.PushTransform(painted, shown)`). Under a turn, text and images are rasterised at twice the scale they
  are shown at and sampled bilinearly, which keeps images sharp; a quarter turn or a mirror draws texels and edges exactly.
  Text is not resampled: under such a map each mono glyph is filled from its outline, tessellated once and kept
  (`GlyphMeshCache`), and covered by the GPU through the transform at any angle; colour glyphs (emoji) and glyphs
  the text system has no outline for stay sprites (see text.md). Under a scale and a translation glyphs are
  rasterised at the scale they are drawn at.
  A scale of zero is drawn through a millionth.

Painted at the map its transitions end at and shown at its current one, a transforming subtree paints once and replays
in every frame of the animation, as a scale transition always did. A range that pushes a transform replays too: the
push is recorded (`TransformRecord`: the map, the origin as whole pixels and a fraction, the shift) so that a replayed
push is bit for bit a fresh one, moved with the range (`TransformRecord.Moved`). A node's own transform is pushed in its
parent's range before the node tries to replay, and a style change marks the node's ancestors, so no ancestor replays
a transform no longer shown.

## In the scene

Clip entries carry the frames (`ClipRect`, 128 bytes; offsets in [`graphics.md`](graphics.md#scene)). An entry has its
own rectangle and radii in its own coordinates (`Shape`), the map from the target's pixels to them (`Frame`), the map of
the primitives that reference it to the target's pixels (`Transform`), its bounds in the target's pixels and an outer
entry (`Outer`), so that an entry is clipped by every entry it was pushed in, each in its frame: coverage is the product
of the chain's coverages. A chain is as long as the clips nested in different frames, and every renderer follows it to
its end: `Outer` is always an earlier entry, so the walk ends within the table. A clip pushed under a transform is a new
entry chained to the one around it; a transform pushed under a clip makes the current entry's `Transform` the composed map
(`Scene.AddUnpushedClip`: one clip record per entry, which keeps patched frames possible while transforms are in the
scene).

Order and culling follow what is drawn: a space begun under a transform, or one with a transform open, places what it
holds through the transforms open in it (`Space.Placing`), and a child space is placed in its parent's frame. A layer's
composite is in the target's pixels; under a transform its shape becomes an entry of its own frame chained to the
composite's, and its mask is mapped (`LayerMask.Transform`).

**Patched frames** take changes beside a transformed node and inside a settled scaled one; a candidate that pushes a
transform of the scene's, or is under one, paints a full frame (see [`graphics.md`](graphics.md#patched-frames-writing-what-changed-in-place)).

## In renderers

Every renderer (Metal, Direct3D 11, wgpu, WebGPU, WebGL 2 and the software renderer) draws a primitive in one of two
ways, by its clip entry's `Transform`: a translation with one positive scale maps its bounds and scales its lengths as
before, and shades in the target's pixels; any other map draws the primitive's own rectangle grown by its margin,
passes the local point to the fragment stage, and divides every length by `w = |inverse-transpose · n|` so that edges
keep a one-pixel ramp. The clip box is tested per fragment and `clip_coverage` walks the chain. `PORTING.md` gives the
struct, the chain and each stage; the per-backend checks are `TransformChecks` (`tests/Shared/Rendering`), which every
renderer's suite runs.

A layer effect's last pass is clipped as every other primitive is: the effect's host wrapper (Metal, Direct3D 11, wgpu,
WebGPU) is given the clip table and its composite's entry (`ClipIndex` and `ClipCount` in `EffectUniforms`, zero when the
entry needs no shape) and multiplies the pass's coverage (opacity, shape, and for a replacing pass the `k` of
`mix(D, op, k)`) by `clip_coverage` over the whole chain, each entry in its frame; the rectangle it covers is the
composite's bounds inside the entry's box. The software renderer does the same (`Shading.ClipChainCoverage`).
`EffectClipChecks` (`tests/Shared/Rendering`) draws a blend layer and an operator layer inside a clip turned by 30° with
rounded corners and a plain one in it.

## Into a sink

`IPaintSink.PushTransform` receives `PaintTransform.Matrix`, any affine map in the node's coordinates about its origin,
as shown; a sink draws what follows through it. `PaintTransform(translation, scale, pivot)` builds the old uniform form.

## Recordings under a transform

`PaintContext.DrawRecording(recording, transform, opacity)` draws a recording's primitives, painted once in their own
coordinates, through `transform` without painting them again: the scene pushes a `TransformRecord` (the transform's linear
part scaled by the ratio of the scale it is drawn at to the one it was recorded at), copies the recording's range inside
it, and pops, so every primitive and clip it copies carries the clip entry's transform like content painted under
`PushTransform(in AffineTransform)`. It is recorded at the device scale times the draw's scale (the square root of its
determinant) rounded up to a power of two, at most 16: a draw zoomed past the recorded octave records it again at the
next one, a draw at a quarter of it or less records it again smaller, and draws in between are not tessellated, shaped
or rasterised again. `PaintRecording.Invalidate` records it again on the next draw. Into a sink the delegate runs under `IPaintSink.PushTransform`. See "Retained paint" in
[Graphics](graphics.md).

## Input, bounds and popups

One map places a node in its parent (`Node.ToParent`): its transform as shown, the scale its parent applies to it (a
viewbox, a zoomed scroll view) and its position. Everything that places a node goes through it:

- **Hit testing** (`Node.HitTest`) takes the point into the node's coordinates through the inverse of its transform, so a
  node and its subtree are hit where they are drawn, by `.Translate` and `.Scale` as by a turn or a matrix; clips are
  tested in the node's coordinates; a node its transform flattens (a scale of zero, a matrix with no area) is not hit.
- **Pointer coordinates**: `Node.PointFromWindow` and `PointToWindow` (public), `PointerTracking.ToLocal`, and so every
  event's `Position` (`DragEventArgs.Position` included): a pointer moving right over a quarter-turned node moves down
  in it. A drag's `Total`, `Delta` and `WindowPosition` stay in window coordinates.
- **Bounds**: `Node.BoundsInWindow` is the smallest upright rectangle holding the node as drawn, part of the way through
  a transition; `SettledBoundsInWindow` is where it settles, through the transforms its transitions end at. A popup is
  anchored to where its anchor settles (`Popup.AnchorBounds`), and scrolling into view reveals where a node settles
  (`SettledBoundsIn`). `UITest` points at a node once it has settled (`FinishMoving`), as a person waits for a node
  sliding in before clicking it.
- **Hover** is taken again after a layout or a scroll moves content under a still pointer, not when only a transform
  changes: the pointer's next move takes it. A node that shrinks when hovered would otherwise flicker at its edge.
- **Accessibility**: each element's transform relative to its parent element is the affine map of the nodes between
  them (`SemanticRecord.Transform`, from `SemanticTree.ToWindow`), which AccessKit receives whole (its per-node
  affine); `AccessibleElement.Bounds` is the upright rectangle around the element as drawn. A parent its transform
  flattens places what is inside it at its origin with no size.

## Tests

`TransformTests` and `TransformChecks` (the scene and every renderer), `PaintRecordingTests` (recordings under a transform), `StyleTransformTests` (the style model, both ways
of painting, transitions against full repaints into a scene and a sink, allocation), `TransformHitTestTests` (input, bounds and
accessibility), `KeyedTabViewTests.ADraggedTabIsHitWhereItIsDrawnAndKeepsThePointItWasGrabbedAtUnderThePointer`,
`AccessKitTests.ATurnedElementCarriesItsWholeTransform`,
`RetainedPaintTests.ScrollingByWholePixelsReplaysTurnedAndScaledContentMoved`,
`PatchedFrameTests.AChangeBesideATurnedNodeOrInsideAScaledOneIsPatchedAndOneOfTheTurnedNodePaintsAFullFrame` and
`RandomChangesWithTurnsPatchAsAFullFrameBuilds` (retained and patched frames), and each renderer's `…TransformTests`.
