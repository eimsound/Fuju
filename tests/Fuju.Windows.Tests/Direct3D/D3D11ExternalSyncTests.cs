using Fuju.Graphics;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// How <see cref="D3D11Renderer"/> imports a surface shared from another device with a keyed mutex or a fence: waited for
/// and copied into a picture of its own, and the last picture kept when the mutex is not released in time. The producer is
/// a second device on the same adapter.
/// </summary>
[TestClass]
public sealed unsafe class D3D11ExternalSyncTests
{
    private const int Size = 16, Edge = 8;
    private static D3D11Context? s_producer;

    private static D3D11Context Producer => s_producer ??= D3D11Context.CreateWarp();

    [TestMethod]
    public void AKeyedMutexSurfaceIsCopiedWhileTheRendererHoldsTheMutex()
    {
        using D3D11Renderer renderer = OffscreenRenderer.Create(OffscreenRenderer.Warp);
        void* texture = CreateShared(D3D.D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX, out nint handle);
        void* mutex = Mutex(texture);
        try
        {
            Write(texture, mutex, 0, 1, Blue);
            var descriptor = new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, handle, Edge, Edge, sync: ExternalTextureSync.KeyedMutex(1, 0));
            TextureId id = renderer.ImportExternalTexture(descriptor);
            AssertCentre(renderer, id, 0, 0, 255, "imported");

            // The renderer released the mutex with key 0, as it was asked: the producer can take it again.
            Write(texture, mutex, 0, 1, Green);
            renderer.ReplaceExternalTexture(id, descriptor);
            AssertCentre(renderer, id, 0, 255, 0, "replaced");
            Assert.AreEqual(0, renderer.SyncTimeouts);
            renderer.DestroyTexture(id);
        }
        finally
        {
            Com.Release(mutex);
            Com.Release(texture);
        }
    }

    [TestMethod]
    public void AKeyedMutexThatIsNotReleasedInTimeKeepsTheLastPicture()
    {
        using D3D11Renderer renderer = OffscreenRenderer.Create(OffscreenRenderer.Warp);
        void* texture = CreateShared(D3D.D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX, out nint handle);
        void* mutex = Mutex(texture);
        try
        {
            Write(texture, mutex, 0, 1, Blue);
            var descriptor = new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, handle, Edge, Edge, sync: ExternalTextureSync.KeyedMutex(1, 0, 20));
            TextureId id = renderer.ImportExternalTexture(descriptor);
            // Reading the picture back finishes the import's copy: WARP may otherwise still be running it once the producer
            // writes past the mutex below, and copy the new contents.
            AssertCentre(renderer, id, 0, 0, 255, "once imported");

            // The producer holds the mutex while it writes: the renderer gives up after its timeout.
            Assert.AreEqual(0, ((IDXGIKeyedMutex*)mutex)->AcquireSync(0, 100));
            Fill(texture, Green);
            renderer.ReplaceExternalTexture(id, descriptor);
            Assert.AreEqual(1, renderer.SyncTimeouts);
            AssertCentre(renderer, id, 0, 0, 255, "while the producer holds the mutex");

            Assert.AreEqual(0, ((IDXGIKeyedMutex*)mutex)->ReleaseSync(1));
            renderer.ReplaceExternalTexture(id, descriptor);
            Assert.AreEqual(1, renderer.SyncTimeouts);
            AssertCentre(renderer, id, 0, 255, 0, "once it is released");
            renderer.DestroyTexture(id);
        }
        finally
        {
            Com.Release(mutex);
            Com.Release(texture);
        }
    }

    [TestMethod]
    public void AFenceIsWaitedOnAndSignalledAroundTheCopyOrIsNotSupported()
    {
        using D3D11Renderer renderer = OffscreenRenderer.Create(OffscreenRenderer.Warp);
        void* texture = CreateShared(D3D.D3D11_RESOURCE_MISC_SHARED, out nint handle);
        Guid deviceIid = Iids.ID3D11Device5, contextIid = Iids.ID3D11DeviceContext4, fenceIid = Iids.ID3D11Fence;
        void* device5 = null, context4 = null, fence = null;
        nint fenceHandle = 0;
        try
        {
            bool available = Com.QueryInterface(Producer.Device, &deviceIid, &device5) >= 0 && Com.QueryInterface(Producer.Context, &contextIid, &context4) >= 0;
            if (!available)
            {
                // A device without Direct3D 11.4 says so when the surface is imported.
                Assert.ThrowsExactly<NotSupportedException>(() => renderer.ImportExternalTexture(
                    new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, handle, Edge, Edge, sync: ExternalTextureSync.Fence(0x1234, 1))));
                return;
            }

            // ID3D11Device5::CreateFence (slot 67 + 1), then ID3D11Fence::CreateSharedHandle (slot 7).
            Assert.AreEqual(0, ((delegate* unmanaged[Stdcall]<void*, ulong, uint, Guid*, void**, int>)Com.Slot(device5, Slots.ID3D11Device5_OpenSharedFence + 1))(
                device5, 0, 2 /* D3D11_FENCE_FLAG_SHARED */, &fenceIid, &fence), "CreateFence");
            Assert.AreEqual(0, ((delegate* unmanaged[Stdcall]<void*, void*, uint, char*, nint*, int>)Com.Slot(fence, 7))(
                fence, null, 0x10000000 /* GENERIC_ALL */, null, &fenceHandle), "CreateSharedHandle");

            Fill(texture, Blue);
            Assert.AreEqual(0, ((ID3D11DeviceContext4*)context4)->Signal(fence, 1));
            ((ID3D11DeviceContext*)Producer.Context)->Flush();
            TextureId id = renderer.ImportExternalTexture(
                new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, handle, Edge, Edge, sync: ExternalTextureSync.Fence(fenceHandle, 1, 2)));
            AssertCentre(renderer, id, 0, 0, 255, "after the first value");
            AssertCompleted(fence, 2);

            Fill(texture, Green);
            Assert.AreEqual(0, ((ID3D11DeviceContext4*)context4)->Signal(fence, 3));
            ((ID3D11DeviceContext*)Producer.Context)->Flush();
            renderer.ReplaceExternalTexture(id,
                new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, handle, Edge, Edge, sync: ExternalTextureSync.Fence(fenceHandle, 3, 4)));
            AssertCentre(renderer, id, 0, 255, 0, "after the second value");
            AssertCompleted(fence, 4);
            renderer.DestroyTexture(id);
        }
        finally
        {
            if (fenceHandle != 0)
                Kernel32.CloseHandle(fenceHandle);
            Com.Release(fence);
            Com.Release(context4);
            Com.Release(device5);
            Com.Release(texture);
        }
    }

    private static readonly byte[] Blue = [255, 0, 0, 255], Green = [0, 255, 0, 255]; // B, G, R, A

    /// <summary>A shared BGRA texture on the producer's device, and its legacy shared handle.</summary>
    private static void* CreateShared(uint miscFlags, out nint handle)
    {
        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = Edge,
            Height = Edge,
            MipLevels = 1,
            ArraySize = 1,
            Format = D3D.DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_SHADER_RESOURCE,
            MiscFlags = miscFlags,
        };
        void* texture = null;
        Assert.AreEqual(0, Producer.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D(shared)");

        // IDXGIResource::GetSharedHandle, the ninth slot of its table.
        Guid resourceIid = new(0x035f3ab4, 0x482e, 0x4e50, 0xb4, 0x1f, 0x8a, 0x7f, 0x8b, 0xd8, 0x96, 0x0b);
        void* resource = null;
        Assert.AreEqual(0, Com.QueryInterface(texture, &resourceIid, &resource), "QueryInterface(IDXGIResource)");
        nint shared = 0;
        int hr = ((delegate* unmanaged[Stdcall]<void*, nint*, int>)Com.Slot(resource, 8))(resource, &shared);
        Com.Release(resource);
        Assert.AreEqual(0, hr, "GetSharedHandle");
        handle = shared;
        return texture;
    }

    private static void* Mutex(void* texture)
    {
        Guid iid = Iids.IDXGIKeyedMutex;
        void* mutex = null;
        Assert.AreEqual(0, Com.QueryInterface(texture, &iid, &mutex), "QueryInterface(IDXGIKeyedMutex)");
        return mutex;
    }

    /// <summary>Writes a colour under the mutex: acquired with one key, released with another.</summary>
    private static void Write(void* texture, void* mutex, ulong acquireKey, ulong releaseKey, byte[] bgra)
    {
        var keyed = (IDXGIKeyedMutex*)mutex;
        Assert.AreEqual(0, keyed->AcquireSync(acquireKey, 1000), "producer AcquireSync");
        Fill(texture, bgra);
        Assert.AreEqual(0, keyed->ReleaseSync(releaseKey), "producer ReleaseSync");
        Producer.Context->Flush();
    }

    private static void Fill(void* texture, byte[] bgra)
    {
        byte[] pixels = new byte[Edge * Edge * 4];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = bgra[i % 4];
        fixed (byte* data = pixels)
            Producer.Context->UpdateSubresource(texture, 0, null, data, Edge * 4, 0);
        Producer.Context->Flush();
    }

    /// <summary>Waits for the fence to reach a value, as the producer's device sees it.</summary>
    private static void AssertCompleted(void* fence, ulong value)
    {
        var getCompletedValue = (delegate* unmanaged[Stdcall]<void*, ulong>)Com.Slot(fence, 8);
        long deadline = Environment.TickCount64 + 5000;
        while (getCompletedValue(fence) < value && Environment.TickCount64 < deadline)
            Thread.Yield();
        Assert.IsGreaterThanOrEqualTo(value, getCompletedValue(fence), "the renderer signalled the fence");
    }

    private static void AssertCentre(D3D11Renderer renderer, TextureId texture, int red, int green, int blue, string what)
    {
        var scene = new Scene();
        scene.Add(new PolySprite
        {
            Texture = texture, Bounds = new Rect(4, 4, Edge, Edge), Source = new Rect(0, 0, Edge, Edge),
            Tint = Color.White, Nearest = 1, Alpha = TextureAlpha.Opaque,
        });
        scene.Finish();
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Rgb(12, 12, 40), pixels);
        int at = (Size / 2 * Size + Size / 2) * 4;
        Assert.IsTrue(
            Math.Abs(pixels[at] - red) <= 2 && Math.Abs(pixels[at + 1] - green) <= 2 && Math.Abs(pixels[at + 2] - blue) <= 2,
            $"{what}: the centre is ({pixels[at]}, {pixels[at + 1]}, {pixels[at + 2]}), expected ({red}, {green}, {blue})");
    }
}
