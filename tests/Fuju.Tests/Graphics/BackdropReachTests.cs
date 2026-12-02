using Fuju.Graphics;
using Fuju.Testing;

namespace Fuju.Tests.Graphics;

/// <summary>
/// What a backdrop blur reads, against what it is ordered by: content within the blur's reach that is painted after a
/// blurring composite must be drawn after it, and content beyond the reach must make no difference to what it draws.
/// </summary>
[TestClass]
public sealed class BackdropReachTests
{
    [TestMethod]
    [DataRow(1f, 4f)]
    [DataRow(2f, 7f)]
    [DataRow(4f, 13f)]
    [DataRow(8f, 25f)]
    [DataRow(9f, 32f)]
    [DataRow(16f, 52f)]
    [DataRow(24f, 79f)]
    [DataRow(33f, 117f)]
    [DataRow(40f, 133f)]
    public void TheReachCoversTheBlurAtTheReducedSizeTheRenderersUse(float sigma, float reach)
    {
        Assert.AreEqual(reach, LayerComposite.BackdropReach(sigma));
        Assert.IsTrue(reach >= MathF.Ceiling(3 * sigma) + 1, "never less than three standard deviations and a pixel");
    }

    [TestMethod]
    public void ABlurOrdersItselfByWhatItReadsAroundItsClipNotByWhatTheClipLeavesVisible()
    {
        // Seed 38 of the randomised replay test: text painted after a clipped blur, just below the clip, was drawn before
        // the blur in a scene filled directly (the blur was ordered by its bounds within the clip), so the blur took it
        // into its backdrop.
        var scene = new Scene();
        uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(30, 0, 50, 25) });
        scene.PushLayer(new LayerOptions { Clip = clip, Opacity = 1, BackdropSigma = 2, HasShape = true, Shape = new ClipRect { Bounds = new Rect(30, 0, 50, 50) } });
        scene.PopLayer();
        scene.Add(new Quad { Bounds = new Rect(40, 28, 10, 10), Background = new Color(0, 0, 0, 1) }); // 3 px below the clip.
        scene.Add(new Quad { Bounds = new Rect(40, 40, 10, 10), Background = new Color(0, 0, 0, 1) }); // Beyond the reach.
        scene.Finish();

        Assert.AreEqual(1u, scene.LayerComposites[0].Order);
        Assert.AreEqual(1u, scene.Quads[0].Order, "beyond the reach of the blur's region (the clip a pixel wider, and 7 px)");
        Assert.AreEqual(new Rect(40, 40, 10, 10), scene.Quads[0].Bounds);
        Assert.AreEqual(2u, scene.Quads[1].Order, "within the reach: drawn after the blur");
    }

    /// <summary>
    /// An opaque column painted before a blurring composite, outside its shape: at the blur's reach or farther, it changes
    /// nothing the composite draws, in the software renderer (whose blur Metal, Direct3D 11 and wgpu share step for step).
    /// </summary>
    [TestMethod]
    [DataRow(4f)]
    [DataRow(8f)]
    [DataRow(9f)]
    [DataRow(16f)]
    [DataRow(33f)]
    [DataRow(40f)]
    public void NothingBeyondTheReachChangesWhatTheBlurDraws(float sigma)
    {
        int reach = (int)LayerComposite.BackdropReach(sigma);
        Assert.IsTrue(Inside(sigma, reach).SequenceEqual(Inside(sigma, -1)), $"a column {reach} px away changed the blur of sigma {sigma}");
        Assert.IsFalse(Inside(sigma, reach / 2).SequenceEqual(Inside(sigma, -1)), "a column within the reach shows in the blur");
    }

    /// <summary>
    /// The blur of sigma that a scene draws over a white backdrop with, if <paramref name="distance"/> is not negative, a
    /// black column, 8 px wide, that far left of the shape (and, sideways, at every subpixel phase of the reduced grid); the pixels
    /// inside the shape.
    /// </summary>
    private static byte[] Inside(float sigma, int distance)
    {
        const int Left = 300, Top = 20, Width = 30, Height = 30, Size = 400;
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, Size, 80), Background = new Color(1, 1, 1, 1) });
        if (distance >= 0)
        {
            for (int phase = 0; phase < 8; phase++)
                scene.Add(new Quad { Bounds = new Rect(Left - distance - 8, Top + phase * 4, 8, 4), Background = new Color(0, 0, 0, 1) });
        }

        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = sigma, HasShape = true, Shape = new ClipRect { Bounds = new Rect(Left, Top, Width, Height) } });
        scene.PopLayer();
        scene.Finish();
        var pixels = new byte[Size * 80 * 4];
        using var renderer = new TestRenderer();
        renderer.RenderToPixels(scene, new PixelSize(Size, 80), new Color(1, 1, 1, 1), pixels);
        var inside = new byte[Width * Height * 4];
        for (int y = 0; y < Height; y++)
            pixels.AsSpan(((Top + y) * Size + Left) * 4, Width * 4).CopyTo(inside.AsSpan(y * Width * 4));
        return inside;
    }
}
