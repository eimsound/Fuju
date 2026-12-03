using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.Metal;
using Fuju.Graphics;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// <see cref="MTLScissorRect"/> ABI size and <see cref="MetalRenderer"/> external <c>IOSurface</c> import,
/// replacement, draw/readback, and argument validation.
/// </summary>
[TestClass]
public sealed unsafe partial class ExternalTextureTests
{
    private const string IOSurfaceFramework = "/System/Library/Frameworks/IOSurface.framework/IOSurface";
    private const nint CfNumberSInt32Type = 3;
    private const uint FourCcBgra = 0x42475241u;

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void* CFDictionaryCreate(void* allocator, void** keys, void** values, nint count, void* keyCallBacks, void* valueCallBacks);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void* CFNumberCreate(void* allocator, nint type, void* value);

    [TestMethod]
    public void ScissorRectSizeMatchesMetalHeader() => Assert.AreEqual(32, sizeof(MTLScissorRect));

    [TestMethod]
    public void ExternalTextureImportsDrawsReplacesAndValidatesOnOffscreenMetal()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
        Assert.IsTrue(renderer.SupportsExternalTexture(ExternalTextureKind.IOSurface));
        Assert.IsFalse(renderer.SupportsExternalTexture(ExternalTextureKind.D3D11SharedHandle));
        Assert.IsFalse(renderer.SupportsExternalTexture(ExternalTextureKind.D3D11SharedNtHandle));

        const int size = 4;
        void* surfaceA = CreateSolidBgraSurface(size, size, b: 40, g: 80, r: 220, a: 255);
        void* surfaceB = CreateSolidBgraSurface(size, size, b: 220, g: 140, r: 30, a: 255);
        try
        {
            var descA = new ExternalTextureDescriptor(ExternalTextureKind.IOSurface, (nint)surfaceA, size, size, ExternalTexturePixelFormat.Bgra8Unorm);
            TextureId external = renderer.ImportExternalTexture(in descA);

            byte[] pixels = new byte[size * size * 4];
            Scene scene = new();
            scene.Add(new PolySprite
            {
                Texture = external,
                Bounds = new Rect(0, 0, size, size),
                Source = new Rect(0, 0, size, size),
                Tint = new Color(1, 1, 1, 1),
            });
            scene.Finish();

            renderer.RenderToPixels(scene, new PixelSize(size, size), new Color(0, 0, 0, 1), pixels);
            Assert.AreEqual(220, pixels[0], 1, "first IOSurface R");
            Assert.AreEqual(80, pixels[1], 1, "first IOSurface G");
            Assert.AreEqual(40, pixels[2], 1, "first IOSurface B");
            Assert.AreEqual(255, pixels[3], 1, "first IOSurface A");

            var descB = new ExternalTextureDescriptor(ExternalTextureKind.IOSurface, (nint)surfaceB, size, size, ExternalTexturePixelFormat.Bgra8Unorm);
            renderer.ReplaceExternalTexture(external, in descB);
            renderer.RenderToPixels(scene, new PixelSize(size, size), new Color(0, 0, 0, 1), pixels);
            Assert.AreEqual(30, pixels[0], 1, "replaced IOSurface R");
            Assert.AreEqual(140, pixels[1], 1, "replaced IOSurface G");
            Assert.AreEqual(220, pixels[2], 1, "replaced IOSurface B");
            Assert.AreEqual(255, pixels[3], 1, "replaced IOSurface A");

            Assert.ThrowsExactly<InvalidOperationException>(() =>
                renderer.UpdateTexture(external, 0, 0, size, size, new byte[size * size * 4]));

            TextureId regular = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Rgba8Premultiplied);
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                renderer.ReplaceExternalTexture(regular, in descB));
            renderer.DestroyTexture(regular);

            var unsupported = new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, (nint)surfaceA, size, size, ExternalTexturePixelFormat.Bgra8Unorm);
            Assert.ThrowsExactly<NotSupportedException>(() => renderer.ImportExternalTexture(in unsupported));
            var zeroHandle = new ExternalTextureDescriptor(ExternalTextureKind.IOSurface, 0, size, size, ExternalTexturePixelFormat.Bgra8Unorm);
            Assert.ThrowsExactly<ArgumentException>(() => renderer.ImportExternalTexture(in zeroHandle));

            renderer.DestroyTexture(external);
        }
        finally
        {
            if (surfaceB != null)
                CoreFoundation.CFRelease(surfaceB);
            if (surfaceA != null)
                CoreFoundation.CFRelease(surfaceA);
        }
    }

    private static void* CreateSolidBgraSurface(int width, int height, byte b, byte g, byte r, byte a)
    {
        nint iosurfaceLib = NativeLibrary.Load(IOSurfaceFramework);
        nint cfLib = NativeLibrary.Load(Libraries.CoreFoundation);

        void* keyWidth = *(void**)NativeLibrary.GetExport(iosurfaceLib, "kIOSurfaceWidth");
        void* keyHeight = *(void**)NativeLibrary.GetExport(iosurfaceLib, "kIOSurfaceHeight");
        void* keyBpe = *(void**)NativeLibrary.GetExport(iosurfaceLib, "kIOSurfaceBytesPerElement");
        void* keyBpr = *(void**)NativeLibrary.GetExport(iosurfaceLib, "kIOSurfaceBytesPerRow");
        void* keyFormat = *(void**)NativeLibrary.GetExport(iosurfaceLib, "kIOSurfacePixelFormat");
        void* keyCallbacks = NativeLibrary.GetExport(cfLib, "kCFTypeDictionaryKeyCallBacks").ToPointer();
        void* valueCallbacks = NativeLibrary.GetExport(cfLib, "kCFTypeDictionaryValueCallBacks").ToPointer();

        int bytesPerElement = 4;
        int bytesPerRow = width * 4;
        int format = unchecked((int)FourCcBgra);
        void* numWidth = CFNumberCreate(null, CfNumberSInt32Type, &width);
        void* numHeight = CFNumberCreate(null, CfNumberSInt32Type, &height);
        void* numBpe = CFNumberCreate(null, CfNumberSInt32Type, &bytesPerElement);
        void* numBpr = CFNumberCreate(null, CfNumberSInt32Type, &bytesPerRow);
        void* numFormat = CFNumberCreate(null, CfNumberSInt32Type, &format);

        void** keys = stackalloc void*[5] { keyWidth, keyHeight, keyBpe, keyBpr, keyFormat };
        void** values = stackalloc void*[5] { numWidth, numHeight, numBpe, numBpr, numFormat };
        void* dict = CFDictionaryCreate(null, keys, values, 5, keyCallbacks, valueCallbacks);

        var ioSurfaceCreate = (delegate* unmanaged[Cdecl]<void*, void*>)NativeLibrary.GetExport(iosurfaceLib, "IOSurfaceCreate");
        var ioSurfaceLock = (delegate* unmanaged[Cdecl]<void*, uint, uint*, int>)NativeLibrary.GetExport(iosurfaceLib, "IOSurfaceLock");
        var ioSurfaceUnlock = (delegate* unmanaged[Cdecl]<void*, uint, uint*, int>)NativeLibrary.GetExport(iosurfaceLib, "IOSurfaceUnlock");
        var ioSurfaceGetBaseAddress = (delegate* unmanaged[Cdecl]<void*, byte*>)NativeLibrary.GetExport(iosurfaceLib, "IOSurfaceGetBaseAddress");

        void* surface = ioSurfaceCreate(dict);
        CoreFoundation.CFRelease(dict);
        CoreFoundation.CFRelease(numWidth);
        CoreFoundation.CFRelease(numHeight);
        CoreFoundation.CFRelease(numBpe);
        CoreFoundation.CFRelease(numBpr);
        CoreFoundation.CFRelease(numFormat);

        Assert.IsTrue(surface != null, "IOSurfaceCreate failed");
        Assert.AreEqual(0, ioSurfaceLock(surface, 0, null));
        try
        {
            byte* dst = ioSurfaceGetBaseAddress(surface);
            Assert.IsTrue(dst != null);
            for (int y = 0; y < height; y++)
            {
                byte* row = dst + y * bytesPerRow;
                for (int x = 0; x < width; x++)
                {
                    int o = x * 4;
                    row[o] = b;
                    row[o + 1] = g;
                    row[o + 2] = r;
                    row[o + 3] = a;
                }
            }
        }
        finally
        {
            ioSurfaceUnlock(surface, 0, null);
        }

        return surface;
    }
}
