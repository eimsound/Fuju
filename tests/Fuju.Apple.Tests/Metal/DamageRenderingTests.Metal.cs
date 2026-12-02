using Fuju.Apple.Interop;
using Fuju.Apple.Metal;
using Fuju.Graphics;

namespace Fuju.Tests.DamagePixels;

/// <summary>The shared damage tests on the Metal renderer, and frames drawn into a layer's own drawables.</summary>
public sealed partial class DamageRenderingTests
{
    private static partial IRenderer CreateRenderer() => MetalRenderer.CreateOffscreen();

    private static partial void RenderKept(IRenderer renderer, Scene scene, PixelSize size, Color clear, ReadOnlySpan<PixelRect> damage, Span<byte> rgba) =>
        ((MetalRenderer)renderer).RenderKeptToPixels(scene, size, clear, damage, rgba);

    /// <summary>
    /// A window's frames as they are drawn: into the drawables a <c>CAMetalLayer</c> gives, each only where the frame
    /// differs from what that drawable's texture holds. Each drawable is read back before it is presented and compared with
    /// the frame drawn whole: this holds the layer to keeping its drawables' contents, which drawing only what changed relies
    /// on, and the renderer to the frames each texture holds.
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(5)]
    public void RandomFramesDrawnIntoALayersDrawablesEqualFullFrames(int seed)
    {
        LibSystem.LoadFramework(Libraries.QuartzCore);
        nint layer = Msg.Id(ObjC.Class("CAMetalLayer"u8), ObjC.Sel("layer"u8));
        using MetalRenderer renderer = MetalRenderer.ForLayer(layer);
        renderer.Resize(new PixelSize(Width, Height));
        renderer.CapturesDrawables = true;
        Run(seed, 60, renderer, (Scene scene, Color clear, FrameDamage damage, Span<byte> rgba) =>
        {
            renderer.Render(scene, clear, damage);
            renderer.LastDrawablePixels.AsSpan().CopyTo(rgba);
            return true;
        });
        Assert.IsTrue(renderer.PartialFrames > 15, "frames were drawn over a drawable the layer gave again: " + renderer.PartialFrames);
    }
}
