using Fuju.Graphics;
using Fuju.Testing;

namespace Fuju.TestSupport;

/// <summary>
/// Checks of a renderer's blend modes (<see cref="BlendMode"/>): each of the sixteen over a backdrop of several colours and
/// alphas, drawn by the renderer and by <see cref="SoftwareRenderer"/>, whose blend functions are the W3C ones written out on
/// the CPU.
/// </summary>
internal static class BlendChecks
{
    private const int Cell = 16;
    private const int Columns = 4, Rows = 4;

    private static readonly Color[] s_backdrops =
    [
        new(0.2f, 0.6f, 0.9f, 1), new(0.9f, 0.5f, 0.1f, 1), new(0.5f, 0.1f, 0.7f, 0.5f), new(0.1f, 0.8f, 0.3f, 0.5f),
    ];

    // No source channel near 0 or 1, where ColorBurn and ColorDodge multiply the backdrop's rounding to 8 bits many times over,
    // and no source and backdrop channel that add up to near 1, where HardMix steps from 0 to 1.
    private static readonly Color[] s_sources =
    [
        new(0.7f, 0.35f, 0.45f, 1), new(0.3f, 0.8f, 0.6f, 1), new(0.75f, 0.35f, 0.5f, 0.5f), new(0.45f, 0.3f, 0.8f, 0.5f),
    ];

    public static void EachBlendModeIsDrawnAsTheSoftwareRendererDrawsIt(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        using var reference = new SoftwareRenderer();
        Assert.IsTrue(renderer.SupportsEffect(BlendModes.Shader), "The renderer runs the blend shader.");
        for (int m = 1; m <= (int)BlendMode.HardMix; m++)
        {
            if (m == (int)BlendMode.PlusLighter)
                continue; // A Plus operator layer, checked with the operators.
            Scene scene = BuildScene((BlendMode)m);
            byte[] expected = Render(reference, scene);
            byte[] actual = Render(renderer, scene);
            for (int i = 0; i < expected.Length; i++)
            {
                if (Math.Abs(expected[i] - actual[i]) > 4)
                    Assert.Fail($"Mode {m}: pixel ({i / 4 % (Columns * Cell)}, {i / 4 / (Columns * Cell)}) channel {i % 4} is {actual[i]}, the software renderer's blend gives {expected[i]}");
            }
        }
    }

    // The columns pair a backdrop with a source; the rows put the backdrop's four alphas under the source's.
    private static Scene BuildScene(BlendMode mode)
    {
        var scene = new Scene();
        uint effect = scene.AddLayerEffect(
            [EffectPass.Shader(BlendModes.Shader, 0, 1, EffectSource.Content, EffectSource.Backdrop)],
            [new System.Numerics.Vector4((int)mode, 0, 0, 0)]);
        for (int row = 0; row < Rows; row++)
        {
            for (int col = 0; col < Columns; col++)
            {
                var cell = new Rect(col * Cell, row * Cell, Cell, Cell);
                Color backdrop = s_backdrops[(col + row) % s_backdrops.Length];
                if (row != 3)
                    scene.Add(new Quad { Bounds = cell, Background = backdrop });
                scene.PushLayer(new LayerOptions
                {
                    Opacity = row == 2 ? 0.6f : 1,
                    Effect = effect,
                    HasShape = true,
                    Shape = new ClipRect { Bounds = cell, CornerRadii = col == 3 ? new CornerRadii(5) : default },
                });
                scene.Add(new Quad { Bounds = cell, Background = s_sources[col] });
                scene.PopLayer();
            }
        }

        scene.Finish();
        return scene;
    }

    private static byte[] Render(IRenderer renderer, Scene scene)
    {
        byte[] pixels = new byte[Columns * Cell * Rows * Cell * 4];
        renderer.RenderToPixels(scene, new PixelSize(Columns * Cell, Rows * Cell), Color.Transparent, pixels);
        return pixels;
    }
}
