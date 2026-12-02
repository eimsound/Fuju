using Fuju;
using static Fuju.UI;

namespace State;

// snippet: signal
// One piece of state shared by two components that know nothing else of each other.
public sealed class Player : Component
{
    private readonly Signal<bool> _muted = new(false);

    protected override Node Build() =>
        Column(
            new MuteButton(_muted),
            Text("Muted").Visible(_muted).TestId("muted")
        );
}

public sealed class MuteButton(Signal<bool> muted) : Component
{
    protected override Node Build() =>
        Button("Mute", () => muted.Value = !muted.Value);
}
// endsnippet: signal
