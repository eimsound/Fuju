using Fuju;
using static Fuju.UI;

namespace CounterFixture;

// The small application the platforms' end-to-end tests (Apple, Windows, Linux, and the browser through
// tests/Fuju.Web.Counter) open, drive and read back.

sealed partial class Counter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times").FontSize(24),
            Row(
                Button("-", () => Count--),
                Button("+", () => Count++)
            ).Gap(8),
            Show(() => Count >= 10, () => Text("That is plenty").Color(Color.Hex(0xD08030)))
        ).Padding(16).Gap(12);
}

// The entry point (Main, which creates the platform the build targets and calls App.Run) is generated.
[Main]
sealed class CounterApp : App
{
    protected override Window MainWindow() => Window("Counter", () => new Counter());
}
