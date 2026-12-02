using Fuju.Apple.Tests.EndToEnd;
using Fuju.Apple.Tests.Support;
using Fuju.Graphics;
using static Fuju.UI;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// Fading without an offscreen layer with real text (Core Text's glyph boxes) on Metal: which faded content draws
/// without a layer, and that it looks as the layer would, within a level.
/// </summary>
[TestClass]
public sealed class OpacityWithoutLayerTests
{
    public TestContext TestContext { get; set; } = null!;

    private static (int Composites, Image Pixels) Render(Func<Node> content)
    {
        using var platform = new OffscreenPlatform { Scale = 2 };
        WindowHost host = WindowHost.Open(platform, new Window("Fade", new Size(240, 120), content) { Background = Color.White });
        try
        {
            platform.Windows[0].Settle();
            return (host.Scene.LayerComposites.Length, platform.Windows[0].Image);
        }
        finally
        {
            host.Close();
        }
    }

    [TestMethod]
    public void AFadedIconAndAFadedWordLookAsThroughALayer()
    {
        // The same content faded, and with a white background of nearly no opacity under it (over the white window),
        // which overlaps everything and so keeps the fade a layer: the pixels must agree within a level or two.
        static Node Content(bool forceLayer)
        {
            RowLayout row = Row(Icon(Glyphs.Add).Width(16).Height(16), Text("Fade")).Gap(12);
            if (forceLayer)
                row.Background(Color.Rgb(255, 255, 255).WithAlpha(1 / 255f));
            return Column(row.Opacity(0.5f)).Padding(8);
        }

        (int composites, Image faded) = Render(() => Content(false));
        TestContext.WriteLine("composites for a faded icon and word: " + composites);
        (int layered, Image reference) = Render(() => Content(true));
        TestContext.WriteLine("composites with the faint background: " + layered);
        Assert.AreEqual(0, composites, "an icon and a word on one line overlap nothing: no layer");
        Assert.AreEqual(1, layered, "the faint background overlaps them: a layer");
        int worst = 0;
        for (int y = 0; y < faded.Height; y++)
        {
            for (int x = 0; x < faded.Width; x++)
                worst = Math.Max(worst, faded[x, y].MaxDifference(reference[x, y]));
        }

        TestContext.WriteLine("largest difference: " + worst);
        Assert.IsLessThanOrEqualTo(2, worst);
    }
}
