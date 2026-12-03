using Fuju.Theming;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>Where a text box's text sits in its frame, as its neighbours see it.</summary>
[TestClass]
public sealed class TextFrameTests
{
    private static void Frames(Harness ui, int count = 3)
    {
        for (int i = 0; i < count && ui.Window.Frame(); i++)
        {
        }
    }

    [TestMethod]
    public void ALabelAlignedByBaselineBesideAFieldSitsOnTheFieldsText()
    {
        TextNode label = null!;
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(Row(label = Text("Name"), field = TextField("x").Header("Header").Height(80))
            .AlignItems(Align.Baseline)).AlignItems(Align.Start));
        Frames(ui);

        // Below the header, in the middle of the frame: wherever the field draws its text's first line.
        float fieldBaseline = field.BoundsInWindow.Y + field.Viewport.Position.Y + field.Editor.Layout.Paragraph(0).LineAt(0).Baseline;
        float labelBaseline = label.BoundsInWindow.Y + label.Layout!.Paragraph(0).LineAt(0).Baseline;
        Assert.IsGreaterThan(field.BoundsInWindow.Y + 30, fieldBaseline);
        Assert.AreEqual(fieldBaseline, labelBaseline, 0.01f);
    }
}
