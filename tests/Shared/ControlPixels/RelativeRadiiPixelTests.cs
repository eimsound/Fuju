using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.ControlPixels;

/// <summary>
/// Start/end corner radii (<see cref="RelativeCornerRadii"/>) drawn by the platform's renderer: in each direction they
/// must draw exactly what the physical radii they resolve to draw, for the background and border, the clip of the
/// content, the elevation shadow and the focus visual; and the mirrored picture must be the left-to-right one flipped.
/// </summary>
[TestClass]
public sealed class RelativeRadiiPixelTests
{
    private static readonly Color Fill = Color.Rgb(0xD0, 0x40, 0x30);
    private static readonly Color Ink = Color.Rgb(0x20, 0x60, 0xC0);

    public static IEnumerable<object[]> Cases()
    {
        yield return [1f, ThemeMode.Light];
        yield return [1.5f, ThemeMode.Dark];
        yield return [2f, ThemeMode.Light];
    }

    // A box rounded on its start side with a border, a shadow and a focus ring, and a box rounded the same way that
    // clips a child filling it: every use of a node's radii. Every edge falls on whole device pixels at each scale (the
    // ring's bands at 2 and 4 px out), so the mirrored picture can be compared with the flipped one exactly.
    private static Node Scene(Func<StackLayout, StackLayout> round) => Column(
        round(Stack().Width(120).Height(48).Background(Fill).Border(2, Ink).Elevation(FluentElevation.Flyout)
            .Style(new Fuju.Styling.Style().Ring(Ink, 2, 4))),
        round(Stack(Stack().Width(120).Height(48).Background(Ink)).Width(120).Height(48).Clip())
    ).Padding(24).Gap(24);

    private static Image Render(float scale, ThemeMode mode, LayoutDirection direction, Func<StackLayout, StackLayout> round)
    {
        using var ui = new PixelUi(scale, mode, direction, new Size(220, 200), () => Scene(round));
        return ui.Image;
    }

    private static void AssertSame(Image expected, Image actual, bool flipped, string what)
    {
        Assert.AreEqual(expected.Width, actual.Width);
        int worst = 0, wx = 0, wy = 0;
        for (int y = 0; y < actual.Height; y++)
        {
            for (int x = 0; x < actual.Width; x++)
            {
                int d = expected[flipped ? expected.Width - 1 - x : x, y].MaxDifference(actual[x, y]);
                if (d > worst)
                    (worst, wx, wy) = (d, x, y);
            }
        }

        Assert.IsLessThanOrEqualTo(1, worst, what + ": largest difference " + worst + " at " + wx + ", " + wy);
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void StartAndEndCornersDrawTheirPhysicalCorners(float scale, ThemeMode mode)
    {
        Image ltr = Render(scale, mode, LayoutDirection.LeftToRight, static b => b.CornerRadius(RelativeCornerRadii.Start(16)));
        Image rtl = Render(scale, mode, LayoutDirection.RightToLeft, static b => b.CornerRadius(RelativeCornerRadii.Start(16)));
        Image left = Render(scale, mode, LayoutDirection.LeftToRight, static b => b.CornerRadius(new CornerRadii(16, 0, 0, 16)));
        Image right = Render(scale, mode, LayoutDirection.RightToLeft, static b => b.CornerRadius(new CornerRadii(0, 16, 16, 0)));
        string at = "scale " + scale + ", " + mode;
        AssertSame(left, ltr, flipped: false, at + ": start radii left to right");
        AssertSame(right, rtl, flipped: false, at + ": start radii right to left");
        AssertSame(ltr, rtl, flipped: true, at + ": the mirrored picture");

        // And physical radii do not mirror: the right-to-left picture of left corners is not the flipped one.
        Image physical = Render(scale, mode, LayoutDirection.RightToLeft, static b => b.CornerRadius(new CornerRadii(16, 0, 0, 16)));
        Assert.ThrowsExactly<AssertFailedException>(() => AssertSame(ltr, physical, flipped: true, "physical"));
    }
}
