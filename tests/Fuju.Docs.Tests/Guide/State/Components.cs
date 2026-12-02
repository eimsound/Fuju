using Fuju;
using static Fuju.UI;

namespace State;

// snippet: component
public sealed partial class Greeting(string name) : Component
{
    [State] public partial int Waves { get; set; }

    protected override Node Build() =>
        Row(
            Text($"Hello, {name}"),
            Button("Wave", () => Waves++),
            Text(() => $"{Waves} waves").TestId("waves")
        ).Gap(8);
}
// endsnippet: component

// snippet: fragment
public static class Fragments
{
    // A piece of interface with no state of its own: a plain function that returns a node.
    public static Node Labeled(string label, Node input) =>
        Column(Text(label).FontSize(12), input).Gap(4);
}

public sealed partial class SignUp : Component
{
    [State] public partial string Email { get; set; } = "";

    protected override Node Build() =>
        Fragments.Labeled("Email", TextField(() => Email, v => Email = v));
}
// endsnippet: fragment

// snippet: threading
public sealed partial class Report : Component
{
    [State] public partial string Summary { get; set; } = "";

    protected override Node Build() =>
        Button("Summarise", async () =>
        {
            // The lambda runs on a thread-pool thread: it receives its input and returns its output, and touches no state.
            string summary = await Background.Run(() => Summarise(42));
            Summary = summary; // after the await, back on the UI thread
        });

    private static string Summarise(int rows) => $"{rows} rows";
}
// endsnippet: threading

public sealed class ReportApp : App
{
    protected override Window MainWindow() => Window("Report", () => new Report());
}
