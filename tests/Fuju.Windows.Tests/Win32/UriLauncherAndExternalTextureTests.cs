using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>URI launching contract and Direct3D 11 shared-handle external texture import/replace/validation on WARP.</summary>
[TestClass]
public sealed unsafe class UriLauncherAndExternalTextureTests
{
    private static readonly Guid IidIdxgiResource = new(0x035f3ab4, 0x482e, 0x4e50, 0xb4, 0x1f, 0x8a, 0x7f, 0x8b, 0xd8, 0x96, 0x0b);
    private const uint ResourceMiscShared = 0x2;
    private const int IdxgiResourceGetSharedHandle = 8;

    [TestMethod]
    public void PlatformSupportsOpeningUrisAndUnregisteredSchemeReturnsFalseWithoutThrowing()
    {
        bool canOpen = false;
        bool openedSlashes = true;
        bool openedOpaque = true;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            canOpen = platform.CanOpenUris;
            openedSlashes = platform.OpenUriAsync(new Uri("fuju-unregistered-test-scheme://invalid"), owner: null).GetAwaiter().GetResult();
            openedOpaque = platform.OpenUriAsync(new Uri("fuju-unregistered-test-scheme:nothing"), owner: null).GetAwaiter().GetResult();
        });

        Assert.IsTrue(canOpen);
        Assert.IsTrue(Win32UriLauncher.HasProtocolHandler("https"));
        Assert.IsFalse(Win32UriLauncher.HasProtocolHandler("fuju-unregistered-test-scheme"));
        Assert.IsFalse(openedSlashes);
        Assert.IsFalse(openedOpaque);
    }

    [TestMethod]
    public void ExternalTextureImportsDrawsReplacesAndValidatesOnWarp()
    {
        D3D11Context context = D3D11Context.CreateWarp();
        using D3D11Renderer renderer = D3D11Renderer.CreateOffscreen(context);

        Assert.IsTrue(renderer.SupportsExternalTexture(ExternalTextureKind.D3D11SharedHandle));
        Assert.IsTrue(renderer.SupportsExternalTexture(ExternalTextureKind.D3D11SharedNtHandle));
        Assert.IsFalse(renderer.SupportsExternalTexture(ExternalTextureKind.IOSurface));

        const int size = 4;
        (nint texA, nint handleA) = CreateSharedBgraTexture(context, size, size, b: 40, g: 80, r: 220, a: 255);
        (nint texB, nint handleB) = CreateSharedBgraTexture(context, size, size, b: 220, g: 140, r: 30, a: 255);
        try
        {
            var descA = new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, handleA, size, size, ExternalTexturePixelFormat.Bgra8Unorm);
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
            Assert.AreEqual(220, pixels[0], 1, "first shared handle R");
            Assert.AreEqual(80, pixels[1], 1, "first shared handle G");
            Assert.AreEqual(40, pixels[2], 1, "first shared handle B");
            Assert.AreEqual(255, pixels[3], 1, "first shared handle A");

            var descB = new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, handleB, size, size, ExternalTexturePixelFormat.Bgra8Unorm);
            renderer.ReplaceExternalTexture(external, in descB);
            renderer.RenderToPixels(scene, new PixelSize(size, size), new Color(0, 0, 0, 1), pixels);
            Assert.AreEqual(30, pixels[0], 1, "replaced shared handle R");
            Assert.AreEqual(140, pixels[1], 1, "replaced shared handle G");
            Assert.AreEqual(220, pixels[2], 1, "replaced shared handle B");
            Assert.AreEqual(255, pixels[3], 1, "replaced shared handle A");

            // External textures cannot be updated via UpdateTexture, and non-external textures cannot be replaced.
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                renderer.UpdateTexture(external, 0, 0, size, size, new byte[size * size * 4]));

            TextureId regular = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Rgba8Premultiplied);
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                renderer.ReplaceExternalTexture(regular, in descB));
            renderer.DestroyTexture(regular);

            // Unsupported kind and invalid descriptor throw cleanly.
            var unsupported = new ExternalTextureDescriptor(ExternalTextureKind.IOSurface, handleA, size, size, ExternalTexturePixelFormat.Bgra8Unorm);
            Assert.ThrowsExactly<NotSupportedException>(() => renderer.ImportExternalTexture(in unsupported));
            var zeroHandle = new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, 0, size, size, ExternalTexturePixelFormat.Bgra8Unorm);
            Assert.ThrowsExactly<ArgumentException>(() => renderer.ImportExternalTexture(in zeroHandle));

            renderer.DestroyTexture(external);
        }
        finally
        {
            Com.Release((void*)texB);
            Com.Release((void*)texA);
        }
    }

    private static (nint Texture, nint SharedHandle) CreateSharedBgraTexture(D3D11Context context, int width, int height, byte b, byte g, byte r, byte a)
    {
        byte[] texels = new byte[width * height * 4];
        for (int i = 0; i < texels.Length; i += 4)
        {
            texels[i] = b;
            texels[i + 1] = g;
            texels[i + 2] = r;
            texels[i + 3] = a;
        }

        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = D3D.DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_SHADER_RESOURCE,
            CPUAccessFlags = 0,
            MiscFlags = ResourceMiscShared,
        };

        void* nativeTexture = null;
        fixed (byte* data = texels)
        {
            D3D11_SUBRESOURCE_DATA init = new() { SysMem = data, SysMemPitch = (uint)(width * 4), SysMemSlicePitch = 0 };
            Com.Check(context.Device->CreateTexture2D(&desc, &init, &nativeTexture), "CreateTexture2D(shared)");
        }
        context.Context->Flush();

        void* dxgiResource = null;
        Guid iid = IidIdxgiResource;
        Com.Check(Com.QueryInterface(nativeTexture, &iid, &dxgiResource), "QueryInterface(IDXGIResource)");
        try
        {
            nint sharedHandle = 0;
            int hr = ((delegate* unmanaged[Stdcall]<void*, nint*, int>)Com.Slot(dxgiResource, IdxgiResourceGetSharedHandle))(dxgiResource, &sharedHandle);
            Com.Check(hr, "IDXGIResource::GetSharedHandle");
            return ((nint)nativeTexture, sharedHandle);
        }
        finally
        {
            Com.Release(dxgiResource);
        }
    }
}
