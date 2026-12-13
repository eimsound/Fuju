# `Fuju.Imaging`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`DecodedImage`](#decodedimage) | A decoded image: upright, premultiplied RGBA frames at the size decoded, and the image's full size. |
| [`FrameBlend`](#frameblend) | How an animation frame is combined with the canvas. |
| [`FrameCompositor`](#framecompositor) | Composites the frames of a GIF, APNG or WebP animation, which store each frame as a rectangle to combine with what the previous frames left, into whole frames. Works in premultiplied RGBA, the result's format. |
| [`FrameDisposal`](#framedisposal) | What happens to a frame's rectangle after the frame has shown, before the next is drawn. |
| [`IImageDecoder`](#iimagedecoder) | Turns encoded raster images (PNG, JPEG and whatever else the platform reads) into pixels the framework can draw. Each platform supplies one as `IPlatform.ImageDecoder`: the system's own decoder where there is one (ImageIO on macOS, WIC on Windows), `Imaging.NativeImageDecoder` on Linux, the browser's on the web. Every platform must decode PNG and JPEG. |
| [`ImageCache`](#imagecache) | The process's cache of decoded images: every image node that shows a source at a size shares one decoded rendition of it, and renditions no node shows are kept, most recently used first, until the decoded pixels of all renditions and the kept encoded bytes of addresses and streams exceed `ImageCache.Capacity`. |
| [`ImageDecodeException`](#imagedecodeexception) | The data is not an image the decoder reads, or is damaged. |
| [`ImageFrame`](#imageframe) | One frame of a decoded image: its pixels and how long it shows. |
| [`ImageHandle`](#imagehandle) | An image from `Imaging.ImageCache` that a node draws in its own paint, from `ImageCache.Load`: it holds the decoded image, which the cache does not evict while it is held, until it is disposed. |
| [`ImageInfo`](#imageinfo) | What an image's header says: its upright size and whether it is animated. |
| [`ImagePixels`](#imagepixels) | Pixel operations shared by image decoders that do not get them from the system: sizing, premultiplying, resampling, orientation and frame timing. All of them run on any thread. |
| [`ImageSource`](#imagesource) | Where an image comes from and what kind it is: a raster image (PNG, JPEG and whatever else the platform decodes), made with the factories here, or an SVG document, made with `Imaging.SvgSource`'s. Shown with `UI.Image`. |
| [`NativeImageDecoder`](#nativeimagedecoder) | The image decoder of platforms without a system decoder (Linux): PNG through `Imaging.PngDecoder`; JPEG, WebP and GIF through the Rust decoders in Fuju's native library (zune-jpeg, image-webp, gif; header `native/include/image/fuju_image.h`), which must have been built with the `image-jpeg`, `image-webp` and `image-gif` features (the Linux set has them). |
| [`PngDecoder`](#pngdecoder) | A PNG and APNG decoder written in C#, for platforms without a system decoder (Linux, through `Imaging.NativeImageDecoder`, and the web) and as the tests' platform-independent reference. |
| [`SvgFontFamilies`](#svgfontfamilies) | The families SVG text uses for CSS's generic names (`sans-serif`, `serif`, `monospace`) and where a document names none. resvg's own defaults are Arial, Times New Roman and Courier New, which macOS and Windows have and Linux generally does not; a platform whose system decides these names elsewhere (Linux: fontconfig) sets them when its text system starts. Null keeps resvg's default. |
| [`SvgSource`](#svgsource) | An SVG document to show with `UI.Image`, rasterised by resvg (in Fuju's native library) at exactly the size and scale it is shown, and again whenever that changes: an SVG image is never a scaled bitmap. |

## DecodedImage

`sealed class DecodedImage`

A decoded image: upright, premultiplied RGBA frames at the size decoded, and the image's full size.

**Constructors**

- `DecodedImage(int width, int height, int intrinsicWidth, int intrinsicHeight, ImageFrame[] frames, int loopCount = 1)`: Creates a decoded image.

**Properties**

- `ImageFrame[] Frames { get; }`: The frames: one for a still image.
- `bool IsAnimated { get; }`: Whether there is more than one frame.
- `float Scale { get; }`: How the decoded size relates to the image's: `DecodedImage.Width` over `DecodedImage.IntrinsicWidth`, at most one.
- `int Height { get; }`: The height of the frames, in pixels.
- `int IntrinsicHeight { get; }`: The height of the whole upright image in the file, in pixels.
- `int IntrinsicWidth { get; }`: The width of the whole upright image in the file, in pixels.
- `int LoopCount { get; }`: How many times an animation plays; zero for forever. One for a still image.
- `int Width { get; }`: The width of the frames, in pixels.
- `long ByteCount { get; }`: The bytes the frames hold.


## FrameBlend

`enum FrameBlend : byte`

How an animation frame is combined with the canvas.

**Fields**

- `Over = 0`: Drawn over the canvas (GIF, and APNG's and WebP's "over").
- `Source = 1`: Replaces the canvas in its rectangle, transparent pixels included (APNG's and WebP's "source").


## FrameCompositor

`sealed class FrameCompositor`

Composites the frames of a GIF, APNG or WebP animation, which store each frame as a rectangle to combine with what the previous frames left, into whole frames. Works in premultiplied RGBA, the result's format.

**Constructors**

- `FrameCompositor(int width, int height)`: Composites the frames of a GIF, APNG or WebP animation, which store each frame as a rectangle to combine with what the previous frames left, into whole frames. Works in premultiplied RGBA, the result's format.

**Properties**

- `int Height { get; }`: The canvas height, in pixels.
- `int Width { get; }`: The canvas width, in pixels.

**Methods**

- `byte[] Compose(ReadOnlySpan<byte> pixels, bool premultiplied, int left, int top, int frameWidth, int frameHeight, FrameBlend blend, FrameDisposal disposal)`: Draws a frame's rectangle, returns a copy of the canvas as it then shows, and applies the frame's disposal for the next. Parts of the rectangle outside the canvas are ignored.


## FrameDisposal

`enum FrameDisposal : byte`

What happens to a frame's rectangle after the frame has shown, before the next is drawn.

**Fields**

- `Background = 1`: The rectangle is cleared to transparent (GIF's "restore to background", as browsers do it).
- `Keep = 0`: The frame stays (GIF's "unspecified" and "do not dispose").
- `Previous = 2`: The rectangle goes back to what it was before the frame was drawn.


## IImageDecoder

`interface IImageDecoder`

Turns encoded raster images (PNG, JPEG and whatever else the platform reads) into pixels the framework can draw. Each platform supplies one as `IPlatform.ImageDecoder`: the system's own decoder where there is one (ImageIO on macOS, WIC on Windows), `Imaging.NativeImageDecoder` on Linux, the browser's on the web. Every platform must decode PNG and JPEG.

**Properties**

- `bool IsAsynchronous { get; }`: Whether this decoder executes asynchronously via `IImageDecoder.ReadInfoAsync` and `IImageDecoder.DecodeAsync` rather than blocking on a background worker thread.

**Methods**

- `DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)`: Decodes an image at a requested size. Called on a thread-pool thread.
- `ImageInfo ReadInfo(ReadOnlySpan<byte> data)`: Reads an image's header: its upright size and whether it is animated. Called on a thread-pool thread.
- `ValueTask<DecodedImage> DecodeAsync(ReadOnlyMemory<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)`: Decodes an image asynchronously at a requested size.
- `ValueTask<ImageInfo> ReadInfoAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)`: Reads an image's header asynchronously: its upright size and whether it is animated.


## ImageCache

`static class ImageCache`

The process's cache of decoded images: every image node that shows a source at a size shares one decoded rendition of it, and renditions no node shows are kept, most recently used first, until the decoded pixels of all renditions and the kept encoded bytes of addresses and streams exceed `ImageCache.Capacity`.

**Properties**

- `static int Count { get; }`: The number of renditions held now.
- `static long Capacity { get; set; }`: How many bytes the cache keeps (decoded pixels, and the encoded bytes of sources that are expensive to read again: addresses and streams) before it evicts renditions no node shows, least recently used first, and then those encoded bytes. 128 MiB by default; zero keeps only what is shown.
- `static long Size { get; }`: The bytes held now: decoded pixels, shown or not, and kept encoded bytes.

**Methods**

- `static ImageHandle Load(ImageSource source, Node within, Size size = default)`: Loads an image for a node to draw in its own paint (with `DrawImage` or an image brush): the handle holds the decoded image, which the cache does not evict while it is held, and repaints `within` when it is ready or has failed.
- `static Task PreloadAsync(ImageSource source, Node within, Size size = default, CancellationToken cancellationToken = default)`: Reads and decodes an image ahead of showing it, so that an image node that shows it later in the same window draws it at once: the next page of a gallery, the picture behind a button not yet pressed.
- `static void Clear()`: Evicts every rendition no node shows, and forgets every source none of them belongs to.


## ImageDecodeException

`sealed class ImageDecodeException : Exception`

The data is not an image the decoder reads, or is damaged.

**Constructors**

- `ImageDecodeException()`: Creates the exception.
- `ImageDecodeException(string message)`: Creates the exception with a message.
- `ImageDecodeException(string message, Exception innerException)`: Creates the exception with a message and the failure behind it.


## ImageFrame

`sealed class ImageFrame`

One frame of a decoded image: its pixels and how long it shows.

**Constructors**

- `ImageFrame(byte[] pixels, int durationMilliseconds)`: Creates a frame.

**Properties**

- `byte[] Pixels { get; }`: The pixels: premultiplied RGBA, rows top to bottom, no padding.
- `int DurationMilliseconds { get; }`: How long the frame shows, in milliseconds; zero for a still image. Decoders apply the browsers' rule to very short delays (`ImagePixels.FrameDuration`), so in an animation this is never 10 or less.


## ImageHandle

`sealed class ImageHandle : IDisposable`

An image from `Imaging.ImageCache` that a node draws in its own paint, from `ImageCache.Load`: it holds the decoded image, which the cache does not evict while it is held, until it is disposed.

**Constructors**

None that is public or protected.

**Properties**

- `Bitmap? Bitmap { get; }`: The decoded image, in pixels at the window's scale, once it is ready; `null` while it loads, when it failed and once the handle is disposed. An animated image's first frame.
- `Exception? Error { get; }`: Why the image could not be read or decoded, or `null`.
- `ImageSource Source { get; }`: The image.
- `bool IsDisposed { get; }`: Whether the handle was disposed.
- `bool IsLoaded { get; }`: Whether the image is ready to draw.

**Methods**

- `void Dispose()`: Gives the image back to the cache, or cancels its load; the bitmap must not be drawn after this.


## ImageInfo

`readonly struct ImageInfo : IEquatable<ImageInfo>`

What an image's header says: its upright size and whether it is animated.

**Constructors**

- `ImageInfo(int Width, int Height, bool IsAnimated)`: Creates an image header.

**Properties**

- `bool IsAnimated { get; init; }`: Whether the image has more than one frame to animate.
- `int Height { get; init; }`: The height of the upright image (orientation applied), in pixels.
- `int Width { get; init; }`: The width of the upright image (orientation applied), in pixels.

**Methods**

- `bool Equals(ImageInfo other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(ImageInfo left, ImageInfo right)`: Whether two headers differ.
- `static bool operator ==(ImageInfo left, ImageInfo right)`: Whether two headers are equal.


## ImagePixels

`static class ImagePixels`

Pixel operations shared by image decoders that do not get them from the system: sizing, premultiplying, resampling, orientation and frame timing. All of them run on any thread.

**Methods**

- `static PixelSize CoverSize(PixelSize intrinsic, PixelSize desired)`: The size an image of `intrinsic` pixels is decoded at to cover `desired`: the smallest size with the image's aspect ratio that is at least the desired size in both dimensions, and never larger than the image. A zero or negative desired dimension places no demand on that dimension; `default` gives the full size.
- `static bool SwapsAxes(int orientation)`: Whether an EXIF orientation swaps width and height.
- `static byte[] Downsample(ReadOnlySpan<byte> source, int width, int height, int targetWidth, int targetHeight)`: Resamples premultiplied RGBA pixels to a smaller (or equal) size by area averaging: each destination pixel is the average of the source area it covers, which neither aliases nor blurs more than it must. Enlarging is not supported; the framework never decodes above an image's size.
- `static byte[] Orient(byte[] pixels, int width, int height, int orientation)`: Applies an EXIF orientation (1 to 8) to RGBA pixels: the result is the upright image, whose width and height are swapped for orientations 5 to 8. Orientation 1, or an unknown value, returns `pixels` itself.
- `static int FrameDuration(int milliseconds)`: How long an animation frame shows, from the delay its file gives: a delay of 10 ms or less shows for 100 ms, as browsers do (many files say zero and mean "as fast as is reasonable").
- `static void ExpandRgb(ReadOnlySpan<byte> rgb, Span<byte> rgba)`: Expands RGB pixels to opaque RGBA.
- `static void Premultiply(Span<byte> rgba)`: Premultiplies straight-alpha RGBA pixels in place.


## ImageSource

`abstract class ImageSource : IEquatable<ImageSource>`

Where an image comes from and what kind it is: a raster image (PNG, JPEG and whatever else the platform decodes), made with the factories here, or an SVG document, made with `Imaging.SvgSource`'s. Shown with `UI.Image`.

**Constructors**

None that is public or protected.

**Methods**

- `bool Equals(ImageSource? other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static ImageSource File(string path)`: A raster image in a file.
- `static ImageSource FromBytes(ReadOnlyMemory<byte> data, string? key = null)`: A raster image held in memory.
- `static ImageSource FromResource(Assembly assembly, string name)`: A raster image embedded in an assembly as a manifest resource.
- `static ImageSource FromStream(Func<Stream> open, string key)`: A raster image read from a stream, which is opened, read to the end and disposed off the UI thread.
- `static ImageSource FromUri(Uri uri)`: A raster image downloaded from an `http` or `https` address with the base library's HTTP client.

**Operators**

- `static bool operator !=(ImageSource? left, ImageSource? right)`: Whether two sources are different images.
- `static bool operator ==(ImageSource? left, ImageSource? right)`: Whether two sources are the same image.


## NativeImageDecoder

`sealed class NativeImageDecoder : IImageDecoder`

The image decoder of platforms without a system decoder (Linux): PNG through `Imaging.PngDecoder`; JPEG, WebP and GIF through the Rust decoders in Fuju's native library (zune-jpeg, image-webp, gif; header `native/include/image/fuju_image.h`), which must have been built with the `image-jpeg`, `image-webp` and `image-gif` features (the Linux set has them).

**Constructors**

- `NativeImageDecoder()`

**Methods**

- `DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)`: (Inherited documentation.)
- `ImageInfo ReadInfo(ReadOnlySpan<byte> data)`: (Inherited documentation.)


## PngDecoder

`sealed class PngDecoder : IImageDecoder`

A PNG and APNG decoder written in C#, for platforms without a system decoder (Linux, through `Imaging.NativeImageDecoder`, and the web) and as the tests' platform-independent reference.

**Constructors**

- `PngDecoder()`

**Methods**

- `DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)`: (Inherited documentation.)
- `ImageInfo ReadInfo(ReadOnlySpan<byte> data)`: (Inherited documentation.)
- `static bool IsPng(ReadOnlySpan<byte> data)`: Whether data starts with the PNG signature.


## SvgFontFamilies

`static class SvgFontFamilies`

The families SVG text uses for CSS's generic names (`sans-serif`, `serif`, `monospace`) and where a document names none. resvg's own defaults are Arial, Times New Roman and Courier New, which macOS and Windows have and Linux generally does not; a platform whose system decides these names elsewhere (Linux: fontconfig) sets them when its text system starts. Null keeps resvg's default.

**Properties**

- `static string? Monospace { get; set; }`: The family for `monospace`.
- `static string? SansSerif { get; set; }`: The family for `sans-serif`, and for text that names no family.
- `static string? Serif { get; set; }`: The family for `serif`.

**Methods**

- `static void AddFontData(ReadOnlySpan<byte> data)`: Registers an in-memory font file (TrueType, OpenType, or collection) so SVG text rendering can resolve families from it.


## SvgSource

`sealed class SvgSource : ImageSource`

An SVG document to show with `UI.Image`, rasterised by resvg (in Fuju's native library) at exactly the size and scale it is shown, and again whenever that changes: an SVG image is never a scaled bitmap.

**Constructors**

None that is public or protected.

**Methods**

- `static SvgSource File(string path)`: An SVG document in a file (`.svg`, or compressed `.svgz`).
- `static SvgSource FromBytes(ReadOnlyMemory<byte> data, string? key = null)`: An SVG document held in memory, as UTF-8 text or SVGZ.
- `static SvgSource FromResource(Assembly assembly, string name)`: An SVG document embedded in an assembly as a manifest resource.
- `static SvgSource FromStream(Func<Stream> open, string key)`: An SVG document read from a stream, opened and read to the end off the UI thread.
- `static SvgSource FromText(string svg)`: An SVG document given as text; the text identifies it for the cache.
- `static SvgSource FromUri(Uri uri)`: An SVG document downloaded from an `http` or `https` address.
