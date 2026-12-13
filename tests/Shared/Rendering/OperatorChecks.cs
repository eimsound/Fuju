using System.Numerics;
using Fuju.Graphics;
using Fuju.Testing;

namespace Fuju.TestSupport;

/// <summary>
/// Checks of a renderer's layer operators (<see cref="LayerOperator"/>): each of the eleven over backdrops and sources of
/// several alphas, with a faded layer and a rounded one, and a luma track matte, drawn by the renderer and by
/// <see cref="SoftwareRenderer"/>, whose operators are written out on the CPU.
/// </summary>
internal static class OperatorChecks
{
    private const int Cell = 16;
    private const int Columns = 4, Rows = 4;

    private static readonly Color[] s_backdrops =
    [
        new(0.2f, 0.6f, 0.9f, 1), new(0.9f, 0.5f, 0.1f, 1), new(0.5f, 0.1f, 0.7f, 0.5f), new(0.1f, 0.8f, 0.3f, 0.5f),
    ];

    private static readonly Color[] s_sources =
    [
        new(0.7f, 0.35f, 0.45f, 1), new(0.3f, 0.8f, 0.6f, 1), new(0.75f, 0.4f, 0.5f, 0.5f), new(0.45f, 0.4f, 0.8f, 0.5f),
    ];

    public static void EachOperatorIsDrawnAsTheSoftwareRendererDrawsIt(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        using var reference = new SoftwareRenderer();
        Assert.IsTrue(renderer.SupportsEffect(LayerOperators.Shader), "The renderer runs the operator shader.");
        for (int o = 0; o <= (int)LayerOperator.Minimum; o++)
            Compare(renderer, reference, BuildGrid((LayerOperator)o), new PixelSize(Columns * Cell, Rows * Cell), $"Operator {o}");
    }

    public static void ALumaTrackMatteIsDrawnAsTheSoftwareRendererDrawsIt(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        using var reference = new SoftwareRenderer();
        Compare(renderer, reference, BuildMatte(), new PixelSize(2 * Cell, Cell), "Track matte");
    }

    private static void Compare(IRenderer renderer, IRenderer reference, Scene scene, PixelSize size, string what)
    {
        byte[] expected = Render(reference, scene, size);
        byte[] actual = Render(renderer, scene, size);
        for (int i = 0; i < expected.Length; i++)
        {
            if (Math.Abs(expected[i] - actual[i]) > 4)
                Assert.Fail($"{what}: pixel ({i / 4 % size.Width}, {i / 4 / size.Width}) channel {i % 4} is {actual[i]}, the software renderer's result is {expected[i]}");
        }
    }

    // The columns pair a backdrop with a source (the last is rounded); the rows are the backdrop's alpha: opaque, half,
    // a faded layer and none.
    private static Scene BuildGrid(LayerOperator op)
    {
        var scene = new Scene();
        uint effect = scene.AddLayerEffect(LayerOperators.Passes, LayerOperators.Parameters.AsSpan((int)op, 1));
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
                scene.Add(new Quad { Bounds = new Rect(cell.X, cell.Y, Cell * 3 / 4, Cell), Background = s_sources[col] });
                scene.PopLayer();
            }
        }

        scene.Finish();
        return scene;
    }

    // A luma matte: a group holding a grey rectangle over half of it, then the content in a LumaIn layer over the group.
    private static Scene BuildMatte()
    {
        var scene = new Scene();
        uint effect = scene.AddLayerEffect(LayerOperators.Passes, LayerOperators.Parameters.AsSpan((int)LayerOperator.LumaIn, 1));
        scene.Add(new Quad { Bounds = new Rect(0, 0, 2 * Cell, Cell), Background = new Color(0.1f, 0.2f, 0.9f, 1) });
        scene.PushLayer(new LayerOptions { Opacity = 1 });
        scene.Add(new Quad { Bounds = new Rect(0, 0, Cell, Cell), Background = new Color(0.6f, 0.6f, 0.6f, 1) });
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(0, 0, 2 * Cell, Cell) },
        });
        scene.Add(new Quad { Bounds = new Rect(0, 0, 2 * Cell, Cell), Background = new Color(0.9f, 0.3f, 0.2f, 1) });
        scene.PopLayer();
        scene.PopLayer();
        scene.Finish();
        return scene;
    }

    private static byte[] Render(IRenderer renderer, Scene scene, PixelSize size)
    {
        byte[] pixels = new byte[size.Width * size.Height * 4];
        renderer.RenderToPixels(scene, size, Color.Transparent, pixels);
        return pixels;
    }
}
