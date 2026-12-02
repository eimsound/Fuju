using Fuju;
using Fuju.Accessibility;
using static Fuju.UI;

namespace Accessibility;

public sealed partial class Settings : Component
{
    [State] public partial bool Notifications { get; set; }

    public int Saves { get; private set; }

    // snippet: built-in
    // Only .Heading is about accessibility: the controls describe themselves.
    protected override Node Build() =>
        Column(
            Text("Settings").Heading(1),
            CheckBox("Notifications", () => Notifications, v => Notifications = v),
            Button("Save", () => Saves++)
        ).Gap(8);
    // endsnippet: built-in
}

public sealed partial class Player : Component
{
    [State] public partial bool Playing { get; set; }

    // snippet: own-control
    // A control drawn from scratch: clickable makes it a button; it still needs a name, because it has no text.
    protected override Node Build() =>
        Stack(Icon(() => Playing ? FluentIcons.Pause20Filled : FluentIcons.Play20Filled).Width(20).Height(20))
            .Padding(6)
            .Clickable(() => Playing = !Playing)
            .AccessibleName(() => Playing ? "Pause" : "Play");
    // endsnippet: own-control
}

public sealed partial class Rating : Component
{
    [State] public partial int Stars { get; set; } = 3;

    // snippet: semantics
    // Five stars drawn as icons; to a screen reader, one slider from 0 to 5.
    protected override Node Build() =>
        Row(Stars1To5())
            .Adjustable(() => Stars, v => Stars = (int)v, minimum: 0, maximum: 5, smallChange: 1)
            .AccessibleName("Rating")
            .Semantics(s => s.Value($"{Stars} of 5 stars"));
    // endsnippet: semantics

    private Node[] Stars1To5()
    {
        var stars = new Node[5];
        for (int i = 0; i < 5; i++)
        {
            int star = i + 1;
            stars[i] = Icon(() => star <= Stars ? FluentIcons.Star20Filled : FluentIcons.Star20Regular).Width(20).Height(20);
        }

        return stars;
    }
}

public sealed partial class Message : Component
{
    public bool Deleted { get; private set; }

    // snippet: action
    // A row that opens on click, and offers "Delete" to a screen reader as a pointer user's context menu would.
    protected override Node Build() =>
        Row(Text("Lunch on Friday?"))
            .Clickable(() => { })
            .AccessibleAction("Delete", () => Deleted = true);
    // endsnippet: action
}

public static class Describing
{
    // snippet: images
    public static Node Header() =>
        Row(
            Image("logo.png").Width(32).AccessibleName("Contoso"), // says something: named
            Image("divider.png").Width(200)                         // decoration: no name, not in the tree
        );
    // endsnippet: images

    // snippet: label
    public static Node EmailField()
    {
        TextNode label = Text("Email");
        return Column(label, TextField().LabelledBy(label)).Gap(4);
    }
    // endsnippet: label

    // snippet: role
    public static Node Toolbar() =>
        Row(Button("Bold", () => { }), Button("Italic", () => { }))
            .Role(SemanticRole.Toolbar)
            .AccessibleName("Formatting");
    // endsnippet: role

    // snippet: hidden
    // The tick is decoration: without AccessibilityHidden it would be a label of its own, read before "Saved".
    public static Node SavedNotice() =>
        Row(Text("\u2713").AccessibilityHidden(), Text("Saved")).Gap(4);
    // endsnippet: hidden

    // snippet: live
    public static Node Status(Func<string> status) => Text(status).LiveRegion();
    // endsnippet: live

    // snippet: test-id
    // Found by tests and by the system's UI automation tools (not read by screen readers).
    public static Node Send() => Button("Send", () => { }).TestId("send");
    // endsnippet: test-id
}
