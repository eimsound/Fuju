using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

/// <summary>
/// What a backdrop blur reads, against what it is ordered by: content within the blur's reach that is painted after a
/// blurring composite must be drawn after it.
/// </summary>
[TestClass]
public sealed class BackdropReachTests
{
    [TestMethod]
    public void ABlurOrdersItselfByWhatItReadsAroundItsClipNotByWhatTheClipLeavesVisible()
    {
        // Seed 38 of the randomised replay test: text painted after a clipped blur, just below the clip, was drawn before
        // the blur in a scene filled directly (the blur was ordered by its bounds within the clip), so the blur took it
        // into its backdrop.
        var scene = new Scene();
        uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(30, 0, 50, 25) });
        uint effect = scene.AddLayerEffect([EffectPass.Blur(2, EffectSource.Backdrop)]);
        scene.PushLayer(new LayerOptions { Clip = clip, Opacity = 1, Effect = effect, HasShape = true, Shape = new ClipRect { Bounds = new Rect(30, 0, 50, 50) } });
        scene.PopLayer();
        scene.Add(new Quad { Bounds = new Rect(40, 28, 10, 10), Background = new Color(0, 0, 0, 1) }); // 3 px below the clip.
        scene.Add(new Quad { Bounds = new Rect(40, 40, 10, 10), Background = new Color(0, 0, 0, 1) }); // Beyond the reach.
        scene.Finish();

        Assert.AreEqual(1u, scene.LayerComposites[0].Order);
        Assert.AreEqual(1u, scene.Quads[0].Order, "beyond the reach of the blur's region (the clip a pixel wider, and 7 px)");
        Assert.AreEqual(new Rect(40, 40, 10, 10), scene.Quads[0].Bounds);
        Assert.AreEqual(2u, scene.Quads[1].Order, "within the reach: drawn after the blur");
    }
}
