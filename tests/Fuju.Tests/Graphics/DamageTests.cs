using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

/// <summary>
/// What a frame changes on the surface (<see cref="DamageTracker"/>): only what differs is damaged, everything that
/// differs is, and drawing only the damage over the last frame gives the pixels of drawing everything.
/// </summary>
[TestClass]
public sealed class DamageTests
{
    private static readonly PixelSize Surface = new(640, 480);

    private static Scene Finished(Action<Scene> build)
    {
        var scene = new Scene();
        build(scene);
        scene.Finish();
        return scene;
    }

    private static Quad Box(float x, float y, float w, float h, Color color) =>
        new() { Bounds = new Rect(x, y, w, h), Background = color };

    private static void Cards(Scene scene)
    {
        scene.Add(Box(0, 0, 640, 480, new Color(0.9f, 0.9f, 0.9f, 1)));
        for (int i = 0; i < 6; i++)
            scene.Add(Box(20 + i * 100, 40, 80, 60, new Color(0.2f, 0.4f, 0.8f, 1)));
    }

    /// <summary>A tracker that has seen one full frame of <see cref="Cards"/>.</summary>
    private static DamageTracker Warm()
    {
        var damage = new DamageTracker();
        Assert.AreEqual(DamageKind.Full, damage.Compute(Finished(Cards), Surface, Color.White), "the first frame is full");
        return damage;
    }

    private static PixelRect Bounds(ReadOnlySpan<PixelRect> rects)
    {
        PixelRect all = default;
        foreach (PixelRect r in rects)
            all = all.Union(r);
        return all;
    }

    private static string Format(PixelRect r) => $"({r.X}, {r.Y}) {r.Width}x{r.Height}";

    private static void AssertDisjointWithin(ReadOnlySpan<PixelRect> rects, PixelSize size)
    {
        var surface = new PixelRect(0, 0, size.Width, size.Height);
        for (int i = 0; i < rects.Length; i++)
        {
            Assert.IsFalse(rects[i].IsEmpty, "no empty rectangle");
            Assert.IsTrue(surface.Contains(rects[i]), "within the surface: " + Format(rects[i]));
            for (int j = i + 1; j < rects.Length; j++)
                Assert.IsFalse(rects[i].Intersects(rects[j]), $"{Format(rects[i])} and {Format(rects[j])} overlap");
        }
    }

    [TestMethod]
    public void AMoveDamagesWhereThingsWereAndWhereTheyAre()
    {
        DamageTracker damage = Warm();
        damage.Compute(Finished(s => { Cards(s); s.Add(Box(10, 300, 20, 20, Color.Black)); }), Surface, Color.White);
        damage.Compute(Finished(s => { Cards(s); s.Add(Box(500, 400, 20, 20, Color.Black)); }), Surface, Color.White);
        ReadOnlySpan<PixelRect> rects = damage.Rects;
        AssertDisjointWithin(rects, Surface);
        bool old = false, now = false;
        foreach (PixelRect r in rects)
        {
            old |= r.Contains(new PixelRect(10, 300, 20, 20));
            now |= r.Contains(new PixelRect(500, 400, 20, 20));
        }

        Assert.IsTrue(old && now, "both places");
        Assert.IsTrue(damage.DamagedPixels <= 4 * 64 * 64, "two small places, not the span between them: " + damage.DamagedPixels);
    }

    [TestMethod]
    public void ReversingTheFirstTriangleChangesTheWindingAndDamagesThePath()
    {
        Point a = new(0, 0), b = new(20, 0), c = new(0, 20);
        Scene Build(Point first, Point second) => Finished(scene =>
            scene.Add(new PathFill { Bounds = new Rect(100, 100, 20, 20), Color = Color.Black },
                [new PathPiece(6, false, 1f)], [first, second, c, a, b, c]));

        // The two triangles cover the same area. With opposite windings they cancel under the non-zero rule.
        var damage = new DamageTracker();
        damage.Compute(Build(a, b), Surface, Color.White);
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Build(b, a), Surface, Color.White));
        Assert.IsTrue(Bounds(damage.Rects).Contains(new PixelRect(100, 100, 20, 20)));
    }

    [TestMethod]
    public void TexelsWrittenUnderASpriteDamageItAndOnlyIt()
    {
        var texture = new TextureId(7);
        void Sprites(Scene scene)
        {
            Cards(scene);
            scene.Add(new MonoSprite { Bounds = new Rect(100, 300, 16, 16), Texture = texture, Source = new Rect(0, 0, 16, 16), Color = Color.Black });
            scene.Add(new MonoSprite { Bounds = new Rect(400, 300, 16, 16), Texture = texture, Source = new Rect(32, 0, 16, 16), Color = Color.Black });
        }

        var damage = new DamageTracker();
        damage.Compute(Finished(Sprites), Surface, Color.White);
        damage.TextureChanged(texture, new PixelRect(200, 200, 8, 8)); // Texels no sprite samples.
        DamageKind kind = damage.Compute(Finished(Sprites), Surface, Color.White);
        Assert.AreEqual(DamageKind.None, kind, kind + ": " + string.Join(" ", damage.Rects.ToArray().Select(Format)));

        damage.TextureChanged(texture, new PixelRect(36, 4, 4, 4)); // Under the second sprite.
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(Sprites), Surface, Color.White));
        PixelRect all = Bounds(damage.Rects);
        Assert.IsTrue(all.Contains(new PixelRect(400, 300, 16, 16)), "the sprite drawing them");
        Assert.IsFalse(all.Intersects(new PixelRect(100, 300, 16, 16)), "not the other one");

        Assert.AreEqual(DamageKind.None, damage.Compute(Finished(Sprites), Surface, Color.White), "reported once");

        damage.TextureChanged(texture, default); // The whole texture: destroyed, replaced or created again.
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(Sprites), Surface, Color.White));
        Assert.IsTrue(Bounds(damage.Rects).Contains(new PixelRect(100, 300, 316, 16)), "both");
    }

    [TestMethod]
    public void AChangeUnderABackdropBlurDamagesAllItReadsInOneRectangle()
    {
        void Blurred(Scene scene, Color dot)
        {
            Cards(scene);
            scene.Add(Box(150, 150, 4, 4, dot)); // Under the blur's reach, outside its panel.
            uint effect = scene.AddLayerEffect([EffectPass.Blur(6, EffectSource.Backdrop)]);
            scene.PushLayer(new LayerOptions
            {
                Opacity = 1,
                Effect = effect,
                HasShape = true,
                Shape = new ClipRect { Bounds = new Rect(170, 170, 200, 120), CornerRadii = new CornerRadii(8) },
            });
            scene.Add(Box(170, 170, 200, 120, new Color(1, 1, 1, 0.3f)));
            scene.PopLayer();
            scene.Add(Box(600, 450, 10, 10, Color.Black)); // Far away: its own rectangle.
        }

        var damage = new DamageTracker();
        damage.Compute(Finished(s => Blurred(s, Color.Black)), Surface, Color.White);
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(s => Blurred(s, new Color(1, 0, 0, 1))), Surface, Color.White));
        ReadOnlySpan<PixelRect> rects = damage.Rects;
        AssertDisjointWithin(rects, Surface);
        float reach = LayerComposite.ComputeBlurReach(6);
        var read = new PixelRect(169 - (int)reach, 169 - (int)reach, 202 + 2 * (int)reach, 122 + 2 * (int)reach);
        bool inOne = false;
        foreach (PixelRect r in rects)
            inOne |= r.Contains(read);
        Assert.IsTrue(inOne, "everything the blur reads lies in one rectangle");
        Assert.IsFalse(Bounds(rects).Intersects(new PixelRect(600, 450, 10, 10)), "the far box did not change");
    }

    [TestMethod]
    public void AChangeUnderACustomShaderEffectDamagesAllItReadsInOneRectangle()
    {
        var shader = new EffectShader(EffectShader.CurrentContract, "fn fuju_effect(input: EffectInput) -> vec4<f32> { return fuju_input0(input.position); }"u8, [], []);

        void Shaded(Scene scene, Color dot)
        {
            Cards(scene);
            scene.Add(Box(145, 145, 4, 4, dot)); // 25 px outside panel, within sampleReach 30.
            uint effect = scene.AddLayerEffect([EffectPass.Shader(shader, input0: EffectSource.Backdrop, sampleReach: 30)]);
            scene.PushLayer(new LayerOptions
            {
                Opacity = 1,
                Effect = effect,
                HasShape = true,
                Shape = new ClipRect { Bounds = new Rect(170, 170, 200, 120), CornerRadii = new CornerRadii(8) },
            });
            scene.PopLayer();
            scene.Add(Box(600, 450, 10, 10, Color.Black));
        }

        var damage = new DamageTracker();
        damage.Compute(Finished(s => Shaded(s, Color.Black)), Surface, Color.White);
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(s => Shaded(s, new Color(0, 1, 0, 1))), Surface, Color.White));
        ReadOnlySpan<PixelRect> rects = damage.Rects;
        AssertDisjointWithin(rects, Surface);
        var read = new PixelRect(139, 139, 262, 182);
        bool inOne = false;
        foreach (PixelRect r in rects)
            inOne |= r.Contains(read);
        Assert.IsTrue(inOne, "everything the custom shader reads lies in one rectangle");
        Assert.IsFalse(Bounds(rects).Intersects(new PixelRect(600, 450, 10, 10)), "the far box did not change");
    }

    [TestMethod]
    public void SwappingInputsBetweenIdenticalParameterlessShaderPassesCausesDamage()
    {
        var shader = new EffectShader(EffectShader.CurrentContract, "fn fuju_effect(input: EffectInput) -> vec4<f32> { return fuju_input0(input.position); }"u8, [], []);

        Scene Build(bool swapped) => Finished(scene =>
        {
            Cards(scene);
            EffectPass pass0 = swapped
                ? EffectPass.Shader(shader, input0: EffectSource.Content, input1: EffectSource.Backdrop)
                : EffectPass.Shader(shader, input0: EffectSource.Backdrop, input1: EffectSource.Content);
            EffectPass pass1 = swapped
                ? EffectPass.Shader(shader, input0: EffectSource.Backdrop, input1: EffectSource.Content)
                : EffectPass.Shader(shader, input0: EffectSource.Content, input1: EffectSource.Backdrop);
            uint effect = scene.AddLayerEffect([pass0, pass1]);
            scene.PushLayer(new LayerOptions
            {
                Opacity = 1,
                Effect = effect,
                HasShape = true,
                Shape = new ClipRect { Bounds = new Rect(170, 170, 200, 120), CornerRadii = new CornerRadii(8) },
            });
            scene.Add(Box(170, 170, 200, 120, new Color(1, 1, 1, 0.5f)));
            scene.PopLayer();
        });

        var damage = new DamageTracker();
        Assert.AreEqual(DamageKind.Full, damage.Compute(Build(swapped: false), Surface, Color.White));
        Assert.AreEqual(DamageKind.None, damage.Compute(Build(swapped: false), Surface, Color.White));

        DamageKind swappedKind = damage.Compute(Build(swapped: true), Surface, Color.White);
        Assert.AreEqual(DamageKind.Partial, swappedKind);
        AssertDisjointWithin(damage.Rects, Surface);
        Assert.IsTrue(Bounds(damage.Rects).Contains(new PixelRect(170, 170, 200, 120)));
    }

    [TestMethod]
    public void WhatChangedSinceAnEarlierFrameIsTheUnionOfWhatEachFrameChanged()
    {
        Scene With(float x) => Finished(s => { Cards(s); s.Add(Box(x, 300, 10, 10, Color.Black)); });
        var damage = new DamageTracker();
        Assert.AreEqual(DamageKind.Full, damage.Compute(With(10), Surface, Color.White));
        long first = damage.Frame;
        damage.Compute(With(200), Surface, Color.White);
        damage.Compute(With(400), Surface, Color.White);
        Assert.AreEqual(first + 2, damage.Frame);

        Assert.IsTrue(damage.TryGetSince(first, out ReadOnlySpan<PixelRect> rects));
        AssertDisjointWithin(rects, Surface);
        foreach (int x in (ReadOnlySpan<int>)[10, 200, 400])
        {
            bool covered = false;
            foreach (PixelRect rect in rects)
                covered |= rect.Contains(new PixelRect(x, 300, 10, 10));
            Assert.IsTrue(covered, "where the box was at " + x);
        }

        Assert.IsTrue(damage.TryGetSince(damage.Frame, out rects) && rects.IsEmpty, "nothing since this frame");

        Assert.AreEqual(DamageKind.None, damage.Compute(With(400), Surface, Color.White));
        Assert.AreEqual(first + 2, damage.Frame, "an unchanged frame gets no number");
        Assert.IsTrue(damage.TryGetSince(first + 1, out rects) && !rects.IsEmpty, "an unchanged frame changes nothing in between");

        Assert.IsFalse(damage.TryGetSince(0, out _), "an unknown frame");
        Assert.IsFalse(damage.TryGetSince(damage.Frame + 1, out _), "a frame to come");
        damage.InvalidateAll();
        damage.Compute(With(400), Surface, Color.White);
        Assert.IsFalse(damage.TryGetSince(first + 2, out _), "across a whole frame");
        for (int i = 0; i < 9; i++)
            damage.Compute(With(i % 2 == 0 ? 20 : 30), Surface, Color.White);
        Assert.IsFalse(damage.TryGetSince(damage.Frame - 9, out _), "too old");
        Assert.IsTrue(damage.TryGetSince(damage.Frame - 3, out _));
    }
}
