using Fuju;
using Fuju.Graphics;
using Fuju.Testing;
using static Fuju.UI;

namespace Testing.Tests;

[TestClass]
public sealed class SurfaceTests
{
    // snippet: surface
    [TestMethod]
    public void TheFrameIsShownAndAFrameFromThePoolAllocatesNothing()
    {
        var shown = new Signal<ExternalTexture?>(null);
        using var ui = UITest.Mount(() => Canvas(c =>
        {
            if (shown.Value is { } frame)
                c.DrawExternalTexture(frame, new Rect(0, 0, 64, 48));
        }).Width(64).Height(48).TestId("preview"));

        using var first = new SoftwareSurface(64, 48);       // BGRA, premultiplied
        using var second = new SoftwareSurface(64, 48);
        first.Fill(200, 40, 10, 255);
        second.Fill(10, 40, 200, 255);
        ExternalTexture texture = AppWindow.Of(ui.Root).CreateExternalTexture(first.Descriptor);
        shown.Value = texture;
        ui.RunUntilIdle();
        Assert.AreEqual(new Pixel(200, 40, 10, 255), ui.Capture()[10, 10]);

        // Each frame the next surface of the pool is shown: nothing is allocated.
        SoftwareSurface[] pool = [first, second];
        Allocations.AssertNone(8, i =>
        {
            texture.Replace(pool[i % 2].Descriptor);
            ui.RunUntilIdle();
        });
    }
    // endsnippet: surface
}
