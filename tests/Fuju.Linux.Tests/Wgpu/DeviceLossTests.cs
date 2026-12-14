using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// Recovery from a lost device on wgpu: the context makes a new device, each renderer moves to it with its textures
/// recreated empty under their identifiers and reports it (<c>ContentsLost</c>, which a window turns into
/// <c>IWindowEvents.OnRendererReset</c>) once, so that their owners write them again, and goes on drawing. A real
/// device loss cannot be caused by a test; <see cref="WgpuContext.SimulateLoss"/> marks the device lost as wgpu's
/// callback does, and everything after that (a new adapter and device, every object made again) is real.
/// </summary>
[TestClass]
public sealed class DeviceLossTests
{
    [TestMethod]
    [DataRow((int)WgpuBackend.Vulkan)]
    [DataRow((int)WgpuBackend.Gl)]
    public void ARendererMovesToANewDeviceAndItsTexturesAreWrittenAgain(int backendValue)
    {
        WgpuContext context = WgpuContext.CreateHeadless((WgpuBackend)backendValue);
        using WgpuRenderer renderer = WgpuRenderer.CreateOffscreen(context);
        TextureId mask = renderer.CreateTexture(new PixelSize(16, 16), TextureFormat.Alpha8);
        byte[] coverage = new byte[16 * 16];
        for (int i = 0; i < coverage.Length; i++)
            coverage[i] = (byte)(i % 16 * 16);
        const int size = 64;
        TextureId image = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Rgba8Premultiplied, mipmapped: true);
        byte[] stripes = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
        {
            byte v = (byte)(i % 2 == 0 ? 255 : 0);
            stripes[i * 4] = stripes[i * 4 + 1] = stripes[i * 4 + 2] = v;
            stripes[i * 4 + 3] = 255;
        }

        void Write()
        {
            renderer.UpdateTexture(mask, 0, 0, 16, 16, coverage);
            renderer.UpdateTexture(image, 0, 0, size, size, stripes);
        }

        Write();
        int resets = 0;
        renderer.ContentsLost = () =>
        {
            resets++;
            Write(); // As the core writes its atlases again.
        };

        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 64, 32), Background = new Color(1, 1, 1, 1) });
        scene.Add(new MonoSprite { Texture = mask, Bounds = new Rect(4, 4, 16, 16), Source = new Rect(0, 0, 16, 16), Color = new Color(0, 0, 0, 1) });
        scene.Add(new PolySprite { Texture = image, Bounds = new Rect(28, 4, 8, 8), Source = new Rect(0, 0, size, size), Tint = new Color(1, 1, 1, 1) });
        scene.PushLayer(new LayerOptions { Opacity = 0.6f });
        scene.Add(new Quad { Bounds = new Rect(40, 2, 20, 12), Background = new Color(1, 0, 0, 1) });
        scene.Add(new Quad { Bounds = new Rect(44, 6, 20, 12), Background = new Color(0, 0, 1, 1) });
        uint blur = scene.AddLayerEffect([EffectPass.Blur(3, EffectSource.Backdrop)]);
        scene.PushLayer(new LayerOptions { Opacity = 1, Effect = blur, HasShape = true, Shape = new ClipRect { Bounds = new Rect(38, 16, 24, 14), CornerRadii = new CornerRadii(4) } });
        scene.PopLayer();
        scene.PopLayer();
        scene.Finish();

        OffscreenRenderer.Render(renderer, scene, 64, 32, new Color(0.1f, 0.1f, 0.12f, 1));
        context.SimulateLoss();
        OffscreenRenderer.Render(renderer, scene, 64, 32, new Color(0.1f, 0.1f, 0.12f, 1));
        Assert.AreEqual(1, context.Generation, "a new device");
        Assert.AreEqual(1, renderer.DeviceRecoveries);
        Assert.AreEqual(1, resets, "the loss is reported once");

        // The identifiers stay valid on the new device: drawn again, written and destroyed.
        OffscreenRenderer.Render(renderer, scene, 64, 32, new Color(0.1f, 0.1f, 0.12f, 1));
        Assert.AreEqual(1, renderer.DeviceRecoveries, "one move");

        renderer.DestroyTexture(mask);
        renderer.DestroyTexture(image);
        context.Dispose();
    }
}
