using Fuju.Graphics;
using Fuju.Testing;

namespace Fuju.TestSupport;

/// <summary>
/// Checks of how a renderer paints the focal radial and the sweep gradients of a colour path
/// (<see cref="PathPaintKind.FocalRadialGradient"/>, <see cref="PathPaintKind.SweepGradient"/>), drawn against what
/// <see cref="SoftwareRenderer"/> draws, whose evaluation is written out on the CPU.
/// </summary>
internal static class GradientChecks
{
    private const int Size = 64, Square = 30;

    private static readonly GradientStop[] s_stops =
    [
        new(0, Color.Rgb(255, 0, 0)), new(0.4f, Color.Rgb(255, 220, 0)), new(1, Color.Rgb(0, 40, 255)),
    ];

    public static void FocalRadialAndSweepGradientsAreDrawnAsTheSoftwareRendererDrawsThem(Func<IRenderer> create)
    {
        var scene = new Scene();
        // A focus inside the end circle with a focal radius; a focus outside it, which a cone reaches only part of the square from.
        AddSquare(scene, 1, 1, Focal(0.35f, -0.25f, 0.2f));
        AddSquare(scene, 33, 1, Focal(1.6f, 0.2f, 0.1f));
        // A whole turn, and a part of one with its ends padded.
        AddSquare(scene, 1, 33, Sweep(0, MathF.Tau));
        AddSquare(scene, 33, 33, Sweep(MathF.PI / 4, 3 * MathF.PI / 2));
        scene.Finish();

        using IRenderer renderer = create();
        using var reference = new SoftwareRenderer();
        byte[] expected = Render(reference, scene), actual = Render(renderer, scene);
        int painted = 0, outliers = 0;
        for (int i = 0; i < expected.Length; i += 4)
        {
            if (expected[i + 3] != 0 && (expected[i] != 12 || expected[i + 1] != 12 || expected[i + 2] != 40))
                painted++;
            int worst = 0;
            for (int k = 0; k < 4; k++)
                worst = Math.Max(worst, Math.Abs(expected[i + k] - actual[i + k]));
            if (worst > 4)
            {
                // The edge of a cone or the seam of a sweep may fall on either side of a pixel's centre; no more than a few do.
                outliers++;
                Assert.IsTrue(outliers <= 12, $"pixel ({i / 4 % Size}, {i / 4 / Size}) is ({actual[i]}, {actual[i + 1]}, {actual[i + 2]}, {actual[i + 3]}), the software renderer draws ({expected[i]}, {expected[i + 1]}, {expected[i + 2]}, {expected[i + 3]})");
            }
        }

        Assert.IsTrue(painted > 2 * Square * Square, "the gradients are drawn");
    }

    /// <summary>A focal radial gradient whose end circle is the one inscribed in the square, in the unit circle's space.</summary>
    private static PathPaint Focal(float fx, float fy, float fr)
    {
        PathPaint paint = Mapped(PathPaintKind.FocalRadialGradient);
        paint.G = fx;
        paint.H = fy;
        paint.I = fr;
        return paint;
    }

    private static PathPaint Sweep(float start, float end)
    {
        PathPaint paint = Mapped(PathPaintKind.SweepGradient);
        paint.G = start;
        paint.H = end;
        return paint;
    }

    private static PathPaint Mapped(PathPaintKind kind)
    {
        const float radius = Square / 2f - 1;
        return new PathPaint
        {
            Kind = kind, Color = Color.White, StopCount = (uint)s_stops.Length,
            A = 1 / radius, D = 1 / radius, E = -Square / 2f / radius, F = -Square / 2f / radius,
        };
    }

    private static void AddSquare(Scene scene, float x, float y, PathPaint paint)
    {
        Point[] triangles = [new(0, 0), new(Square, 0), new(Square, Square), new(0, 0), new(Square, Square), new(0, Square)];
        scene.Add(new PathFill { Bounds = new Rect(x, y, Square, Square), Color = Color.White }, [new PathPiece(6, false, 1u)],
            triangles, [paint], s_stops);
    }

    private static byte[] Render(IRenderer renderer, Scene scene)
    {
        byte[] pixels = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), Color.Rgb(12, 12, 40), pixels);
        return pixels;
    }
}
