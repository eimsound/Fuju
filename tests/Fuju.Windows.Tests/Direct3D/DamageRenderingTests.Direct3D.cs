using Fuju.Graphics;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Tests.DamagePixels;

/// <summary>The shared damage tests on the Direct3D 11 renderer (the hardware adapter), and frames drawn into a window's swap chain.</summary>
public sealed partial class DamageRenderingTests
{
    private static partial IRenderer CreateRenderer() => D3D11Renderer.CreateOffscreen();

    private static partial void RenderKept(IRenderer renderer, Scene scene, PixelSize size, Color clear, ReadOnlySpan<PixelRect> damage, Span<byte> rgba) =>
        ((D3D11Renderer)renderer).RenderKeptToPixels(scene, size, clear, damage, rgba);

    /// <summary>
    /// A window's frames as they are drawn: into the back buffers of its flip-sequential swap chain, each only where the
    /// frame differs from what that buffer holds. Each back buffer is read before it is presented and compared with the
    /// frame drawn whole: this holds the swap chain to keeping its buffers' contents, which drawing only what changed relies
    /// on, and the renderer to the frames each buffer holds.
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(5)]
    public void RandomFramesDrawnIntoASwapChainsBuffersEqualFullFrames(int seed)
    {
        InteractiveSession.Require();
        int partialFrames = 0;
        Exception? failure = null;
        UiThread.Run(() =>
        {
            using Fuju.Windows.WindowsPlatform platform = new();
            Fuju.Platform.IPlatformWindow? window = null;
            Loop.Run(platform, () =>
            {
                window = platform.CreateWindow(new Fuju.Platform.WindowOptions("Fuju test", new Size(Width, Height)) { ShowInactive = true }, new Recorder());
                var renderer = (D3D11Renderer)window.Renderer;
                renderer.Resize(new PixelSize(Width, Height)); // At scale one: one window pixel per device pixel.
                renderer.CapturesBackBuffers = true;
                try
                {
                    Run(seed, 60, renderer, (Scene scene, Color clear, FrameDamage damage, Span<byte> rgba) =>
                    {
                        renderer.Render(scene, clear, damage);
                        renderer.LastBackBufferPixels.AsSpan().CopyTo(rgba);
                        return true;
                    });
                }
                catch (Exception e)
                {
                    failure = e;
                }

                partialFrames = renderer.PartialFrames;
                window.Close();
            });
            window!.Dispose();
        });
        if (failure is not null)
            throw failure;
        Assert.IsTrue(partialFrames > 15, "frames were drawn over a buffer the swap chain gave again: " + partialFrames);
    }
}
