# `Fuju.Typography.Rasterization`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`OutlineRasterizer`](#outlinerasterizer) | Turns a glyph outline into an anti-aliased 8-bit coverage mask under the non-zero fill rule, with exact area coverage and no hinting. Reusable: it keeps its scratch buffers between glyphs, so once they have grown to the largest glyph, rasterising allocates only the returned mask. |
| [`OutlineTransform`](#outlinetransform) | An affine map from outline coordinates to the rasteriser's device space: x to the right and y down, in device pixels, with the glyph origin (on the baseline) at `(subpixelX, subpixelY)`. |
| [`OutlineVerb`](#outlineverb) | One command of a glyph outline, as passed in bulk to `OutlineRasterizer.Append`. |

## OutlineRasterizer

`sealed class OutlineRasterizer`

Turns a glyph outline into an anti-aliased 8-bit coverage mask under the non-zero fill rule, with exact area coverage and no hinting. Reusable: it keeps its scratch buffers between glyphs, so once they have grown to the largest glyph, rasterising allocates only the returned mask.

**Constructors**

- `OutlineRasterizer()`: Creates a rasteriser with an identity transform (outline coordinates are device pixels, y down).

**Fields**

- `const float FlatteningTolerance = 0.0078125f`: How far, in device pixels, a flattened curve may deviate from the true curve.
- `const int MaxDimension = 4096`: The largest width or height of a mask, in pixels.

**Properties**

- `bool ResolvesOverlaps { get; set; }`: Whether pixels where accumulated area may be wrong get their exact coverage under the non-zero rule. On by default.

**Methods**

- `GlyphBitmap Finish()`: Rasterises the outline fed since `OutlineRasterizer.Begin` and clears it, keeping the transform.
- `GlyphBitmap FinishInto(byte[]? buffer)`: As `OutlineRasterizer.Finish`, but writes the mask into `buffer` when it is large enough, so that a caller that uses the mask at once and keeps nothing of it (the path cache copying it into a texture, a colour font compositor using it as a clip) allocates nothing once its buffer has grown.
- `void Append(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> coordinates)`: Feeds a whole outline at once, for back ends that produce a command buffer.
- `void Begin(in OutlineTransform transform)`: Starts a new glyph, discarding any outline fed since the last `OutlineRasterizer.Finish`.
- `void Close()`: Closes the current contour; the current point returns to its first point.
- `void CubicTo(float c1x, float c1y, float c2x, float c2y, float x, float y)`: Adds a cubic Bézier curve from the current point.
- `void LineTo(float x, float y)`: Adds a straight line from the current point.
- `void MoveTo(float x, float y)`: Starts a new contour at a point, closing the current one.
- `void QuadTo(float cx, float cy, float x, float y)`: Adds a quadratic Bézier curve from the current point.


## OutlineTransform

`readonly struct OutlineTransform : IEquatable<OutlineTransform>`

An affine map from outline coordinates to the rasteriser's device space: x to the right and y down, in device pixels, with the glyph origin (on the baseline) at `(subpixelX, subpixelY)`.

**Constructors**

- `OutlineTransform(float M11, float M12, float M21, float M22, float OffsetX, float OffsetY)`: Creates a transform from its six coefficients.

**Properties**

- `float M11 { get; init; }`: How much device x changes per unit of outline x.
- `float M12 { get; init; }`: How much device y changes per unit of outline x.
- `float M21 { get; init; }`: How much device x changes per unit of outline y.
- `float M22 { get; init; }`: How much device y changes per unit of outline y.
- `float OffsetX { get; init; }`: The device x of the outline's origin.
- `float OffsetY { get; init; }`: The device y of the outline's origin.

**Methods**

- `bool Equals(OutlineTransform other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static OutlineTransform ForFontUnits(float unitsPerEm, float size, float scale, float subpixelX, float subpixelY)`: The transform for an outline in font units (y up), drawn at a font size in logical pixels on a surface with `scale` device pixels per logical pixel.
- `static OutlineTransform ForPixelsYUp(float subpixelX, float subpixelY)`: The transform for an outline already scaled to device pixels with y up, as font outlines are.

**Operators**

- `static bool operator !=(OutlineTransform left, OutlineTransform right)`: Whether two transforms differ.
- `static bool operator ==(OutlineTransform left, OutlineTransform right)`: Whether two transforms are equal.


## OutlineVerb

`enum OutlineVerb : byte`

One command of a glyph outline, as passed in bulk to `OutlineRasterizer.Append`.

**Fields**

- `Close = 4`: Closes the current contour with a line back to its first point. Takes no coordinates.
- `CubicTo = 3`: A cubic Bézier curve through two control points to an end point. Takes six coordinates.
- `LineTo = 1`: A straight line to one point. Takes two coordinates.
- `MoveTo = 0`: Starts a new contour at one point, closing the current one. Takes two coordinates.
- `QuadTo = 2`: A quadratic Bézier curve through one control point to an end point. Takes four coordinates.
