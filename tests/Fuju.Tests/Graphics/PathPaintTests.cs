using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
using Fuju.Typography.Rasterization;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Painting paths and icons: what reaches the scene, the cache, clipping, paint-time scale, direction, colour,
/// the glyph set, retained paint and allocation.
/// </summary>
[TestClass]
public sealed class PathPaintTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        public Action<PaintContext> Painter { get; set; } = paint;

        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => Painter(context);
    }

    private static readonly VectorPath Square = VectorPath.Parse("M0 0 H10 V10 H0 Z");

    /// <summary>The coverage a sprite samples at a device pixel, from the fake renderer's copy of its texture.</summary>
    private static int Coverage(Harness ui, in MonoSprite sprite, int x, int y)
    {
        int sx = x - (int)sprite.Bounds.X, sy = y - (int)sprite.Bounds.Y;
        if (sx < 0 || sy < 0 || sx >= sprite.Bounds.Width || sy >= sprite.Bounds.Height)
            return 0;
        TextureContents texture = ui.Renderer.GetTexture(sprite.Texture);
        return texture.Pixels[((int)sprite.Source.Y + sy) * texture.Size.Width + (int)sprite.Source.X + sx];
    }

    /// <summary>A mask as rows of coverage, for comparing two sprites.</summary>
    private static byte[] Mask(Harness ui, in MonoSprite sprite)
    {
        TextureContents texture = ui.Renderer.GetTexture(sprite.Texture);
        int w = (int)sprite.Source.Width, h = (int)sprite.Source.Height;
        var mask = new byte[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
                mask[y * w + x] = texture.Pixels[((int)sprite.Source.Y + y) * texture.Size.Width + (int)sprite.Source.X + x];
        }

        return mask;
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void AFilledPathIsAMonochromeSpriteAtTheDeviceScale(float scale)
    {
        using var ui = Harness.Open(() => new Canvas(40, 40, c => c.FillPath(Square, new Point(4, 6), 2, Red)), scale: scale);
        MonoSprite sprite = ui.Scene.MonoSprites[0];
        Assert.AreEqual(1, ui.Scene.MonoSprites.Length);
        Assert.AreEqual(Red, sprite.Color);
        Assert.AreEqual(new Rect(4 * scale, 6 * scale, 20 * scale, 20 * scale), sprite.Bounds, "a 10-unit square at two pixels per unit");
        Assert.AreEqual(sprite.Bounds.Size, sprite.Source.Size);
        Assert.AreEqual(TextureFormat.Alpha8, ui.Renderer.GetTexture(sprite.Texture).Format);
        Assert.AreEqual(255, Coverage(ui, sprite, (int)(10 * scale), (int)(10 * scale)));
    }

    [TestMethod]
    public void APathIsRasterisedOncePerSizeAndEqualGeometryShares()
    {
        var canvas = new Canvas(100, 40, c =>
        {
            c.FillPath(Square, new Point(0, 0), 1, Red);
            c.FillPath(VectorPath.Parse("M0 0 H10 V10 H0 Z"), new Point(20, 0), 1, Blue); // Equal geometry, another object.
            c.FillPath(Square, new Point(40, 0), 2, Red);                              // Another size.
        });
        using var ui = Harness.Open(() => canvas);
        PathMasks masks = ui.Host.Atlas!.Paths!;
        Assert.AreEqual(2, masks.RasterizeCount);
        ReadOnlySpan<MonoSprite> sprites = ui.Scene.MonoSprites;
        Assert.AreEqual(sprites[0].Source, sprites[1].Source);
        Assert.AreEqual(sprites[0].Texture, sprites[2].Texture);
        Assert.AreEqual(1, ui.Scene.Batches.Length, "every path shares the atlas texture and draws in one batch");

        canvas.Repaint();
        ui.Settle();
        Assert.AreEqual(2, masks.RasterizeCount, "repainting looks the masks up");
    }

    [TestMethod]
    public void OriginsAreSnappedToQuarterPixelsAndTheSpriteToWholeOnes()
    {
        var canvas = new Canvas(40, 40, c =>
        {
            c.FillPath(Square, new Point(3.3f, 5.6f), 1, Red);
            c.FillPath(Square, new Point(13.24f, 5.6f), 1, Red);  // 0.24 and 0.3 both round to the quarter at 0.25.
        });
        using var ui = Harness.Open(() => canvas);
        MonoSprite a = ui.Scene.MonoSprites[0], b = ui.Scene.MonoSprites[1];
        Assert.AreEqual(3, a.Bounds.X);
        Assert.AreEqual(5, a.Bounds.Y);
        Assert.AreEqual(11, a.Bounds.Width, "x from 3.25 to 13.25");
        Assert.AreEqual(11, a.Bounds.Height, "y from 5.5 to 15.5");
        Assert.AreEqual(191, Coverage(ui, a, 3, 8), 1, "three quarters of the first column");
        Assert.AreEqual(64, Coverage(ui, a, 13, 8), 1, "a quarter of the last");
        Assert.AreEqual(128, Coverage(ui, a, 6, 5), 1, "half of the first row");
        Assert.AreEqual(a.Source, b.Source, "the same quarter pixel along both axes shares the mask");
    }

    [TestMethod]
    public void AStrokedPathScalesItsWidthWithThePath()
    {
        var canvas = new Canvas(60, 60, c => c.StrokePath(VectorPath.Parse("M0 5 H20"), new Point(0, 0), 2, Blue, 1, cap: StrokeCap.Butt));
        using var ui = Harness.Open(() => canvas);
        MonoSprite sprite = ui.Scene.MonoSprites[0];
        Assert.AreEqual(new Rect(0, 9, 40, 2), sprite.Bounds, "one unit wide at two pixels per unit");
        Assert.AreEqual(255, Coverage(ui, sprite, 20, 10));
    }

    [TestMethod]
    public void APathAfterAQuadIsDrawnOverItAndAClipConfinesIt()
    {
        Node content = Column(Stack(new Canvas(40, 40, c =>
        {
            c.FillRect(new Rect(0, 0, 40, 40), Color.White);
            c.FillPath(Square, new Point(30, 30), 2, Red);
        })).Width(35).Height(35).Clip());
        using var ui = Harness.Open(() => content);
        Assert.AreEqual(2, ui.Scene.Batches.Length);
        Assert.AreEqual(PrimitiveKind.Quad, ui.Scene.Batches[0].Kind);
        Assert.AreEqual(PrimitiveKind.MonoSprite, ui.Scene.Batches[1].Kind);
        MonoSprite sprite = ui.Scene.MonoSprites[0];
        Assert.AreNotEqual(0u, sprite.Clip);
        Assert.AreEqual(new Rect(0, 0, 35, 35), ui.Scene.Clips[(int)sprite.Clip].Bounds);
    }

    /// <summary>A dot half as wide as the default 16-unit view box, centred.</summary>
    private static readonly VectorPath HalfDot = new PathBuilder().AddCircle(new Point(8, 8), 4).ToPath();

    [TestMethod]
    public void APaintTimeScaleRasterisesAtTheScaledSize()
    {
        Node icon = Icon(HalfDot).Scale(2);
        using var ui = Harness.Open(() => Stack(icon).Padding(20));
        MonoSprite sprite = ui.Scene.MonoSprites[0];
        Assert.AreEqual(16, sprite.Bounds.Width, "a dot 8 wide in a 16-pixel icon, scaled by two about its centre");
        Assert.AreEqual(20, sprite.Bounds.X, "the icon at 20..36, its scaled dot at 28 - 8");
    }

    [TestMethod]
    public void AnIconIsSixteenPixelsUnlessSizedAndFitsItsViewBox()
    {
        IconNode small = Icon(HalfDot), large = Icon(HalfDot).Width(32).Height(24);
        IconNode boxed = Icon(VectorPath.Parse("M0 0 H48 V48 H0 Z").WithViewBox(new Rect(0, 0, 48, 48)));
        using var ui = Harness.Open(() => Column(small, large, boxed));
        Assert.AreEqual(new Size(16, 16), small.Size);
        Assert.AreEqual(new Size(32, 24), large.Size);
        ReadOnlySpan<MonoSprite> sprites = ui.Scene.MonoSprites;
        Assert.AreEqual(new Rect(4, 4, 8, 8), sprites[0].Bounds, "the dot is half the box, centred");
        Assert.AreEqual(new Rect(10, 16 + 6, 12, 12), sprites[1].Bounds, "fitted by height (1.5 per unit) and centred along x");
        Assert.AreEqual(new Rect(0, 40, 16, 16), sprites[2].Bounds, "a 48-unit view box fills the 16-pixel icon");
    }

    [TestMethod]
    public void AnIconTakesTheInheritedForegroundUnlessItsOwnColourIsSet()
    {
        var label = new Signal<Color>(Red);
        IconNode? tracked = null;
        using var ui = Harness.Open(() => Column(
            Row(Icon(Glyphs.Dot), Icon(Glyphs.Dot).Color(Blue), tracked = Icon(Glyphs.Dot).Color(label)).Foreground(Red),
            Icon(Glyphs.Dot)));
        ReadOnlySpan<MonoSprite> sprites = ui.Scene.MonoSprites;
        Assert.AreEqual(Red, sprites[0].Color);
        Assert.AreEqual(Blue, sprites[1].Color);
        Assert.AreEqual(Red, sprites[2].Color);
        Assert.AreEqual(AppTheme.Light.Get(FluentColors.TextFillColorPrimary), sprites[3].Color, "the theme's text colour by default");

        label.Value = Blue;
        ui.Settle();
        Assert.AreEqual(Blue, tracked!.IconColor);
        Assert.AreEqual(Blue, ui.Scene.MonoSprites[2].Color);
        Assert.AreEqual(1, ui.Host.PaintContext!.PaintedNodes, "a colour change repaints the icon alone");
        Assert.AreEqual(1, ui.Host.PaintContext!.PatchedNodes, "written over its last paint, in place");
    }

    [TestMethod]
    public void DirectionalGlyphsMirrorInARightToLeftLayoutAndOthersDoNot()
    {
        var host = Row(Icon(Glyphs.ChevronEnd), Icon(Glyphs.ChevronStart), Icon(Glyphs.Checkmark));
        using var ui = Harness.Open(() => host);
        byte[] endLtr = Mask(ui, ui.Scene.MonoSprites[0]), startLtr = Mask(ui, ui.Scene.MonoSprites[1]);
        byte[] checkLtr = Mask(ui, ui.Scene.MonoSprites[2]);
        Rect endBounds = ui.Scene.MonoSprites[0].Bounds;

        host.Direction(LayoutDirection.RightToLeft);
        ui.Settle();
        // In a right-to-left row the first icon is at the right; ChevronEnd now points left, like ChevronStart did.
        MonoSprite end = ui.Scene.MonoSprites[0];
        Assert.IsTrue(end.Bounds.X >= 400 - 16 && endBounds.X < 16, "the first icon moved to the right");
        CollectionAssert.AreEqual(startLtr, Mask(ui, end), "ChevronEnd mirrored is ChevronStart");
        CollectionAssert.AreEqual(endLtr, Mask(ui, ui.Scene.MonoSprites[1]), "ChevronStart mirrored is ChevronEnd");
        CollectionAssert.AreEqual(checkLtr, Mask(ui, ui.Scene.MonoSprites[2]), "the check mark keeps its shape");
    }

    [TestMethod]
    public void EveryGlyphIsTheOfficialIconOnItsOwnViewBox()
    {
        // Each glyph is generated from the Fluent UI System Icons file named here (tools/icons/fluent-icons.cs), at the
        // size WinUI draws its glyph, on that size's view box.
        (string Name, VectorPath Path, int Size)[] glyphs =
        [
            ("Checkmark", Glyphs.Checkmark, 12), ("Dash", Glyphs.Dash, 12), ("ChevronDown", Glyphs.ChevronDown, 12),
            ("ChevronUp", Glyphs.ChevronUp, 12), ("ChevronStart", Glyphs.ChevronStart, 12), ("ChevronEnd", Glyphs.ChevronEnd, 12),
            ("Close", Glyphs.Close, 16), ("Clear", Glyphs.Clear, 12), ("Add", Glyphs.Add, 12), ("More", Glyphs.More, 16),
            ("Search", Glyphs.Search, 16), ("Dot", Glyphs.Dot, 12),
            ("CaretUp", Glyphs.CaretUp, 12), ("CaretDown", Glyphs.CaretDown, 12), ("CaretStart", Glyphs.CaretStart, 12),
            ("CaretEnd", Glyphs.CaretEnd, 12), ("Reveal", Glyphs.Reveal, 12),
            ("SortAscending", Glyphs.SortAscending, 16), ("SortDescending", Glyphs.SortDescending, 16),
            ("InfoBadge", Glyphs.InfoBadge, 16), ("SuccessBadge", Glyphs.SuccessBadge, 16), ("WarningBadge", Glyphs.WarningBadge, 16),
            ("ErrorBadge", Glyphs.ErrorBadge, 16),
            ("ToastInfo", Glyphs.ToastInfo, 20), ("ToastSuccess", Glyphs.ToastSuccess, 20), ("ToastWarning", Glyphs.ToastWarning, 20),
            ("ToastError", Glyphs.ToastError, 20),
        ];
        var rasterizer = new OutlineRasterizer();
        foreach ((string name, VectorPath path, int size) in glyphs)
        {
            Assert.IsFalse(path.IsEmpty, name);
            Assert.AreEqual(new Rect(0, 0, size, size), path.ViewBox, name);
            Assert.IsTrue(path.Bounds.X >= 0 && path.Bounds.Y >= 0 && path.Bounds.Right <= size && path.Bounds.Bottom <= size,
                name + " lies inside its box: " + path.Bounds.X + ", " + path.Bounds.Y + ", " + path.Bounds.Right + ", " + path.Bounds.Bottom);
            Assert.AreEqual(name is "ChevronStart" or "ChevronEnd" or "CaretStart" or "CaretEnd", path.MirroredWhenRightToLeft, name);
        }

        static int At(OutlineRasterizer r, VectorPath path, float x, float y)
        {
            r.Begin(new OutlineTransform(4, 0, 0, 4, 0, 0)); // Four pixels per unit.
            r.Append(path.Commands, path.Coordinates);
            GlyphBitmap mask = r.Finish();
            int px = (int)(x * 4) - mask.Left, py = (int)(y * 4) - mask.Top;
            return px >= 0 && py >= 0 && px < mask.Width && py < mask.Height ? mask.Coverage[py * mask.Width + px] : 0;
        }

        // A few points of the official drawings: on the stroke, and in the openings.
        Assert.AreEqual(255, At(rasterizer, Glyphs.Checkmark, 5, 8), "the check mark's joint");
        Assert.AreEqual(255, At(rasterizer, Glyphs.Clear, 6, 6), "the cross's centre");
        Assert.AreEqual(255, At(rasterizer, Glyphs.Add, 6, 6), "the plus's centre");
        Assert.AreEqual(255, At(rasterizer, Glyphs.Dot, 6, 6));
        foreach (VectorPath caret in new[] { Glyphs.CaretUp, Glyphs.CaretDown, Glyphs.CaretStart, Glyphs.CaretEnd })
            Assert.AreEqual(255, At(rasterizer, caret, caret.Bounds.X + caret.Bounds.Width / 2, caret.Bounds.Y + caret.Bounds.Height / 2), "a caret is solid");
        foreach (VectorPath badge in new[] { Glyphs.InfoBadge, Glyphs.SuccessBadge, Glyphs.WarningBadge, Glyphs.ErrorBadge })
            Assert.AreEqual(255, At(rasterizer, badge, 8, 1.5f), "the badge's circle");
        Assert.AreEqual(0, At(rasterizer, Glyphs.ErrorBadge, 8, 8), "the error badge's cross is cut out");
    }

    private static List<int> Covered(OutlineRasterizer r, VectorPath path, int level)
    {
        r.Begin(new OutlineTransform(4, 0, 0, 4, 0, 0));
        r.Append(path.Commands, path.Coordinates);
        GlyphBitmap mask = r.Finish();
        var pixels = new List<int>();
        for (int y = 0; y < mask.Height; y++)
        {
            for (int x = 0; x < mask.Width; x++)
            {
                if (mask.Coverage[y * mask.Width + x] >= level)
                    pixels.Add((y + mask.Top) * 1000 + x + mask.Left);
            }
        }

        return pixels;
    }

    [TestMethod]
    public void AGlyphIsCreatedOnce()
    {
        VectorPath first = Glyphs.ChevronDown;
        VectorPath second = Glyphs.ChevronDown;
        Assert.IsTrue(ReferenceEquals(first, second));
    }

    [TestMethod]
    public void ReplayedFramesWithPathsEqualFullRepaintsInBothDirections()
    {
        var changing = new Signal<Color>(Red);
        StackLayout? moving = null;
        Node Content() => Column(
            Row(Icon(Glyphs.Checkmark), Icon(Glyphs.ChevronEnd).Color(Blue), Text("Label")).Gap(4),
            new Canvas(60, 30, c =>
            {
                c.FillPath(VectorPath.Parse("M0 0 L10 0 L5 8 Z", FillRule.EvenOdd), new Point(2.3f, 1.6f), 1.5f, Red);
                c.StrokePath(Glyphs.Search, new Point(30, 0), 1, Blue, 1, StrokeJoin.Round, StrokeCap.Round);
            }),
            moving = Stack(Icon(Glyphs.Close).Color(changing)).Padding(2),
            Stack(Icon(Glyphs.More)).Width(10).Height(10).Clip());

        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            using var ui = Harness.Open(() => Content().Direction(direction), scale: 1.5f);
            int patched = ui.Host.PatchedFrames;
            changing.Value = changing.Value == Red ? Blue : Red;
            ui.Settle();
            PaintContext paint = ui.Host.PaintContext!;
            Assert.IsTrue(paint.ReplayedNodes > 0 || ui.Host.PatchedFrames > patched, "the unchanged nodes were replayed or kept");
            MonoSprite[] retained = ui.Scene.MonoSprites.ToArray();
            Batch[] batches = ui.Scene.Batches.ToArray();
            ui.Host.InvalidatePaint();
            ui.Settle();
            Assert.AreEqual(0, paint.ReplayedNodes);
            CollectionAssert.AreEqual(ui.Scene.MonoSprites.ToArray(), retained, direction + ": sprites");
            CollectionAssert.AreEqual(ui.Scene.Batches.ToArray(), batches, direction + ": batches");
            _ = moving;
        }
    }

    [TestMethod]
    public void FramesThatPaintCachedPathsAllocateNothing()
    {
        var hover = new Signal<Color>(Red);
        var canvas = new Canvas(200, 40, c =>
        {
            c.FillPath(Glyphs.Checkmark, new Point(0, 0), 1, Red);
            c.StrokePath(Glyphs.Search, new Point(20, 0), 2, Blue, 1, StrokeJoin.Round, StrokeCap.Round);
        });
        using var ui = Harness.Open(() => Column(canvas, Row(Icon(Glyphs.ChevronDown).Color(hover), Icon(Glyphs.Add))), scale: 2);

        void Round()
        {
            canvas.Repaint();
            hover.Value = hover.Value == Red ? Blue : Red;
            ui.Settle();
            ui.Host.InvalidatePaint(); // A full repaint too, as after a theme change.
            ui.Settle();
        }

        for (int i = 0; i < 4; i++)
            Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
            Round();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [TestMethod]
    public void AnAnimatedScaleAllocatesNothingOnceTheAtlasIsAtItsBudget()
    {
        // Every frame rasterises the icon at a new size (as a scale transition does), forever: once the atlas has
        // reached its budget and recycles pages, a frame allocates nothing.
        int frame = 0;
        var canvas = new Canvas(64, 64, c => c.FillPath(Glyphs.Search, new Point(0, 0), 2 + frame % 1000 / 1000f, Red));
        using var ui = Harness.Open(() => Column(canvas), maxTextureSize: 128);
        ui.Host.Atlas!.BudgetBytes = 4 * 128 * 128;
        for (frame = 1; frame < 1000; frame++) // Until the cache's tables have grown to their size at the budget.
        {
            canvas.Repaint();
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (; frame < 1400; frame++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.IsTrue(ui.Host.Atlas.Paths!.RasterizeCount >= 1399, "every frame rasterised");
    }

    /// <summary>An arc that turns and grows every frame, as an indeterminate progress ring's, rebuilt in one builder.</summary>
    private static void Arc(PathBuilder builder, int frame, float radius)
    {
        float p = frame % 120 / 120f;
        builder.Clear().AddArc(new Point(radius + 2, radius + 2), radius, p * 900 - 90, 10 + 170 * MathF.Sin(p * MathF.PI));
    }

    [TestMethod]
    [DataRow(1f, 14f)]
    [DataRow(2f, 14f)]
    [DataRow(2f, 120f)]
    public void AShapeRebuiltEveryFrameInABuilderAllocatesNothingAndKeepsItsAtlasSpace(float scale, float radius)
    {
        // A builder painted every frame redraws its own atlas slot: no Path, no new cache entry, no growing atlas.
        var builder = new PathBuilder();
        int frame = 0;
        var canvas = new Canvas(2 * radius + 4, 2 * radius + 4, c =>
        {
            Arc(builder, frame, radius);
            c.StrokePath(builder, default, 1, Red, 3, StrokeJoin.Round, StrokeCap.Round);
        });
        using var ui = Harness.Open(() => Column(canvas, Text("label")), scale: scale);
        for (frame = 1; frame < 240; frame++) // Two cycles, so that the slot has grown to the largest arc.
        {
            canvas.Repaint();
            ui.Settle();
        }

        AtlasAllocator allocator = ui.Host.Atlas!.Allocator;
        (long bytes, int pages, int slots) = (allocator.Bytes, allocator.PageCount, allocator.LiveSlots);
        int cached = ui.Host.Atlas.Paths!.Count;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (; frame < 600; frame++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual((bytes, pages, slots), (allocator.Bytes, allocator.PageCount, allocator.LiveSlots), "the atlas holds as much as before");
        Assert.AreEqual(cached, ui.Host.Atlas.Paths.Count, "nothing is cached by geometry");
        Assert.AreEqual(1, builder.Masks!.Count, "one slot, redrawn in place");
    }

    [TestMethod]
    public void ABuilderPaintsWhatItsPathWouldAndEqualsAFullRepaintWhenReplayed()
    {
        var builder = new PathBuilder();
        VectorPath reference = null!;
        var other = new Signal<Color>(Red);
        int frame = 30;
        var canvas = new Canvas(40, 40, c =>
        {
            Arc(builder, frame, 14);
            reference = builder.ToPath();
            c.StrokePath(builder, new Point(1.3f, 0.6f), 1, Red, 3, StrokeJoin.Round, StrokeCap.Round);
            c.StrokePath(reference, new Point(1.3f, 0.6f), 1, Blue, 3, StrokeJoin.Round, StrokeCap.Round);
        });
        using var ui = Harness.Open(() => Column(canvas, Icon(Glyphs.Add).Color(other)), scale: 1.5f);
        MonoSprite fromBuilder = ui.Scene.MonoSprites[0], fromPath = ui.Scene.MonoSprites[1];
        Assert.AreEqual(fromPath.Bounds, fromBuilder.Bounds);
        CollectionAssert.AreEqual(Mask(ui, fromPath), Mask(ui, fromBuilder), "the same coverage as the path's cached mask");

        // The canvas replays while something else changes, then the arc changes and the canvas paints again.
        foreach (int next in new[] { 30, 31, 31, 90 })
        {
            if (next != frame)
            {
                frame = next;
                canvas.Repaint();
            }

            other.Value = other.Value == Red ? Blue : Red;
            ui.Settle();
            MonoSprite[] retained = ui.Scene.MonoSprites.ToArray();
            byte[] mask = Mask(ui, retained[0]);
            ui.Host.InvalidatePaint();
            ui.Settle();
            CollectionAssert.AreEqual(ui.Scene.MonoSprites.ToArray(), retained, "sprites");
            CollectionAssert.AreEqual(Mask(ui, ui.Scene.MonoSprites[0]), mask, "the builder's mask");
        }
    }

    [TestMethod]
    public void ABuilderPaintedInALoopDrawsEveryShapeAndThenAllocatesNothing()
    {
        // One builder reused for nine shapes in a frame: nine slots, every one drawn, kept for the next frames.
        var builder = new PathBuilder();
        int frame = 0;
        var canvas = new Canvas(400, 40, c =>
        {
            for (int i = 0; i < 9; i++)
            {
                builder.Clear().AddCircle(new Point(8, 8), 3 + (i + frame) % 5);
                c.FillPath(builder, new Point(i * 40, 0), 1, Red);
            }
        });
        using var ui = Harness.Open(() => canvas);
        Assert.AreEqual(9, ui.Scene.MonoSprites.Length);
        Assert.AreEqual(9, builder.Masks!.Count);
        for (frame = 1; frame < 10; frame++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (; frame < 30; frame++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(9, ui.Scene.MonoSprites.Length);
        Assert.AreEqual(9, builder.Masks.Count);
    }

    [TestMethod]
    public void ABuilderPaintedTwiceInAFrameTakesTwoSlotsAndEmptyShapesNone()
    {
        var builder = new PathBuilder();
        var canvas = new Canvas(80, 40, c =>
        {
            builder.Clear().AddCircle(new Point(8, 8), 6);
            c.FillPath(builder, default, 1, Red);
            builder.Clear().AddCircle(new Point(8, 8), 4);
            c.FillPath(builder, new Point(30, 0), 1, Blue);
            builder.Clear().MoveTo(3, 3);
            c.FillPath(builder, new Point(60, 0), 1, Blue); // A lone move: nothing to draw.
        });
        using var ui = Harness.Open(() => canvas);
        Assert.AreEqual(2, ui.Scene.MonoSprites.Length);
        Assert.AreNotEqual(ui.Scene.MonoSprites[0].Source, ui.Scene.MonoSprites[1].Source);
        Assert.AreEqual(2, builder.Masks!.Count);
        Assert.AreEqual(255, Coverage(ui, ui.Scene.MonoSprites[0], 8, 8));
        Assert.AreEqual(255, Coverage(ui, ui.Scene.MonoSprites[1], 38, 8));
    }
}
