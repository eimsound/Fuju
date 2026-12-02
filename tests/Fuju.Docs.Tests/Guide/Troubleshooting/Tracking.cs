using Fuju;
using static Fuju.UI;

namespace Troubleshooting;

// The tracking mistakes the analyzers report (FUJU01xx), each next to the form that works. The wrong forms are
// suppressed here only so that the page can show what they do; an application keeps the warning on.

#pragma warning disable FUJU0103 // the mistake this page shows
// snippet: snapshot-wrong
public sealed partial class SnapshotCounter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text($"Clicked {Count} times"),          // FUJU0103: read once, never updated
            Button("+", () => Count++));
}
// endsnippet: snapshot-wrong
#pragma warning restore FUJU0103

// snippet: snapshot-right
public sealed partial class TrackedCounter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times"),    // a function: re-runs when Count changes
            Button("+", () => Count++));
}
// endsnippet: snapshot-right

#pragma warning disable FUJU0104 // the mistake this page shows
// snippet: decide-wrong
public sealed partial class WrongGreeting : Component
{
    [State] public partial bool SignedIn { get; set; }

    protected override Node Build()
    {
        if (SignedIn)                                 // FUJU0104: decided once, when the component mounts
            return Text("Welcome back");
        return Button("Sign in", () => SignedIn = true);
    }
}
// endsnippet: decide-wrong
#pragma warning restore FUJU0104

// snippet: decide-right
public sealed partial class Greeting : Component
{
    [State] public partial bool SignedIn { get; set; }

    protected override Node Build() =>
        Show(() => SignedIn,
            () => Text("Welcome back"),
            () => Button("Sign in", () => SignedIn = true));
}
// endsnippet: decide-right

#pragma warning disable FUJU0105 // the mistake this page shows
// snippet: write-wrong
public sealed partial class WrongVolume : Component
{
    [State] public partial int Level { get; set; }

    protected override Node Build()
    {
        Level = 5;                                    // FUJU0105: every rebuild resets it
        return Column(
            Text(() => $"Volume {Level}"),
            Button("Louder", () => Level++));
    }
}
// endsnippet: write-wrong
#pragma warning restore FUJU0105

// snippet: write-right
public sealed partial class Volume : Component
{
    [State] public partial int Level { get; set; }

    public Volume() => Level = 5;                     // once, when the instance is created

    protected override Node Build() =>
        Column(
            Text(() => $"Volume {Level}"),
            Button("Louder", () => Level++));
}
// endsnippet: write-right

#pragma warning disable FUJU0106 // the mistake this page shows
// snippet: dynamic-wrong
public sealed partial class WrongBadge : Component
{
    [State] public partial int Unread { get; set; }

    protected override Node Build() =>
        Dynamic(() => Unread > 99 ? Text("99+") : Text("New mail"));   // FUJU0106
}
// endsnippet: dynamic-wrong
#pragma warning restore FUJU0106

// snippet: dynamic-right
public sealed partial class Badge : Component
{
    [State] public partial int Unread { get; set; }

    protected override Node Build() =>
        Show(() => Unread > 99, () => Text("99+"), () => Text("New mail"));
}
// endsnippet: dynamic-right

#pragma warning disable FUJU0101 // the mistake this page shows
// snippet: accessor-wrong
public sealed class WrongDocument : Observable
{
    public int Pages { get => Get(ref field); set => field = value; }   // FUJU0101: the write notifies nothing
}
// endsnippet: accessor-wrong
#pragma warning restore FUJU0101

// snippet: accessor-right
public sealed class Document : Observable
{
    public int Pages { get => Get(ref field); set => Set(ref field, value); }
}
// endsnippet: accessor-right

#pragma warning disable FUJU0001 // the mistake this page shows
// snippet: not-partial
public sealed partial class WrongToggle : Component
{
    [State] public bool On { get; set; }              // FUJU0001: not partial, so a plain auto-property

    protected override Node Build() => Text(() => On ? "on" : "off");
}
// endsnippet: not-partial
#pragma warning restore FUJU0001
