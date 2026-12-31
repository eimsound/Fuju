using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Graphics;

/// <summary>What a node paints is placed where its logical coordinates fall, to a fraction of a device pixel.</summary>
[TestClass]
public sealed class SubpixelPlacementTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    private static void AssertPlaced(Rect logical, float scale, Rect actual, string what)
    {
        // Each edge to the 1/256 of a pixel places are held to.
        Assert.AreEqual(logical.X * scale, actual.X, 1 / 512f + 1e-4f, what + ", left");
        Assert.AreEqual(logical.Y * scale, actual.Y, 1 / 512f + 1e-4f, what + ", top");
        Assert.AreEqual(logical.Right * scale, actual.Right, 1 / 512f + 1e-4f, what + ", right");
        Assert.AreEqual(logical.Bottom * scale, actual.Bottom, 1 / 512f + 1e-4f, what + ", bottom");
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    public void WhatFallsInsideAPixelIsDrawnThere(float scale)
    {
        var box = new Rect(3.3f, 4.7f, 10.2f, 0.4f);
        var clip = new Rect(1.3f, 2.6f, 30.5f, 20.1f);
        using var ui = Harness.Open(() => new TestCanvas(40, 40, c =>
        {
            c.PushClip(clip, default);
            c.DrawShadow(box, default, new BoxShadow(0.3f, 0.6f, 2, 0, Blue));
            c.FillQuad(box, Red, Blue, new Edges(0.6f), default);
            c.DrawUnderline(box.X, box.Y, box.Width, box.Height, Red);
            c.PopClip();
        }), scale: scale);

        Quad quad = ui.Scene.Quads.ToArray().Single(q => q.Background == Red);
        AssertPlaced(box, scale, quad.Bounds, "a quad");
        Assert.AreEqual(0.6f * scale, quad.BorderWidths.Left, 1e-4f, "a border is as wide as asked for");
        AssertPlaced(box, scale, ui.Scene.Underlines[0].Bounds, "a line");
        ShadowPrimitive shadow = ui.Scene.Shadows[0];
        AssertPlaced(box, scale, shadow.Bounds, "a shadow's box");
        Assert.AreEqual(0.3f * scale, shadow.ShapeBounds.X - shadow.Bounds.X, 1 / 512f + 1e-4f, "a shadow's offset");

        ClipRect entry = ui.Scene.Clips[(int)quad.Clip];
        AssertPlaced(clip, scale, entry.Shape, "a clip");
        Assert.AreEqual(new Rect(MathF.Floor(entry.Shape.X), MathF.Floor(entry.Shape.Y), MathF.Ceiling(entry.Shape.Right) - MathF.Floor(entry.Shape.X),
            MathF.Ceiling(entry.Shape.Bottom) - MathF.Floor(entry.Shape.Y)), entry.Bounds, "a clip's box is the pixels it touches");
        Assert.IsTrue(entry.NeedsShape, "which its shape covers in part");
    }

    [TestMethod]
    public void AGlyphIsDrawnFromTheMaskOfTheStepNearestToItOnBothAxes()
    {
        (float X, float Y)[] at = [(8, 10), (8, 10.3f), (8.3f, 10), (7.9f, 9.9f)];
        using var ui = Harness.Open(() => new TestCanvas(40, 40, c =>
        {
            ShapedGlyph[] glyph = [new ShapedGlyph { Glyph = 'a' }];
            foreach ((float x, float y) in at)
                c.DrawGlyphs(glyph, new Point(x, y), 14, Red);
        }));

        MonoSprite[] sprites = ui.Scene.MonoSprites.ToArray();
        Assert.AreNotEqual(sprites[0].Source, sprites[1].Source, "down a quarter of a pixel is another mask");
        Assert.AreEqual(sprites[0].Bounds, sprites[1].Bounds, "from the same whole pixel");
        Assert.AreNotEqual(sprites[0].Source, sprites[2].Source, "and so is across");
        Assert.AreNotEqual(sprites[1].Source, sprites[2].Source);
        Assert.AreEqual(sprites[0].Source, sprites[3].Source, "nearer to the next pixel than to the last step");
        Assert.AreEqual(sprites[0].Bounds, sprites[3].Bounds, "is that pixel's own mask, there");
    }
}
