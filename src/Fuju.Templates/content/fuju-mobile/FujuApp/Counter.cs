using Fuju;
using static Fuju.UI;

namespace FujuApp;

/// <summary>The first component: a count and two buttons that change it.</summary>
public sealed partial class Counter : Component
{
    /// <summary>The count. Reading it in a lambda below makes that lambda re-run when it changes.</summary>
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times").FontSize(24).TestId("count"),
            Row(
                Button("-", () => Count--).TestId("decrement"),
                Button("+", () => Count++).TestId("increment")
            ).Gap(8)
        ).Padding(16).Gap(12);
}
