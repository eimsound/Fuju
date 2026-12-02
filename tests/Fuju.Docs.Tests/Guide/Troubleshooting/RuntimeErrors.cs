using Fuju;
using static Fuju.UI;

namespace Troubleshooting;

// Mistakes the compiler cannot see and the framework reports by throwing, each next to the form that works.

public sealed partial class Inbox : Component
{
    public string[] Subjects { get; } = ["Hello", "Minutes", "Invoice"];

    protected override Node Build() =>
        // snippet: list-unbounded
        Column(
            Text("Inbox"),
            List(() => Subjects, s => s, s => Text(s)))   // throws: a column gives it unlimited height
        // endsnippet: list-unbounded
        ;
}

public sealed partial class GrowingInbox : Component
{
    public string[] Subjects { get; } = ["Hello", "Minutes", "Invoice"];

    protected override Node Build() =>
        // snippet: list-bounded
        Column(
            Text("Inbox"),
            List(() => Subjects, s => s, s => Text(s)).Grow())   // takes the column's remaining height
        // endsnippet: list-bounded
        ;
}

public sealed record Contact(string Name, string Email);

public sealed partial class Contacts : Component
{
    public StateList<Contact> People { get; } = [new("Ada", "ada@example.com"), new("Ada", "ada@example.org")];

    protected override Node Build() =>
        // snippet: duplicate-key
        For(() => People, p => p.Name, p => Text(p.Email))     // throws: two people are called Ada
        // endsnippet: duplicate-key
        ;
}

public sealed partial class KeyedContacts : Component
{
    public StateList<Contact> People { get; } = [new("Ada", "ada@example.com"), new("Ada", "ada@example.org")];

    protected override Node Build() =>
        // snippet: unique-key
        For(() => People, p => p.Email, p => Text(p.Email))    // the e-mail address is unique
        // endsnippet: unique-key
        ;
}

public static class Reuse
{
    public static Node Twice()
    {
        // snippet: node-twice
        TextNode star = Text("*");
        return Row(star, Text("Favourites"), star);            // throws: a node has one parent
        // endsnippet: node-twice
    }

    public static Node Once()
    {
        // snippet: node-factory
        static TextNode Star() => Text("*");
        return Row(Star(), Text("Favourites"), Star());        // a new node for each place
        // endsnippet: node-factory
    }
}

// snippet: thread-wrong
public sealed partial class Clock : Component
{
    [State] public partial string Time { get; set; } = "";

    protected override Node Build() =>
        Column(
            Text(() => Time),
            Button("Refresh", () => Task.Run(() => Time = DateTime.Now.ToString("T"))));   // throws on the pool thread
}
// endsnippet: thread-wrong

// snippet: thread-right
public sealed partial class AsyncClock : Component
{
    [State] public partial string Time { get; set; } = "";

    protected override Node Build() =>
        Column(
            Text(() => Time),
            Button("Refresh", async () =>
            {
                string now = await Background.Run(() => DateTime.Now.ToString("T"));   // work off the UI thread
                Time = now;                                                            // back on the UI thread
            }));
}
// endsnippet: thread-right

// snippet: measure-twice
public sealed class FirstFits : Layout
{
    public void Add(Node child) => AddChild(child);

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        for (int i = 0; i < children.Count; i++)
        {
            Size size = children[i].Measure(constraints);
            if (size.Width <= constraints.MaxWidth)
            {
                Size again = children[i].Measure(Constraints.Tight(size));   // Debug: throws, measured twice
                children[i].Place(0, 0);
                return again;
            }
        }
        return default;
    }
}
// endsnippet: measure-twice
