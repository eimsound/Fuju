using System.Runtime.InteropServices;
using Fuju.Apple.Metal;
using Fuju.Graphics;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// How <see cref="MetalRenderer"/> imports the biplanar <c>IOSurface</c> of a camera or a decoder (NV12): imported, written,
/// replaced from a pool or with another colorimetry and drawn each time, and a packed surface refused.
/// </summary>
[TestClass]
public sealed unsafe partial class MetalExternalYuvTests
{
    private const int Size = 32;

    // Odd in both directions, so that the last chroma column and row stand for one pixel.
    private const int Width = 13, Height = 9;

    [TestMethod]
    public void AnNv12SurfaceIsImportedReplacedOrWrittenAndDrawnAndAYuy2OneIsRefused()
    {
        using var renderer = MetalRenderer.CreateOffscreen();
        nint a = NewSurface(), b = NewSurface(), c = NewSurface();
        try
        {
            var bt601 = new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited);
            var bt709 = new VideoColorimetry(VideoColorMatrix.Bt709, VideoColorRange.Full);
            Write(a, 1);
            Write(b, 2);
            Write(c, 3);

            TextureId texture = renderer.ImportExternalTexture(Describe(a, bt601));
            Draw(renderer, texture);

            // Written in place and replaced by the same surface.
            Write(a, 4);
            renderer.ReplaceExternalTexture(texture, Describe(a, bt601));
            Draw(renderer, texture);

            // A pool of three, each replacing the last.
            foreach (nint surface in new[] { b, c, a })
            {
                renderer.ReplaceExternalTexture(texture, Describe(surface, bt601));
                Draw(renderer, texture);
            }

            // Another colorimetry for the same surface.
            renderer.ReplaceExternalTexture(texture, Describe(a, bt709));
            Draw(renderer, texture);

            // Metal imports planes: a packed surface is not one.
            Assert.ThrowsExactly<NotSupportedException>(() =>
                renderer.ImportExternalTexture(new ExternalTextureDescriptor(ExternalTextureKind.IOSurface,
                    CoreVideo.CVPixelBufferGetIOSurface(a), Width, Height, ExternalTexturePixelFormat.Yuy2)));
            renderer.DestroyTexture(texture);
        }
        finally
        {
            CoreFoundation.CFRelease(a);
            CoreFoundation.CFRelease(b);
            CoreFoundation.CFRelease(c);
        }
    }

    private static ExternalTextureDescriptor Describe(nint pixelBuffer, VideoColorimetry colorimetry) =>
        new(ExternalTextureKind.IOSurface, CoreVideo.CVPixelBufferGetIOSurface(pixelBuffer), Width, Height, ExternalTexturePixelFormat.Nv12, colorimetry: colorimetry);

    /// <summary>Draws a frame of the texture.</summary>
    private static void Draw(IRenderer renderer, TextureId texture)
    {
        var scene = new Scene();
        scene.Add(new PolySprite
        {
            Texture = texture, Bounds = new Rect(3, 2, Width, Height), Source = new Rect(0, 0, Width, Height),
            Tint = Color.White, Nearest = 1, Alpha = TextureAlpha.Opaque,
        });
        scene.Finish();
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Rgb(12, 12, 40), new byte[Size * Size * 4]);
    }

    private static byte Sample(int x, int y, int seed) => (byte)(16 + ((x * 53 + y * 91 + seed * 37 + 11) % 220));

    /// <summary>Makes a '420v' pixel buffer backed by an <c>IOSurface</c>.</summary>
    private static nint NewSurface()
    {
        nint key = CoreFoundation.CFStringCreateWithCString(0, "IOSurfaceProperties"u8, 0x08000100);
        nint empty = CoreFoundation.CFDictionaryCreate(0, null, null, 0, CoreFoundation.TypeKeyCallBacks, CoreFoundation.TypeValueCallBacks);
        nint keys = key, values = empty;
        nint attributes = CoreFoundation.CFDictionaryCreate(0, &keys, &values, 1, CoreFoundation.TypeKeyCallBacks, CoreFoundation.TypeValueCallBacks);
        int status = CoreVideo.CVPixelBufferCreate(0, Width, Height, 0x34323076 /* '420v' */, attributes, out nint buffer);
        CoreFoundation.CFRelease(attributes);
        CoreFoundation.CFRelease(empty);
        CoreFoundation.CFRelease(key);
        Assert.AreEqual(0, status, "CVPixelBufferCreate");
        Assert.AreNotEqual(0, CoreVideo.CVPixelBufferGetIOSurface(buffer), "the pixel buffer is backed by an IOSurface");
        return buffer;
    }

    private static void Write(nint buffer, int seed)
    {
        CoreVideo.CVPixelBufferLockBaseAddress(buffer, 0);
        try
        {
            byte* luma = (byte*)CoreVideo.CVPixelBufferGetBaseAddressOfPlane(buffer, 0);
            nint lumaStride = CoreVideo.CVPixelBufferGetBytesPerRowOfPlane(buffer, 0);
            byte* chroma = (byte*)CoreVideo.CVPixelBufferGetBaseAddressOfPlane(buffer, 1);
            nint chromaStride = CoreVideo.CVPixelBufferGetBytesPerRowOfPlane(buffer, 1);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    luma[y * lumaStride + x] = Sample(x, y, seed);
            for (int y = 0; y < (Height + 1) / 2; y++)
                for (int x = 0; x < (Width + 1) / 2 * 2; x++)
                    chroma[y * chromaStride + x] = Sample(x, y, seed + 5);
        }
        finally
        {
            CoreVideo.CVPixelBufferUnlockBaseAddress(buffer, 0);
        }
    }

    private static partial class CoreFoundation
    {
        private const string Library = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

        public static readonly void* TypeKeyCallBacks = (void*)NativeLibrary.GetExport(NativeLibrary.Load(Library), "kCFTypeDictionaryKeyCallBacks");
        public static readonly void* TypeValueCallBacks = (void*)NativeLibrary.GetExport(NativeLibrary.Load(Library), "kCFTypeDictionaryValueCallBacks");

        [LibraryImport(Library)]
        public static partial void CFRelease(nint cf);

        [LibraryImport(Library)]
        public static partial nint CFStringCreateWithCString(nint allocator, ReadOnlySpan<byte> value, uint encoding);

        [LibraryImport(Library)]
        public static partial nint CFDictionaryCreate(nint allocator, nint* keys, nint* values, nint count, void* keyCallBacks, void* valueCallBacks);
    }

    private static partial class CoreVideo
    {
        private const string Library = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo";

        [LibraryImport(Library)]
        public static partial int CVPixelBufferCreate(nint allocator, nint width, nint height, uint pixelFormat, nint attributes, out nint buffer);

        [LibraryImport(Library)]
        public static partial nint CVPixelBufferGetIOSurface(nint buffer);

        [LibraryImport(Library)]
        public static partial int CVPixelBufferLockBaseAddress(nint buffer, ulong flags);

        [LibraryImport(Library)]
        public static partial int CVPixelBufferUnlockBaseAddress(nint buffer, ulong flags);

        [LibraryImport(Library)]
        public static partial nint CVPixelBufferGetBaseAddressOfPlane(nint buffer, nint plane);

        [LibraryImport(Library)]
        public static partial nint CVPixelBufferGetBytesPerRowOfPlane(nint buffer, nint plane);
    }
}
