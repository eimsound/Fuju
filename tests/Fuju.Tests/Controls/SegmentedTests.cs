using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class SegmentedTests
{
    private static List<Quad> Pills(Harness ui)
    {
        Color accent = ui.Host.PaintEnvironment.Theme.Get(SegmentedStyles.SelectionIndicator);
        var pills = new List<Quad>();
        foreach (Quad q in ui.Scene.Quads)
        {
            if (q.Background with { A = accent.A } == accent && q.Bounds.Height == SegmentedStyles.IndicatorHeight)
                pills.Add(q);
        }

        return pills;
    }

    [TestMethod]
    public void ThePillGrowsInPlaceUnderTheNewSegment()
    {
        var selected = new Signal<int>(0);
        SegmentedNode node = null!;
        using Harness ui = Harness.Open(() => Column(node = Segmented(() => selected.Value, i => selected.Value = i,
            SegmentedItem("Day"), SegmentedItem("Week"), SegmentedItem("Month"))));
        selected.Value = 2;
        Step(ui, 4);
        Rect segment = new(UITest.CenterOf(node.SegmentButtons[2]).X - (node.SegmentButtons[2].Size.Width / 2), 0, node.SegmentButtons[2].Size.Width, 0);
        Assert.HasCount(1, Pills(ui));
        Quad growing = Pills(ui)[0];
        Assert.IsTrue(growing.Bounds.Width is >= 4 and < 16, $"{growing.Bounds.Width} px wide");
        Assert.AreEqual(segment.X + (segment.Width / 2), growing.Bounds.X + (growing.Bounds.Width / 2), 0.5f);
        Assert.IsLessThan(1f, growing.Background.A);
        Finish(ui);
        Assert.AreEqual(16, Pills(ui)[0].Bounds.Width);

        selected.Value = -1;
        Finish(ui);
        Assert.AreEqual(-1, node.Selected);
        Assert.IsEmpty(Pills(ui));
    }

    [TestMethod]
    public void TheArrowsMoveAndSelectAmongTheSegmentsOfAListAndItsLabelsFollow()
    {
        var items = new StateList<(int Id, string Name, bool On)> { (1, "Day", true), (2, "Week", false), (3, "Month", true) };
        var selected = new Signal<int>(1);
        SegmentedNode node = null!;
        using Harness ui = Harness.Open(() => Column(node = Segmented(() => items, i => i.Id, i => SegmentedItem(i.Name, isEnabled: () => i.On),
            () => selected.Value, k => selected.Value = k)));
        ui.Window.Tab();
        PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual(1, selected.Value, "an arrow with Shift is not the control's");
        PressKey(ui, NamedKey.ArrowRight);
        Assert.AreEqual(3, selected.Value, "the disabled one is skipped");
        items[1] = (2, "Fortnight", true);
        Finish(ui);
        PressKey(ui, NamedKey.ArrowLeft);
        Assert.AreEqual(2, selected.Value);
        Assert.AreEqual("Fortnight", ui.FindAccessible(SemanticRole.RadioButton, "Fortnight").Name);
        Assert.AreEqual(1, node.Selected);
    }
}
