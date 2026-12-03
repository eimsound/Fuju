using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class PaintTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void DecorationBecomesOneQuadInDevicePixels(float scale)
    {
        using var ui = Harness.Open(
            () => Stack(Box(100, 40).Background(Red).Border(1, Blue).CornerRadius(4)).Padding(10),
            scale: scale);

        Scene scene = ui.Scene;
        Assert.AreEqual(1, scene.Quads.Length);
        Quad quad = scene.Quads[0];
        Assert.AreEqual(new Rect(10, 10, 100, 40).Scale(scale), quad.Bounds);
        Assert.AreEqual(Red, quad.Background);
        Assert.AreEqual(Blue, quad.BorderColor);
        Assert.AreEqual(new Edges(scale), quad.BorderWidths);
        Assert.AreEqual(new CornerRadii(4 * scale), quad.CornerRadii);
        Assert.AreEqual(0u, quad.Clip);
    }

    [TestMethod]
    public void NodesWithoutVisibleDecorationEmitNothing()
    {
        using var ui = Harness.Open(() => Column(Box(10, 10), Box(10, 10).Background(Color.Transparent).Border(2, Color.Transparent)));
        Assert.AreEqual(0, ui.Scene.Quads.Length);
    }

    [TestMethod]
    public void ChildrenPaintAfterTheirParentAndInOrder()
    {
        using var ui = Harness.Open(() => Stack(Box(50, 50).Background(Red), Box(20, 20).Background(Blue)).Background(Color.White));
        Scene scene = ui.Scene;
        Assert.AreEqual(3, scene.Quads.Length);
        Assert.AreEqual(Color.White, scene.Quads[0].Background);
        Assert.AreEqual(Red, scene.Quads[1].Background);
        Assert.AreEqual(Blue, scene.Quads[2].Background);
    }

    [TestMethod]
    public void AdjacentRectanglesAtFractionalPositionsShareTheirEdgePixel()
    {
        StackLayout a = Box(10.3f, 10).Background(Red), b = Box(10.4f, 10).Background(Blue);
        using var ui = Harness.Open(() => Stack(Row(a, b)), scale: 1.5f);

        Quad first = ui.Scene.Quads[0];
        Quad second = ui.Scene.Quads[1];
        Assert.AreEqual(first.Bounds.Right, second.Bounds.X, "No gap and no overlap.");
        Assert.AreEqual(MathF.Floor(10.3f * 1.5f + 0.5f), first.Bounds.Right);
        Assert.AreEqual(MathF.Floor(20.7f * 1.5f + 0.5f), second.Bounds.Right);
        foreach (Quad quad in ui.Scene.Quads)
        {
            Assert.AreEqual(MathF.Round(quad.Bounds.X), quad.Bounds.X);
            Assert.AreEqual(MathF.Round(quad.Bounds.Width), quad.Bounds.Width);
        }
    }

    [TestMethod]
    public void ThinBordersAreAtLeastOneDevicePixel()
    {
        using var ui = Harness.Open(() => Stack(Box(10, 10).Border(0.3f, Blue)), scale: 2);
        Assert.AreEqual(new Edges(1), ui.Scene.Quads[0].BorderWidths);
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void ClipsAreIntersectedAndReferencedByWhatTheyClip(float scale)
    {
        StackLayout inner = Box(100, 100).Background(Red);
        // A row is unbounded along its axis, so the box overflows it to the right.
        RowLayout innerClip = Row(inner).Clip().Width(40).Height(40).Padding(5);
        using var ui = Harness.Open(
            () => Stack(Stack(innerClip).Clip().Width(50).Height(50).Background(Blue)).Padding(10),
            scale: scale);

        Scene scene = ui.Scene;
        Assert.AreEqual(3, scene.Clips.Length, "The unbounded clip plus one per clipping node.");
        Assert.AreEqual(new Rect(10, 10, 50, 50).Scale(scale), scene.Clips[1].Bounds);

        // The inner clip is 40 square at (10, 10), inside the outer one, so the intersection is itself.
        Assert.AreEqual(new Rect(10, 10, 40, 40).Scale(scale), scene.Clips[2].Bounds);

        Quad outer = scene.Quads[0];
        Quad clipped = scene.Quads[1];
        Assert.AreEqual(0u, outer.Clip, "A clipping node's own decoration is not clipped by itself.");
        Assert.AreEqual(2u, clipped.Clip);
        Assert.AreEqual(new Rect(15, 15, 100, 30).Scale(scale), clipped.Bounds, "Unclipped bounds; the clip entry confines it.");
    }

    [TestMethod]
    public void NothingInsideAnEmptyClipIsPainted()
    {
        using var ui = Harness.Open(() => Stack(Stack(Box(50, 50).Background(Red)).Clip().Width(0).Height(0)));
        Assert.AreEqual(0, ui.Scene.Quads.Length);
        Assert.AreEqual(1, ui.Scene.Clips.Length);
    }

    [TestMethod]
    public void HiddenNodesArePaintedNot()
    {
        using var ui = Harness.Open(() => Column(Box(10, 10).Background(Red).Visible(false), Box(10, 10).Background(Blue)));
        Assert.AreEqual(1, ui.Scene.Quads.Length);
        Assert.AreEqual(Blue, ui.Scene.Quads[0].Background);
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void TextBecomesOneSpritePerInkedGlyph(float scale)
    {
        using var ui = Harness.Open(() => Stack(Text("a b").Color(Red).Padding(4, 10)), scale: scale);

        Scene scene = ui.Scene;
        Assert.AreEqual(2, scene.MonoSprites.Length, "The space has no ink.");

        // 14 px text: glyphs advance 7, the ascent is 11.2 and the mask is as tall as the ascent.
        float baseline = MathF.Floor((10 + 11.2f) * scale + 0.5f);
        int height = (int)MathF.Ceiling(11.2f * scale);
        MonoSprite a = scene.MonoSprites[0];
        MonoSprite b = scene.MonoSprites[1];
        Assert.AreEqual(4 * scale, a.Bounds.X);
        Assert.AreEqual((4 + 14) * scale, b.Bounds.X);
        Assert.AreEqual(baseline, a.Bounds.Bottom);
        Assert.AreEqual(height, a.Bounds.Height);
        Assert.AreEqual(Red, a.Color);
        Assert.AreEqual(a.Bounds.Width, a.Source.Width);
        Assert.AreNotEqual(default, a.Texture);
        Assert.AreEqual(a.Texture, b.Texture);
    }

    [TestMethod]
    public void GlyphsAtFractionalPositionsUseSubpixelRasterisations()
    {
        // At 10.5 px the glyphs advance 5.25: origins at 0 and 5.25 fall in buckets 0 and 1.
        using var ui = Harness.Open(() => Stack(Text("aa").FontSize(10.5f)));
        Assert.AreEqual(2, ui.Host.Atlas!.Count, "One rasterisation per subpixel bucket.");
        Assert.AreEqual(0, ui.Scene.MonoSprites[0].Bounds.X);
        Assert.AreEqual(5, ui.Scene.MonoSprites[1].Bounds.X, "The sprite sits on the whole pixel; the quarter is in the mask.");
    }

    [TestMethod]
    public void BackgroundsAndTextAreBatchedByKind()
    {
        using var ui = Harness.Open(() => Row(Button("One", () => { }), Button("Two", () => { })).Gap(10));
        Scene scene = ui.Scene;
        Assert.AreEqual(2 * 3, scene.Quads.Length, "Fill, border and bottom edge per button.");
        Assert.AreEqual(6, scene.MonoSprites.Length);
        Assert.AreEqual(2, scene.Batches.Length, "Two buttons side by side need one quad batch and one sprite batch.");
        Assert.AreEqual(PrimitiveKind.Quad, scene.Batches[0].Kind);
        Assert.AreEqual(PrimitiveKind.MonoSprite, scene.Batches[1].Kind);
    }

    [TestMethod]
    public void TheWindowIsClearedToItsBackground()
    {
        using var ui = Harness.Open(() => Box(10, 10));
        Assert.AreEqual(Fuju.Theming.Theme.Light.Get(Fuju.Fluent.FluentColors.SolidBackgroundFillColorBase), ui.Renderer.LastClear,
            "With no background of its own, a window takes the theme's.");
        Assert.AreEqual(new PixelSize(400, 300), ui.Host.PixelSize);
        Assert.AreEqual(0, ui.Renderer.ResizeCalls, "the platform sizes the surface, not the core");
    }

    [TestMethod]
    public void AScaleChangeRepaintsAtTheNewScaleWithoutLayout()
    {
        TextNode text = null!;
        using var ui = Harness.Open(() => Stack(Box(10, 10).Background(Red), text = Text("x")));
        int shapes = ui.Text.ShapeCalls;

        ui.Window.Resize(new Size(400, 300), 2);
        ui.Settle();
        Assert.AreEqual(new Rect(0, 0, 20, 20), ui.Scene.Quads[0].Bounds);
        Assert.AreEqual(new PixelSize(800, 600), ui.Host.PixelSize);
        Assert.AreEqual(0, ui.Renderer.ResizeCalls, "the platform resizes the surface, not the core");
        Assert.AreEqual(shapes, ui.Text.ShapeCalls, "Shaping is in logical pixels and survives a scale change.");
        Assert.AreEqual((int)MathF.Ceiling(11.2f * 2), (int)ui.Scene.MonoSprites[0].Bounds.Height);
    }

    [TestMethod]
    public void CornerRadiiClampCapsOversizedAndNonUniformRadiiAtPaintTime()
    {
        CornerRadii circle = new CornerRadii(7).Clamp(12, 12);
        Assert.AreEqual(6f, circle.TopLeft, 1e-4f);
        Assert.AreEqual(6f, circle.TopRight, 1e-4f);
        Assert.AreEqual(6f, circle.BottomRight, 1e-4f);
        Assert.AreEqual(6f, circle.BottomLeft, 1e-4f);

        CornerRadii narrow = new CornerRadii(1.5f).Clamp(2, 3);
        Assert.AreEqual(1f, narrow.TopLeft, 1e-4f);
        Assert.AreEqual(1f, narrow.BottomRight, 1e-4f);

        CornerRadii scaled = new CornerRadii(10, 4, 2, 2).Clamp(7, 10);
        Assert.AreEqual(new CornerRadii(5, 2, 1, 1), scaled);

        using var ui = Harness.Open(() => Stack(
            Stack(Box(12, 12).Background(Red).CornerRadius(7))
                .Width(12).Height(12).CornerRadius(7).Clip()
                .Style(new Style().Shadow(Elevation.ForDepth(16, false)))));
        Assert.AreEqual(new CornerRadii(6), ui.Scene.Quads[0].CornerRadii,
            "PaintContext.FillQuad clamps oversized corner radii to half the shorter edge");
        Assert.AreEqual(new CornerRadii(6), ui.Scene.Clips[1].CornerRadii,
            "PaintContext.PushClip clamps oversized corner radii to half the shorter edge");
        Assert.AreEqual(new CornerRadii(6), ui.Scene.Shadows[0].CornerRadii,
            "PaintContext.DrawShadow clamps oversized corner radii to half the shorter edge");
    }
}
