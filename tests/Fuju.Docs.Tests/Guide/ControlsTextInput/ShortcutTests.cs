using Fuju;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace ControlsTextInput.Tests;

[TestClass]
public sealed class ShortcutTests
{
    [TestMethod]
    public void EscapeClosesAPanelWhileItsSearchFieldHasFocus()
    {
        var open = new Signal<bool>(true);
        int typedShortcut = 0;
        using var ui = UITest.Mount(() => Column(
            Show(() => open.Value, () => Column(TextField().TestId("search"))
                .Shortcut(new KeyChord(Key.Escape), () => open.Value = false)
                .Shortcut(new KeyChord(Key.FromCodePoint('f')), () => typedShortcut++))));

        ui.Type(ui.FindByTestId("search"), "f");
        Assert.AreEqual(0, typedShortcut, "a character key types into the field");
        ui.Press(Key.Escape);
        Assert.IsFalse(open.Value, "a named key the field does not use reaches the panel's shortcut");
    }
}
