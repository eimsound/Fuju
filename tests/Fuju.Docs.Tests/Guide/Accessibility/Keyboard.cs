using Fuju;
using Fuju.Styling;
using static Fuju.UI;

namespace Accessibility;

public static class Keyboard
{
    // snippet: focus-order
    // Tab visits Save before Cancel, though Cancel comes first in the row.
    public static Node Buttons() =>
        Row(
            Button("Cancel", () => { }).FocusOrder(2),
            Button("Save", () => { }).FocusOrder(1)
        ).Gap(8);
    // endsnippet: focus-order

    // snippet: focus-scope
    // While focus is inside, Tab goes round the dialog's fields and never leaves it.
    public static Node Dialog() =>
        Column(
            TextField().TestId("name"),
            Button("OK", () => { })
        ).FocusScope(contain: true);
    // endsnippet: focus-scope

    // snippet: focus-visible
    // A control of your own: a focus visual when focus arrived by keyboard, not when it was clicked.
    public static Node Tile(string title) =>
        Stack(Text(title))
            .Padding(12)
            .Clickable(() => { })
            .FocusVisible(s => s.FocusVisual());
    // endsnippet: focus-visible
}
