using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// What a field shows besides its text: the caret's own colour, the placeholder's opacity, and how a password box masks
/// what is typed (everything, the last character typed for a moment, or as the system does) and reveals it all.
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
}
