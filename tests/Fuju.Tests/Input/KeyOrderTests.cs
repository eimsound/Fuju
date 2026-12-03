using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>
/// The order of key handling at a node: the application's <c>.OnKeyDown(...)</c> handlers first, then the node's own
/// behaviour as a control, whatever order the two were attached in; and typing into a text box stops at it.
/// </summary>
[TestClass]
public sealed class KeyOrderTests
{
    private static void Frames(Harness ui, int count = 3)
    {
        for (int i = 0; i < count; i++)
        {
            if (!ui.Window.Frame())
                return;
        }
    }

    [TestMethod]
    public void TheApplicationsHandlerRunsBeforeTheControlsWhicheverWasAttachedFirst()
    {
        double value = 50;
        int seen = 0;
        SliderNode slider = null!;
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(
            slider = Slider(() => value, v => value = v).OnKeyDown(e =>
            {
                seen++;
                e.Handled = e.Key.Named == NamedKey.ArrowRight;
            }),
            // The behaviour (.Selectable()) is attached after the handler here.
            text = Text("select me").OnKeyDown(e => e.Handled = e.Key.Named == NamedKey.ArrowRight).Selectable()));
        Assert.IsTrue(slider.Focus());
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.ArrowRight));
        Assert.AreEqual(50, value, "the application took ArrowRight before the slider moved");
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.ArrowLeft));
        Assert.AreEqual(49, value, "a press the application leaves goes on to the slider");
        Assert.AreEqual(2, seen);

        Assert.IsTrue(text.Focus());
        var selection = (SelectableText)text.Behavior!;
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift), "taken by the application");
        Assert.AreEqual(0, selection.SelectionEnd, "the selection did not extend");
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.End, KeyModifiers.Shift), "left to the selectable text");
        Assert.AreEqual(9, selection.SelectionEnd);
    }

    [TestMethod]
    public void SpaceTypedIntoAFieldInAScrollerIsTextNotPaging()
    {
        TextEditorNode field = null!;
        ScrollViewNode scroll = null!;
        using Harness ui = Harness.Open(() => scroll = ScrollView(Column(field = TextField(""), Spacer().Height(2000))).Height(200));
        ui.Window.Click(field);
        Frames(ui);
        Assert.IsFalse(ui.Window.KeyDown(Key.Space), "left to the platform, which makes text of it");
        ui.Window.Type(" ");
        Frames(ui);
        Assert.AreEqual(" ", field.Text);
        Assert.AreEqual(0, scroll.ScrollOffset.Y, "the scroller did not page");

        Assert.IsTrue(field.Focus());
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.PageDown), "the field's own page movement");
    }
}
