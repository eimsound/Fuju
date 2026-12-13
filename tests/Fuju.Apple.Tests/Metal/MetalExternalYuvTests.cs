using System.Runtime.InteropServices;
using Fuju.Apple.Metal;
using Fuju.Graphics;
using Fuju.Testing;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// How <see cref="MetalRenderer"/> imports the biplanar <c>IOSurface</c> of a camera or a decoder (NV12): converted when it
/// is imported, replaced or written, to what <see cref="SoftwareRenderer"/> draws from the same samples written to a video texture.
/// </summary>
[TestClass]
public sealed unsafe partial class MetalExternalYuvTests
{
    private const int Size = 32;

    // Odd in both directions, so that the last chroma column and row stand for one pixel.
    private const int Width = 13, Height = 9;

    [TestMethod]
    public void AnNv12SurfaceIsConvertedWhenImportedReplacedOrWrittenAndAYuy2OneIsRefused()
    {
        using var renderer = MetalRenderer.CreateOffscreen();
        using var reference = new SoftwareRenderer();
        nint a = NewSurface(), b = NewSurface(), c = NewSurface();
        try
        {
            var bt601 = new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited);
            var bt709 = new VideoColorimetry(VideoColorMatrix.Bt709, VideoColorRange.Full);
            Write(a, 1);
            Write(b, 2);
            Write(c, 3);

            TextureId texture = renderer.ImportExternalTexture(Describe(a, bt601));
            Check(renderer, reference, texture, a, bt601, "imported");

            // Written in place and replaced by the same surface: it is converted again.
            Write(a, 4);
            renderer.ReplaceExternalTexture(texture, Describe(a, bt601));
            Check(renderer, reference, texture, a, bt601, "written");

            // A pool of three: each is opened once, and found again after.
            foreach (nint surface in new[] { b, c, a, b, c, a })
            {
                renderer.ReplaceExternalTexture(texture, Describe(surface, bt601));
                Check(renderer, reference, texture, surface, bt601, "replaced from the pool");
            }

            // The colorimetry is the descriptor's.
            renderer.ReplaceExternalTexture(texture, Describe(a, bt709));
            Check(renderer, reference, texture, a, bt709, "converted by another matrix");

            // Metal imports planes: a packed surface is not one.
            Assert.ThrowsExactly<NotSupportedException>(() =>
                renderer.ImportExternalTexture(new ExternalTextureDescriptor(ExternalTextureKind.IOSurface, a, Width, Height, ExternalTexturePixelFormat.Yuy2)));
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

    private static void Check(MetalRenderer renderer, SoftwareRenderer reference, TextureId texture, nint pixelBuffer, VideoColorimetry colorimetry, string what)
    {
        byte[] luma = new byte[Width * Height];
        byte[] chroma = new byte[(Width + 1) / 2 * 2 * ((Height + 1) / 2)];
        Read(pixelBuffer, luma, chroma);
        TextureId expected = reference.CreateVideoTexture(new PixelSize(Width, Height), VideoPixelFormat.Nv12);
        reference.UpdateVideoTexture(expected, luma, Width, chroma, (Width + 1) / 2 * 2, colorimetry);
        byte[] want = Render(reference, expected), got = Render(renderer, texture);
        reference.DestroyTexture(expected);
        for (int i = 0; i < want.Length; i++)
        {
            if (Math.Abs(want[i] - got[i]) > 3)
                Assert.Fail($"{what}: pixel ({i / 4 % Size}, {i / 4 / Size}) channel {i % 4} is {got[i]}, the software conversion gives {want[i]}");
        }
    }

    private static byte[] Render(IRenderer renderer, TextureId texture)
    {
        var scene = new Scene();
        scene.Add(new PolySprite
        {
            Texture = texture, Bounds = new Rect(3, 2, Width, Height), Source = new Rect(0, 0, Width, Height),
            Tint = Color.White, Nearest = 1, Alpha = TextureAlpha.Opaque,
        });
        scene.Finish();
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Rgb(12, 12, 40), pixels);
        return pixels;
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

    private static void Read(nint buffer, byte[] luma, byte[] chroma)
    {
        CoreVideo.CVPixelBufferLockBaseAddress(buffer, 1);
        try
        {
            byte* lumaPlane = (byte*)CoreVideo.CVPixelBufferGetBaseAddressOfPlane(buffer, 0);
            nint lumaStride = CoreVideo.CVPixelBufferGetBytesPerRowOfPlane(buffer, 0);
            byte* chromaPlane = (byte*)CoreVideo.CVPixelBufferGetBaseAddressOfPlane(buffer, 1);
            nint chromaStride = CoreVideo.CVPixelBufferGetBytesPerRowOfPlane(buffer, 1);
            int chromaRow = (Width + 1) / 2 * 2;
            for (int y = 0; y < Height; y++)
                new ReadOnlySpan<byte>(lumaPlane + y * lumaStride, Width).CopyTo(luma.AsSpan(y * Width));
            for (int y = 0; y < (Height + 1) / 2; y++)
                new ReadOnlySpan<byte>(chromaPlane + y * chromaStride, chromaRow).CopyTo(chroma.AsSpan(y * chromaRow));
        }
        finally
        {
            CoreVideo.CVPixelBufferUnlockBaseAddress(buffer, 1);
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
