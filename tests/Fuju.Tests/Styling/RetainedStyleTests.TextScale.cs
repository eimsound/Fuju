using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>The system's text scale (<see cref="SystemAppearance.TextScale"/>) and interface font, followed live.</summary>
public sealed partial class RetainedStyleTests
{
    [TestMethod]
    public void TheSystemsTextScaleEnlargesOnlyTextAndAReplayedFrameEqualsAFullRepaint()
    {
        TextNode label = null!, heading = null!;
        StackLayout box = null!;
        using var ui = Harness.Open(() => Column(
            label = Text("Hello"),
            heading = Text("Heading").FontSize(28),
            box = Stack().Width(50).Height(20)).AlignItems(Align.Start), width: 400, height: 300);
        float size = label.ResolvedSize;
        Size labelSize = label.Size;
        Assert.AreEqual(28f, heading.ResolvedSize);

        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { TextScale = 1.5f };
        SettleComparing(ui, "a larger text scale");
        Assert.AreEqual(size * 1.5f, label.ResolvedSize, "the theme's size, scaled");
        Assert.AreEqual(42f, heading.ResolvedSize, "an explicit size, scaled");
        Assert.IsGreaterThan(labelSize.Height, label.Size.Height, "laid out again, taller");
        Assert.IsGreaterThan(labelSize.Width, label.Size.Width);
        Assert.AreEqual(new Size(50, 20), box.Size, "nothing but text is scaled");
        Assert.AreEqual(1.5f, ui.Host.TextScale);

        // Idle frames at the new scale allocate nothing, counted from the second: the first warms the call sites.
        ui.Settle();
        long before = 0;
        for (int i = 0; i <= 20; i++)
        {
            if (i == 1)
                before = GC.GetAllocatedBytesForCurrentThread();
            ui.Host.InvalidatePaint();
            ui.Window.FrameAtSameTime();
        }
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "repainting scaled text allocates nothing");

        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { TextScale = 1 };
        SettleComparing(ui, "back to designed sizes");
        Assert.AreEqual(size, label.ResolvedSize);
        Assert.AreEqual(labelSize, label.Size);

        // 0 (unreported) and nonsense both mean as designed, and change nothing.
        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { TextScale = float.NaN };
        ui.Settle();
        Assert.AreEqual(size, label.ResolvedSize);
    }

    [TestMethod]
    public void ANewInterfaceFontResolvesFontsAgainAndTheTextScaleReachesPopups()
    {
        TextNode label = null!, inside = null!;
        var open = new Signal<bool>(true);
        using var ui = Harness.Open(() => Column(
            label = Text("Hello"),
            ShowPopup(() => open.Value, () => inside = Text("In a popup"))), width: 400, height: 300);
        ui.Settle();
        Assert.IsNotNull(inside);
        float size = inside.ResolvedSize;
        int shapes = ui.Text.ShapeCalls;

        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { InterfaceFontFamily = "Cantarell" };
        ui.Settle();
        Assert.IsGreaterThan(shapes, ui.Text.ShapeCalls, "the text is laid out again with the fonts resolved again");
        Assert.AreEqual(size, inside.ResolvedSize, "a new font alone changes no size");

        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { InterfaceFontFamily = "Cantarell", TextScale = 2 };
        ui.Settle();
        Assert.AreEqual(size * 2, inside.ResolvedSize, "a popup follows its window's text scale");
        Assert.AreEqual(label.ResolvedSize, inside.ResolvedSize);

        // A popup opened while the scale is already set lays out at it from the start.
        open.Value = false;
        ui.Settle();
        open.Value = true;
        ui.Settle();
        Assert.AreEqual(size * 2, inside.ResolvedSize, "a new popup takes the scale in effect");
        AppTheme.Reset();
    }
}
