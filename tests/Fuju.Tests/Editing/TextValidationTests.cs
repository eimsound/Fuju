using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>A text box's validation state: Fluent 2's Field message, the error border, accessibility, mirroring and paint.</summary>
[TestClass]
public sealed class TextValidationTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static void Frames(Harness ui, int count = 3)
    {
        for (int i = 0; i < count; i++)
        {
            if (!ui.Window.Frame())
                return;
        }
    }

    private static bool HasTextIn(Harness ui, Color color)
    {
        foreach (MonoSprite sprite in ui.Scene.MonoSprites)
        {
            if (sprite.Color == color)
                return true;
        }

        return false;
    }

    [TestMethod]
    public void AnErrorShowsItsMessageBelowTheBoxAndTurnsTheBorderRedUntilFocused()
    {
        var email = new Signal<string>("x");
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(
            field = TextField(() => email.Value, v => email.Value = v)
                .Validation(() => email.Value.Contains('@') ? Validation.None : Validation.Error("Enter an email address"))
                .Width(200),
            Button("other", () => { })).AlignItems(Align.Start), 400, 300);
        Theme theme = ui.Host.Theme;
        RowLayout row = field.ValidationRow!;
        float frameHeight = field.FrameBounds.Height;
        Assert.IsTrue(row.IsVisible);
        Assert.AreEqual(frameHeight + AppTheme.Design.TextFields.ValidationGap, row.Position.Y, "below the frame");
        Assert.AreEqual(frameHeight + AppTheme.Design.TextFields.ValidationGap + row.Size.Height, field.Size.Height);
        IconNode icon = Find<IconNode>(row);
        TextNode message = Find<TextNode>(row);
        Assert.IsGreaterThan(0f, icon.Size.Width);
        Assert.IsGreaterThan(icon.Position.X + icon.Size.Width, message.Position.X, "message sits after the icon");
        Assert.AreEqual(theme.Get(FluentColors.SystemFillColorCritical), field.PeekStyle().Border.Main, "red at rest");
        Assert.IsTrue(HasTextIn(ui, theme.Get(FluentColors.SystemFillColorCritical)), "the message is red");

        ui.Window.Click(field);
        Frames(ui);
        Assert.AreNotEqual(theme.Get(FluentColors.SystemFillColorCritical), field.PeekStyle().Border.Main, "focus keeps its own border");

        ui.Window.Type("@");
        Frames(ui);
        Assert.IsFalse(row.IsVisible, "valid: no message");
        Assert.AreEqual(frameHeight, field.Size.Height);
        ui.Window.Tab();
        Frames(ui);
        Assert.AreNotEqual(theme.Get(FluentColors.SystemFillColorCritical), field.PeekStyle().Border.Main, "the resting border comes back");
    }

    [TestMethod]
    public void WarningAndSuccessKeepTheBorderAndColourOnlyTheirIcons()
    {
        var state = new Signal<Validation>(Validation.Warning("Unusual"));
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(field = TextField("x").Validation(state).Width(200)));
        Theme theme = ui.Host.Theme;
        Color resting = field.PeekStyle().Border.Main;
        var icon = (IconNode)field.ValidationRow!.Children[0];
        Assert.AreEqual(Glyphs.ValidationWarning, icon.IconPath);
        Assert.IsTrue(HasTextIn(ui, theme.Get(FluentColors.TextFillColorSecondary)), "the message is secondary text");
        state.Value = Validation.Success("Available");
        Frames(ui);
        Assert.AreEqual(Glyphs.ValidationSuccess, icon.IconPath);
        Assert.AreEqual(resting, field.PeekStyle().Border.Main);
    }

    [TestMethod]
    public void AnErrorMarksTheBoxInvalidAndDescribesItBeforeTheHelpText()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(field = TextField("x").HelpText("Your work address").Validation(Validation.Error("Enter an email address"))));
        AccessibleElement? element = null;
        foreach (AccessibleElement e in ui.Host.ReadAccessibility()!.DescendantsAndSelf())
        {
            if (e.Node == field)
                element = e;
        }

        Assert.IsNotNull(element);
        Assert.IsTrue(element.IsInvalid);
        Assert.AreEqual("Enter an email address\nYour work address", element.Description);
    }

    [TestMethod]
    public void TheMessageIsAtTheStartEdgeInRightToLeftLayoutAndBelowItComesTheHelpText()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(field = TextField("x").HelpText("Help").Validation(Validation.Error("Wrong")).Width(200))
            .Direction(LayoutDirection.RightToLeft).AlignItems(Align.Start), 400, 300);
        RowLayout row = field.ValidationRow!;
        Assert.AreEqual(200, row.Position.X + row.Size.Width, 0.01f, "against the right edge");
        Assert.IsTrue(row.Children[0].Position.X > row.Children[1].Position.X, "the icon on the right");
        TextNode help = null!;
        foreach (Node child in field.Children)
        {
            if (child is TextNode { Content: "Help" } t)
                help = t;
        }

        Assert.AreEqual(row.Position.Y + row.Size.Height, help.Position.Y, 0.01f, "the help text below the message");
    }

    [TestMethod]
    public void ARetainedFrameOfAChangedValidationEqualsAFullRepaint()
    {
        var state = new Signal<Validation>(Validation.None);
        using var ui = Harness.Open(() => Column(TextField("x").Validation(state).Width(200), Text("below")));
        foreach (Validation v in new[] { Validation.Error("Wrong"), Validation.Warning("Hm"), Validation.None, Validation.Success("Good") })
        {
            state.Value = v;
            ui.Window.Frame();
            Quad[] quads = ui.Scene.Quads.ToArray();
            MonoSprite[] sprites = ui.Scene.MonoSprites.ToArray();
            ui.Host.InvalidatePaint();
            ui.Window.FrameAtSameTime();
            CollectionAssert.AreEqual(quads, ui.Scene.Quads.ToArray());
            CollectionAssert.AreEqual(sprites, ui.Scene.MonoSprites.ToArray());
        }
    }
}
