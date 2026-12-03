using Fuju.Theming;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>What a text box has around its text: the header and description, and a text area's scroll bar.</summary>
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
    public void AHeaderSitsAboveTheFrameAndAHelpTextBelowIt()
    {
        TextEditorNode plain = null!, field = null!;
        using Harness ui = Harness.Open(() => Column(plain = TextField("x"), field = TextField("x").Header("Name").HelpText("As on your passport")).AlignItems(Align.Start));
        Frames(ui);
        float frame = plain.Size.Height;
        Assert.AreEqual(TextFieldStyles.MinHeight, frame);
        Assert.IsGreaterThan(frame + AppTheme.Design.TextFields.HeaderGap + 10, field.Size.Height, "the header, its gap and the help text come on top of the frame");
        Assert.AreEqual("Name", field.HeaderText);

        // The background and border are drawn for the frame only: the quads of the frame start below the header.
        Quad[] frames = ui.Scene.Quads.ToArray().Where(q => q.Bounds.Height == frame && q.Bounds.Width > 20).ToArray();
        Assert.IsNotEmpty(frames);
        Assert.IsTrue(frames.Any(q => q.Bounds.Y > field.Position.Y + AppTheme.Design.TextFields.HeaderGap), "a frame below the header");
        Assert.IsTrue(field.CaretLayer.Position.Y + field.Viewport.Position.Y > AppTheme.Design.TextFields.HeaderGap + 10, "the text is in the frame");

        ui.Window.Click(field);
        Frames(ui);
        Assert.IsTrue(field.IsFocused);
    }

    [TestMethod]
    public void ASingleLineFieldCentresItsLineInATallerFrame()
    {
        TextEditorNode field = null!, area = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("x").Height(80), area = TextArea("x").Height(80)).AlignItems(Align.Start));
        Frames(ui);
        float line = field.CaretLayer.Size.Height;
        float top = field.Viewport.Position.Y + field.CaretLayer.Position.Y;
        Assert.AreEqual(field.Size.Height / 2, top + line / 2, 1f, "the line is in the middle of the frame, whatever the font's line height");

        float areaTop = area.Viewport.Position.Y + area.CaretLayer.Position.Y;
        Assert.IsLessThan(area.Size.Height / 4, areaTop, "a text area keeps its first line at the top");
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

    [TestMethod]
    public void ATextAreaShowsAScrollBarWhenItsTextOverflows()
    {
        TextEditorNode area = null!;
        var document = new TextDocument(string.Join('\n', Enumerable.Range(0, 300).Select(i => "line " + i)));
        using Harness ui = Harness.Open(() => Column(area = TextArea(document).Height(200)));
        Frames(ui);
        ScrollBar bar = area.VerticalBar!;
        Assert.IsTrue(bar.IsVisible, "the text overflows");
        Assert.AreSame(area, bar.Owner);
        Assert.AreEqual(area.Size.Width - 1 - ScrollBar.EdgeMargin - bar.Thickness, bar.Position.X, 0.01f, "inside the border at the end edge");
        float thumb = bar.Thumb.Position.Y;
        ui.Window.Scroll(50, 50, 0, 1500);
        Frames(ui);
        Assert.IsGreaterThan(thumb, bar.Thumb.Position.Y, "the thumb follows the text");

        // Pressing the track below the thumb pages down.
        float before = area.ScrollOffset.Y;
        Point track = UITest.CenterOf(bar);
        ui.Window.Click(new Point(track.X, bar.Position.Y + area.Position.Y + bar.Size.Height - 16));
        Frames(ui);
        Assert.IsGreaterThan(before, area.ScrollOffset.Y);

        TextEditorNode short_ = null!;
        using Harness small = Harness.Open(() => Column(short_ = TextArea("one line").Height(200)));
        Frames(small);
        Assert.IsFalse(short_.VerticalBar!.IsVisible, "no bar for text that fits");
        Assert.IsNull(TextField("x").VerticalBar, "a single-line field has none");
    }
}
