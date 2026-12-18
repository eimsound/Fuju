using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// What a field shows besides its text: the caret's own colour, the placeholder's opacity, how a password box masks
/// what is typed (everything, the last character typed for a moment, or as the system does) and reveals it all, and
/// where the lines are placed across the field.
/// </summary>
[TestClass]
public sealed class TextFieldPresentationTests
{
    private const char Bullet = '\u25CF';

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static void Focus(Harness ui, Node node)
    {
        ui.Window.Click(node);
        for (int i = 0; i < 3 && ui.Window.Frame(); i++)
        {
        }
    }

    private static string Shown(TextEditorNode field) => field.Editor.Display.ParagraphText(0).ToString();

    private static string Read(TextEditorNode field) => field.SemanticText!.Source!.ParagraphText(0).ToString();

    [TestMethod]
    public void AFieldsCaretTakesItsOwnColour()
    {
        Color red = Color.Hex(0xE81123);
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(field = TextField("ab").CaretColor(red)));
        Focus(ui, field);
        Assert.IsTrue(field.CaretVisible);
        Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Background == red), "the caret is drawn in its colour");

        field.CaretColor(ThemeColors.Accent);
        ui.Window.Frame();
        Color accent = ui.Host.Theme.Get(ThemeColors.Accent);
        Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Background == accent), "or a token's");
    }

    [TestMethod]
    public void ThePlaceholderFadesWithItsOpacity()
    {
        var opacity = new Signal<float>(1);
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(field = TextField("").Placeholder("Name").PlaceholderOpacity(() => opacity.Value)));
        Color full = ui.Scene.MonoSprites[0].Color;
        opacity.Value = 0.5f;
        ui.Settle();
        Assert.AreEqual(full.A * 0.5f, ui.Scene.MonoSprites[0].Color.A, 0.01f);
        Assert.AreEqual(full.R, ui.Scene.MonoSprites[0].Color.R, 0.01f);
        opacity.Value = 0;
        ui.Settle();
        Assert.AreEqual(0, ui.Scene.MonoSprites.Length, "a transparent placeholder draws nothing");
    }

    [TestMethod]
    public void APasswordBoxShowsTheLastCharacterTypedForAMoment()
    {
        TextEditorNode box = null!;
        using var ui = Harness.Open(() => Column(box = PasswordBox("").PasswordMasking(PasswordMasking.RevealLastTyped)));
        Focus(ui, box);
        ui.Window.Type("a");
        ui.Window.Type("b");
        ui.Window.Frame();
        Assert.AreEqual($"{Bullet}b", Shown(box), "the character just typed, the earlier one masked");
        Assert.AreEqual($"{Bullet}{Bullet}", Read(box), "assistive technology never reads it");

        ui.Window.Wait(TimeSpan.FromMilliseconds(1600));
        Assert.AreEqual($"{Bullet}{Bullet}", Shown(box), "masked again after a moment");

        ui.Window.Type("c");
        ui.Window.Frame();
        Assert.AreEqual($"{Bullet}{Bullet}c", Shown(box));
        box.Editor.Insert("de", Fuju.Editing.EditKind.Other);
        ui.Window.Frame();
        Assert.AreEqual(new string(Bullet, 5), Shown(box), "a paste reveals nothing");

        ui.Window.Type("f");
        ui.Window.Frame();
        Assert.AreEqual(new string(Bullet, 5) + "f", Shown(box));
        ui.Host.Input.ClearFocus();
        ui.Window.Frame();
        Assert.AreEqual(new string(Bullet, 6), Shown(box), "losing focus masks it");
    }

    [TestMethod]
    public void APasswordBoxMasksEverythingByDefaultAndFollowsTheSystemWhenAsked()
    {
        TextEditorNode plain = null!, system = null!;
        using var ui = Harness.Open(() => Column(plain = PasswordBox(""), system = PasswordBox("").PasswordMasking(PasswordMasking.System)));
        Focus(ui, plain);
        ui.Window.Type("a");
        ui.Window.Frame();
        Assert.AreEqual($"{Bullet}", Shown(plain));

        Focus(ui, system);
        ui.Window.Type("a");
        ui.Window.Frame();
        Assert.AreEqual($"{Bullet}", Shown(system), "a system that does not show typed characters");

        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { ShowsTypedPasswordCharacters = true };
        ui.Settle();
        ui.Window.Type("b");
        ui.Window.Frame();
        Assert.AreEqual($"{Bullet}b", Shown(system), "a system that does");
    }

    [TestMethod]
    public void RevealingAPasswordShowsItAllUntilItIsMaskedAgain()
    {
        TextEditorNode box = null!;
        using var ui = Harness.Open(() => Column(box = PasswordBox("secret")));
        Assert.IsFalse(box.IsPasswordRevealed);
        box.IsPasswordRevealed = true;
        ui.Window.Frame();
        Assert.AreEqual("secret", Shown(box));
        box.IsPasswordRevealed = false;
        ui.Window.Frame();
        Assert.AreEqual(new string(Bullet, 6), Shown(box));
    }

    private static float CaretX(Harness ui, TextEditorNode field, int index)
    {
        field.Editor.Select(index, index);
        ui.Window.Frame();
        return ((ITextInputTarget)field).CaretBounds.X;
    }

    [TestMethod]
    public void AFieldAlignsItsTextAndPutsTheCaretClicksAndPlaceholderWhereTheTextIs()
    {
        TextEditorNode start = null!, center = null!, end = null!, mirrored = null!, area = null!, hint = null!, centredHint = null!;
        using var ui = Harness.Open(() => Column(
            start = TextField("12").Width(96),
            center = TextField("12").Width(96).TextAlign(TextAlignment.Center),
            end = TextField("12").Width(96).TextAlign(TextAlignment.End),
            Stack(mirrored = TextField("12").Width(96).TextAlign(TextAlignment.End)).Direction(LayoutDirection.RightToLeft),
            area = TextArea("12").Width(200).TextAlign(TextAlignment.Center),
            hint = TextField("").Width(96).Placeholder("hh"),
            centredHint = TextField("").Width(96).Placeholder("hh").TextAlign(TextAlignment.Center)), 400, 400);

        float x0 = CaretX(ui, start, 0), width = CaretX(ui, start, 2) - x0;
        float centerShift = CaretX(ui, center, 0) - x0, endShift = CaretX(ui, end, 0) - x0;
        Assert.IsGreaterThan(width, endShift, "the end of the field holds the text");
        Assert.AreEqual(endShift / 2, centerShift, 1, "the middle holds it centred");
        Assert.IsLessThan(CaretX(ui, center, 0), CaretX(ui, mirrored, 2), "the end of a mirrored field is its left");
        Assert.IsGreaterThan(50f, CaretX(ui, area, 0), "a text area centres its lines too");

        Rect box = UITest.BoundsOf(center);
        float left = CaretX(ui, center, 0);
        ui.Window.Click(new Point(box.X + left - 4, box.Y + (box.Height / 2)));
        Assert.AreEqual(0, center.Editor.Caret, "a click before the centred text");
        ui.Window.Click(new Point(box.X + left + (width / 2) + 1, box.Y + (box.Height / 2)));
        Assert.AreEqual(1, center.Editor.Caret, "a click between its digits");

        float GlyphsLeft(Node field)
        {
            Rect at = UITest.BoundsOf(field);
            return ui.Scene.MonoSprites.ToArray().Where(s => s.Bounds.Y >= at.Y && s.Bounds.Bottom <= at.Bottom).Min(s => s.Bounds.X) - at.X;
        }

        Assert.AreEqual(GlyphsLeft(start) + centerShift, GlyphsLeft(center), 1, "the digits are drawn where the caret says");
        Assert.IsGreaterThan(GlyphsLeft(hint) + 10, GlyphsLeft(centredHint), "the placeholder is centred with the text");
    }
}
