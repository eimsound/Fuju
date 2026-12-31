# `Fuju.Graphics`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`AffineTransform`](#affinetransform) | An affine map of the plane: a point `(x, y)` maps to `(M11 · x + M21 · y + OffsetX, M12 · x + M22 · y + OffsetY)`, the SVG matrix `(a, b, c, d, e, f)`. |
| [`Batch`](#batch) | A run of consecutive primitives of one kind that a renderer draws with a single instanced call. |
| [`Bitmap`](#bitmap) | Decoded pixels to draw, such as an image: premultiplied RGBA, rows top to bottom. |
| [`BlendMode`](#blendmode) | How a layer's contents are combined with what is already drawn behind it, as defined by the W3C "Compositing and Blending Level 1" specification. Pass one to `PaintContext.PushLayer`. |
| [`BlendModes`](#blendmodes) | The shader and the cached parameters that blend a layer with what is behind it by a `Graphics.BlendMode`. A blend layer is a one-pass effect chain: the shader reads the layer's own content and the backdrop (both premultiplied), takes the mode from the first parameter, and outputs `cs·(1−αb) + αs·αb·B(Cb, Cs)` with alpha `αs` (premultiplied). The renderer draws it source-over, which gives the W3C result `cs·(1−αb) + cb·(1−αs) + αs·αb·B(Cb, Cs)`. Applications blend a layer with `PaintContext.PushLayer`; the shader is public so that a renderer that does not run effect shaders (as the software renderer of `Fuju.Testing` does not) can recognise it by reference and compute the same result itself. |
| [`BoxShadow`](#boxshadow) | A box shadow, as in CSS `box-shadow`. Lengths are in logical pixels. |
| [`BrushWrap`](#brushwrap) | What an image brush reads outside the picture, along one axis. |
| [`CanvasContext`](#canvascontext) | What a `Fuju.CanvasNode`'s callback draws with: shapes, paths, strokes, text and images in the node's content box, and the theme in effect at the node to resolve tokens with. Valid only during the callback. |
| [`ClipRect`](#cliprect) | An entry of a scene's clip table: where the primitives that reference it are drawn (`ClipRect.Transform`), and what confines them (`ClipRect.Bounds`, a shape and the entries it chains to). |
| [`DashPattern`](#dashpattern) | The lengths of the dashes and gaps along a stroke, as SVG's `stroke-dasharray` and `stroke-dashoffset` give them. Lengths are in the path's own units, so the dashes scale and turn with the path. |
| [`DmaBufLayout`](#dmabuflayout) | How a surface lies in Linux DMA-BUFs (`ExternalTextureKind.DmaBuf`): its DRM format modifier and its planes, as PipeWire, V4L2, VA-API or GBM state them. |
| [`DmaBufPlane`](#dmabufplane) | One plane of a Linux DMA-BUF surface: the buffer it lies in, and where its rows are. |
| [`DrawTransform`](#drawtransform) | An affine map from the device pixels a primitive was painted in to the pixels of the target it is drawn into: `target = (M11 · x + M21 · y + OffsetX, M12 · x + M22 · y + OffsetY)`, as `Graphics.AffineTransform`. The transform of a subtree shown otherwise than it was painted: turned, skewed, mirrored, or moved and scaled while it animates, so that what it painted is drawn transformed without being painted again. |
| [`EffectPass`](#effectpass) | One step in a layer's 2D effect chain passed to `PaintContext.PushLayer`. |
| [`EffectPassKind`](#effectpasskind) | The kind of step represented by an `Graphics.EffectPass`. |
| [`EffectShader`](#effectshader) | A custom fragment shader attached to an `Graphics.EffectPass`, holding source code for each GPU backend against a versioned host shader contract. An instance is typically stored in a `static readonly` field by a library. |
| [`EffectSource`](#effectsource) | Identifies a texture input slot of an `Graphics.EffectPass`. |
| [`ExternalTexture`](#externaltexture) | A zero-copy GPU texture imported into an `Fuju.AppWindow`'s renderer from an external native surface. |
| [`ExternalTextureDescriptor`](#externaltexturedescriptor) | Describes a native GPU surface to import zero-copy into a window's renderer. |
| [`ExternalTextureKind`](#externaltexturekind) | Identifies the native handle kind carried by an `Graphics.ExternalTextureDescriptor`. |
| [`ExternalTexturePixelFormat`](#externaltexturepixelformat) | Pixel layout of an imported external GPU texture: the order of its channels. What its fourth channel holds is the descriptor's `ExternalTextureDescriptor.Alpha`. |
| [`ExternalTextureSync`](#externaltexturesync) | How the renderer waits for the producer of a surface shared between devices (`ExternalTextureDescriptor.Sync`). |
| [`ExternalTextureSyncKind`](#externaltexturesynckind) | How a shared Direct3D 11 surface is synchronised between the device that writes it and the renderer that draws it. |
| [`FrameDamage`](#framedamage) | What a frame changes on a window's surface, which the window works out and hands to `IRenderer.Render`: nothing, everything, or some rectangles; and what changed since any of the last few frames, for a renderer that draws into one of several buffers in turn. |
| [`IPaintSink`](#ipaintsink) | Receives what a window paints as drawing commands grouped by node, instead of a `Graphics.Scene`: for a platform whose system draws (a page's elements) and for tools that read what is painted. |
| [`IRenderer`](#irenderer) | Draws scenes to one surface. Each platform supplies its own implementation on its native graphics API. |
| [`ImageOrientation`](#imageorientation) | How a picture as stored is turned or mirrored to be shown upright: the eight orientations of EXIF's orientation tag, which are also a camera's quarter turns, with or without a front camera's mirror. A sprite's `PolySprite.Orientation`; `Graphics.ImageOrientations` converts and combines them. |
| [`ImageOrientations`](#imageorientations) | Converts and combines `Graphics.ImageOrientation`s, and places a turned picture in a box. |
| [`LayerComposite`](#layercomposite) | Draws an offscreen layer's content back into the layer it was painted in: with one opacity for the whole group, optionally confined to a rounded shape, and optionally running a backdrop/effect chain over what is already behind it or its own content. All coordinates are in device pixels. Created by `Scene.PopLayer`. |
| [`LayerEffectData`](#layereffectdata) | Describes one layer's effect chain inside a `Graphics.Scene`, with device-pixel metrics. |
| [`LayerInfo`](#layerinfo) | A layer of a scene: content drawn into its own target and composited back by a `Graphics.LayerComposite`. |
| [`LayerMask`](#layermask) | A path mask confining an offscreen layer's composite (see `LayerOptions.Mask`), rasterised alongside `Graphics.PathFill` into the frame's coverage texture (`Graphics.PathCoverageLayout`). CPU-only metadata. |
| [`LayerOperator`](#layeroperator) | How a layer's content is composited with what is already drawn behind it, so that one piece of content masks another: the Porter-Duff operators and two luminance mattes. Pass one to `PaintContext.PushLayer`. |
| [`LayerOperators`](#layeroperators) | The shader and the cached passes and parameters that composite a layer with what is behind it by a `Graphics.LayerOperator`. An operator layer is a one-pass effect chain: the shader reads the layer's own content as input 0 and the backdrop as input 1 (both premultiplied), takes the operator from the first parameter and outputs `op(S, D)`. The pass is marked as replacing the backdrop: a renderer draws it without blending and writes `mix(D, op(S, D), k)`, where `k` is the layer's opacity times its shape and clip coverage. Applications use `PaintContext.PushLayer`; the shader is public so that a renderer that does not run effect shaders (as the software renderer of `Fuju.Testing` does not) can recognise it by reference and compute the same result itself. |
| [`LayerOptions`](#layeroptions) | How a layer is composited back; the argument of `Scene.PushLayer`. Device pixels. |
| [`MonoSprite`](#monosprite) | A rectangle textured with a single-channel coverage mask and tinted with one colour. All coordinates are in device pixels. |
| [`NativeGraphicsApi`](#nativegraphicsapi) | Identifies the native GPU graphics API backing a window renderer. |
| [`NativeGraphicsDevice`](#nativegraphicsdevice) | Identifies the native GPU device associated with a window's renderer. |
| [`PaintBrush`](#paintbrush) | Describes how a `Graphics.PaintPath` is filled or stroked. |
| [`PaintBrushKind`](#paintbrushkind) | The kind of fill or stroke paint carried by a `Graphics.PaintBrush`. |
| [`PaintContext`](#paintcontext) | Turns a node tree into scene primitives. Nodes paint through it in logical pixels relative to their own top-left corner; it applies the accumulated translation, the logical-to-device scale and the current clip, snaps to device pixels and appends to the `Graphics.Scene` in back-to-front order. |
| [`PaintContext.TransformState`](#paintcontexttransformstate) | The state `PaintContext.PushTransform` replaces, which `PaintContext.PopTransform` puts back. |
| [`PaintFrame`](#paintframe) | Metadata for one painted frame received by an `Graphics.IPaintSink`. |
| [`PaintGlyphRun`](#paintglyphrun) | A shaped run of glyphs passed to `IPaintSink.DrawGlyphs`. |
| [`PaintLayer`](#paintlayer) | Describes an isolated compositing layer passed to `IPaintSink.PushLayer`. |
| [`PaintPath`](#paintpath) | Vector geometry and placement passed to `IPaintSink.DrawPath` and `IPaintSink.PushClip`. |
| [`PaintRecording`](#paintrecording) | Paint calls kept to be drawn again under any transform without running them again, for content whose shapes stay while its transforms animate (an animation's layers, a map). Created once with the delegate that paints it; drawn with `PaintContext.DrawRecording`. |
| [`PaintTransform`](#painttransform) | A shown transform passed to `IPaintSink.PushTransform`: an affine map of the logical coordinates relative to the enclosing node (those every command inside it uses), applied to what the commands up to the matching `IPaintSink.PopTransform` draw. |
| [`PathBlurDraw`](#pathblurdraw) | One draw of the blur pass (see `Graphics.PathCoverageLayout`): covers `PathBlurDraw.Scissor` of layer `PathBlurDraw.Layer` of the blur texture, single-sampled and unblended, with the blur fragment of its uniforms. |
| [`PathColorDraw`](#pathcolordraw) | One draw of the colour pass (see `Graphics.PathCoverageLayout`), inside `PathColorDraw.Scissor` of layer `PathColorDraw.Layer` of the colour texture. |
| [`PathColorDrawKind`](#pathcolordrawkind) | What a draw of the colour pass does (see `Graphics.PathColorDraw`). |
| [`PathCoverageDraw`](#pathcoveragedraw) | One draw of a coverage pass (see `Graphics.PathCoverageLayout`): a piece of a path, its triangles filled into the stencil inside `PathCoverageDraw.Scissor` of layer `PathCoverageDraw.Layer` and then covered with `PathCoverageDraw.Alpha` where the stencil is not zero. |
| [`PathCoverageLayout`](#pathcoveragelayout) | What a renderer needs to draw a scene's paths (see `Graphics.PathFill`) into textures of its own before the scene: a rectangle of those textures for every path that can be seen, the path's triangles mapped there, and the draws that fill them. Shared by every renderer, so that they all place, map and paint paths alike. |
| [`PathFill`](#pathfill) | A path: triangles drawn with four samples per pixel, filled with one colour or painted shape by shape. All coordinates are in device pixels. |
| [`PathMeasure`](#pathmeasure) | Measures a path by its length: where the point a distance along it falls, and which way the path runs there. It is what lays text, dashes or a moving marker along a curve. |
| [`PathOutlines`](#pathoutlines) | Strokes with round ends built as filled outlines, for shapes that must not need the stroker (`Graphics.PathStroker`, about 10 KB): the glyphs, and the controls that animate them or draw arcs. Every contour runs clockwise (with y down), as a circle from `PathBuilder.AddCircle` does, so that pieces that overlap add up under the non-zero rule. |
| [`PathPaint`](#pathpaint) | One paint of a piece of a colour path (see `Graphics.PathFill`): drawn where the piece fills a sample, blended over what the paints and pieces before it drew there, except a shadow, which is drawn wherever it falls. |
| [`PathPaintKind`](#pathpaintkind) | What a paint of a `Graphics.PathPiece` draws where the piece fills (see `Graphics.PathPaint`). |
| [`PathPaintUniforms`](#pathpaintuniforms) | What a fragment of the blur and colour passes reads (see `Graphics.PathCoverageLayout`), laid out for a uniform buffer: `PathPaintUniforms` in the shaders. 432 bytes. |
| [`PathPaintUniforms.StopColorArray`](#pathpaintuniformsstopcolorarray) | Sixteen colours. |
| [`PathPaintUniforms.StopOffsetArray`](#pathpaintuniformsstopoffsetarray) | Sixteen offsets, four to a vector. |
| [`PathPiece`](#pathpiece) | One piece of a `Graphics.PathFill`: a run of triangles filled under one rule, either drawn at one alpha over the pieces before it, as an SVG renderer paints separate paths of one colour, or painted with its paints, as one shape of a colour path. |
| [`PolySprite`](#polysprite) | A rectangle textured from a colour texture (an image or a colour glyph), with an optional tint, rounded corners and nearest-texel sampling. All coordinates are in device pixels. |
| [`PrimitiveKind`](#primitivekind) | The kinds of primitive a scene can hold. |
| [`Quad`](#quad) | A filled rectangle. All coordinates are in device pixels with the origin at the top-left of the surface. |
| [`Scene`](#scene) | What patched frames wrote in the arrays a renderer reads, so that it copies only that to the GPU. |
| [`SceneEffectPass`](#sceneeffectpass) | A resolved pass of a layer effect chain in `Scene.EffectPasses`, in device pixels. |
| [`SceneRanges`](#sceneranges) | The parts of one of a `Graphics.Scene`'s arrays that a renderer copies to the GPU: ranges of elements in ascending order, none empty and none touching another. `Scene.GetChanges` says when it is all of the array. |
| [`SceneRanges.Enumerator`](#scenerangesenumerator) | Enumerates `Graphics.SceneRanges`. |
| [`ShadowPrimitive`](#shadowprimitive) | The shadow of a rounded box: a rounded rectangle blurred with a Gaussian, drawn outside the box (a drop shadow) or inside it (an inset shadow). All coordinates are in device pixels. |
| [`StrokeCap`](#strokecap) | The shape of the ends of an open stroke (SVG `stroke-linecap`). |
| [`StrokeJoin`](#strokejoin) | The shape of a stroke where two of its lines or curves meet at an angle (SVG `stroke-linejoin`). |
| [`TextureAlpha`](#texturealpha) | What the fourth channel of a texture a sprite draws holds. |
| [`TextureFit`](#texturefit) | A picture placed in a box (`ImageOrientations.Fit`): the part of it that shows, and where. |
| [`TextureFormat`](#textureformat) | The pixel layout of a renderer texture. |
| [`TextureId`](#textureid) | Identifies a texture owned by a renderer. Zero is never a valid texture. |
| [`Underline`](#underline) | A straight or wavy line, such as an underline, a strikethrough or a spelling squiggle. All coordinates are in device pixels. |
| [`VideoColorMatrix`](#videocolormatrix) | The matrix that turns a video's luma and chroma (Y'CbCr) into RGB. |
| [`VideoColorRange`](#videocolorrange) | The range of a video's 8-bit samples. |
| [`VideoColorimetry`](#videocolorimetry) | How a video's Y'CbCr samples map to RGB: the matrix and the range. |
| [`VideoPixelFormat`](#videopixelformat) | How a video frame's 8-bit Y'CbCr samples are laid out in memory. |
| [`VideoTexture`](#videotexture) | Video frames for a window's renderer, written as 8-bit NV12 planes (a full-size luma plane and a half-size plane of interleaved Cb and Cr) or packed YUY2 (`Graphics.VideoPixelFormat`) and turned into RGB on the GPU: the frames of a decoder or a camera that does not hand out GPU surfaces, drawn without converting their colours on the CPU. On Android a decoder's hardware buffers are drawn as they are, on the GPU (`VideoTexture.Update`). Created with `AppWindow.CreateVideoTexture` where `AppWindow.SupportsVideoTexture`; drawn with `CanvasContext.DrawVideoTexture`. |

## AffineTransform

`readonly struct AffineTransform : IEquatable<AffineTransform>`

An affine map of the plane: a point `(x, y)` maps to `(M11 · x + M21 · y + OffsetX, M12 · x + M22 · y + OffsetY)`, the SVG matrix `(a, b, c, d, e, f)`.

**Constructors**

- `AffineTransform(float M11, float M12, float M21, float M22, float OffsetX, float OffsetY)`: Creates a transform from its six coefficients.

**Properties**

- `bool IsIdentity { get; }`: Whether the map leaves every point where it is.
- `bool IsInvertible { get; }`: Whether the map can be undone: its determinant is neither zero nor too small to divide by, and it is finite.
- `bool IsRectilinear { get; }`: Whether the map takes every axis-aligned rectangle to an axis-aligned rectangle: scales of the axes (mirrors included), quarter turns and moves, and nothing that turns by another angle or skews.
- `bool IsTranslation { get; }`: Whether the map only moves points.
- `float Determinant { get; }`: The determinant of the linear part: the factor areas are scaled by, negative for a map that mirrors.
- `float M11 { get; }`: How much x changes per unit of the source's x (SVG `a`).
- `float M12 { get; }`: How much y changes per unit of the source's x (SVG `b`).
- `float M21 { get; }`: How much x changes per unit of the source's y (SVG `c`).
- `float M22 { get; }`: How much y changes per unit of the source's y (SVG `d`).
- `float MaxScale { get; }`: The largest factor any length is scaled by (the larger singular value of the linear part): the scale at which something drawn through the map should be rasterised to lose no detail.
- `float OffsetX { get; }`: The x the source's origin maps to (SVG `e`).
- `float OffsetY { get; }`: The y the source's origin maps to (SVG `f`).
- `static AffineTransform Identity { get; }`: The map that leaves every point where it is.

**Methods**

- `AffineTransform Then(in AffineTransform next)`: The map that applies this one and then `next`.
- `Point Map(Point p)`: A point mapped.
- `Point MapVector(Point v)`: A vector mapped: its direction and length, without the offset.
- `Rect MapBounds(in Rect r)`: The smallest axis-aligned rectangle holding the rectangle mapped.
- `bool Equals(AffineTransform other)`: (Inherited documentation.)
- `bool TryInvert(out AffineTransform inverse)`: The map that undoes this one, if there is one (`AffineTransform.IsInvertible`).
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static AffineTransform CreateRotation(float radians, Point centre = default)`: A rotation by `radians`, clockwise on the screen, about a centre (the origin by default).
- `static AffineTransform CreateRotationDegrees(float degrees, Point centre = default)`: A rotation by `degrees`, clockwise on the screen, about a centre (the origin by default).
- `static AffineTransform CreateScale(float scale, Point centre = default)`: A uniform scale about a centre (the origin by default).
- `static AffineTransform CreateScale(float scaleX, float scaleY, Point centre = default)`: A scale of each axis about a centre (the origin by default).
- `static AffineTransform CreateSkew(float radiansX, float radiansY, Point centre = default)`: A skew: x moves by `tan() · y` and y by `tan() · x`, as CSS's `skew()`, about a centre (the origin by default).
- `static AffineTransform CreateTranslation(float x, float y)`: A move by `x` and `y`.

**Operators**

- `static AffineTransform operator *(in AffineTransform first, in AffineTransform second)`: The map that applies `first` and then `second`.
- `static bool operator !=(AffineTransform left, AffineTransform right)`: Whether two transforms differ.
- `static bool operator ==(AffineTransform left, AffineTransform right)`: Whether two transforms are equal.


## Batch

`readonly struct Batch : IEquatable<Batch>`

A run of consecutive primitives of one kind that a renderer draws with a single instanced call.

**Constructors**

- `Batch(PrimitiveKind Kind, int Start, int Count, TextureId Texture)`: Creates a batch in layer zero.

**Properties**

- `PrimitiveKind Kind { get; init; }`: The primitive kind.
- `TextureId Texture { get; init; }`: The texture to bind; default for kinds that do not sample one.
- `int Count { get; init; }`: The number of primitives.
- `int Layer { get; init; }`: The layer the batch is drawn into, an index in `Scene.Layers`. Zero without layers.
- `int Start { get; init; }`: Index of the first primitive in the scene's list for that kind.

**Methods**

- `bool Equals(Batch other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Batch left, Batch right)`: Whether two batches differ.
- `static bool operator ==(Batch left, Batch right)`: Whether two batches are equal.


## Bitmap

`sealed class Bitmap : IDisposable`

Decoded pixels to draw, such as an image: premultiplied RGBA, rows top to bottom.

**Constructors**

- `Bitmap(int width, int height, ReadOnlySpan<byte> premultipliedRgba)`: Creates a bitmap from premultiplied RGBA pixels, which are copied.

**Properties**

- `ReadOnlySpan<byte> Pixels { get; }`: The pixels: `Width * Height * 4` bytes, rows top to bottom, red, green, blue, alpha, premultiplied.
- `bool IsDisposed { get; }`: Whether the bitmap has been disposed.
- `int Height { get; }`: The height, in pixels.
- `int Version { get; }`: A number that changes whenever the pixels do: what a holder of a copy compares to know its copy is stale.
- `int Width { get; }`: The width, in pixels.

**Methods**

- `static Bitmap FromStraightRgba(int width, int height, ReadOnlySpan<byte> rgba)`: Creates a bitmap from straight-alpha RGBA pixels, premultiplying them.
- `void Dispose()`: Releases the bitmap's pixels and its textures in every window. Drawing it afterwards throws. A window whose last frame drew it, or whose `Graphics.IPaintSink` holds a node that drew it (as for `Bitmap.Update`), paints everything again.
- `void Update(ReadOnlySpan<byte> premultipliedRgba)`: Replaces the pixels, keeping the size: every window that holds the bitmap writes them into the same texture or atlas slot, and a window whose last frame drew it renders again. A window that paints into an `Graphics.IPaintSink` draws a frame, in which its sink sees the new `Bitmap.Version`, when what its sink holds draws the bitmap: a node painted or retained in its last frame, or one inside such a node, drew it the last time it was painted. Nothing allocates.


## BlendMode

`enum BlendMode : byte`

How a layer's contents are combined with what is already drawn behind it, as defined by the W3C "Compositing and Blending Level 1" specification. Pass one to `PaintContext.PushLayer`.

**Fields**

- `Color = 14`: The hue and saturation of the layer with the luminosity of the backdrop.
- `ColorBurn = 7`: The backdrop is darkened to reflect the layer's colour.
- `ColorDodge = 6`: The backdrop is brightened to reflect the layer's colour.
- `Darken = 4`: The darker of the two colours in each channel.
- `Difference = 10`: The absolute difference of the two colours in each channel.
- `Exclusion = 11`: Like `BlendMode.Difference` with lower contrast.
- `HardLight = 8`: Multiplies or screens depending on how light the layer's colour is.
- `HardMix = 17`: Each channel is 1 where the layer's and the backdrop's colours add up to 1 or more and 0 elsewhere: `B(Cb, Cs) = Cs + Cb ≥ 1 ? 1 : 0` on unpremultiplied colours, composited as the separable W3C modes are. After Effects' and Photoshop's "hard mix", Lottie's blend mode 17 (Skottie's `hardMix` blender, `min(floor(Cs + Cb), 1)`).
- `Hue = 12`: The hue of the layer with the saturation and luminosity of the backdrop.
- `Lighten = 5`: The lighter of the two colours in each channel.
- `Luminosity = 15`: The luminosity of the layer with the hue and saturation of the backdrop.
- `Multiply = 1`: The colours are multiplied, so the result is never lighter than either.
- `Normal = 0`: The layer is drawn over what is behind it; the layer's colours are not mixed with the backdrop's.
- `Overlay = 3`: Multiplies or screens depending on how light the backdrop is.
- `PlusLighter = 16`: The colours and the alpha are added, each at most 1: `min(1, S + D)` on premultiplied values. Lottie's "add" blend. A layer with this mode is composited as a `LayerOperator.Plus` operator layer, because the sum cannot be produced by drawing over the backdrop; a paint sink still receives `BlendMode.PlusLighter`.
- `Saturation = 13`: The saturation of the layer with the hue and luminosity of the backdrop.
- `Screen = 2`: The colours are inverted, multiplied and inverted again, so the result is never darker than either.
- `SoftLight = 9`: A softer `BlendMode.HardLight`: darkens or lightens the backdrop depending on the layer's colour.


## BlendModes

`static class BlendModes`

The shader and the cached parameters that blend a layer with what is behind it by a `Graphics.BlendMode`. A blend layer is a one-pass effect chain: the shader reads the layer's own content and the backdrop (both premultiplied), takes the mode from the first parameter, and outputs `cs·(1−αb) + αs·αb·B(Cb, Cs)` with alpha `αs` (premultiplied). The renderer draws it source-over, which gives the W3C result `cs·(1−αb) + cb·(1−αs) + αs·αb·B(Cb, Cs)`. Applications blend a layer with `PaintContext.PushLayer`; the shader is public so that a renderer that does not run effect shaders (as the software renderer of `Fuju.Testing` does not) can recognise it by reference and compute the same result itself.

**Fields**

- `static readonly EffectShader Shader`: The shader, the same on every renderer that runs effect shaders.


## BoxShadow

`readonly struct BoxShadow : IEquatable<BoxShadow>`

A box shadow, as in CSS `box-shadow`. Lengths are in logical pixels.

**Constructors**

- `BoxShadow(float OffsetX, float OffsetY, float Blur, float Spread, Color Color, bool Inset = false)`: Describes a shadow.

**Properties**

- `Color Color { get; init; }`: The colour.
- `bool Inset { get; init; }`: Whether the shadow is drawn inside the box instead of outside it.
- `float Blur { get; init; }`: The blur radius, as in CSS: the Gaussian's standard deviation is half of it.
- `float OffsetX { get; init; }`: How far the shadow is moved right.
- `float OffsetY { get; init; }`: How far the shadow is moved down.
- `float Spread { get; init; }`: How much the shape grows (shrinks, for an inset shadow) before it is blurred.

**Methods**

- `bool Equals(BoxShadow other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(BoxShadow left, BoxShadow right)`: Whether two shadows differ.
- `static bool operator ==(BoxShadow left, BoxShadow right)`: Whether two shadows are equal.


## BrushWrap

`enum BrushWrap : byte`

What an image brush reads outside the picture, along one axis.

**Fields**

- `Clamp = 0`: The picture's edge texel, as far as the shape reaches.
- `Mirror = 2`: The picture repeated, every other copy mirrored along the axis, so that copies meet edge to edge in the same colour.
- `Repeat = 1`: The picture repeated.


## CanvasContext

`sealed class CanvasContext`

What a `Fuju.CanvasNode`'s callback draws with: shapes, paths, strokes, text and images in the node's content box, and the theme in effect at the node to resolve tokens with. Valid only during the callback.

**Constructors**

None that is public or protected.

**Properties**

- `Color Foreground { get; }`: The foreground the node inherits (`.Foreground(...)`, a state style above it), else the theme's primary text colour: what text and icons here would be drawn in.
- `Size Size { get; }`: The size of the content box drawn in, in logical pixels.
- `Theme Theme { get; }`: The theme in effect at the node: the window's theme with every `.Theme(...)` above the node applied.
- `bool IsDisabled { get; }`: Whether the node or an ancestor is disabled, for a drawing that dims itself as controls do.
- `bool IsRightToLeft { get; }`: Whether the node lays out right to left; see `CanvasContext.FromStart`.
- `bool ReducesTransparency { get; }`: Whether translucent surfaces in the window fall back to solid fills: follows `AppTheme.ReducesTransparency` and the system's setting.
- `float Scale { get; }`: Device pixels per logical pixel where the canvas is drawn now (the window's scale, times any paint-time scale).

**Methods**

- `Color Resolve(ColorToken token)`: A colour token's value in the theme in effect at the node.
- `PathBuilder NewPath()`: An empty path builder of this canvas, for one shape drawn in this run of the callback: build it, then fill or stroke it here. The canvas keeps its builders between runs (a replayed frame draws from their rasterised shapes), so the callback allocates nothing once they exist; never keep one for later.
- `Size DrawText(string text, Point origin, Color color, float fontSize = 0f, int weight = 0)`: Draws one line of text with its top-left corner at `origin`, in the font the node inherits (its family; the size and weight given here when they are set). The text is shaped with the window's text system, in the node's direction, and kept while the callback keeps drawing it.
- `Size DrawTextOnBaseline(string text, Point origin, Color color, float fontSize = 0f, int weight = 0)`: Draws one line of text as `CanvasContext.DrawText` does, with its baseline at `origin`'s y instead of its box's top there: for texts of different sizes on one line, and labels on an axis or a ruled line.
- `Size MeasureText(string text, float fontSize = 0f, int weight = 0)`: The size of the box a line of text would take, for aligning it at its end or centre before drawing it.
- `TextLine MeasureTextLine(string text, float fontSize = 0f, int weight = 0)`: Where the baseline of a line of text and the middle of its letters are, down from the top of the box `CanvasContext.MeasureText` measures: to centre something beside the letters, or the letters in something.
- `bool Supports(EffectShader shader)`: Returns whether the active renderer supports executing `shader`.
- `float FromStart(float distance)`: The physical x of a point `distance` logical pixels from the content box's start edge: the left edge in left-to-right layout, the right edge in right-to-left layout. A drawing that places its x coordinates with it mirrors with the layout.
- `float Resolve(MetricToken token)`: A metric token's value in the theme in effect at the node, in logical pixels.
- `void DrawExternalTexture(ExternalTexture texture, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1f, bool nearest = false, ImageOrientation orientation = ImageOrientation.Normal)`: Draws an external GPU texture scaled into a rectangle, optionally rounded, translucent and turned.
- `void DrawExternalTexture(ExternalTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest = false, ImageOrientation orientation = ImageOrientation.Normal)`: Draws part of an external GPU texture scaled into a rectangle, tinted, optionally rounded and turned.
- `void DrawImage(Bitmap bitmap, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1f)`: Draws a bitmap scaled into a rectangle, optionally rounded and translucent.
- `void DrawLine(Point from, Point to, Color color, float width = 1f, StrokeCap cap = StrokeCap.Butt)`: Draws a straight line of a width centred on the segment. A horizontal or vertical line with butt ends is a rectangle snapped to device pixels (a crisp grid line); any other is a stroke.
- `void DrawRecording(PaintRecording recording, in AffineTransform transform, float opacity = 1f)`: Draws a recording where `transform` maps it (see `PaintContext.DrawRecording`).
- `void DrawRect(Rect bounds, Color fill, Color border, float borderWidth, CornerRadii cornerRadii = default)`: Fills a rectangle, rounded or not, and draws a border of one width inside it, as a node's background and border are drawn. Either colour may be transparent.
- `void DrawVideoTexture(VideoTexture texture, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1f, ImageOrientation orientation = ImageOrientation.Normal)`: Draws the last frame written to a video texture, scaled into a rectangle, optionally rounded, translucent and turned.
- `void DrawVideoTexture(VideoTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, ImageOrientation orientation = ImageOrientation.Normal)`: Draws part of the last frame written to a video texture into a rectangle, tinted, optionally rounded and turned.
- `void FillCircle(Point center, float radius, Color color)`: Fills a circle.
- `void FillPath(PathBuilder path, Color color)`: Fills a shape built in a builder from `CanvasContext.NewPath`, in logical pixels.
- `void FillPath(VectorPath path, Color color, Point origin = default, float scale = 1f)`: Fills a path whose point (0, 0) is at `origin`, scaled by `scale` logical pixels per unit.
- `void FillRect(Rect bounds, Color color)`: Fills a rectangle with one colour.
- `void FillRect(Rect bounds, in PaintBrush brush)`: Fills a rectangle with a brush: a colour or a gradient, in the canvas's logical pixels like the rectangle. A stroked brush (`PaintBrush.Stroked`) strokes the rectangle's outline instead, as a gradient border.
- `void FillRoundedRect(Rect bounds, CornerRadii cornerRadii, Color color)`: Fills a rectangle with rounded corners.
- `void FillRoundedRect(Rect bounds, CornerRadii cornerRadii, in PaintBrush brush)`: Fills a rectangle with rounded corners with a brush; see `CanvasContext.FillRect`.
- `void PopClip()`: Ends the innermost clip started by `CanvasContext.PushClip` or its overloads.
- `void PopLayer()`: Ends the innermost group started by `CanvasContext.PushLayer` or its overloads.
- `void PushClip(IShape shape)`: Confines what is drawn until the matching `CanvasContext.PopClip` to an `Fuju.IShape` sized to the content box.
- `void PushClip(IShape shape, Rect bounds)`: Confines what is drawn until the matching `CanvasContext.PopClip` to an `Fuju.IShape` resolved within `bounds`.
- `void PushClip(PathBuilder path)`: Confines what is drawn until the matching `CanvasContext.PopClip` to a shape built in a builder from `CanvasContext.NewPath`, in logical pixels.
- `void PushClip(Rect bounds, CornerRadii cornerRadii = default)`: Confines what is drawn until the matching `CanvasContext.PopClip` to a rectangle, rounded or not, inside the current clip. Clips the callback leaves open are closed after it.
- `void PushClip(VectorPath path, Point origin = default, float scale = 1f)`: Confines what is drawn until the matching `CanvasContext.PopClip` to a `Fuju.VectorPath` whose point (0, 0) is at `origin`, scaled by `scale` logical pixels per unit.
- `void PushLayer(Rect bounds, BlendMode mode, float opacity = 1f)`: Starts a layer confined to a rectangle whose contents are combined with what is drawn behind it by `mode`; `BlendMode.Normal` where the renderer cannot blend.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, BlendMode mode, float opacity = 1f)`: Starts a layer confined to a rounded rectangle whose contents are combined with what is drawn behind it by `mode`; `BlendMode.Normal` where the renderer cannot blend.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, EffectPass pass, ReadOnlySpan<Vector4> parameters = default, float opacity = 1f)`: Starts a shaped layer executing one 2D effect pass until the matching `CanvasContext.PopLayer`.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, LayerOperator op, float opacity = 1f)`: Starts a layer confined to a rounded rectangle whose contents are composited with what is drawn behind it by `op`, replacing it inside the shape; a plain layer where the renderer cannot.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, ReadOnlySpan<EffectPass> passes, ReadOnlySpan<Vector4> parameters = default, float opacity = 1f)`: Starts a shaped layer executing a 2D effect chain until the matching `CanvasContext.PopLayer`.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, float opacity = 1f)`: Starts a shaped layer confined to a rounded rectangle and composited at `opacity`.
- `void PushLayer(Rect bounds, LayerOperator op, float opacity = 1f)`: Starts a layer confined to a rectangle whose contents are composited with what is drawn behind it by `op`, replacing it inside the rectangle; a plain layer where the renderer cannot.
- `void PushLayer(float opacity)`: Starts a group drawn offscreen and composited at an opacity until the matching `CanvasContext.PopLayer`, so that its overlapping shapes do not show through one another. Layers the callback leaves open are closed after it.
- `void StrokePath(PathBuilder path, Color color, float width, StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, DashPattern? dash = null, bool nonScaling = false)`: Strokes a shape built in a builder from `CanvasContext.NewPath`, in logical pixels; `dash` cuts the stroke into dashes, and `nonScaling` keeps the width and the dashes in the window's logical pixels under a transform that scales the canvas.
- `void StrokePath(VectorPath path, Color color, float width, StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, Point origin = default, float scale = 1f, DashPattern? dash = null, bool nonScaling = false)`: Strokes a path whose point (0, 0) is at `origin`; the width and the `dash` lengths are in the path's units, or with `nonScaling` in logical pixels whatever scales the path (SVG's `non-scaling-stroke`; see `PaintContext.StrokePath`).
- `void StrokePolyline(ReadOnlySpan<Point> points, Color color, float width = 1f, StrokeJoin join = StrokeJoin.Round, StrokeCap cap = StrokeCap.Round)`: Strokes the open line through a sequence of points, as a line chart draws its series.


## ClipRect

`struct ClipRect`

An entry of a scene's clip table: where the primitives that reference it are drawn (`ClipRect.Transform`), and what confines them (`ClipRect.Bounds`, a shape and the entries it chains to).

**Fields**

- `CornerRadii CornerRadii`: The corner radii of the shape, in the shape's coordinates. Zero for a plain rectangle.
- `DrawTransform Frame`: The map from the target's pixels to the coordinates of `ClipRect.Shape`: the identity (and a default value) for a shape in the target's pixels, otherwise the inverse of the transform it was pushed under.
- `DrawTransform Transform`: How the coordinates of the primitives that reference this entry map to the target's pixels. A default value (all zero) is the identity: `Scene.AddClip` stores it as one.
- `Rect Bounds`: A box in the target's pixels holding everything the entry lets through: its shape (mapped) and its chain cut by one another. For a clip in the target's frame without a chain, the clip rectangle itself.
- `Rect Shape`: The clip's rounded rectangle, in the coordinates `ClipRect.Frame` maps to. Empty: `ClipRect.Bounds`.
- `uint Outer`: The index of another entry whose shape confines the primitives too, or zero: always an earlier entry than this one, so that a renderer follows the chain to its end, however long, and the walk ends within the table.

**Properties**

- `bool NeedsShape { get; }`: Whether the entry's shapes must be evaluated at each pixel: its shape is rounded, in another frame than the target's, or chained. Otherwise `ClipRect.Bounds` alone is the clip.


## DashPattern

`sealed class DashPattern : IEquatable<DashPattern>`

The lengths of the dashes and gaps along a stroke, as SVG's `stroke-dasharray` and `stroke-dashoffset` give them. Lengths are in the path's own units, so the dashes scale and turn with the path.

**Constructors**

- `DashPattern(ReadOnlySpan<float> intervals, float offset = 0f)`: Makes a pattern, copying `intervals`.

**Properties**

- `ReadOnlySpan<float> Intervals { get; }`: The lengths of dash, gap, dash, gap and so on, an even number of them; empty when the pattern `DashPattern.IsSolid`.
- `bool IsSolid { get; }`: Whether the pattern draws the stroke whole: it had no intervals, an invalid one, or they were all zero.
- `float Length { get; }`: The length of one repeat of the pattern, in path units; zero when it `DashPattern.IsSolid`.
- `float Offset { get; }`: How far into the pattern each subpath starts, in path units.

**Methods**

- `bool Equals(DashPattern? other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)


## DmaBufLayout

`readonly struct DmaBufLayout : IEquatable<DmaBufLayout>`

How a surface lies in Linux DMA-BUFs (`ExternalTextureKind.DmaBuf`): its DRM format modifier and its planes, as PipeWire, V4L2, VA-API or GBM state them.

**Constructors**

- `DmaBufLayout(ulong modifier, params scoped ReadOnlySpan<DmaBufPlane> planes)`: Creates a layout.

**Fields**

- `const int MaxPlanes = 4`: The most planes a surface has.
- `const ulong LinearModifier = 0`: The modifier of rows one after another (`DRM_FORMAT_MOD_LINEAR`), as a camera or the CPU writes them.

**Properties**

- `DmaBufPlane this[int index] { get; }`: A plane.
- `int PlaneCount { get; }`: The number of planes; 0 for a default value, which describes no surface.
- `ulong Modifier { get; }`: The DRM format modifier.

**Methods**

- `bool Equals(DmaBufLayout other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(DmaBufLayout left, DmaBufLayout right)`: Checks whether two layouts differ.
- `static bool operator ==(DmaBufLayout left, DmaBufLayout right)`: Checks whether two layouts are equal.


## DmaBufPlane

`readonly struct DmaBufPlane : IEquatable<DmaBufPlane>`

One plane of a Linux DMA-BUF surface: the buffer it lies in, and where its rows are.

**Constructors**

- `DmaBufPlane(int fileDescriptor, int offset, int stride)`: Creates a plane.

**Properties**

- `int FileDescriptor { get; }`: The DMA-BUF's file descriptor.
- `int Offset { get; }`: Bytes from the start of the buffer to the plane.
- `int Stride { get; }`: Bytes from one row to the next.

**Methods**

- `bool Equals(DmaBufPlane other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(DmaBufPlane left, DmaBufPlane right)`: Checks whether two planes differ.
- `static bool operator ==(DmaBufPlane left, DmaBufPlane right)`: Checks whether two planes are equal.


## DrawTransform

`struct DrawTransform : IEquatable<DrawTransform>`

An affine map from the device pixels a primitive was painted in to the pixels of the target it is drawn into: `target = (M11 · x + M21 · y + OffsetX, M12 · x + M22 · y + OffsetY)`, as `Graphics.AffineTransform`. The transform of a subtree shown otherwise than it was painted: turned, skewed, mirrored, or moved and scaled while it animates, so that what it painted is drawn transformed without being painted again.

**Constructors**

- `DrawTransform(float m11, float m12, float m21, float m22, float offsetX, float offsetY)`: Creates a transform from its six coefficients (see `Graphics.AffineTransform`).
- `DrawTransform(float scale, float offsetX, float offsetY)`: Creates a uniform scale followed by an offset.
- `DrawTransform(in AffineTransform t)`: Creates the transform of an `Graphics.AffineTransform`.

**Fields**

- `float M11`: How much x changes per unit of the source's x.
- `float M12`: How much y changes per unit of the source's x.
- `float M21`: How much x changes per unit of the source's y.
- `float M22`: How much y changes per unit of the source's y.
- `float OffsetX`: The horizontal offset, in target pixels.
- `float OffsetY`: The vertical offset, in target pixels.

**Properties**

- `AffineTransform Affine { get; }`: The same map as an `Graphics.AffineTransform`.
- `bool IsIdentity { get; }`: Whether this is the identity.
- `bool IsRectilinear { get; }`: Whether the map keeps rectangles axis-aligned (see `AffineTransform.IsRectilinear`).
- `bool IsScaleTranslate { get; }`: Whether the map is a positive uniform scale followed by an offset, under which a primitive is shaded in the target's pixels with its lengths scaled by `DrawTransform.Scale`.
- `float Scale { get; }`: The scale lengths are multiplied by: exact for a uniform scale with turns and mirrors; for any other map, the square root of the area factor.
- `static DrawTransform Identity { get; }`: The identity.

**Methods**

- `DrawTransform After(in DrawTransform inner)`: This transform applied after `inner`.
- `DrawTransform Inverse()`: The transform that undoes this one; the identity for one that cannot be undone.
- `Point Map(Point p)`: A point mapped to the target.
- `Rect Map(in Rect r)`: The smallest axis-aligned rectangle holding a rectangle mapped to the target; exactly the rectangle mapped when the map keeps rectangles axis-aligned.
- `Rect Unmap(in Rect r)`: The smallest rectangle of the primitives' coordinates whose map holds a rectangle of the target.
- `bool Equals(DrawTransform other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(DrawTransform left, DrawTransform right)`: Whether two transforms differ.
- `static bool operator ==(DrawTransform left, DrawTransform right)`: Whether two transforms are equal.


## EffectPass

`readonly struct EffectPass : IEquatable<EffectPass>`

One step in a layer's 2D effect chain passed to `PaintContext.PushLayer`.

**Fields**

- `const int MaxParameters = 64`: The maximum number of `Numerics.Vector4` parameters read by one custom shader pass (1 KB).
- `const int MaxPasses = 8`: The maximum number of caller-supplied passes in one layer effect chain.

**Properties**

- `EffectPassKind Kind { get; }`: The kind of pass.
- `EffectShader? CustomShader { get; }`: For a `EffectPassKind.Shader` pass, the custom shader; otherwise `null`.
- `EffectSource Input { get; }`: The first input source: the content of a composite pass, what a blur pass blurs, or the source bound to `fuju_input0` on a shader pass.
- `EffectSource SecondInput { get; }`: The second input source: the backdrop of a composite pass, or the source bound to `fuju_input1` on a shader pass.
- `float BlurRadius { get; }`: For a `EffectPassKind.Blur` pass, the standard deviation in logical pixels.
- `int ParameterCount { get; }`: For a `EffectPassKind.Shader` pass, the number of `Numerics.Vector4` parameters read.
- `int ParameterOffset { get; }`: For a `EffectPassKind.Shader` pass, the starting offset in the parameters span.

**Methods**

- `bool Equals(EffectPass other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static EffectPass Blur(float radius, EffectSource input)`: Creates a separable Gaussian blur pass of standard deviation `radius` (in logical pixels) over `input`. Zero radius copies the input without blurring.
- `static EffectPass Composite(EffectSource content, EffectSource backdrop)`: Creates the built-in rounded-shape composite pass: `(content + backdrop * (1 - content.a)) * opacity * coverage`. Valid only as the final pass in a chain.
- `static EffectPass Shader(EffectShader shader, int paramOffset = 0, int paramCount = 0, EffectSource input0 = default, EffectSource input1 = default, float sampleReach = 0f, int scaleDivisor = 1)`: Creates a custom fragment shader pass using up to two texture inputs and a slice of `Numerics.Vector4` parameters.

**Operators**

- `static bool operator !=(EffectPass left, EffectPass right)`: Checks whether two effect passes differ.
- `static bool operator ==(EffectPass left, EffectPass right)`: Checks whether two effect passes are equal.


## EffectPassKind

`enum EffectPassKind : byte`

The kind of step represented by an `Graphics.EffectPass`.

**Fields**

- `Blur = 1`: Applies a separable Gaussian blur.
- `Composite = 0`: Blends layer content and backdrop with opacity and rounded-shape coverage.
- `Shader = 2`: Executes a custom `Graphics.EffectShader`.


## EffectShader

`sealed class EffectShader`

A custom fragment shader attached to an `Graphics.EffectPass`, holding source code for each GPU backend against a versioned host shader contract. An instance is typically stored in a `static readonly` field by a library.

**Constructors**

- `EffectShader(int contract, ReadOnlySpan<byte> wgsl, ReadOnlySpan<byte> msl, ReadOnlySpan<byte> hlsl)`: Creates a custom fragment shader from UTF-8 source bytes for each GPU shading language.

**Fields**

- `const int CurrentContract = 1`: The current version of the host shader contract (`EffectInput`, `fuju_input0`, `fuju_input1`, `fuju_param`, `fuju_effect`).

**Properties**

- `ReadOnlySpan<byte> Hlsl { get; }`: The HLSL fragment source bytes.
- `ReadOnlySpan<byte> Msl { get; }`: The Metal Shading Language fragment source bytes.
- `ReadOnlySpan<byte> Wgsl { get; }`: The WGSL fragment source bytes.
- `int Contract { get; }`: The host shader contract version this shader was authored against.
- `ulong Id { get; }`: A process-unique identifier for caching compiled shader pipelines.


## EffectSource

`readonly struct EffectSource : IEquatable<EffectSource>`

Identifies a texture input slot of an `Graphics.EffectPass`.

**Properties**

- `bool IsBackdrop { get; }`: Whether this source reads the enclosing layer's backdrop.
- `bool IsContent { get; }`: Whether this source reads the layer's own content.
- `bool IsNone { get; }`: Whether this source reads nothing.
- `bool IsPrevious { get; }`: Whether this source refers to the immediately preceding pass.
- `static EffectSource Backdrop { get; }`: The unblurred contents already drawn behind the layer in the enclosing layer.
- `static EffectSource Content { get; }`: The layer's own child content drawn between `PushLayer` and `PopLayer`.
- `static EffectSource None { get; }`: No input texture; sampling this slot yields transparent black.
- `static EffectSource Previous { get; }`: The output of the immediately preceding pass in the same effect chain.

**Methods**

- `bool Equals(EffectSource other)`: (Inherited documentation.)
- `bool TryGetPass(out int index)`: Returns whether this source refers to an indexed pass in the chain, and its index.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static EffectSource Pass(int index)`: The output of an earlier pass in the same effect chain by zero-based index.

**Operators**

- `static bool operator !=(EffectSource left, EffectSource right)`: Checks whether two effect sources differ.
- `static bool operator ==(EffectSource left, EffectSource right)`: Checks whether two effect sources are equal.


## ExternalTexture

`sealed class ExternalTexture : IDisposable`

A zero-copy GPU texture imported into an `Fuju.AppWindow`'s renderer from an external native surface.

**Constructors**

None that is public or protected.

**Properties**

- `ExternalTextureDescriptor Descriptor { get; }`: The descriptor of the currently bound native surface.
- `bool IsDisposed { get; }`: Whether this external texture has been disposed.
- `bool IsReset { get; }`: Whether the underlying renderer lost its textures (for example after GPU device reset) and requires re-import.
- `int Height { get; }`: The height of the external texture in texels.
- `int Width { get; }`: The width of the external texture in texels.
- `long Version { get; }`: Monotonic update counter incremented when the external surface changes or notifies an update.

**Events**

- `event Action? Reset`: Raised when the window's renderer resets and invalidates imported textures.

**Methods**

- `void Dispose()`: Releases the renderer slot and wrapper associated with this external texture.
- `void NotifyUpdated()`: Marks an already-bound shared surface as having updated contents in GPU memory.
- `void Replace(in ExternalTextureDescriptor descriptor)`: Replaces the underlying native surface bound to this external texture without changing its renderer slot.


## ExternalTextureDescriptor

`readonly struct ExternalTextureDescriptor : IEquatable<ExternalTextureDescriptor>`

Describes a native GPU surface to import zero-copy into a window's renderer.

**Constructors**

- `ExternalTextureDescriptor(ExternalTextureKind kind, nint handle, int width, int height, ExternalTexturePixelFormat pixelFormat = ExternalTexturePixelFormat.Bgra8Unorm, int plane = 0, int stride = 0, TextureAlpha alpha = TextureAlpha.Premultiplied, VideoColorimetry colorimetry = default, ExternalTextureSync sync = default)`: Creates an external GPU texture descriptor.
- `ExternalTextureDescriptor(in DmaBufLayout dmaBuf, int width, int height, ExternalTexturePixelFormat pixelFormat = ExternalTexturePixelFormat.Bgra8Unorm, TextureAlpha alpha = TextureAlpha.Premultiplied, VideoColorimetry colorimetry = default)`: Creates the descriptor of a Linux DMA-BUF surface (`ExternalTextureKind.DmaBuf`).

**Properties**

- `DmaBufLayout DmaBuf { get; }`: The modifier and planes of a `ExternalTextureKind.DmaBuf`; empty for another kind.
- `ExternalTextureKind Kind { get; }`: The native shared-handle kind.
- `ExternalTexturePixelFormat PixelFormat { get; }`: The pixel format of the external surface.
- `ExternalTextureSync Sync { get; }`: How the renderer waits for the producer before it reads the surface; none by default.
- `TextureAlpha Alpha { get; }`: What the fourth channel holds: premultiplied or straight alpha, or nothing (the surface is opaque).
- `VideoColorimetry Colorimetry { get; }`: How a YUV surface's samples map to RGB; unused for an RGB surface.
- `bool IsValid { get; }`: Whether this descriptor identifies a non-empty, non-zero-sized external surface.
- `bool IsYuv { get; }`: Whether `ExternalTextureDescriptor.PixelFormat` is a YUV one, converted to RGB when imported and when written.
- `int Height { get; }`: The texture height in texels.
- `int Plane { get; }`: The plane index for multi-planar surfaces, or 0 for packed surfaces.
- `int Stride { get; }`: Optional row stride in bytes, or 0 when owned by the native surface.
- `int Width { get; }`: The texture width in texels.
- `nint Handle { get; }`: The native shared texture or surface handle; the first plane's file descriptor for a DMA-BUF.

**Methods**

- `bool Equals(ExternalTextureDescriptor other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(ExternalTextureDescriptor left, ExternalTextureDescriptor right)`: Checks whether two external texture descriptors differ.
- `static bool operator ==(ExternalTextureDescriptor left, ExternalTextureDescriptor right)`: Checks whether two external texture descriptors are equal.


## ExternalTextureKind

`enum ExternalTextureKind : byte`

Identifies the native handle kind carried by an `Graphics.ExternalTextureDescriptor`.

**Fields**

- `BrowserExternalImage = 5`: Browser external visual source (such as `HTMLVideoElement`, `VideoFrame`, or `HTMLCanvasElement`) identified by an integer handle registered with the web host's external image table. Its current picture is copied into the texture when it is imported or replaced and on `ExternalTexture.NotifyUpdated`.
- `D3D11SharedHandle = 1`: Direct3D 11 legacy shared resource `HANDLE` opened via `ID3D11Device.OpenSharedResource`.
- `D3D11SharedNtHandle = 2`: Direct3D 11 NT shared resource `HANDLE` opened via `ID3D11Device1.OpenSharedResource1`.
- `DmaBuf = 6`: A Linux DMA-BUF, as a camera, a decoder or another graphics device shares it, imported with Vulkan; made with the descriptor's constructor that takes a `Graphics.DmaBufLayout`. It is copied on the GPU, never through the CPU, into the texture when it is imported or replaced and on `ExternalTexture.NotifyUpdated`.
- `IOSurface = 3`: Apple `IOSurfaceRef` imported via `MTLDevice newTextureWithDescriptor:iosurface:plane:`.
- `None = 0`: No external texture handle.
- `SoftwarePixels = 4`: Pixels in memory, for the software and test renderers (Fuju.Testing's `SoftwareSurface`): the handle is the address of the first row, which stays valid while the texture reads it; rows are the descriptor's stride apart (four bytes a texel when it is 0). They are read where they are each time a frame is drawn, as a GPU renderer samples a shared surface. For `ExternalTexturePixelFormat.Nv12` the handle is the first luma row, the stride is the bytes between rows (the width when 0), and the chroma plane starts stride times height bytes after the handle with rows of the same stride; for `ExternalTexturePixelFormat.Yuy2` the stride is the bytes between rows of pairs (four bytes a pair when 0). They are converted to RGB when imported, replaced or notified.


## ExternalTexturePixelFormat

`enum ExternalTexturePixelFormat : byte`

Pixel layout of an imported external GPU texture: the order of its channels. What its fourth channel holds is the descriptor's `ExternalTextureDescriptor.Alpha`.

**Fields**

- `Bgra8Unorm = 0`: 8-bit-per-channel BGRA unsigned normalized format (`DXGI_FORMAT_B8G8R8A8_UNORM` / `MTLPixelFormatBGRA8Unorm` / `DRM_FORMAT_ARGB8888`, and `DRM_FORMAT_XRGB8888` when read as opaque).
- `Nv12 = 2`: Video as two planes: a luma plane (Y', one byte a texel), then a plane of interleaved Cb and Cr bytes at half the width and half the height (4:2:0), as a camera or a decoder shares it (`DXGI_FORMAT_NV12`, a biplanar `IOSurface`, `DRM_FORMAT_NV12`). The renderer converts it to RGB with the descriptor's `ExternalTextureDescriptor.Colorimetry`, and draws it opaque.
- `Rgba8Unorm = 1`: 8-bit-per-channel RGBA unsigned normalized format (`DXGI_FORMAT_R8G8B8A8_UNORM` / `MTLPixelFormatRGBA8Unorm` / `DRM_FORMAT_ABGR8888`, and `DRM_FORMAT_XBGR8888` when read as opaque).
- `Yuy2 = 3`: Video as one plane of pixel pairs, four bytes a pair: Y'0, Cb, Y'1, Cr (4:2:2), as USB cameras share it (`DXGI_FORMAT_YUY2`, `DRM_FORMAT_YUYV`). The renderer converts it to RGB with the descriptor's `ExternalTextureDescriptor.Colorimetry`, and draws it opaque.


## ExternalTextureSync

`readonly struct ExternalTextureSync : IEquatable<ExternalTextureSync>`

How the renderer waits for the producer of a surface shared between devices (`ExternalTextureDescriptor.Sync`).

**Properties**

- `ExternalTextureSyncKind Kind { get; }`: How the surface is synchronised; `ExternalTextureSyncKind.None` for a default value.
- `int TimeoutMilliseconds { get; }`: For a keyed mutex, how long the renderer waits to acquire it, in milliseconds.
- `nint FenceHandle { get; }`: For a fence, the shared `HANDLE` of the `ID3D11Fence`.
- `ulong AcquireKey { get; }`: For a keyed mutex, the key the renderer acquires it with (the key the producer released it with).
- `ulong ReleaseKey { get; }`: For a keyed mutex, the key the renderer releases it with (the key the producer acquires it with).
- `ulong SignalValue { get; }`: For a fence, the value the GPU signals after it has read the surface; 0 signals nothing.
- `ulong WaitValue { get; }`: For a fence, the value the GPU waits for before it reads the surface.

**Methods**

- `bool Equals(ExternalTextureSync other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static ExternalTextureSync Fence(nint sharedFenceHandle, ulong waitValue, ulong signalValue = 0)`: Synchronises with a shared fence.
- `static ExternalTextureSync KeyedMutex(ulong acquireKey, ulong releaseKey, int timeoutMilliseconds = 100)`: Synchronises with a keyed mutex.

**Operators**

- `static bool operator !=(ExternalTextureSync left, ExternalTextureSync right)`: Checks whether two synchronisations differ.
- `static bool operator ==(ExternalTextureSync left, ExternalTextureSync right)`: Checks whether two synchronisations are equal.


## ExternalTextureSyncKind

`enum ExternalTextureSyncKind : byte`

How a shared Direct3D 11 surface is synchronised between the device that writes it and the renderer that draws it.

**Fields**

- `Fence = 2`: A shared `ID3D11Fence` orders the work: the renderer's GPU waits for the fence to reach a value before it copies the surface, and signals a value after.
- `KeyedMutex = 1`: The surface was created with `D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX`: the renderer acquires its keyed mutex with the acquire key, copies the surface, and releases the mutex with the release key.
- `None = 0`: No synchronisation: the producer and the renderer order their use of the surface themselves.


## FrameDamage

`readonly ref struct FrameDamage`

What a frame changes on a window's surface, which the window works out and hands to `IRenderer.Render`: nothing, everything, or some rectangles; and what changed since any of the last few frames, for a renderer that draws into one of several buffers in turn.

**Properties**

- `ReadOnlySpan<PixelRect> Rects { get; }`: What changed since the last frame that changed something; empty if the frame is unchanged or whole.
- `bool IsUnchanged { get; }`: Whether the frame draws exactly what the last one did: nothing is to be drawn or presented.
- `bool IsWhole { get; }`: Whether every pixel may have changed (the first frame, a resize, a new theme): everything is drawn.
- `long Frame { get; }`: The number of this frame, or of the last that changed something if this one changes nothing; zero when unknown.

**Methods**

- `bool TryGetSince(long frame, out ReadOnlySpan<PixelRect> rects)`: What changed since the frame numbered `frame`: true with the rectangles (none if it is this frame), or false if that frame is not known any more (too old, or before a whole frame), or the change covers most of the surface: then everything is drawn.


## IPaintSink

`interface IPaintSink`

Receives what a window paints as drawing commands grouped by node, instead of a `Graphics.Scene`: for a platform whose system draws (a page's elements) and for tools that read what is painted.

**Properties**

- `int MaxImageSize { get; }`: The largest image dimension the sink shows, in pixels: what a renderer's largest texture is to a scene window.

**Methods**

- `bool RetainNode(Node node, Point origin)`: Keeps a node as the sink holds it, at `origin` now.
- `bool SupportsEffect(EffectShader shader)`: Whether a layer can run `shader`; when not, callers fall back as they do on a renderer without it.
- `void BeginFrame(in PaintFrame frame)`: Starts a frame.
- `void BeginNode(Node node, Point origin, Size size, bool contentChanged)`: Starts a node painted afresh.
- `void DrawGlyphs(in PaintGlyphRun run)`: Draws a run of shaped glyphs.
- `void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest)`: Draws part of a bitmap scaled into a rectangle.
- `void DrawPath(in PaintPath path, in PaintBrush brush)`: Fills or strokes a vector path with a solid colour or gradient brush.
- `void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow)`: Draws the shadow of a rounded box.
- `void DrawUnderline(Rect bounds, Color color, bool wavy)`: Draws a straight or wavy line, such as an underline, a strikethrough or a spelling squiggle.
- `void EndFrame()`: Ends the frame started by `IPaintSink.BeginFrame`.
- `void EndNode()`: Ends the node started by `IPaintSink.BeginNode`.
- `void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii)`: Fills a rectangle with optional border and rounded corners.
- `void PlaceTextField(IPlatformNativeTextField field, Rect bounds)`: Places a native text field (`Platform.IPlatformNativeTextField`) here in the paint order, filling `bounds`.
- `void PopClip()`: Ends the clip started by the innermost `IPaintSink.PushClip` overload.
- `void PopLayer()`: Ends the layer started by the innermost `IPaintSink.PushLayer`.
- `void PopTransform()`: Ends the transform started by the innermost `IPaintSink.PushTransform`.
- `void PushClip(Rect bounds, CornerRadii cornerRadii)`: Confines subsequent drawing inside the current node to a rounded rectangle.
- `void PushClip(in PaintPath path)`: Confines subsequent drawing inside the current node to a vector path.
- `void PushLayer(in PaintLayer layer)`: Starts an isolated compositing layer.
- `void PushTransform(in PaintTransform transform)`: Applies a shown transform (`PaintTransform.Matrix`, any affine map) to what follows.


## IRenderer

`interface IRenderer : IDisposable`

Draws scenes to one surface. Each platform supplies its own implementation on its native graphics API.

**Properties**

- `NativeGraphicsDevice NativeDevice { get; }`: The native GPU device handle backing this renderer, or `default` when none is exposed.
- `bool SupportsMipmaps { get; }`: Whether `IRenderer.CreateTexture` can create textures with mipmaps.
- `bool SupportsVideoHardwareBuffers { get; }`: Whether this renderer draws Android hardware buffers into video textures (`IRenderer.UpdateVideoTexture`): on Android with Vulkan.
- `bool SupportsVideoTextures { get; }`: Whether this renderer draws video textures (`IRenderer.CreateVideoTexture`).
- `int MaxTextureSize { get; }`: The largest texture dimension the device supports.

**Methods**

- `TextureId CreateTexture(PixelSize size, TextureFormat format)`: Creates a texture with undefined contents.
- `TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)`: Creates a texture with undefined contents and, if `mipmapped`, a full chain of mipmaps. `IRenderer.UpdateTexture` writes the full-size level; the renderer derives the smaller levels before the texture is next drawn. Sprites sample such textures trilinearly, which keeps images drawn much smaller than their size from aliasing.
- `TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)`: Creates a video texture: drawn like any texture, written as 8-bit NV12 planes with `IRenderer.UpdateVideoTexture` or as packed 8-bit YUY2 with `IRenderer.UpdateVideoTexture`, and turned into RGB on the GPU before the next frame draws it.
- `TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)`: Imports a native GPU surface into the renderer as a zero-copy drawable texture.
- `bool SupportsEffect(EffectShader shader)`: Whether this renderer can compile and run `shader` inside a layer effect chain.
- `bool SupportsExternalTexture(ExternalTextureKind kind)`: Whether this renderer can import external GPU surfaces of the specified `kind`.
- `int UpdateVideoTexture(TextureId texture, nint hardwareBuffer, PixelRect visible, VideoColorimetry colorimetry)`: Draws an Android hardware buffer into a video texture on the GPU, converting it to RGB as it reads, without a copy through the CPU. The GPU work is submitted before this returns.
- `ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat)`: The DRM format modifiers with which this renderer imports a `ExternalTextureKind.DmaBuf` of a format; empty when it imports none.
- `void DestroyTexture(TextureId texture)`: Releases a texture.
- `void Render(Scene scene, Color clear)`: Draws a finished scene over a cleared surface and presents it.
- `void Render(Scene scene, Color clear, FrameDamage damage)`: Presents a finished scene of a window with what it changes (`Graphics.FrameDamage`): a renderer that keeps what it drew may draw only the rectangles that changed since what it holds, and draws nothing for an unchanged frame.
- `void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)`: Draws a finished scene into an offscreen target of the given size and copies the target's contents out. The contents are premultiplied alpha.
- `void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)`: Replaces an existing imported external texture slot with a new native surface descriptor.
- `void Resize(PixelSize size)`: Tells the renderer the surface's size in device pixels has changed.
- `void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)`: Replaces a rectangle of a texture.
- `void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)`: Writes a video texture's next frame; the planes are copied before this returns.
- `void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)`: Writes a YUY2 video texture's next frame; the samples are copied before this returns.


## ImageOrientation

`enum ImageOrientation : uint`

How a picture as stored is turned or mirrored to be shown upright: the eight orientations of EXIF's orientation tag, which are also a camera's quarter turns, with or without a front camera's mirror. A sprite's `PolySprite.Orientation`; `Graphics.ImageOrientations` converts and combines them.

**Fields**

- `FlipHorizontal = 1`: Mirrored left to right (EXIF 2).
- `FlipVertical = 2`: Mirrored top to bottom (EXIF 4).
- `Normal = 0`: Shown as stored (EXIF 1).
- `Rotate180 = 3`: Turned half a turn (EXIF 3).
- `Rotate270 = 5`: Turned a quarter turn anticlockwise (EXIF 8).
- `Rotate90 = 6`: Turned a quarter turn clockwise (EXIF 6).
- `Transpose = 4`: Mirrored across the diagonal from the top-left corner: rows become columns (EXIF 5).
- `Transverse = 7`: Mirrored across the diagonal from the top-right corner (EXIF 7).


## ImageOrientations

`static class ImageOrientations`

Converts and combines `Graphics.ImageOrientation`s, and places a turned picture in a box.

**Methods**

- `static ImageOrientation FromExif(int value)`: The orientation an EXIF orientation tag names; `ImageOrientation.Normal` for a value outside 1 to 8.
- `static ImageOrientation FromRotation(int clockwiseDegrees, bool mirrored = false)`: The orientation that turns a picture clockwise by a number of degrees and then, if asked, mirrors what that shows left to right: a camera frame shown upright, from the sensor's rotation and whether the camera faces the user.
- `static ImageOrientation Inverse(this ImageOrientation orientation)`: The orientation that undoes this one.
- `static ImageOrientation Then(this ImageOrientation first, ImageOrientation second)`: The orientation that applies `first` and then `second` to what it shows.
- `static Size Apply(this ImageOrientation orientation, Size stored)`: The size a picture of a stored size is shown at under the orientation.
- `static TextureFit Fit(Size stored, ImageOrientation orientation, Rect box, Stretch stretch, Align horizontal = Align.Center, Align vertical = Align.Center)`: Where a picture goes in a box and which part of it shows, as an image node places its image: the picture turned by `orientation`, scaled by `stretch` and aligned, cut to the box. Draw the result's `TextureFit.Source` into its `TextureFit.Bounds` with the same orientation.
- `static bool SwapsAxes(this ImageOrientation orientation)`: Whether the orientation swaps width and height: a quarter turn or a mirror across a diagonal.
- `static int ToExif(this ImageOrientation orientation)`: The EXIF orientation tag's value for an orientation, 1 to 8.


## LayerComposite

`struct LayerComposite`

Draws an offscreen layer's content back into the layer it was painted in: with one opacity for the whole group, optionally confined to a rounded shape, and optionally running a backdrop/effect chain over what is already behind it or its own content. All coordinates are in device pixels. Created by `Scene.PopLayer`.

**Fields**

- `CornerRadii CornerRadii`: The corner radii of the shape; zero without one.
- `Rect Bounds`: The region drawn: the shape if there is one, otherwise the content's bounds.
- `Rect ContentBounds`: The bounds of the layer's content, on whole device pixels. A renderer may make the layer's texture smaller by intersecting this with the target it is composited into.
- `const uint BackdropFlag = 2`: Flag: the composite reads the enclosing layer's backdrop.
- `const uint EffectFlag = 4`: Flag: the composite executes an effect chain in `Scene.LayerEffects`.
- `const uint PathMaskFlag = 8`: Flag: the composite is masked by its layer's `LayerInfo.Mask` coverage.
- `const uint ShapeFlag = 1`: Flag: `LayerComposite.Bounds` and `LayerComposite.CornerRadii` are a shape the result is confined to.
- `float BackdropReach`: Total device-pixel margin outside `LayerComposite.Bounds` read from the backdrop, when `LayerComposite.BackdropFlag` is set.
- `float Opacity`: The opacity applied to the whole group, from 0 to 1.
- `uint Clip`: Index into the scene's clip table. Zero means not clipped.
- `uint Effect`: One-based index into `Scene.LayerEffects` for the layer's effect chain, or zero for none.
- `uint Flags`: `LayerComposite.ShapeFlag`, `LayerComposite.BackdropFlag`, `LayerComposite.EffectFlag` and `LayerComposite.PathMaskFlag`.
- `uint Order`: The draw order. Assigned by the scene.
- `uint Source`: The index in `Scene.Layers` of the layer whose content this draws.

**Properties**

- `Rect PaintBounds { get; }`: The rectangle the composite reads or writes: `LayerComposite.Bounds` (expanded to whole pixels when `LayerComposite.PathMaskFlag` is set), grown by `LayerComposite.BackdropReach` when it reads its backdrop.


## LayerEffectData

`readonly struct LayerEffectData : IEquatable<LayerEffectData>`

Describes one layer's effect chain inside a `Graphics.Scene`, with device-pixel metrics.

**Fields**

- `const byte HasCustomShaderFlag = 4`: Flag: at least one pass in the chain executes a custom `Graphics.EffectShader`.
- `const byte ReadsBackdropFlag = 1`: Flag: at least one pass in the chain reads the enclosing layer's backdrop.
- `const byte ReadsContentFlag = 2`: Flag: at least one pass in the chain reads the layer's own content.

**Properties**

- `bool HasCustomShader { get; }`: Whether any pass uses a custom `Graphics.EffectShader`.
- `bool ReadsBackdrop { get; }`: Whether any pass reads the enclosing layer's backdrop.
- `bool ReadsContent { get; }`: Whether any pass reads the layer's own content.
- `byte Flags { get; }`: Capability flags (`LayerEffectData.ReadsBackdropFlag`, `LayerEffectData.ReadsContentFlag`, `LayerEffectData.HasCustomShaderFlag`).
- `float BackdropReach { get; }`: Total device-pixel margin beyond the layer's bounds read from the backdrop across the whole chain.
- `float LogicalScale { get; }`: The logical-to-device scale used when this chain was recorded.
- `int PassCount { get; }`: The number of passes in this chain.
- `int PassStart { get; }`: The starting index in `Scene.EffectPasses`.

**Methods**

- `bool Equals(LayerEffectData other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static bool TryGetBackdropBlurSigma(Scene scene, uint effectIndex, out float sigma)`: Returns the device-pixel blur standard deviation of the first pass chain step blurring the backdrop (including cascaded blurs), for backends or fallbacks that draw only built-in backdrop blur.

**Operators**

- `static bool operator !=(LayerEffectData left, LayerEffectData right)`: Checks whether two layer effect entries differ.
- `static bool operator ==(LayerEffectData left, LayerEffectData right)`: Checks whether two layer effect entries are equal.


## LayerInfo

`readonly struct LayerInfo : IEquatable<LayerInfo>`

A layer of a scene: content drawn into its own target and composited back by a `Graphics.LayerComposite`.

**Constructors**

- `LayerInfo(int Parent, int Composite, int BatchStart, int BatchCount, bool HasBackdrop)`: Describes a layer.

**Properties**

- `bool HasBackdrop { get; init; }`: Whether a composite drawn into this layer blurs its backdrop, so that the layer's target must be readable.
- `int BatchCount { get; init; }`: The number of its batches.
- `int BatchStart { get; init; }`: The index of its first batch in `Scene.Batches`.
- `int Composite { get; init; }`: The index of its composite in `Scene.LayerComposites`; -1 for layer zero and for a layer that is not drawn.
- `int Parent { get; init; }`: The layer this one is composited into; zero for layer zero.
- `uint Mask { get; init; }`: One-based index into `Scene.LayerMasks` for this layer's path clip mask, or zero for none.

**Methods**

- `bool Equals(LayerInfo other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(LayerInfo left, LayerInfo right)`: Whether two descriptions differ.
- `static bool operator ==(LayerInfo left, LayerInfo right)`: Whether two descriptions are equal.


## LayerMask

`struct LayerMask`

A path mask confining an offscreen layer's composite (see `LayerOptions.Mask`), rasterised alongside `Graphics.PathFill` into the frame's coverage texture (`Graphics.PathCoverageLayout`). CPU-only metadata.

**Fields**

- `DrawTransform Transform`: The transform mapping painted pixels to target pixels when composited under a `Graphics.DrawTransform`.
- `Rect Bounds`: The tight bounds of the mask's triangles, in painted device pixels before `LayerMask.Transform`.
- `Rect VisibleClip`: The composite's clip bounds in target pixels, filled when the layer's composite is emitted.
- `bool IsEmitted`: Whether this layer emitted a `Graphics.LayerComposite` and therefore needs coverage rasterised.
- `uint PieceCount`: The number of pieces in `Scene.PathPieces`.
- `uint PieceStart`: Index of the first piece in `Scene.PathPieces`.
- `uint VertexStart`: Index of the first vertex in `Scene.PathVertices`.


## LayerOperator

`enum LayerOperator : byte`

How a layer's content is composited with what is already drawn behind it, so that one piece of content masks another: the Porter-Duff operators and two luminance mattes. Pass one to `PaintContext.PushLayer`.

**Fields**

- `DestinationAtop = 5`: The backdrop over the content, but only where the content is: `D · αS + S · (1 − αD)`.
- `DestinationIn = 3`: The backdrop where the content is: `D · αS`. Intersects a mask with what was drawn before it.
- `DestinationOut = 4`: The backdrop where the content is not: `D · (1 − αS)`. Subtracts the content from what was drawn before it.
- `LumaIn = 7`: The content scaled by the luminance of the backdrop: `S · L(D)`. A luma track matte.
- `LumaOut = 8`: The content scaled by one minus the luminance of the backdrop: `S · (1 − L(D))`. An inverted luma track matte.
- `Maximum = 9`: The larger of the two, per channel and in alpha: `max(S, D)`. Lottie's "lighten" mask mode.
- `Minimum = 10`: The smaller of the two, per channel and in alpha: `min(S, D)`. Lottie's "darken" mask mode.
- `Plus = 11`: The sum, at most 1, per channel and in alpha: `min(1, S + D)`. Lottie's "add" blend; `BlendMode.PlusLighter`.
- `SourceAtop = 2`: The content over the backdrop, but only where the backdrop is: `S · αD + D · (1 − αS)`.
- `SourceIn = 0`: The content where the backdrop is: `S · αD`. The backdrop is replaced; an alpha track matte.
- `SourceOut = 1`: The content where the backdrop is not: `S · (1 − αD)`. An inverted alpha track matte.
- `Xor = 6`: Each where the other is not: `S · (1 − αD) + D · (1 − αS)`. The difference of two masks.


## LayerOperators

`static class LayerOperators`

The shader and the cached passes and parameters that composite a layer with what is behind it by a `Graphics.LayerOperator`. An operator layer is a one-pass effect chain: the shader reads the layer's own content as input 0 and the backdrop as input 1 (both premultiplied), takes the operator from the first parameter and outputs `op(S, D)`. The pass is marked as replacing the backdrop: a renderer draws it without blending and writes `mix(D, op(S, D), k)`, where `k` is the layer's opacity times its shape and clip coverage. Applications use `PaintContext.PushLayer`; the shader is public so that a renderer that does not run effect shaders (as the software renderer of `Fuju.Testing` does not) can recognise it by reference and compute the same result itself.

**Fields**

- `static readonly EffectShader Shader`: The shader, the same on every renderer that runs effect shaders.


## LayerOptions

`struct LayerOptions`

How a layer is composited back; the argument of `Scene.PushLayer`. Device pixels.

**Fields**

- `ClipRect Shape`: The rounded rectangle the result is confined to.
- `bool HasShape`: Whether `LayerOptions.Shape` confines the result.
- `float Opacity`: The opacity applied to the whole group, from 0 to 1.
- `uint Clip`: The clip the composite is drawn with: an index in the scene's clip table, zero for none.
- `uint Effect`: One-based index into `Scene.LayerEffects`, or zero for a plain opacity/shape layer.
- `uint Mask`: One-based index into `Scene.LayerMasks` for an arbitrary path clip mask, or zero for none.


## MonoSprite

`struct MonoSprite`

A rectangle textured with a single-channel coverage mask and tinted with one colour. All coordinates are in device pixels.

**Fields**

- `Color Color`: The tint. The mask's coverage multiplies its alpha.
- `Rect Bounds`: Where the sprite is drawn.
- `Rect Source`: The source rectangle inside the texture, in texels.
- `TextureId Texture`: The texture holding the mask. Sprites are batched per texture.
- `uint Clip`: Index into the scene's clip table. Zero means not clipped.
- `uint Order`: The draw order. Assigned by the scene; callers leave it zero.


## NativeGraphicsApi

`enum NativeGraphicsApi : byte`

Identifies the native GPU graphics API backing a window renderer.

**Fields**

- `Direct3D11 = 1`: Microsoft Direct3D 11 (`ID3D11Device`).
- `Metal = 2`: Apple Metal (`id<MTLDevice>`).
- `None = 0`: No native graphics device handle is available.
- `Software = 6`: In-memory software renderer used for headless tests.
- `Vulkan = 3`: Khronos Vulkan (`VkDevice`).
- `WebGl2 = 5`: WebGL 2.0 context.
- `WebGpu = 4`: W3C WebGPU (`WGPUDevice`).


## NativeGraphicsDevice

`readonly struct NativeGraphicsDevice : IEquatable<NativeGraphicsDevice>`

Identifies the native GPU device associated with a window's renderer.

**Constructors**

- `NativeGraphicsDevice(NativeGraphicsApi api, nint handle, nint secondaryHandle = 0)`: Creates a native graphics device descriptor.

**Properties**

- `NativeGraphicsApi Api { get; }`: The underlying native graphics API.
- `bool IsAvailable { get; }`: Whether a native graphics device handle is available.
- `nint Handle { get; }`: The primary native device pointer or handle.
- `nint SecondaryHandle { get; }`: An optional companion handle such as an immediate context or command queue.

**Methods**

- `bool Equals(NativeGraphicsDevice other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `override string ToString()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(NativeGraphicsDevice left, NativeGraphicsDevice right)`: Checks whether two native graphics device descriptors differ.
- `static bool operator ==(NativeGraphicsDevice left, NativeGraphicsDevice right)`: Checks whether two native graphics device descriptors are equal.


## PaintBrush

`readonly ref struct PaintBrush`

Describes how a `Graphics.PaintPath` is filled or stroked.

**Properties**

- `AffineTransform ImageTransform { get; }`: For `PaintBrushKind.Image`, the map from the picture's texels to path units (the same value as `PaintBrush.RadialTransform`).
- `AffineTransform RadialTransform { get; }`: For `PaintBrushKind.RadialGradient`, `PaintBrushKind.FocalRadialGradient` and `PaintBrushKind.SweepGradient`, the map from the gradient's unit circle (centre `(0, 0)`, at offset 0; radius 1, at offset 1) to path units: the SVG `gradientTransform` of a `userSpaceOnUse` gradient.
- `Bitmap? Bitmap { get; }`: For a `PaintBrushKind.Image` brush made from a `Graphics.Bitmap`, that bitmap; `null` for one made from a texture. Its `PaintBrush.ImageSource` is then in the bitmap's own pixels, and `PaintBrush.Texture` is not set: the paint context finds the bitmap's place in its image atlas when it draws.
- `BrushWrap WrapX { get; }`: For `PaintBrushKind.Image`, what is read left and right of the picture.
- `BrushWrap WrapY { get; }`: For `PaintBrushKind.Image`, what is read above and below the picture.
- `Color Color { get; }`: The colour for a `PaintBrushKind.Solid` brush.
- `DashPattern? Dash { get; }`: The dashes the stroke is cut into, in the width's units, when `PaintBrush.IsStroke` is `true`; `null` for a solid stroke.
- `PaintBrushKind Kind { get; }`: The paint kind.
- `Point FocalPoint { get; }`: For `PaintBrushKind.FocalRadialGradient`, the centre of the focal circle (offset 0) in the unit circle's space, the one `PaintBrush.RadialTransform` maps to path units.
- `Point GradientEnd { get; }`: For `PaintBrushKind.LinearGradient`, the end point at offset 1 in path units.
- `Point GradientStart { get; }`: For `PaintBrushKind.LinearGradient`, the start point at offset 0 in path units.
- `ReadOnlySpan<GradientStop> Stops { get; }`: The sorted colour stops for a gradient brush; empty for a solid brush.
- `Rect ImageSource { get; }`: For `PaintBrushKind.Image`, the texels of `PaintBrush.Texture` that hold the picture (its size is the picture's).
- `Size TextureSize { get; }`: For `PaintBrushKind.Image`, the picture's size in texels.
- `StrokeCap StrokeCap { get; }`: The end cap style when `PaintBrush.IsStroke` is `true`.
- `StrokeJoin StrokeJoin { get; }`: The corner join style when `PaintBrush.IsStroke` is `true`.
- `TextureId Texture { get; }`: For `PaintBrushKind.Image`, the texture the picture is read from.
- `bool IsNonScaling { get; }`: Whether the stroke's width and dashes are in the window's logical pixels instead of path units, whatever transforms the path, as SVG's `vector-effect: non-scaling-stroke` (`PaintBrush.NonScaling`).
- `bool IsStroke { get; }`: `true` to stroke the path; `false` to fill it with `PaintPath.FillRule`.
- `bool Nearest { get; }`: For `PaintBrushKind.Image`, whether the nearest texel is read instead of a mix of four.
- `bool StraightAlpha { get; }`: For `PaintBrushKind.Image`, whether the texture's alpha is straight rather than premultiplied.
- `float Blur { get; }`: The standard deviation, in path units, of the Gaussian blur a solid brush is drawn with (`PaintBrush.Blurred`); zero for a sharp brush.
- `float EndAngle { get; }`: For `PaintBrushKind.SweepGradient`, the angle of offset 1, in degrees, measured as `PaintBrush.StartAngle` is.
- `float FocalRadius { get; }`: For `PaintBrushKind.FocalRadialGradient`, the radius of the focal circle in the unit circle's space; not negative.
- `float MiterLimit { get; }`: The miter limit ratio when `PaintBrush.IsStroke` is `true`.
- `float Opacity { get; }`: An overall opacity multiplier from 0 to 1 applied to the brush.
- `float StartAngle { get; }`: For `PaintBrushKind.SweepGradient`, the angle of offset 0, in degrees clockwise from the positive x axis of the space `PaintBrush.RadialTransform` maps to path units (its origin is the centre).
- `float StrokeWidth { get; }`: The stroke width when `PaintBrush.IsStroke` is `true`: in path units, or in logical pixels when `PaintBrush.IsNonScaling`.

**Methods**

- `PaintBrush Blurred(float sigma)`: This brush as a Gaussian-blurred silhouette: a path painted with it (`PaintContext.DrawPath`, `PaintContext.FillRect`) is drawn as a soft copy of itself, at the same place, in the brush's colour, as a text halo's blur is. The brush's stroke, if it has one, is what blurs.
- `PaintBrush Dashed(DashPattern? dash)`: This brush with its stroke cut into dashes; it has no effect on a fill.
- `PaintBrush NonScaling(bool nonScaling = true)`: This brush with its stroke's width and dashes in the window's logical pixels whatever scales the path, as SVG's `vector-effect: non-scaling-stroke` (see `PaintContext.StrokePath`); it has no effect on a fill.
- `PaintBrush Stroked(float width, StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, float miterLimit = 4f)`: This brush's paint laid along a stroke instead of filling the shape.
- `static PaintBrush FocalRadialGradient(AffineTransform transform, Point focus, float focusRadius, ReadOnlySpan<GradientStop> stops, float opacity = 1f)`: A fill with a focal radial gradient (see `PaintBrush.FocalRadialGradient`) whose unit circle (the circle at offset 1) `transform` maps into path units, as for `PaintBrush.RadialGradient`: an elliptical or skewed gradient.
- `static PaintBrush FocalRadialGradient(Point center, float radius, Point focus, float focusRadius, ReadOnlySpan<GradientStop> stops, float opacity = 1f)`: A fill with a radial gradient that has a focal circle (a two-point conical gradient: SVG's `fx`, `fy` and `fr`, Lottie's highlight), in path units (pad spread); see `PaintBrush.LinearGradient`. Offset 0 is the focal circle and offset 1 the circle of `center` and `radius`; the colour at a point is the one of the largest offset whose circle (between those two, with a radius that is not negative) passes through it, and a point no such circle reaches, which is possible when the focal circle is not inside the other, is not painted.
- `static PaintBrush Image(Bitmap bitmap, Rect source, AffineTransform imageToLocal, BrushWrap wrapX = BrushWrap.Clamp, BrushWrap wrapY = BrushWrap.Clamp, bool nearest = false, float opacity = 1f)`: A fill with a picture that is part of a `Graphics.Bitmap`, as `PaintBrush.Image`: the brush keeps the bitmap, and the paint context that draws it uploads the bitmap to its image atlas (as `PaintContext.DrawImage` does) and reads the picture from there, wrapping inside `source`. The atlas keeps the bitmap while a frame that draws it is the current or the previous one.
- `static PaintBrush Image(TextureId texture, Rect source, AffineTransform imageToLocal, BrushWrap wrapX = BrushWrap.Clamp, BrushWrap wrapY = BrushWrap.Clamp, bool nearest = false, float opacity = 1f, bool straightAlpha = false)`: A fill with a picture that is part of a texture (an image in an atlas): as `PaintBrush.Image`, the picture being the texels of `source`, whose top-left corner is the picture's `(0, 0)`; wrapping stays inside it.
- `static PaintBrush Image(TextureId texture, Size textureSize, AffineTransform imageToLocal, BrushWrap wrapX = BrushWrap.Clamp, BrushWrap wrapY = BrushWrap.Clamp, bool nearest = false, float opacity = 1f, bool straightAlpha = false)`: A fill with a picture: a texture of the window's renderer (see `Graphics.TextureId`), in `TextureFormat.Rgba8Premultiplied` unless `straightAlpha` says otherwise. The picture is the whole of the texture's first `textureSize` texels, its pixel `(i, j)` lying at `imageToLocal` applied to `(i, j)` in path units, and what lies beyond the picture is read as `wrapX` and `wrapY` say. The picture is filtered (bilinear) where a shape's pixel falls between its texels, or not (`nearest`). It paints nothing where the texture does not exist; a texture that is not RGBA (`TextureFormat.Alpha8`) is read as red. Nothing is allocated; see `PaintContext.DrawPath`.
- `static PaintBrush LinearGradient(Point start, Point end, ReadOnlySpan<GradientStop> stops, float opacity = 1f)`: A fill with a linear gradient in path units (pad spread), for `PaintContext.DrawPath`: what a shape whose gradient changes every frame (an animation's) paints with, since it keeps the stops it is given rather than a copy.
- `static PaintBrush Pattern(Bitmap bitmap, Rect source, AffineTransform tiling, float opacity = 1f)`: A fill with part of a bitmap repeated both ways as a pattern, such as a sprite cell: `tiling` maps one copy (the cell `source`, in the bitmap's own pixels, its top-left corner at `(0, 0)`) into path units, and the copies tile the plane from there. See `PaintBrush.Image`.
- `static PaintBrush Pattern(TextureId texture, Size textureSize, Size tileSize, Point origin, bool nearest = false, float opacity = 1f, bool straightAlpha = false)`: A fill with a picture repeated both ways as a pattern: one copy, scaled to `tileSize` path units, has its top-left corner at `origin`, and the copies tile the plane from there.
- `static PaintBrush RadialGradient(AffineTransform transform, ReadOnlySpan<GradientStop> stops, float opacity = 1f)`: A fill with a radial gradient whose unit circle (centre at offset 0, radius 1 at offset 1) `transform` maps into path units (pad spread): an elliptical or skewed gradient; see `PaintBrush.LinearGradient`. An affine map keeps offset 0 at the image of the centre, so it cannot move the focus: for a gradient with its focus off the centre use `PaintBrush.FocalRadialGradient`.
- `static PaintBrush RadialGradient(Point center, float radius, ReadOnlySpan<GradientStop> stops, float opacity = 1f)`: A fill with a circular radial gradient in path units (pad spread); see `PaintBrush.LinearGradient`.
- `static PaintBrush Solid(Color color)`: A fill with one colour.
- `static PaintBrush SweepGradient(AffineTransform transform, float startAngle, float endAngle, ReadOnlySpan<GradientStop> stops, float opacity = 1f)`: A fill with a sweep gradient (see `PaintBrush.SweepGradient`) whose angles are measured in the space `transform` maps into path units, its origin the centre: an elliptical or skewed sweep.
- `static PaintBrush SweepGradient(Point center, float startAngle, float endAngle, ReadOnlySpan<GradientStop> stops, float opacity = 1f)`: A fill with a sweep (conic) gradient in path units (pad spread); see `PaintBrush.LinearGradient`. The colour depends on the angle round `center`, measured in degrees clockwise from the positive x axis (with y down, 90 is straight down), from 0 up to 360: offset 0 at `startAngle` and offset 1 at `endAngle`, the first and last stops' colours outside them.


## PaintBrushKind

`enum PaintBrushKind : byte`

The kind of fill or stroke paint carried by a `Graphics.PaintBrush`.

**Fields**

- `FocalRadialGradient = 3`: A radial gradient with a focal circle (SVG's `fx`, `fy` and `fr`, Lottie's highlight): see `PaintBrush.FocalRadialGradient`.
- `Image = 5`: A picture (an image or a repeated pattern) read from a renderer texture: see `PaintBrush.Image`.
- `LinearGradient = 1`: A linear gradient in path units (`userSpaceOnUse`, pad spread).
- `RadialGradient = 2`: A radial gradient mapped by an affine matrix from the unit circle into path units (`userSpaceOnUse`, pad spread).
- `Solid = 0`: A single solid colour.
- `SweepGradient = 4`: A sweep (conic) gradient: see `PaintBrush.SweepGradient`.


## PaintContext

`sealed class PaintContext`

Turns a node tree into scene primitives. Nodes paint through it in logical pixels relative to their own top-left corner; it applies the accumulated translation, the logical-to-device scale and the current clip, snaps to device pixels and appends to the `Graphics.Scene` in back-to-front order.

**Constructors**

None that is public or protected.

**Properties**

- `Color Foreground { get; }`: The colour text and icons take at the node being painted when they set none: the foreground a node above set, else `ThemeColors.Foreground`.
- `Point Origin { get; }`: The current translation: where the painting node's top-left corner is, in logical window coordinates.
- `Theme Theme { get; }`: The theme in effect at the node being painted: the window's theme with every `.Theme(...)` above the node applied. A context that paints on its own (a drag image) has the application's light theme.
- `bool IsDisabled { get; }`: Whether the node being painted is disabled, itself or through an ancestor.
- `bool ReducesTransparency { get; }`: Whether translucent surfaces in the window being painted fall back to solid fills: follows `AppTheme.ReducesTransparency` and the system's setting.
- `float Scale { get; }`: Device pixels per logical pixel.

**Methods**

- `PaintContext.TransformState PushAlignedVerticalCenter(float logicalHeight, bool subpixel)`: Translates vertically so that `logicalHeight`'s logical centre aligns with the snapped vertical centre of a `PaintContext.SnapRect` of that height at the current origin, and optionally enables subpixel quad emission. Undo with `PaintContext.PopTransform`.
- `PaintContext.TransformState PushTransform(float translateX, float translateY, float scale, float pivotX, float pivotY, bool subpixel = false)`: Applies a paint-time transform to what follows, for styling: a translation, then a uniform scale about a pivot, both in the current node's logical coordinates. Undo with `PaintContext.PopTransform`. Opacity is not part of it: it is a layer (`PaintContext.PushLayer`).
- `PaintContext.TransformState PushTransform(float translateX, float translateY, float scale, float pivotX, float pivotY, float shownTranslateX, float shownTranslateY, float shownScale)`: Applies a transform that is painted at one value and shown at another, for a translation or scale that animates: what follows is painted (laid out, snapped, rasterised) with `translateX`, `translateY` and `scale`, as `PaintContext.PushTransform` does, and drawn by the renderer moved and scaled to the shown values. The scene records it as a transform of the next node's range, so that what that range painted replays under any shown value without being painted again. The pivot is in the current node's logical coordinates. Undo with `PaintContext.PopTransform`, after the node's range ends.
- `PaintContext.TransformState PushTransform(in AffineTransform painted, in AffineTransform shown)`: Applies an affine transform that is painted at one value and shown at another, for a transform that animates: what follows is painted as `PaintContext.PushTransform` paints it under `painted` and drawn by the renderer through `shown`, so that what a node's range painted replays under any shown value without being painted again. Undo with `PaintContext.PopTransform`, after the node's range ends.
- `PaintContext.TransformState PushTransform(in AffineTransform transform)`: Applies an affine transform to what follows: a point `p` of the current node's logical coordinates is drawn where `transform` maps it. Undo with `PaintContext.PopTransform`.
- `bool PushClip(IShape shape, Size size, bool rightToLeft = false)`: Confines what follows to a resolved `Fuju.IShape` for `size`, intersected with the current clip.
- `bool PushClip(PathBuilder path, Point origin = default, float scale = 1f)`: Confines what follows to what a `Fuju.PathBuilder` holds now, intersected with the current clip, without creating a `Fuju.VectorPath`: for a clip path rebuilt every frame.
- `bool PushClip(PathBuilder path, Point origin, float scale, bool snap)`: Confines what follows to what a `Fuju.PathBuilder` holds now, optionally snapping its origin to a whole device pixel.
- `bool PushClip(Rect bounds, CornerRadii cornerRadii)`: Confines what follows to a rectangle, intersected with the current clip.
- `bool PushClip(VectorPath path, Point origin = default, float scale = 1f)`: Confines what follows to an arbitrary `Fuju.VectorPath`, intersected with the current clip.
- `bool PushClip(VectorPath path, Point origin, float scale, bool snap)`: Confines what follows to an arbitrary `Fuju.VectorPath`, optionally snapping its origin to a whole device pixel.
- `bool PushSubpixel(bool subpixel)`: Enables or disables subpixel quad emission without integer snapping, returning the previous flag.
- `bool Supports(EffectShader shader)`: Returns whether this context's renderer supports compiling and executing `shader`. When `false`, layers using the shader fall back to built-in passes or omit it.
- `void DrawExternalTexture(ExternalTexture texture, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1f, bool nearest = false, ImageOrientation orientation = ImageOrientation.Normal)`: Draws an external zero-copy GPU texture scaled into a rectangle, optionally rounded, translucent and turned.
- `void DrawExternalTexture(ExternalTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest = false, ImageOrientation orientation = ImageOrientation.Normal)`: Draws part of an external zero-copy GPU texture into a rectangle, tinted, optionally rounded and turned.
- `void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color)`: Draws positioned glyphs, as `PaintContext.DrawGlyphs` does a line's.
- `void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, in TextStroke stroke)`: Draws positioned glyphs and strokes their outlines, under their fill or over it as `stroke` says: a text halo or an outlined title. A transparent `color` draws the stroke alone.
- `void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, in PaintBrush brush)`: Draws positioned glyphs filled with a brush: a colour, or a gradient across the text.
- `void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, ReadOnlySpan<AffineTransform> transforms, float fontSize, Color color)`: Draws glyphs that each have a transform of their own, such as the letters of a street name laid along a bend: `transforms[i]` carries glyph `i` from its own space to the painting node's.
- `void DrawGlyphs(ShapedLine line, Point baselineOrigin, float fontSize, Color color)`: Draws a shaped line of text.
- `void DrawImage(Bitmap bitmap, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1f, bool nearest = false)`: Draws a bitmap scaled to a rectangle.
- `void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest = false)`: Draws part of a bitmap scaled to a rectangle, multiplied by a tint.
- `void DrawPath(PathBuilder path, Point origin, float scale, in PaintBrush brush)`: Fills or strokes the shape a builder holds now with a brush: a colour, a linear, radial, focal radial or sweep gradient or a picture (`PaintBrush.Image`) in the builder's coordinates, filling the shape or laid along a stroke (`PaintBrush.Stroked`). Nothing is kept from call to call, the stops included, so a shape and a gradient that both change every frame (an animation's) allocate nothing once the paint context's buffers have grown.
- `void DrawRecording(PaintRecording recording, in AffineTransform transform, float opacity = 1f)`: Draws a recording where `transform` maps it: a point `p` of the recording's coordinates is drawn where the transform maps it from the current node's logical coordinates, as if the delegate had been run under `PaintContext.PushTransform`. Scene contexts copy what the recording kept instead of running it (see `Graphics.PaintRecording`).
- `void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow)`: Draws the shadow of a rounded box, as CSS `box-shadow` does.
- `void DrawUnderline(float x, float y, float width, float thickness, Color color, bool wavy = false)`: Draws a straight or wavy line, such as an underline, a strikethrough or a spelling squiggle.
- `void DrawVideoTexture(VideoTexture texture, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1f, ImageOrientation orientation = ImageOrientation.Normal)`: Draws the last frame written to a video texture, scaled into a rectangle, optionally rounded, translucent and turned.
- `void DrawVideoTexture(VideoTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, ImageOrientation orientation = ImageOrientation.Normal)`: Draws part of the last frame written to a video texture into a rectangle, tinted, optionally rounded and turned.
- `void FillPath(PathBuilder path, Point origin, float scale, Color color)`: Fills the shape a builder holds now, as `PaintContext.FillPath` fills a path, without creating a `Fuju.VectorPath`: for a shape rebuilt every frame, such as a progress ring's arc.
- `void FillPath(PathBuilder path, Point origin, float scale, Color color, Rect extent)`: Fills what a builder holds with bounds that hold `extent` (in the builder's coordinates) whatever the shape: a shape that changes inside it every frame (a progress ring's arc) keeps its bounds, so that its frames are patched in place (PaintContext.Patch.cs).
- `void FillPath(PathBuilder path, Point origin, float scale, Color color, bool snap)`: Fills what a builder holds, as `PaintContext.FillPath` does; with `snap`, the origin is rounded to a whole device pixel, as an icon's is, which keeps a shape designed on a pixel grid sharp.
- `void FillPath(VectorPath path, Point origin, float scale, Color color)`: Fills a path with one colour, under the path's `VectorPath.FillRule`.
- `void FillPath(VectorPath path, Point origin, float scale, Color color, bool snap)`: Fills a path, as `PaintContext.FillPath` does; with `snap`, the origin is rounded to a whole device pixel, as an icon's is.
- `void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii)`: Fills a rectangle with optional border and rounded corners. Nothing is emitted if both the fill and the border are invisible.
- `void FillRect(Rect bounds, Color color)`: Fills a rectangle with one colour.
- `void FillRect(Rect bounds, CornerRadii cornerRadii, in PaintBrush brush)`: Fills a rectangle with rounded corners with a brush: a colour, or a linear, radial, focal radial or sweep gradient. A stroked brush (`PaintBrush.Stroked`) strokes the rectangle's outline instead, centred on its edge: a gradient border.
- `void FillRect(Rect bounds, in PaintBrush brush)`: Fills a rectangle with a brush: a colour, or a gradient laid over the rectangle.
- `void FillRectKeepingPlace(Rect bounds, Color color)`: Fills a rectangle with one colour, emitting it even fully transparent: for something that shows and hides from frame to frame (a caret), whose paint then keeps its shape and is patched in place (PaintContext.Patch.cs).
- `void PopClip()`: Ends what the last `PaintContext.PushClip` or path clip overload that returned `true` confined.
- `void PopLayer()`: Ends the innermost open layer, started by `PaintContext.PushLayer` or `PaintContext.PushLayer`, and composites it.
- `void PopSubpixel(bool previous)`: Restores the subpixel emission flag returned by `PaintContext.PushSubpixel`.
- `void PopTransform(in PaintContext.TransformState saved)`: Restores the transform saved by `PaintContext.PushTransform`.
- `void PushLayer(Rect bounds, BlendMode mode, float opacity = 1f)`: Starts a layer confined to a rectangle whose contents are combined with what is already drawn behind it by `mode` and composited at `opacity`.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, BlendMode mode, float opacity = 1f)`: Starts a layer confined to a rounded rectangle whose contents are combined with what is already drawn behind it by `mode` and composited at `opacity`.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, EffectPass pass, ReadOnlySpan<Vector4> parameters = default, float opacity = 1f)`: Starts a layer with a single 2D effect pass confined to a rounded rectangle.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, LayerOperator op, float opacity = 1f)`: Starts a layer confined to a rounded rectangle whose contents are composited with what is already drawn behind it by `op`, replacing it inside the shape, at `opacity`.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, ReadOnlySpan<EffectPass> passes, ReadOnlySpan<Vector4> parameters = default, float opacity = 1f)`: Starts a layer with a multi-pass 2D effect chain confined to a rounded rectangle.
- `void PushLayer(Rect bounds, CornerRadii cornerRadii, float opacity = 1f)`: Starts a layer confined to a rounded rectangle and composites it at `opacity`.
- `void PushLayer(Rect bounds, LayerOperator op, float opacity = 1f)`: Starts a layer confined to a rectangle whose contents are composited with what is already drawn behind it by `op`, replacing it inside the rectangle, at `opacity`.
- `void PushLayer(float opacity = 1f)`: Starts a layer: what is painted until `PaintContext.PopLayer` is drawn offscreen and composited back as one, at `opacity`. Overlapping content inside it does not show through itself, unlike content that is each made translucent on its own.
- `void StrokePath(PathBuilder path, Point origin, float scale, Color color, float width, StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, float miterLimit = 4f, DashPattern? dash = null, bool nonScaling = false)`: Strokes the shape a builder holds now, as `PaintContext.StrokePath` strokes a path, without creating a `Fuju.VectorPath`; see `PaintContext.FillPath`.
- `void StrokePath(VectorPath path, Point origin, float scale, Color color, float width, StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, float miterLimit = 4f, DashPattern? dash = null, bool nonScaling = false)`: Strokes a path with one colour, as SVG's `stroke` does.


## PaintContext.TransformState

`readonly struct PaintContext.TransformState`

The state `PaintContext.PushTransform` replaces, which `PaintContext.PopTransform` puts back.


## PaintFrame

`readonly struct PaintFrame : IEquatable<PaintFrame>`

Metadata for one painted frame received by an `Graphics.IPaintSink`.

**Constructors**

- `PaintFrame(Size size, float scale, Color clear, bool isFull)`: Creates frame metadata.

**Properties**

- `Color Clear { get; }`: The background clear colour.
- `Size Size { get; }`: The window's content size, in logical pixels.
- `bool IsFull { get; }`: `true` when nothing is retained and every node is painted in this frame.
- `float Scale { get; }`: Device pixels per logical pixel.

**Methods**

- `bool Equals(PaintFrame other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PaintFrame left, PaintFrame right)`: Whether two frame descriptions differ.
- `static bool operator ==(PaintFrame left, PaintFrame right)`: Whether two frame descriptions are equal.


## PaintGlyphRun

`readonly ref struct PaintGlyphRun`

A shaped run of glyphs passed to `IPaintSink.DrawGlyphs`.

**Properties**

- `Color Color { get; }`: The text colour; with `PaintGlyphRun.HasBrush`, the colour of the brush's first stop at its opacity, which a sink that cannot paint a gradient draws the text in.
- `FontFeatures? Features { get; }`: The OpenType feature settings the glyphs were shaped with, or `null` for the font's defaults. A sink that draws `PaintGlyphRun.Text` as text itself sets them too (CSS's `font-feature-settings`), so that it draws the glyphs that were measured.
- `PaintBrush Brush { get; }`: The gradient the glyphs are filled with, wherever they cover, colour glyphs included, in the same coordinates as `PaintGlyphRun.BaselineOrigin` (logical pixels relative to the enclosing node); meaningful only with `PaintGlyphRun.HasBrush`.
- `Point BaselineOrigin { get; }`: The baseline origin relative to the enclosing node, in logical pixels.
- `ReadOnlySpan<ShapedGlyph> Glyphs { get; }`: Positioned glyphs in visual order; positions are relative to `PaintGlyphRun.BaselineOrigin`.
- `ReadOnlySpan<char> Text { get; }`: The source characters the glyphs represent in logical order, or empty when unavailable.
- `TextStroke Stroke { get; }`: The stroke along the glyphs' outlines, its colour resolved, drawn over or under their fill as it says; the default (no width) for none. Its colour is at `PaintGlyphRun.Opacity` as the fill's is. A sink that draws `PaintGlyphRun.Text` as text itself strokes it too (CSS's `-webkit-text-stroke` and `paint-order`). The run is passed when the text colour is transparent and the stroke is not: outlined text. A blurred stroke (`TextStroke.Blur`) is drawn as the stroke's Gaussian-blurred silhouette only, as `PaintBrush.Blurred` is (CSS's `text-shadow` with no offset).
- `bool DrawsColorGlyphs { get; }`: Whether colour glyphs in the run should be drawn.
- `bool HasBrush { get; }`: Whether the text is filled with `PaintGlyphRun.Brush`, a gradient, rather than with `PaintGlyphRun.Color`.
- `bool IsRightToLeft { get; }`: Whether the run's reading direction is right-to-left.
- `float Advance { get; }`: The run's total advance width in logical pixels, or `Single.NaN` when unknown.
- `float FontSize { get; }`: The font size in logical pixels.
- `float Opacity { get; }`: The run opacity from 0 to 1 (1 unless faded by a text effect).
- `int TextStart { get; }`: The `ShapedGlyph.Cluster` value corresponding to `Text[0]`.


## PaintLayer

`readonly ref struct PaintLayer`

Describes an isolated compositing layer passed to `IPaintSink.PushLayer`.

**Properties**

- `BlendMode BlendMode { get; }`: How the layer is combined with what is behind it. A layer with a mode other than `BlendMode.Normal` has `PaintLayer.HasBounds` set and no `PaintLayer.Passes`: the mode is the whole effect.
- `CornerRadii CornerRadii { get; }`: When `PaintLayer.HasBounds` is `true`, the corner radii confining the layer.
- `LayerOperator? Operator { get; }`: The operator that composites the layer with what is behind it, replacing it inside the layer's bounds (see `Graphics.LayerOperator`), or `null` for any other layer. A layer with an operator has `PaintLayer.HasBounds` set, `BlendMode.Normal` and no `PaintLayer.Passes`: the operator is the whole effect.
- `ReadOnlySpan<EffectPass> Passes { get; }`: The ordered effect passes applied by the layer; empty for a plain opacity group, a blended layer or an operator layer.
- `ReadOnlySpan<Vector4> Parameters { get; }`: The `Numerics.Vector4` parameters referenced by shader passes in `PaintLayer.Passes`.
- `Rect Bounds { get; }`: When `PaintLayer.HasBounds` is `true`, the layer bounds relative to the enclosing node in logical pixels.
- `bool HasBounds { get; }`: Whether the layer is confined to `PaintLayer.Bounds` and `PaintLayer.CornerRadii`.
- `float Opacity { get; }`: The opacity applied when compositing the layer, from 0 to 1.


## PaintPath

`readonly ref struct PaintPath`

Vector geometry and placement passed to `IPaintSink.DrawPath` and `IPaintSink.PushClip`.

**Properties**

- `FillRule FillRule { get; }`: The fill rule used when filling the path.
- `Point Origin { get; }`: Where the path's origin `(0, 0)` maps, relative to the enclosing node in logical pixels.
- `ReadOnlySpan<byte> Commands { get; }`: The path outline commands, one `Rasterization.OutlineVerb` value per byte.
- `ReadOnlySpan<float> Coordinates { get; }`: The command coordinates in path units, x before y.
- `VectorPath? Source { get; }`: The source `Fuju.VectorPath` when available for identity caching, or `null` for a dynamic builder.
- `float MirrorAxis { get; }`: The vertical line in path units about which x is mirrored, or `Single.NaN` when unmirrored.
- `float Scale { get; }`: Logical pixels per path unit.
- `int LayerCount { get; }`: The number of layers, each filled by itself, that the path is the union of. Always one for a path to draw, whose layers are drawn one by one; a path to clip to has those of its `Fuju.VectorPath` that show, or one for each colour of a colour path.

**Methods**

- `PaintPath GetLayer(int index)`: A layer as a path of its own, with its outline and fill rule and this path's placement; this path itself when it has only one.


## PaintRecording

`sealed class PaintRecording`

Paint calls kept to be drawn again under any transform without running them again, for content whose shapes stay while its transforms animate (an animation's layers, a map). Created once with the delegate that paints it; drawn with `PaintContext.DrawRecording`.

**Constructors**

- `PaintRecording(Action<PaintContext> paint)`: Creates a recording of what `paint` paints.

**Methods**

- `void Invalidate()`: Forgets what was recorded: the next draw runs the delegate again, at the scale of that draw.


## PaintTransform

`readonly struct PaintTransform : IEquatable<PaintTransform>`

A shown transform passed to `IPaintSink.PushTransform`: an affine map of the logical coordinates relative to the enclosing node (those every command inside it uses), applied to what the commands up to the matching `IPaintSink.PopTransform` draw.

**Constructors**

- `PaintTransform(AffineTransform matrix)`: Creates a paint transform from its map.
- `PaintTransform(Point translation, float scale, Point pivot)`: Creates the paint transform of a translation and a uniform scale about a pivot: a point `p` is shown at `pivot + scale · (p − pivot) + translation`.

**Properties**

- `AffineTransform Matrix { get; }`: The map, in logical pixels relative to the enclosing node.

**Methods**

- `bool Equals(PaintTransform other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PaintTransform left, PaintTransform right)`: Whether two transforms differ.
- `static bool operator ==(PaintTransform left, PaintTransform right)`: Whether two transforms are equal.


## PathBlurDraw

`readonly struct PathBlurDraw : IEquatable<PathBlurDraw>`

One draw of the blur pass (see `Graphics.PathCoverageLayout`): covers `PathBlurDraw.Scissor` of layer `PathBlurDraw.Layer` of the blur texture, single-sampled and unblended, with the blur fragment of its uniforms.

**Constructors**

- `PathBlurDraw(PixelRect scissor, int layer, int uniforms)`: Creates a draw.

**Properties**

- `PixelRect Scissor { get; }`: The silhouette's rectangle.
- `int Layer { get; }`: The layer the rectangle is in, of the blur texture and of the coverage texture it reads.
- `int Uniforms { get; }`: The index of what its fragment reads in `PathCoverageLayout.Uniforms`.

**Methods**

- `bool Equals(PathBlurDraw other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PathBlurDraw left, PathBlurDraw right)`: Whether two draws differ.
- `static bool operator ==(PathBlurDraw left, PathBlurDraw right)`: Whether two draws are equal.


## PathColorDraw

`readonly struct PathColorDraw : IEquatable<PathColorDraw>`

One draw of the colour pass (see `Graphics.PathCoverageLayout`), inside `PathColorDraw.Scissor` of layer `PathColorDraw.Layer` of the colour texture.

**Constructors**

- `PathColorDraw(PathColorDrawKind kind, PixelRect scissor, int layer, int vertexStart, int vertexCount, bool evenOdd, bool zeroStencil, int uniforms, TextureId texture = default)`: Creates a draw.

**Properties**

- `PathColorDrawKind Kind { get; }`: What it does.
- `PixelRect Scissor { get; }`: The colour path's rectangle of the colour texture.
- `TextureId Texture { get; }`: For a paint of `PathPaintKind.Image`, the texture its fragment reads (not part of the uniforms, which stay the same size); none for every other draw. A renderer that does not know the texture binds a transparent one.
- `bool EvenOdd { get; }`: For a stencil fill, whether it fills by the even-odd rule rather than the non-zero rule.
- `bool ZeroStencil { get; }`: For a paint, whether it zeroes the stencil where it draws; for a reset, true.
- `int Layer { get; }`: The layer of the colour texture the rectangle is in.
- `int Uniforms { get; }`: For a paint or a shadow, the index of what its fragment reads in `PathCoverageLayout.Uniforms`; otherwise -1.
- `int VertexCount { get; }`: For a stencil fill, the number of points, three per triangle.
- `int VertexStart { get; }`: For a stencil fill, the index of its first point in `PathCoverageLayout.Vertices`.

**Methods**

- `bool Equals(PathColorDraw other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PathColorDraw left, PathColorDraw right)`: Whether two draws differ.
- `static bool operator ==(PathColorDraw left, PathColorDraw right)`: Whether two draws are equal.


## PathColorDrawKind

`enum PathColorDrawKind`

What a draw of the colour pass does (see `Graphics.PathColorDraw`).

**Fields**

- `Paint = 1`: Covers the rectangle where the stencil is not zero with the fragment of its uniforms, blended (One, OneMinusSourceAlpha), and zeroes the stencil there if `PathColorDraw.ZeroStencil`.
- `ResetStencil = 2`: Zeroes the stencil where it is not zero, writing no colour.
- `Shadow = 3`: Covers the rectangle with the shadow fragment of its uniforms, blended (One, OneMinusSourceAlpha), without the stencil.
- `Stencil = 0`: Fills the piece's triangles into the stencil, as a draw of the coverage pass does, writing no colour: incremented with wrap by front faces and decremented by back faces for the non-zero rule, inverted for the even-odd rule.


## PathCoverageDraw

`readonly struct PathCoverageDraw : IEquatable<PathCoverageDraw>`

One draw of a coverage pass (see `Graphics.PathCoverageLayout`): a piece of a path, its triangles filled into the stencil inside `PathCoverageDraw.Scissor` of layer `PathCoverageDraw.Layer` and then covered with `PathCoverageDraw.Alpha` where the stencil is not zero.

**Constructors**

- `PathCoverageDraw(PixelRect scissor, int layer, int vertexStart, int vertexCount, bool evenOdd, float alpha)`: Creates a draw.

**Properties**

- `PixelRect Scissor { get; }`: The path's rectangle of the coverage texture.
- `bool EvenOdd { get; }`: Whether it fills by the even-odd rule rather than the non-zero rule.
- `float Alpha { get; }`: The coverage it writes, blended over what the pieces before it wrote.
- `int Layer { get; }`: The layer of the coverage texture the rectangle is in.
- `int VertexCount { get; }`: The number of points, three per triangle.
- `int VertexStart { get; }`: The index of its first point in `PathCoverageLayout.Vertices`.

**Methods**

- `bool Equals(PathCoverageDraw other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PathCoverageDraw left, PathCoverageDraw right)`: Whether two draws differ.
- `static bool operator ==(PathCoverageDraw left, PathCoverageDraw right)`: Whether two draws are equal.


## PathCoverageLayout

`sealed class PathCoverageLayout`

What a renderer needs to draw a scene's paths (see `Graphics.PathFill`) into textures of its own before the scene: a rectangle of those textures for every path that can be seen, the path's triangles mapped there, and the draws that fill them. Shared by every renderer, so that they all place, map and paint paths alike.

**Constructors**

- `PathCoverageLayout()`

**Fields**

- `const int MaximumLayers = 64`: The most layers a coverage texture has.
- `const int MinimumWidth = 256`: The narrowest coverage texture.

**Properties**

- `ReadOnlySpan<PathBlurDraw> BlurDraws { get; }`: The draws of the blur pass, one per shadow, layer by layer.
- `ReadOnlySpan<PathColorDraw> ColorDraws { get; }`: The draws of the colour pass, those of each colour path in order, layer by layer.
- `ReadOnlySpan<PathCoverageDraw> Draws { get; }`: The draws of the coverage pass, one per piece of every path filled with one colour and per silhouette of a shadow, layer by layer.
- `ReadOnlySpan<PathPaintUniforms> Uniforms { get; }`: What the fragments of `PathCoverageLayout.BlurDraws` and `PathCoverageLayout.ColorDraws` read (their `Uniforms`).
- `ReadOnlySpan<Point> MaskOffsets { get; }`: The offset of each layer mask of `Scene.LayerMasks`, in its order; zero for one left out.
- `ReadOnlySpan<Point> Offsets { get; }`: The offset of each path of `Scene.PathFills`, in its order; zero for one left out.
- `ReadOnlySpan<Point> Vertices { get; }`: The points of every draw's triangles, in texels of the coverage texture.
- `ReadOnlySpan<bool> Colors { get; }`: Whether a path of `Scene.PathFills` is a colour path, held by the colour texture.
- `ReadOnlySpan<int> Layers { get; }`: The layer of the coverage texture each path of `Scene.PathFills` is in, in its order.
- `ReadOnlySpan<int> MaskLayers { get; }`: The layer of the coverage texture each layer mask of `Scene.LayerMasks` is in, in its order; `-1` for one left out.
- `int BlurLayerCount { get; }`: The number of layers the blur texture must have, at least; zero when no shadow is drawn.
- `int ColorLayerCount { get; }`: The number of layers the colour texture must have, at least; zero when no colour path is drawn.
- `int Height { get; }`: The height the coverage texture must have, at least: what the rectangles of its fullest layer take.
- `int LayerCount { get; }`: The number of layers the coverage texture must have, at least; zero when no path is drawn.
- `int MaskCount { get; }`: The number of layer masks laid out: every mask of `Scene.LayerMasks`.
- `int PathCount { get; }`: The number of paths laid out: every path of the scene.
- `int Width { get; }`: The width the coverage texture must have: a power of two.

**Methods**

- `SceneRanges UpdateCopy(Scene scene, ref byte[] paths, bool isHeld)`: Brings a renderer's copy of `Scene.PathFills` up to the scene laid out, the layers and offsets written in as `PathCoverageLayout.WriteOffsets` does, and tells which paths differ from what the copy held: those to send to a buffer on the GPU that holds what the copy did.
- `bool TryGetMask(Scene scene, in LayerComposite composite, out Point offset, out int layer)`: Where the path mask of a composite with `LayerComposite.PathMaskFlag` lies in the coverage texture: the offset from a target pixel to its texel and the texture's layer.
- `void Build(Scene scene, PixelSize surface, int maxTextureSize, ReadOnlySpan<PixelRect> damage = default)`: Lays out the paths of a finished scene.
- `void WriteOffsets(Span<byte> paths)`: Writes the layers and offsets into a renderer's copy of `Scene.PathFills`, as its bytes: the three last words of each path (see `Graphics.PathFill`).


## PathFill

`struct PathFill`

A path: triangles drawn with four samples per pixel, filled with one colour or painted shape by shape. All coordinates are in device pixels.

**Fields**

- `Color Color`: The colour, straight alpha, which the path's coverage multiplies the alpha of; of a colour path, only the alpha counts, multiplying its picture.
- `Rect Bounds`: A rectangle that holds every triangle; their points are relative to its top-left corner.
- `uint Clip`: Index into the scene's clip table. Zero means not clipped.
- `uint Order`: The draw order. Assigned by the scene; callers leave it zero.
- `uint PaintStart`: The index of the first paint in `Scene.PathPaints`. Assigned by the scene.
- `uint PieceCount`: The number of pieces. Assigned by the scene.
- `uint PieceStart`: The index of the first piece in `Scene.PathPieces`. Assigned by the scene.
- `uint VertexStart`: The index of the first point in `Scene.PathVertices`. Assigned by the scene.


## PathMeasure

`sealed class PathMeasure`

Measures a path by its length: where the point a distance along it falls, and which way the path runs there. It is what lays text, dashes or a moving marker along a curve.

**Constructors**

- `PathMeasure()`

**Properties**

- `float Length { get; }`: The length of the path's first contour, in path units; 0 when it has none.

**Methods**

- `bool TryGetPosition(float distance, out Point position, out Vector2 tangent, bool extend = false)`: Finds the point a distance along the path and the direction the path runs there.
- `void Reset(PathBuilder path)`: Measures what a builder holds now.
- `void Reset(VectorPath path, float scale = 1f)`: Measures a path.


## PathOutlines

`static class PathOutlines`

Strokes with round ends built as filled outlines, for shapes that must not need the stroker (`Graphics.PathStroker`, about 10 KB): the glyphs, and the controls that animate them or draw arcs. Every contour runs clockwise (with y down), as a circle from `PathBuilder.AddCircle` does, so that pieces that overlap add up under the non-zero rule.

**Methods**

- `static void AddArcStroke(PathBuilder builder, Point centre, float radius, float half, float startDegrees, float sweepDegrees)`: The stroke of a circular arc with round ends, `half` either side of the circle: from `startDegrees` (clockwise from the positive x axis, with y down) for `sweepDegrees` clockwise, up to a whole turn, which is a ring without ends.
- `static void AddCapsule(PathBuilder builder, float x0, float y0, float x1, float y1, float half)`: The stroke of one line with round ends: a contour of two straight sides and two half circles of radius `half`.


## PathPaint

`struct PathPaint : IEquatable<PathPaint>`

One paint of a piece of a colour path (see `Graphics.PathFill`): drawn where the piece fills a sample, blended over what the paints and pieces before it drew there, except a shadow, which is drawn wherever it falls.

**Fields**

- `Color Color`: The colour, straight alpha: of a solid paint or a shadow, and the alpha that multiplies a gradient's.
- `PathPaintKind Kind`: What it draws.
- `Rect Source`: The rectangle of `PathPaint.Texture`, in texels, that holds an image paint's picture.
- `TextureId Texture`: The texture an image paint reads; none for the other kinds. Damages the path's tiles when its texels change.
- `float A`: A coefficient of the gradient's map (see `Graphics.PathPaintKind`), or the shadow's x offset.
- `float B`: A coefficient of the gradient's map, or the shadow's y offset.
- `float C`: A coefficient of the gradient's map, or the shadow's standard deviation.
- `float D`: A coefficient of a radial gradient's map.
- `float E`: A coefficient of a radial gradient's map.
- `float F`: A coefficient of a radial gradient's map.
- `float G`: The x of a focal radial gradient's focal circle's centre, a sweep gradient's start angle in radians, or an image's wrap (see `PathPaintKind.Image`).
- `float H`: The y of a focal radial gradient's focal circle's centre, a sweep gradient's end angle in radians, or 1 for an image read at the nearest texel.
- `float I`: A focal radial gradient's focal radius, not negative, or 1 for an image whose alpha is straight.
- `uint StopCount`: The number of the gradient's stops, at least one.
- `uint StopStart`: The index of the gradient's first stop in `Scene.PathStops`. Assigned by the scene.

**Methods**

- `bool Equals(PathPaint other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PathPaint left, PathPaint right)`: Whether two paints differ.
- `static bool operator ==(PathPaint left, PathPaint right)`: Whether two paints are equal.


## PathPaintKind

`enum PathPaintKind : uint`

What a paint of a `Graphics.PathPiece` draws where the piece fills (see `Graphics.PathPaint`).

**Fields**

- `FocalRadialGradient = 4`: A radial gradient with a focal circle (a two-point conical gradient: SVG's `fx`, `fy` and `fr`, Lottie's highlight). `PathPaint.A` … `PathPaint.F` map a pixel to `g` as for `PathPaintKind.RadialGradient`, whose end circle is the unit circle at the origin; (`PathPaint.G`, `PathPaint.H`) is the focal circle's centre and `PathPaint.I` its radius, in that space. The stops are at the largest `t` whose circle, centred at `(G, H) · (1 − t)` with radius `I + t · (1 − I)` (not negative), passes through `g`; a pixel no such circle reaches is not painted.
- `Image = 6`: A picture: texels of `PathPaint.Texture` (premultiplied alpha, the format of `TextureFormat.Rgba8Premultiplied` images and of the image atlas, unless `PathPaint.I` is 1). `PathPaint.A` … `PathPaint.F` map a pixel `(x, y)` to a position in the picture's own texels, `u = A·x + C·y + E` and `v = B·x + D·y + F`, the picture being the `PathPaint.Source` rectangle of the texture and `(0, 0)` its top-left corner. Outside the picture `PathPaint.G` says what is read, per axis: bits 0 and 1 for `u`, bits 2 and 3 for `v`, each 0 for the nearest edge texel, 1 for the picture repeated and 2 for the picture repeated and mirrored every other time. `PathPaint.H` is 1 to read the texel the position falls in, and otherwise (bilinear) the four texels about it, weighted by how near they are; `PathPaint.I` is 1 when the texture's alpha is straight, in which case each texel is premultiplied before it is weighted. The paint's `PathPaint.Color` alpha multiplies the result. A texture that does not exist, or a source that is empty, paints nothing.
- `LinearGradient = 1`: A linear gradient: the stops at `t = A·x + B·y + C`.
- `RadialGradient = 2`: A radial gradient: the stops at `t = |(A·x + C·y + E, B·x + D·y + F)|`.
- `Shadow = 3`: A drop shadow of the piece in `PathPaint.Color`: its silhouette moved by (`PathPaint.A`, `PathPaint.B`) pixels and blurred with a standard deviation of `PathPaint.C` pixels.
- `Solid = 0`: `PathPaint.Color`.
- `SweepGradient = 5`: A sweep (conic) gradient: `PathPaint.A` … `PathPaint.F` map a pixel to `g` as for `PathPaintKind.RadialGradient`, the centre being the origin, and the stops are at `t = (θ − G) / (H − G)`, θ being the angle of `g` from the positive x axis in radians, from 0 up to 2π (it grows clockwise on the screen, y pointing down), and `PathPaint.G` and `PathPaint.H` the start and end angles in radians.


## PathPaintUniforms

`struct PathPaintUniforms`

What a fragment of the blur and colour passes reads (see `Graphics.PathCoverageLayout`), laid out for a uniform buffer: `PathPaintUniforms` in the shaders. 432 bytes.

**Fields**

- `Color Color`: The colour, straight alpha.
- `PathPaintUniforms.StopColorArray StopColors`: The stops' colours, straight alpha.
- `PathPaintUniforms.StopOffsetArray StopOffsets`: The stops' offsets, four to a vector.
- `Vector4 Blur`: The blur's standard deviation and the fraction of a texel its kernel is moved by; an image's rectangle of its texture (x, y, width, height).
- `Vector4 Map0`: The coefficients of a gradient's map.
- `Vector4 Map1`: The last coefficients of a radial gradient's map, and the range of `t` drawn.
- `Vector4 Shift`: What a shadow adds to a texel to read the blur texture, in whole texels; a focal radial gradient's focal circle (x, y, radius); a sweep gradient's start and end angles (x, y); an image's wrap, nearest and straight flags (x, y, z).
- `const int MaximumStops = 16`: The most stops one draw reads; a gradient with more is drawn in runs.
- `const uint KindBlur = 16`: The `PathPaintUniforms.Kind` of a draw of the blur pass.
- `int Layer`: The layer a blur or a shadow reads.
- `int Radius`: The radius of a blur's kernel, in texels.
- `int RegionHeight`: The height of the region.
- `int RegionWidth`: The width of the region.
- `int RegionX`: The left edge of the region a blur or a shadow reads.
- `int RegionY`: The top edge of the region.
- `uint Kind`: A `Graphics.PathPaintKind`, or `PathPaintUniforms.KindBlur`.
- `uint StopCount`: The number of stops.


## PathPaintUniforms.StopColorArray

`struct PathPaintUniforms.StopColorArray`

Sixteen colours.


## PathPaintUniforms.StopOffsetArray

`struct PathPaintUniforms.StopOffsetArray`

Sixteen offsets, four to a vector.


## PathPiece

`struct PathPiece : IEquatable<PathPiece>`

One piece of a `Graphics.PathFill`: a run of triangles filled under one rule, either drawn at one alpha over the pieces before it, as an SVG renderer paints separate paths of one colour, or painted with its paints, as one shape of a colour path.

**Constructors**

- `PathPiece(uint vertexCount, bool evenOdd, float alpha)`: Creates a piece.
- `PathPiece(uint vertexCount, bool evenOdd, uint paintCount)`: Creates a piece of a colour path.

**Fields**

- `const uint EvenOddFlag = 1`: The bit of `PathPiece.Flags` that fills by the even-odd rule instead of the non-zero rule.
- `float Alpha`: The coverage it adds where it fills, from 0 to 1, drawn over the pieces before it; unused when it has paints.
- `uint Flags`: How its triangles are filled: `PathPiece.EvenOddFlag` or zero.
- `uint PaintCount`: The number of its paints, which follow those of the pieces before it in `Scene.PathPaints` from the path's `PathFill.PaintStart`; zero in a path filled with one colour.
- `uint VertexCount`: The number of points of its triangles, three per triangle.

**Methods**

- `bool Equals(PathPiece other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PathPiece left, PathPiece right)`: Whether two pieces differ.
- `static bool operator ==(PathPiece left, PathPiece right)`: Whether two pieces are equal.


## PolySprite

`struct PolySprite`

A rectangle textured from a colour texture (an image or a colour glyph), with an optional tint, rounded corners and nearest-texel sampling. All coordinates are in device pixels.

**Fields**

- `Color Tint`: The tint, straight alpha. White draws the texture as it is.
- `CornerRadii CornerRadii`: The corner radii of `PolySprite.Bounds`.
- `ImageOrientation Orientation`: How `PolySprite.Source` is turned or mirrored to fill `PolySprite.Bounds`: a quarter turn shows the source's rows as columns. `PolySprite.CornerRadii` stay on the corners of `PolySprite.Bounds`.
- `Rect Bounds`: Where the sprite is drawn.
- `Rect Source`: The source rectangle inside the texture, in texels.
- `TextureAlpha Alpha`: What the texture's fourth channel holds; premultiplied colour by default.
- `TextureId Texture`: The texture. Sprites are batched per texture.
- `uint Clip`: Index into the scene's clip table. Zero means not clipped.
- `uint Nearest`: Non-zero to sample the nearest texel instead of filtering, for pixel art or exact copies.
- `uint Order`: The draw order. Assigned by the scene; callers leave it zero.


## PrimitiveKind

`enum PrimitiveKind : byte`

The kinds of primitive a scene can hold.

**Fields**

- `Layer = 5`: An offscreen layer composited back into its parent. See `Graphics.LayerComposite`.
- `MonoSprite = 1`: A single-channel coverage mask, such as a glyph, tinted with one colour.
- `Path = 6`: A filled path: triangles the GPU covers with four samples per pixel. See `Graphics.PathFill`.
- `PolySprite = 4`: A rectangle textured from a colour texture, such as an image or a colour glyph. See `Graphics.PolySprite`.
- `Quad = 0`: A filled rectangle with optional rounded corners and border.
- `Shadow = 2`: A blurred rounded rectangle cast by a box, outside it or inside it. See `Graphics.ShadowPrimitive`.
- `Underline = 3`: A straight or wavy line, such as a text decoration. See `Graphics.Underline`.


## Quad

`struct Quad`

A filled rectangle. All coordinates are in device pixels with the origin at the top-left of the surface.

**Fields**

- `Color Background`: The fill colour.
- `Color BorderColor`: The border colour. Ignored where the border width is zero.
- `CornerRadii CornerRadii`: The corner radii.
- `Edges BorderWidths`: The border width on each side. The border is drawn inside `Quad.Bounds`.
- `Rect Bounds`: The rectangle to fill.
- `uint Clip`: Index into the scene's clip table. Zero means not clipped.
- `uint Order`: The draw order. Assigned by the scene; callers leave it zero.


## Scene

`sealed class Scene`

What patched frames wrote in the arrays a renderer reads, so that it copies only that to the GPU.

**Constructors**

- `Scene()`: Creates an empty scene.

**Properties**

- `ReadOnlySpan<Batch> Batches { get; }`: The batches to draw, grouped by layer and in order within each. Valid once `Scene.Finish` has run.
- `ReadOnlySpan<ClipRect> Clips { get; }`: The clip table. Entry zero is the unbounded clip.
- `ReadOnlySpan<GradientStop> PathStops { get; }`: The stops of the gradients of `Scene.PathPaints` (`PathPaint.StopStart`).
- `ReadOnlySpan<LayerComposite> LayerComposites { get; }`: The layer composites, sorted by draw order once `Scene.Finish` has run.
- `ReadOnlySpan<LayerEffectData> LayerEffects { get; }`: The layer effect chains referenced by `LayerComposite.Effect` (1-based indices).
- `ReadOnlySpan<LayerInfo> Layers { get; }`: The layers, layer zero first. Valid once `Scene.Finish` has run; a scene without layers has exactly one, holding every batch.
- `ReadOnlySpan<LayerMask> LayerMasks { get; }`: The layer path masks referenced by `LayerOptions.Mask` and `LayerInfo.Mask` (1-based indices).
- `ReadOnlySpan<MonoSprite> MonoSprites { get; }`: The monochrome sprites, sorted by draw order once `Scene.Finish` has run.
- `ReadOnlySpan<PathFill> PathFills { get; }`: The filled paths, sorted by draw order once `Scene.Finish` has run.
- `ReadOnlySpan<PathPaint> PathPaints { get; }`: The paints of the pieces of colour paths (`PathFill.PaintStart`).
- `ReadOnlySpan<PathPiece> PathPieces { get; }`: The pieces of `Scene.PathFills` (`PathFill.PieceStart`).
- `ReadOnlySpan<Point> PathVertices { get; }`: The points of the triangles of `Scene.PathFills`, three to a triangle, each relative to the top-left corner of the bounds of the path that refers to it (`PathFill.VertexStart`).
- `ReadOnlySpan<PolySprite> PolySprites { get; }`: The colour sprites, sorted by draw order once `Scene.Finish` has run.
- `ReadOnlySpan<Quad> Quads { get; }`: The quads, sorted by draw order once `Scene.Finish` has run.
- `ReadOnlySpan<SceneEffectPass> EffectPasses { get; }`: The passes of `Scene.LayerEffects`.
- `ReadOnlySpan<ShadowPrimitive> Shadows { get; }`: The shadows, sorted by draw order once `Scene.Finish` has run.
- `ReadOnlySpan<Underline> Underlines { get; }`: The underlines, sorted by draw order once `Scene.Finish` has run.
- `ReadOnlySpan<Vector4> EffectParameters { get; }`: The shader parameter pool referenced by `Scene.EffectPasses`.
- `long Version { get; }`: The number of what the scene holds: given by `Scene.Finish`, another after each frame that changes the finished scene in place, and never the same for two scenes or two contents. Zero until the scene is finished.

**Methods**

- `SceneRanges GetChanges(long version, PrimitiveKind kind)`: The ranges of the array of a kind (`Scene.Quads` and so on) to copy into a buffer that holds the array as it was at `version`, for it to hold the array as it is: none if nothing changed, and all of the array if that version is another scene's or too old.
- `SceneRanges GetClipChanges(long version)`: The ranges of `Scene.Clips` to copy into a buffer, as `Scene.GetChanges` gives those of a kind.
- `uint AddClip(in ClipRect clip)`: Adds a clip to the clip table and returns its index.
- `uint AddLayerEffect(ReadOnlySpan<EffectPass> passes, ReadOnlySpan<Vector4> parameters = default, float logicalScale = 1f)`: Appends a 2D effect chain to this scene, converting radii and sample reaches to device pixels and computing per-pass intermediate margins and total backdrop reach. Returns its one-based index for `LayerOptions.Effect`.
- `void Add(MonoSprite sprite)`: Appends a monochrome sprite. Sprites that are entirely clipped away are dropped.
- `void Add(PathFill path, ReadOnlySpan<PathPiece> pieces, ReadOnlySpan<Point> triangles)`: Appends a path filled with one colour, its pieces and their triangles. Paths that are entirely clipped away are dropped.
- `void Add(PathFill path, ReadOnlySpan<PathPiece> pieces, ReadOnlySpan<Point> triangles, ReadOnlySpan<PathPaint> paints, ReadOnlySpan<GradientStop> stops)`: Appends a path, its pieces, their triangles and, for a colour path, their paints and the stops of their gradients. Paths that are entirely clipped away are dropped.
- `void Add(PolySprite sprite)`: Appends a colour sprite. Sprites that are entirely clipped away are dropped.
- `void Add(Quad quad)`: Appends a quad. Quads that are entirely clipped away are dropped.
- `void Add(ShadowPrimitive shadow)`: Appends a shadow. Shadows that are entirely clipped away are dropped.
- `void Add(Underline underline)`: Appends an underline. Underlines that are entirely clipped away are dropped.
- `void Clear()`: Removes everything so the scene can be filled for the next frame.
- `void Finish()`: Sorts the primitives by draw order and builds `Scene.Batches` and `Scene.Layers`.
- `void PopLayer()`: Ends the innermost layer and appends its `Graphics.LayerComposite` to the layer around it. A layer with no visible content and no backdrop blur, or with zero opacity, produces no composite.
- `void PushLayer(in LayerOptions options)`: Starts a layer: what is added until the matching `Scene.PopLayer` is drawn into an offscreen target and composited back as one primitive, with `options`.


## SceneEffectPass

`readonly struct SceneEffectPass : IEquatable<SceneEffectPass>`

A resolved pass of a layer effect chain in `Scene.EffectPasses`, in device pixels.

**Fields**

- `const byte BlurKind = 1`: Pass kind: separable Gaussian blur.
- `const byte CompositeKind = 0`: Pass kind: built-in rounded composite.
- `const byte ShaderKind = 2`: Pass kind: custom fragment shader.

**Properties**

- `EffectShader? Shader { get; }`: The custom shader for `SceneEffectPass.ShaderKind`; `null` otherwise.
- `EffectSource Input0 { get; }`: Resolved input 0 (`EffectSource.Previous` has been resolved to a concrete pass index).
- `EffectSource Input1 { get; }`: Resolved input 1 (`EffectSource.Previous` has been resolved to a concrete pass index).
- `bool ReplacesBackdrop { get; }`: Whether this final `SceneEffectPass.ShaderKind` pass replaces what is behind the layer instead of being drawn over it. A renderer draws it without blending, and writes `mix(backdrop, output, k)` where `k` is the layer's opacity times its shape and clip coverage, reading the backdrop as the pass's second input.
- `byte Kind { get; }`: The pass kind (`SceneEffectPass.CompositeKind`, `SceneEffectPass.BlurKind` or `SceneEffectPass.ShaderKind`).
- `byte ScaleDivisor { get; }`: Resolution divisor (`1`, `2`, `4` or `8`) for intermediate targets.
- `float OutputMargin { get; }`: Device pixels outside the layer's bounds needed in this pass's output by downstream passes.
- `float Value { get; }`: For `SceneEffectPass.BlurKind`, the Gaussian standard deviation in device pixels; for `SceneEffectPass.ShaderKind`, the sample reach in device pixels.
- `int ParamCount { get; }`: The number of `Numerics.Vector4` parameters for this pass.
- `int ParamStart { get; }`: The starting index in `Scene.EffectParameters`.

**Methods**

- `bool Equals(SceneEffectPass other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SceneEffectPass left, SceneEffectPass right)`: Checks whether two scene effect passes differ.
- `static bool operator ==(SceneEffectPass left, SceneEffectPass right)`: Checks whether two scene effect passes are equal.


## SceneRanges

`readonly struct SceneRanges`

The parts of one of a `Graphics.Scene`'s arrays that a renderer copies to the GPU: ranges of elements in ascending order, none empty and none touching another. `Scene.GetChanges` says when it is all of the array.

**Properties**

- `bool IsEmpty { get; }`: Whether there is nothing to copy.

**Methods**

- `SceneRanges.Enumerator GetEnumerator()`: Enumerates the ranges, each the index of its first element and the number of its elements.
- `static SceneRanges All(int count)`: All of an array.


## SceneRanges.Enumerator

`struct SceneRanges.Enumerator`

Enumerates `Graphics.SceneRanges`.

**Properties**

- `(int Start, int Count) Current { get; }`: The current range.

**Methods**

- `bool MoveNext()`: Moves to the next range; false after the last.


## ShadowPrimitive

`struct ShadowPrimitive`

The shadow of a rounded box: a rounded rectangle blurred with a Gaussian, drawn outside the box (a drop shadow) or inside it (an inset shadow). All coordinates are in device pixels.

**Fields**

- `Color Color`: The shadow's colour, straight alpha.
- `CornerRadii CornerRadii`: The box's corner radii.
- `CornerRadii ShapeRadii`: The corner radii of `ShadowPrimitive.ShapeBounds`.
- `Rect Bounds`: The box that casts the shadow.
- `Rect ShapeBounds`: The shape that is blurred: the box offset and spread.
- `float Sigma`: The standard deviation of the blur, in device pixels. Zero draws the shape sharp.
- `uint Clip`: Index into the scene's clip table. Zero means not clipped.
- `uint Inset`: Non-zero for an inset shadow.
- `uint Order`: The draw order. Assigned by the scene; callers leave it zero.

**Properties**

- `Rect PaintBounds { get; }`: The rectangle the shadow can colour, which is also the rectangle it is drawn over.


## StrokeCap

`enum StrokeCap : byte`

The shape of the ends of an open stroke (SVG `stroke-linecap`).

**Fields**

- `Butt = 0`: The stroke ends square at the end point.
- `Round = 1`: A half circle around the end point.
- `Square = 2`: A half square beyond the end point, as far as half the stroke width.


## StrokeJoin

`enum StrokeJoin : byte`

The shape of a stroke where two of its lines or curves meet at an angle (SVG `stroke-linejoin`).

**Fields**

- `Bevel = 2`: The corner is cut off by a straight line between the outer edges.
- `Miter = 0`: The outer edges are extended until they meet, unless that is farther than the miter limit allows; then as `StrokeJoin.Bevel`.
- `Round = 1`: A circular arc around the corner.


## TextureAlpha

`enum TextureAlpha : uint`

What the fourth channel of a texture a sprite draws holds.

**Fields**

- `Opaque = 2`: Nothing: the texture is opaque, and whatever the channel holds (the unused byte of RGB32, say) is not read.
- `Premultiplied = 0`: Alpha, by which the colour channels are already multiplied.
- `Straight = 1`: Alpha, by which the colour channels are not multiplied: the renderer multiplies them as it samples.


## TextureFit

`readonly struct TextureFit : IEquatable<TextureFit>`

A picture placed in a box (`ImageOrientations.Fit`): the part of it that shows, and where.

**Constructors**

- `TextureFit(Rect source, Rect bounds)`: Creates a fit.

**Properties**

- `Rect Bounds { get; }`: Where `TextureFit.Source` is drawn, in the box's coordinates.
- `Rect Source { get; }`: The part of the picture that shows, in its stored texels.
- `bool IsEmpty { get; }`: Whether nothing shows.

**Methods**

- `bool Equals(TextureFit other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextureFit left, TextureFit right)`: Checks whether two fits differ.
- `static bool operator ==(TextureFit left, TextureFit right)`: Checks whether two fits are equal.


## TextureFormat

`enum TextureFormat : byte`

The pixel layout of a renderer texture.

**Fields**

- `Alpha8 = 0`: One 8-bit coverage channel. Used for glyph masks.
- `Rgba8 = 1`: Four 8-bit channels in red, green, blue, alpha order, with straight alpha.
- `Rgba8Premultiplied = 2`: Four 8-bit channels in red, green, blue, alpha order, with premultiplied alpha. Stored exactly like `TextureFormat.Rgba8`; only the meaning of the values differs. `Graphics.PolySprite` samples these.


## TextureId

`readonly struct TextureId : IEquatable<TextureId>`

Identifies a texture owned by a renderer. Zero is never a valid texture.

**Constructors**

- `TextureId(uint Value)`: Wraps a renderer's texture number.

**Properties**

- `uint Value { get; init; }`: The renderer's number for the texture.

**Methods**

- `bool Equals(TextureId other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextureId left, TextureId right)`: Whether two ids differ.
- `static bool operator ==(TextureId left, TextureId right)`: Whether two ids are equal.


## Underline

`struct Underline`

A straight or wavy line, such as an underline, a strikethrough or a spelling squiggle. All coordinates are in device pixels.

**Fields**

- `Color Color`: The line's colour, straight alpha.
- `Rect Bounds`: The rectangle the line occupies.
- `float Amplitude`: How far a wavy line swings from its centre, in device pixels.
- `float Thickness`: The stroke width of a wavy line, in device pixels. Unused for a straight line.
- `float Wavelength`: The length of one period of a wavy line, in device pixels.
- `uint Clip`: Index into the scene's clip table. Zero means not clipped.
- `uint Order`: The draw order. Assigned by the scene; callers leave it zero.
- `uint Wavy`: Non-zero for a wavy line.


## VideoColorMatrix

`enum VideoColorMatrix : byte`

The matrix that turns a video's luma and chroma (Y'CbCr) into RGB.

**Fields**

- `Bt2020 = 2`: ITU-R BT.2020 (non-constant luminance): ultra-high-definition video.
- `Bt601 = 0`: ITU-R BT.601: standard-definition video.
- `Bt709 = 1`: ITU-R BT.709: high-definition video.


## VideoColorRange

`enum VideoColorRange : byte`

The range of a video's 8-bit samples.

**Fields**

- `Full = 1`: Full ("PC", "JPEG") range: 0 to 255.
- `Limited = 0`: Limited ("TV", "studio") range: luma 16 to 235, chroma 16 to 240.


## VideoColorimetry

`readonly struct VideoColorimetry : IEquatable<VideoColorimetry>`

How a video's Y'CbCr samples map to RGB: the matrix and the range.

**Constructors**

- `VideoColorimetry(VideoColorMatrix matrix, VideoColorRange range)`: Creates a colorimetry.

**Properties**

- `VideoColorMatrix Matrix { get; }`: The Y'CbCr to RGB matrix.
- `VideoColorRange Range { get; }`: The range of the samples.

**Methods**

- `bool Equals(VideoColorimetry other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static VideoColorimetry Default(int height)`: What a video without colorimetry is taken to use: BT.709 from 720 rows up, BT.601 below, limited range (the convention of players and of GStreamer's defaults).
- `void ToRgbMatrix(Span<float> rows)`: Writes the 3 x 4 matrix, rows R, G and B, that takes (Y', Cb, Cr, 1), with 8-bit samples normalised to 0..1, to RGB: the range and the chroma offset are folded in. What a renderer's conversion of `Graphics.VideoTexture` frames multiplies by.

**Operators**

- `static bool operator !=(VideoColorimetry left, VideoColorimetry right)`: Checks whether two colorimetries differ.
- `static bool operator ==(VideoColorimetry left, VideoColorimetry right)`: Checks whether two colorimetries are equal.


## VideoPixelFormat

`enum VideoPixelFormat : byte`

How a video frame's 8-bit Y'CbCr samples are laid out in memory.

**Fields**

- `Nv12 = 0`: Two planes: a full-size luma plane, then a plane of interleaved Cb and Cr at half the width and half the height (4:2:0).
- `Yuy2 = 1`: One plane of pixel pairs, four bytes a pair: Y'0, Cb, Y'1, Cr (4:2:2, chroma at full height and half the width, sited with the pair's first pixel): what USB cameras and many capture devices give.


## VideoTexture

`sealed class VideoTexture : IDisposable`

Video frames for a window's renderer, written as 8-bit NV12 planes (a full-size luma plane and a half-size plane of interleaved Cb and Cr) or packed YUY2 (`Graphics.VideoPixelFormat`) and turned into RGB on the GPU: the frames of a decoder or a camera that does not hand out GPU surfaces, drawn without converting their colours on the CPU. On Android a decoder's hardware buffers are drawn as they are, on the GPU (`VideoTexture.Update`). Created with `AppWindow.CreateVideoTexture` where `AppWindow.SupportsVideoTexture`; drawn with `CanvasContext.DrawVideoTexture`.

**Constructors**

None that is public or protected.

**Properties**

- `VideoPixelFormat Format { get; }`: How the frames written with `Update` are laid out.
- `bool IsDisposed { get; }`: Whether the texture has been disposed.
- `bool IsReset { get; }`: Whether the renderer lost its textures (a GPU device reset); a new texture is needed.
- `int Height { get; }`: The height of the frames, in pixels.
- `int Width { get; }`: The width of the frames, in pixels.

**Events**

- `event Action? Reset`: Raised when the window's renderer resets and the texture can no longer be drawn.

**Methods**

- `int Update(nint hardwareBuffer, PixelRect visible, VideoColorimetry colorimetry)`: Draws the next frame from an Android hardware buffer, on the GPU and without a copy through the CPU, where `AppWindow.SupportsVideoHardwareBuffers` is set: a decoder's output through an `AImageReader` made with `AHARDWAREBUFFER_USAGE_GPU_SAMPLED_IMAGE`, in whatever format the decoder chose. The visible part is scaled to the texture's size; the window draws the texture again.
- `void Dispose()`: Releases the texture.
- `void Update(ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)`: Writes the next frame. The planes are copied before this returns; the frame is converted on the GPU before the window next draws, and the window draws the texture again.
- `void Update(ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)`: Writes the next frame of packed YUY2 samples. They are copied before this returns; the frame is converted on the GPU before the window next draws, and the window draws the texture again.
