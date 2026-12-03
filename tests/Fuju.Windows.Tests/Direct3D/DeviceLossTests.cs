using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Tests.Win32;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// Recovery from a lost device: every renderer of the device moves to a new one and recreates what it owns, the swap
/// chain and every texture (same identifiers, sizes and mipmaps, but undefined contents: no copy is kept), and reports
/// it through <see cref="D3D11Renderer.ContentsLost"/>, where its owner writes the textures again. The window-level
/// path (the core rewriting its atlases on <c>IWindowEvents.OnRendererReset</c>) is in RendererResetTests.
/// </summary>
/// <remarks>
/// A real device removal cannot be caused without disturbing the machine: <c>dxcap -forcetdr</c> (not installed
/// here) resets the GPU for every program, the user's included. The loss is therefore simulated with
/// <see cref="D3D11Context.SimulateDeviceRemoval"/>: the next device call of the context's renderers is treated as
/// having returned <c>DXGI_ERROR_DEVICE_REMOVED</c>. Everything after that is real: a new device is created and
/// the renderers rebuild on it.
/// </remarks>
[TestClass]
public sealed class DeviceLossTests
{
    private static readonly Color Clear = new(0.1f, 0.1f, 0.12f, 1);

    private static Scene SceneWith(TextureId mask)
    {
        Scene scene = new();
        scene.Add(Prim.Quad(4, 4, 24, 24, new Color(0.9f, 0.2f, 0.1f, 1)));
        scene.Add(Prim.Sprite(mask, new Rect(40, 8, 16, 16), new Rect(0, 0, 16, 16), new Color(1, 1, 1, 1)));
        scene.Finish();
        return scene;
    }

    private static TextureId Mask(D3D11Renderer renderer)
    {
        TextureId mask = renderer.CreateTexture(new PixelSize(16, 16), TextureFormat.Alpha8);
        WriteMask(renderer, mask);
        return mask;
    }

    /// <summary>What an owner of the mask writes, at first and again after a reset.</summary>
    private static void WriteMask(D3D11Renderer renderer, TextureId mask)
    {
        byte[] pixels = new byte[16 * 16];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)(i % 16 * 16);
        renderer.UpdateTexture(mask, 0, 0, 16, 16, pixels);
        renderer.UpdateTexture(mask, 2, 2, 4, 4, new byte[16] { 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255 });
    }

    private static byte[] Render(D3D11Renderer renderer, Scene scene)
    {
        byte[] pixels = new byte[64 * 32 * 4];
        renderer.RenderToPixels(scene, new PixelSize(64, 32), Clear, pixels);
        return pixels;
    }

    [TestMethod]
    public void LayersBlursMipmapsAndTheNewPrimitivesComeBackOnANewDevice()
    {
        D3D11Context context = D3D11Context.CreateWarp();
        using D3D11Renderer renderer = D3D11Renderer.CreateOffscreen(context);

        // A mipmapped image drawn at an eighth of its size samples its smaller levels, which must be generated
        // again on the new device.
        const int size = 64;
        TextureId image = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Rgba8Premultiplied, mipmapped: true);
        byte[] stripes = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
        {
            byte v = (byte)(i % 2 == 0 ? 255 : 0);
            stripes[i * 4] = stripes[i * 4 + 1] = stripes[i * 4 + 2] = v;
            stripes[i * 4 + 3] = 255;
        }
        renderer.UpdateTexture(image, 0, 0, size, size, stripes);
        int resets = 0;
        renderer.ContentsLost = () =>
        {
            resets++;
            renderer.UpdateTexture(image, 0, 0, size, size, stripes); // As the core writes its images again.
        };

        Scene scene = new();
        scene.Add(Prim.Quad(0, 0, 64, 32, new Color(1, 1, 1, 1)));
        for (int x = 0; x < 64; x += 4)
            scene.Add(Prim.Quad(x, 0, 2, 32, new Color(0.1f, 0.2f, 0.9f, 1)));
        scene.Add(new ShadowPrimitive { Bounds = new Rect(4, 4, 16, 10), ShapeBounds = new Rect(4, 6, 16, 10), Sigma = 2, Color = new Color(0, 0, 0, 0.5f) });
        scene.Add(new Underline { Wavy = 1, Bounds = new Rect(4, 20, 20, 6), Color = new Color(0, 0, 0, 1), Thickness = 1, Amplitude = 1, Wavelength = 6 });
        scene.Add(new PolySprite { Texture = image, Bounds = new Rect(28, 4, 8, 8), Source = new Rect(0, 0, size, size), Tint = new Color(1, 1, 1, 1) });
        scene.PushLayer(new LayerOptions { Opacity = 0.6f });
        scene.Add(Prim.Quad(40, 2, 20, 12, new Color(1, 0, 0, 1)));
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 3, HasShape = true, Shape = new ClipRect { Bounds = new Rect(38, 16, 24, 14), CornerRadii = new CornerRadii(4) } });
        scene.PopLayer();
        scene.PopLayer();
        scene.Finish();

        byte[] before = Render(renderer, scene);
        int pooled = renderer.PooledTargetCount;
        Assert.IsTrue(pooled > 0, "layers and the blur use pooled targets");

        long bytes = renderer.TextureBytes;
        context.SimulateDeviceRemoval();
        byte[] after = Render(renderer, scene);
        Assert.AreEqual(1, renderer.DeviceRecoveries);
        Assert.AreEqual(1, resets, "the loss is reported once");
        Assert.AreNotSame(context, renderer.Context);
        CollectionAssert.AreEqual(before, after, "the same pixels from the new device, mipmaps derived again from the rewritten image");
        Assert.AreEqual(bytes, renderer.TextureBytes, "the same textures");
        Assert.AreEqual(pooled, renderer.PooledTargetCount, "the pool was rebuilt on the new device");
        renderer.DestroyTexture(image);
    }

    [TestMethod]
    public void OffscreenRenderersRecreateTheirTexturesWithTheirContentsOnANewDevice()
    {
        D3D11Context context = D3D11Context.CreateWarp();
        using D3D11Renderer first = D3D11Renderer.CreateOffscreen(context);
        using D3D11Renderer second = D3D11Renderer.CreateOffscreen(context);
        TextureId mask = Mask(first);
        TextureId otherMask = Mask(second);
        first.ContentsLost = () => WriteMask(first, mask);
        second.ContentsLost = () => WriteMask(second, otherMask);
        Scene scene = SceneWith(mask);
        Scene otherScene = SceneWith(otherMask);
        byte[] before = Render(first, scene);
        byte[] otherBefore = Render(second, otherScene);

        context.SimulateDeviceRemoval();
        byte[] after = Render(first, scene);
        Assert.IsTrue(context.IsReplaced, "the context was replaced");
        D3D11Context replacement = context.Latest;
        Assert.AreEqual(1, replacement.Generation);
        Assert.AreEqual(1, first.DeviceRecoveries);
        Assert.AreSame(replacement, first.Context);
        CollectionAssert.AreEqual(before, after, "the same pixels from the new device, the textures written again");

        // The other renderer moves when it is next used, and its texture still renders.
        Assert.AreEqual(0, second.DeviceRecoveries);
        Assert.IsFalse(context.IsReleased, "the old device stays while a renderer still uses it");
        byte[] otherAfter = Render(second, otherScene);
        Assert.AreSame(replacement, second.Context);
        CollectionAssert.AreEqual(otherBefore, otherAfter);
        Assert.IsTrue(context.IsReleased, "and goes with the last one");

        // Texture identifiers stay valid: they can be updated and destroyed, and new ones are made on the new device.
        first.UpdateTexture(mask, 0, 0, 16, 1, new byte[16]);
        first.DestroyTexture(mask);
        TextureId fresh = first.CreateTexture(new PixelSize(4, 4), TextureFormat.Rgba8);
        first.DestroyTexture(fresh);
        second.DestroyTexture(otherMask);
    }

    [TestMethod]
    public void ALossFoundWhileCreatingATextureIsRecoveredToo()
    {
        D3D11Context context = D3D11Context.CreateWarp();
        using D3D11Renderer renderer = D3D11Renderer.CreateOffscreen(context);
        TextureId kept = Mask(renderer);
        renderer.ContentsLost = () => WriteMask(renderer, kept);
        byte[] before = Render(renderer, SceneWith(kept));
        context.SimulateDeviceRemoval();
        TextureId created = renderer.CreateTexture(new PixelSize(8, 8), TextureFormat.Alpha8);
        Assert.AreEqual(1, renderer.DeviceRecoveries);
        Assert.AreNotEqual(kept, created);
        CollectionAssert.AreEqual(before, Render(renderer, SceneWith(kept)));
    }

    [TestMethod]
    public void AWindowRendererRecreatesItsSwapChainReportsTheResetAndPresentsAgain()
    {
        InteractiveSession.Require();
        int framesAfterLoss = 0, recoveries = 0, generation = -1, resets = 0;
        bool swapChainReplaced = false, contextShared = false;
        PixelSize surfaceAfter = default, expected = default;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Recorder events = new();
            Scene scene = new();
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, events);
                D3D11Renderer renderer = (D3D11Renderer)window.Renderer;
                TextureId mask = Mask(renderer);
                events.RendererReset = () =>
                {
                    resets++;
                    WriteMask(renderer, mask);
                };
                Scene drawn = SceneWith(mask);
                renderer.Render(drawn, Clear);
                int swapChains = renderer.SwapChainsCreated;
                D3D11Context before = renderer.Context;
                before.SimulateDeviceRemoval();
                renderer.Render(drawn, Clear); // Fails on the old device, moves to a new one and drops the frame.
                // Counted rather than compared by address: the new swap chain may reuse the released one's memory.
                unsafe
                {
                    swapChainReplaced = (nint)renderer.SwapChain != 0 && renderer.SwapChainsCreated == swapChains + 1;
                }
                recoveries = renderer.DeviceRecoveries;
                generation = renderer.Context.Generation;
                contextShared = ReferenceEquals(renderer.Context, D3D11Context.Shared);
                NativeWindows.SetClientSize(window.NativeWindow, window.PixelSize.Width + 10, window.PixelSize.Height + 6);
                surfaceAfter = renderer.Size;
                expected = window.PixelSize;
                events.Frame = _ =>
                {
                    renderer.Render(drawn, Clear);
                    if (++framesAfterLoss < 5)
                        window.RequestFrame();
                    else
                        window.Close();
                };
                window.RequestFrame();
            });
            window!.Dispose();
        });

        Assert.IsTrue(swapChainReplaced, "a new swap chain");
        Assert.AreEqual(1, recoveries);
        Assert.AreEqual(1, resets, "the window reported the reset");
        Assert.IsTrue(generation >= 1);
        Assert.IsTrue(contextShared, "the new context is the shared one now");
        Assert.AreEqual(expected, surfaceAfter, "the new swap chain resizes");
        Assert.AreEqual(5, framesAfterLoss, "frames go on after the loss");
    }

    [TestMethod]
    public void ATransparentWindowRendererRecreatesItsCompositionSurfaceReportsTheResetAndPresentsAgain()
    {
        InteractiveSession.Require();
        int framesAfterLoss = 0, recoveries = 0, resets = 0;
        bool swapChainReplaced = false, contextShared = false;
        PixelSize surfaceAfter = default;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Win32Window? owner = null;
            Win32Window? popup = null;
            Recorder ownerEvents = new();
            Recorder popupEvents = new();
            Loop.Run(platform, () =>
            {
                owner = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, ownerEvents);
                popup = (Win32Window)owner.CreatePopup(new PopupRequest(new Rect(10, 20, 40, 20), new Size(120, 80)), popupEvents)!;
                D3D11Renderer renderer = (D3D11Renderer)popup.Renderer;
                TextureId mask = Mask(renderer);
                popupEvents.RendererReset = () =>
                {
                    resets++;
                    WriteMask(renderer, mask);
                };
                Scene drawn = SceneWith(mask);
                renderer.Render(drawn, new Color(0.1f, 0.1f, 0.12f, 0.5f));
                int swapChains = renderer.SwapChainsCreated;
                D3D11Context before = renderer.Context;
                before.SimulateDeviceRemoval();
                renderer.Render(drawn, new Color(0.1f, 0.1f, 0.12f, 0.5f));
                unsafe
                {
                    swapChainReplaced = (nint)renderer.SwapChain != 0 && renderer.SwapChainsCreated == swapChains + 1;
                }
                recoveries = renderer.DeviceRecoveries;
                contextShared = ReferenceEquals(renderer.Context, D3D11Context.Shared);
                surfaceAfter = renderer.Size;
                popupEvents.Frame = _ =>
                {
                    renderer.Render(drawn, new Color(0.1f, 0.1f, 0.12f, 0.5f));
                    if (++framesAfterLoss < 5)
                        popup.RequestFrame();
                    else
                        owner.Close();
                };
                popup.RequestFrame();
            });
            owner!.Dispose();
        });

        Assert.IsTrue(swapChainReplaced, "a new composition swap chain");
        Assert.AreEqual(1, recoveries);
        Assert.AreEqual(1, resets, "the transparent popup reported the reset");
        Assert.IsTrue(contextShared);
        Assert.IsGreaterThan(0, surfaceAfter.Width);
        Assert.AreEqual(5, framesAfterLoss);
    }
}
