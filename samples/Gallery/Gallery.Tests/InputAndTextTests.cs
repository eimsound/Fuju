using Fuju.Accessibility;
using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>The controls of the basic input and text pages respond as their pages say.</summary>
[TestClass]
public sealed class InputAndTextTests
{
    private static (UITest Ui, AppState State) Open(string page)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    private static string TextOf(UITest ui, string id) => ui.FindByTestId<TextNode>(id).Content;

    private static void Settle(UITest ui)
    {
        ui.RunUntilIdle();
        ui.AdvanceTime(TimeSpan.FromMilliseconds(50));
    }

    [TestMethod]
    public void CheckBoxesToggleCycleAndSummariseTheirChildren()
    {
        (UITest ui, _) = Open("check-box");
        using (ui)
        {
            ui.Click(ui.FindByTestId("checkbox-subscribe"));
            Settle(ui);
            Assert.AreEqual("Subscribed", TextOf(ui, "checkbox-subscribe-state"));

            Node three = ui.FindByTestId("checkbox-three");
            Assert.AreEqual("Unchecked", TextOf(ui, "checkbox-three-state-value"));
            ui.Click(three);
            Settle(ui);
            Assert.AreEqual("Checked", TextOf(ui, "checkbox-three-state-value"));
            ui.Click(three);
            Settle(ui);
            Assert.AreEqual("Indeterminate", TextOf(ui, "checkbox-three-state-value"));
            ui.Click(three);
            Settle(ui);
            Assert.AreEqual("Unchecked", TextOf(ui, "checkbox-three-state-value"));

            ui.Click(ui.FindByTestId("checkbox-apples"));
            Settle(ui);
            AccessibleElement all = ui.AccessibleElementOf(ui.FindByTestId("checkbox-all"))!;
            Assert.IsTrue(all.IsMixed, "One child checked: the parent is indeterminate.");
            ui.Click(ui.FindByTestId("checkbox-all"));
            Settle(ui);
            Assert.IsTrue(ui.AccessibleElementOf(ui.FindByTestId("checkbox-all"))!.Toggled == true, "Clicking the indeterminate parent checks every child.");
            ui.Click(ui.FindByTestId("checkbox-all"));
            Settle(ui);
            Assert.IsTrue(ui.AccessibleElementOf(ui.FindByTestId("checkbox-apples"))!.Toggled == false);
        }
    }

    [TestMethod]
    public void RadioButtonsSelectByClickAndByArrows()
    {
        (UITest ui, _) = Open("radio");
        using (ui)
        {
            ui.Click(ui.FindByTestId("radio-blue"));
            Settle(ui);
            Assert.AreEqual("Colour: Blue", TextOf(ui, "radio-colour-state"));

            ui.Click(ui.FindByText("Small"));
            Settle(ui);
            Assert.AreEqual("Selected: Small", TextOf(ui, "radio-size-state"));
            ui.Press(Key.FromNamed(NamedKey.ArrowDown));
            Settle(ui);
            Assert.AreEqual("Selected: Medium", TextOf(ui, "radio-size-state"));
        }
    }

    [TestMethod]
    public void TheToggleSwitchTurnsOn()
    {
        (UITest ui, _) = Open("toggle-switch");
        using (ui)
        {
            ui.Click(ui.FindByTestId("toggle-wifi"));
            Settle(ui);
            Assert.AreEqual("Wi-Fi is on", TextOf(ui, "toggle-wifi-state"));
        }
    }

    [TestMethod]
    public void TheSliderMovesWithTheKeys()
    {
        (UITest ui, _) = Open("slider");
        using (ui)
        {
            ui.Focus(ui.FindByTestId("slider-volume"));
            ui.Press(Key.FromNamed(NamedKey.ArrowRight));
            Settle(ui);
            Assert.AreEqual("41", TextOf(ui, "slider-volume-value"));
            ui.Press(Key.FromNamed(NamedKey.End));
            Settle(ui);
            Assert.AreEqual("100", TextOf(ui, "slider-volume-value"));
            ui.Press(Key.FromNamed(NamedKey.Home));
            Settle(ui);
            Assert.AreEqual("0", TextOf(ui, "slider-volume-value"));
        }
    }

    [TestMethod]
    public void TheLinkInRichTextOpens()
    {
        (UITest ui, _) = Open("text");
        using (ui)
        {
            AccessibleElement link = ui.FindAccessible(SemanticRole.Link, "a link");
            Assert.IsTrue(ui.PerformAccessibilityAction(link, SemanticAction.Click));
            Settle(ui);
            Assert.AreEqual("The link was opened 1 times", TextOf(ui, "text-link-count"));
        }
    }

    [TestMethod]
    public void TextFieldsTakeTypingLimitsAndPasswords()
    {
        (UITest ui, _) = Open("text-field");
        using (ui)
        {
            ui.Type(ui.FindByTestId("text-field-name"), "Ada");
            Settle(ui);
            Assert.AreEqual("Hello, Ada!", TextOf(ui, "text-field-greeting"));

            ui.Click(ui.FindByText("Set from code"));
            Settle(ui);
            Assert.AreEqual("Ada Lovelace", ui.FindByTestId<TextEditorNode>("text-field-name").Text);

            TextEditorNode postcode = ui.Find<TextEditorNode>(n => n.LengthLimit == 5);
            ui.Type(postcode, "1234567");
            Settle(ui);
            Assert.AreEqual("12345", postcode.Text);

            ui.Type(ui.FindByTestId("text-field-secret"), "secret12");
            Settle(ui);
            Assert.IsNotNull(ui.TryFind(n => n is TextNode t && t.Content == "Long enough"));
        }
    }

    [TestMethod]
    public void TextAreasFollowTheirStringAndTheirSharedDocument()
    {
        (UITest ui, _) = Open("text-area");
        using (ui)
        {
            TextEditorNode notes = ui.FindByTestId<TextEditorNode>("text-area-notes");
            ui.Focus(notes);
            ui.Press(Key.FromNamed(NamedKey.End), KeyModifiers.Primary);
            ui.Press(Key.Enter);
            ui.Type("Third");
            Settle(ui);
            Assert.AreEqual("First line\nSecond line\nThird", notes.Text);
            Assert.AreEqual("28 characters, 3 lines", TextOf(ui, "text-area-count"));

            Assert.AreEqual("3 lines, 23 characters", TextOf(ui, "text-area-lines"));
            ui.Click(ui.FindByTestId("text-area-insert"));
            Settle(ui);
            Assert.AreEqual("4 lines, 30 characters", TextOf(ui, "text-area-lines"));
            ui.Click(ui.FindByTestId("text-area-undo"));
            Settle(ui);
            Assert.AreEqual("3 lines, 23 characters", TextOf(ui, "text-area-lines"));

            ui.Click(ui.FindByTestId("text-area-make-large"));
            Settle(ui);
            Assert.AreEqual("100,000 lines", TextOf(ui, "text-area-large-lines"));
        }
    }
}
