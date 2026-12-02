using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace TextGuide.Tests;

[TestClass]
public sealed class EmojiTests
{
    [TestMethod]
    public void EmojiAreDrawnInColourAndAreWholeCaretStops()
    {
        var text = new TestTextSystem { ColorGlyphs = true };
        using var ui = UITest.Mount(() => new Reactions(), new TestOptions { TextSystem = text });
        ui.Capture();
        Assert.IsGreaterThan(0, text.RasterizeColorCalls, "the emoji are colour glyphs");

        TextEditorNode field = ui.FindByTestId<TextEditorNode>("message");
        ui.Focus(field);
        ui.Press(Key.FromNamed(NamedKey.End));
        ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
        int rocket = "Ship it ".Length;
        Assert.AreEqual((rocket, rocket), field.Selection, "one step over the rocket's surrogate pair");
    }
}
