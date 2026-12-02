using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;
using static Fuju.UI;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// Recovery from a lost device on wgpu: the context makes a new device, each renderer moves to it with its textures
/// recreated empty under their identifiers and reports it (<c>ContentsLost</c>, which a window turns into
/// <c>IWindowEvents.OnRendererReset</c>), and once the textures are written again the pixels are those of before. A real
/// device loss cannot be caused by a test; <see cref="WgpuContext.SimulateLoss"/> marks the device lost as wgpu's
/// callback does, and everything after that (a new adapter and device, every object made again) is real.
/// </summary>
[TestClass]
public sealed class DeviceLossTests
{
    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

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
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 3, HasShape = true, Shape = new ClipRect { Bounds = new Rect(38, 16, 24, 14), CornerRadii = new CornerRadii(4) } });
        scene.PopLayer();
        scene.PopLayer();
        scene.Finish();

        Image before = OffscreenRenderer.Render(renderer, scene, 64, 32, new Color(0.1f, 0.1f, 0.12f, 1));
        context.SimulateLoss();
        Image after = OffscreenRenderer.Render(renderer, scene, 64, 32, new Color(0.1f, 0.1f, 0.12f, 1));
        Assert.AreEqual(1, context.Generation, "a new device");
        Assert.AreEqual(1, renderer.DeviceRecoveries);
        Assert.AreEqual(1, resets, "the loss is reported once");
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 64; x++)
                Assert.AreEqual(before[x, y], after[x, y], $"pixel {x}, {y} on the new device");
        }

        renderer.DestroyTexture(mask);
        renderer.DestroyTexture(image);
        context.Dispose();
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void AWindowWritesEverythingAgainAfterTheLossAndLooksAsBefore(string configuration)
    {
        WgpuContext context = WgpuContext.CreateHeadless(configuration == OffscreenRenderer.Gl ? WgpuBackend.Gl : WgpuBackend.Vulkan);
        using var bitmap = Bitmap.FromStraightRgba(300, 300, Stripes(300));
        var colour = new Signal<Color>(Color.Rgb(30, 30, 30));
        Node Content() => Column(
            Text("Glyphs come back").Color(() => colour.Value),
            Stack().Width(8).Height(8).Background(() => colour.Value), // A change the frame draws, whatever the fonts.
            Icon(Glyphs.Add).Width(16).Height(16),
            new Canvas(60, 44, c => c.DrawImage(bitmap, new Rect(2, 2, 40, 40), new CornerRadii(4))),
            Stack(Stack().Width(30).Height(12).Background(Color.Rgb(255, 0, 0)), Text("in a layer")).Background(Color.Rgb(0, 128, 255)).Opacity(0.6f),
            Stack(Text("blurred")).Padding(4).BackdropBlur(3).Background(Color.Rgb(255, 255, 255).WithAlpha(0.3f))).Gap(4).Padding(6);

        using var platform = new OffscreenPlatform(configuration) { Scale = 2, Context = context };
        WindowHost host = WindowHost.Open(platform, new Window("Lost", new Size(160, 200), Content) { Background = Color.White });
        try
        {
            OffscreenWindow window = platform.Windows[0];
            window.Settle();
            Image before = window.Image;

            // The loss is found by the next frame that draws something, whose textures come back empty; the reset it
            // reports repaints. (A frame that changes no pixel is not drawn, so it finds nothing.)
            context.SimulateLoss();
            colour.Value = Color.Rgb(31, 30, 30);
            window.Settle();
            colour.Value = Color.Rgb(30, 30, 30);
            window.Settle();
            Assert.AreEqual(1, host.RendererResets, "the reset was reported once");
            Image after = window.Image;
            for (int y = 0; y < before.Height; y++)
            {
                for (int x = 0; x < before.Width; x++)
                    Assert.AreEqual(before[x, y], after[x, y], $"pixel {x}, {y}");
            }
        }
        finally
        {
            host.Close();
            context.Dispose();
        }
    }

    private static byte[] Stripes(int size)
    {
        byte[] pixels = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
        {
            byte v = (byte)(i % 2 == 0 ? 255 : 0);
            pixels[i * 4] = v;
            pixels[i * 4 + 1] = (byte)(255 - v);
            pixels[i * 4 + 3] = 255;
        }

        return pixels;
    }
}
