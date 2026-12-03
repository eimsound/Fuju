using Fuju.Graphics;
using static Fuju.Testing.Tests.Rendering.ReferenceScenes;

namespace Fuju.Testing.Tests.Rendering;

/// <summary>Software renderer texture management and steady-state allocation tests.</summary>
[TestClass]
public sealed class SoftwareRendererTests
{
    [TestMethod]
    public void TexturesAreCountedAndValidated()
    {
        var renderer = new SoftwareRenderer(maxTextureSize: 64);
        TextureId a = renderer.CreateTexture(new PixelSize(4, 4), TextureFormat.Alpha8);
        TextureId b = renderer.CreateTexture(new PixelSize(4, 4), TextureFormat.Rgba8);
        Assert.AreEqual(2, renderer.TextureCount);
        renderer.DestroyTexture(a);
        Assert.AreEqual(1, renderer.TextureCount);
        Assert.ThrowsExactly<ArgumentException>(() => renderer.UpdateTexture(a, 0, 0, 1, 1, [0]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.UpdateTexture(b, 3, 3, 2, 2, new byte[16]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.CreateTexture(new PixelSize(65, 1), TextureFormat.Alpha8));
        Assert.IsFalse(((IRenderer)renderer).SupportsMipmaps);
        TextureId c = renderer.CreateTexture(new PixelSize(1, 1), TextureFormat.Alpha8);
        Assert.AreEqual(a, c, "a destroyed texture's id is reused");
    }

    [TestMethod]
    public void ASteadyFrameAllocatesNothing()
    {
        var renderer = new SoftwareRenderer();
        foreach (Case c in new[] { Layers().First(), Backdrops().First(), CounterLike(1), CounterLike(2) })
        {
            Scene scene = c.Build(renderer);
            scene.Finish();
            renderer.Resize(new PixelSize(c.Width, c.Height));
            renderer.Render(scene, c.Clear);
            renderer.Render(scene, c.Clear);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 3; i++)
                renderer.Render(scene, c.Clear);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, c.Name);
        }
    }
}
