using System.Numerics;
using Fuju.Graphics;
using Fuju.Testing;

namespace Fuju.TestSupport;

/// <summary>
/// Checks that the last pass of a layer effect is clipped by the whole chain of its composite's clip entries, each in its
/// own frame, as other primitives are: a blend-mode layer and an operator layer drawn inside two nested clips, the outer
/// one turned by 30 degrees with rounded corners and the inner one a plain rectangle, drawn by the renderer and by
/// <see cref="SoftwareRenderer"/>.
/// </summary>
internal static class EffectClipChecks
{
    public const int Size = 64;

    public static readonly Color Backdrop = new(0.2f, 0.6f, 0.9f, 1);

    private static readonly Rect s_outer = new(8, 8, 48, 48);
    private const float OuterRadius = 12;
    private static readonly Rect s_inner = new(12, 4, 40, 56);
    private static readonly AffineTransform s_turn = AffineTransform.CreateRotationDegrees(30, new Point(32, 32));

    public static void ALayerEffectIsClippedByTheWholeChainOfItsClipEntries(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        using var reference = new SoftwareRenderer();
        Assert.IsTrue(renderer.SupportsEffect(BlendModes.Shader), "The renderer runs the blend shader.");
        Assert.IsTrue(renderer.SupportsEffect(LayerOperators.Shader), "The renderer runs the operator shader.");
        foreach (bool replace in new[] { false, true })
        {
            Scene scene = BuildScene(replace);
            byte[] expected = Render(reference, scene);
            byte[] actual = Render(renderer, scene);
            string what = replace ? "Operator layer" : "Blend layer";
            for (int i = 0; i < expected.Length; i++)
            {
                if (Math.Abs(expected[i] - actual[i]) > 4)
                    Assert.Fail($"{what}: pixel ({i / 4 % Size}, {i / 4 / Size}) channel {i % 4} is {actual[i]}, the software renderer's result is {expected[i]}");
            }
        }
    }

    /// <summary>
    /// A backdrop over the target and a layer of one colour over all of it in the two clips, with a blend of the layer
    /// (Multiply) or an operator that replaces the backdrop (DestinationOut, which leaves a quarter of it at this opacity).
    /// </summary>
    public static Scene BuildScene(bool replace)
    {
        Assert.IsTrue(s_turn.TryInvert(out AffineTransform inverse));
        var scene = new Scene();
        uint effect = replace
            ? scene.AddLayerEffect(LayerOperators.Passes, LayerOperators.Parameters.AsSpan((int)LayerOperator.DestinationOut, 1))
            : scene.AddLayerEffect([EffectPass.Shader(BlendModes.Shader, 0, 1, EffectSource.Content, EffectSource.Backdrop)],
                [new Vector4((int)BlendMode.Multiply, 0, 0, 0)]);
        uint outer = scene.AddClip(new ClipRect
        {
            Bounds = s_turn.MapBounds(s_outer),
            Shape = s_outer,
            CornerRadii = new CornerRadii(OuterRadius),
            Frame = new DrawTransform(inverse),
        });
        uint inner = scene.AddClip(new ClipRect { Bounds = s_inner.Intersect(s_turn.MapBounds(s_outer)), Outer = outer });
        scene.Add(new Quad { Bounds = new Rect(0, 0, Size, Size), Background = Backdrop });
        scene.PushLayer(new LayerOptions { Opacity = 0.75f, Effect = effect, Clip = inner });
        scene.Add(new Quad { Bounds = new Rect(0, 0, Size, Size), Background = new Color(0.9f, 0.5f, 0.2f, 1) });
        scene.PopLayer();
        scene.Finish();
        return scene;
    }

    /// <summary>
    /// How far a pixel's centre lies inside both clips (negative outside either): the smaller of its distances to the
    /// turned rounded rectangle and the plain one.
    /// </summary>
    public static float DepthInsideClips(int x, int y)
    {
        Assert.IsTrue(s_turn.TryInvert(out AffineTransform inverse));
        Point p = inverse.Map(new Point(x + 0.5f, y + 0.5f));
        float half = s_outer.Width / 2;
        float qx = MathF.Abs(p.X - 32) - half + OuterRadius, qy = MathF.Abs(p.Y - 32) - half + OuterRadius;
        float sdf = MathF.Sqrt(MathF.Max(qx, 0) * MathF.Max(qx, 0) + MathF.Max(qy, 0) * MathF.Max(qy, 0)) +
            MathF.Min(MathF.Max(qx, qy), 0) - OuterRadius;
        float px = x + 0.5f, py = y + 0.5f;
        float plain = MathF.Min(MathF.Min(px - s_inner.X, s_inner.Right - px), MathF.Min(py - s_inner.Y, s_inner.Bottom - py));
        return MathF.Min(-sdf, plain);
    }

    private static byte[] Render(IRenderer renderer, Scene scene)
    {
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Transparent, pixels);
        return pixels;
    }
}
