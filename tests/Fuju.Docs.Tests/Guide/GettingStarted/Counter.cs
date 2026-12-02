// snippet: whole
using Fuju;
using static Fuju.UI;

namespace GettingStarted;

// snippet: component
public sealed partial class Counter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times").FontSize(24).TestId("count"),
            Row(
                Button("-", () => Count--),
                Button("+", () => Count++).TestId("increment")
            ).Gap(8)
        ).Padding(16).Gap(12);
}
// endsnippet: component

// snippet: app
[Main]
public sealed class CounterApp : App
{
    protected override Window MainWindow() => Window("Counter", new Size(480, 320), () => new Counter());
}
// endsnippet: app
// endsnippet: whole
