using Fuju.Platform;
using Fuju.Testing;
using Gallery;

namespace Gallery.Tests;

/// <summary>The emoji page's text field steps over whole emoji sequences, as the page says.</summary>
[TestClass]
public sealed class EmojiPageTests
{
    [TestMethod]
    public void TheFieldsCaretStepsOverWholeSequencesAndBackspaceDeletesOne()
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        using (ui)
        {
            GalleryHarness.Show(ui, state, "emoji");
            TextEditorNode field = ui.FindByTestId<TextEditorNode>("emoji-field-input");
            Scroller.BringIntoView(field, ScrollAlignment.Center);
            ui.RunUntilIdle();
            ui.Focus(field);
            string text = field.Text;
            Assert.AreEqual("Hi 👋🏽 from the 👨‍👩‍👧‍👦 in 🇯🇵 1️⃣", text);

            // From the end, Left steps over the keycap, the space, the flag: whole sequences each time.
            ui.Press(Key.FromNamed(NamedKey.End));
            int keycap = text.Length - "1️⃣".Length;
            ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
            Assert.AreEqual((keycap, keycap), field.Selection, "over the keycap");
            ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
            ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
            int flag = keycap - 1 - "🇯🇵".Length;
            Assert.AreEqual((flag, flag), field.Selection, "over the flag");

            // Backspace after the family deletes all of it.
            int afterFamily = text.IndexOf(" in ", StringComparison.Ordinal);
            field.Select(afterFamily, afterFamily);
            ui.Press(Key.FromNamed(NamedKey.Backspace));
            ui.RunUntilIdle();
            Assert.AreEqual("Hi 👋🏽 from the  in 🇯🇵 1️⃣", field.Text);
        }
    }
}
