using Fuju;
using static Fuju.UI;

namespace State;

public enum Page { Home, Settings, About }

// snippet: dynamic
public sealed partial class Shell : Component
{
    [State] public partial Page Page { get; set; }

    protected override Node Build() =>
        Column(
            Row(
                Button("Home", () => Page = Page.Home),
                Button("Settings", () => Page = Page.Settings),
                Button("About", () => Page = Page.About)
            ),
            Dynamic(() => Page switch
            {
                Page.Home => new HomePage(),
                Page.Settings => new SettingsPage(),
                _ => Text("Fuju, version 1"),
            })
        );
}
// endsnippet: dynamic

public sealed class HomePage : Component
{
    protected override Node Build() => Text("Home");
}

public sealed class SettingsPage : Component
{
    protected override Node Build() => Text("Settings");
}

public sealed partial class Mailbox : Component
{
    [State] public partial int Unread { get; set; } = 5;

    protected override Node Build() =>
        // snippet: dynamic-cost
        Dynamic(() => Unread switch
        {
            0 => Text("No new messages"),
            1 => Text("One new message"),
            _ => new MessageList(Unread), // built again on every change of Unread, from 5 to 6 as well
        });
        // endsnippet: dynamic-cost
}

public sealed class MessageList(int count) : Component
{
    protected override Node Build() => Text($"{count} new messages");
}

// snippet: dynamic-kept
public sealed partial class Workbench : Component
{
    [State] public partial int Tab { get; set; }

    protected override Node Build()
    {
        // Created once, outside the block, so every run returns the same instances.
        var editor = new Editor();
        var preview = new Preview(editor);

        return Column(
            Row(
                Button("Edit", () => Tab = 0),
                Button("Preview", () => Tab = 1),
                Button("Help", () => Tab = 2)
            ),
            Dynamic(() => Tab switch
            {
                0 => editor,
                1 => preview,
                _ => Text("Press Edit to write."),
            })
        );
    }
}
// endsnippet: dynamic-kept

public sealed partial class Editor : Component
{
    [State] public partial string Text { get; set; } = "";

    protected override Node Build() =>
        TextField(() => Text, v => Text = v).TestId("editor");
}

public sealed class Preview(Editor editor) : Component
{
    protected override Node Build() => Text(() => editor.Text).TestId("preview");
}

public sealed partial class WorkbenchCachedInside : Component
{
    [State] public partial int Tab { get; set; }

    protected override Node Build()
    {
        // snippet: dynamic-cached-inside
        Editor? editor = null;
        return Dynamic(() => Tab switch
        {
            0 => editor ??= new Editor(), // wrong: created by one run, returned by later ones
            1 => Text("Preview"),
            _ => Text("Help"),
        });
        // endsnippet: dynamic-cached-inside
    }
}
