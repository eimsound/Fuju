using Fuju;
using Fuju.Theming;
using static Fuju.UI;

namespace TextGuide;

// snippet: emoji
public sealed partial class Reactions : Component
{
    [State] public partial string Message { get; set; }

    public Reactions() => Message = "Ship it 🚀";

    protected override Node Build() =>
        Column(
            Text("👍🏽 3   ❤️ 5   🎉 2").FontSize(20),             // in colour, from the system's emoji font
            Text("Team 👩‍👩‍👧‍👦 in 🇯🇵").Wrap().Selectable(),          // a family or a flag is one caret stop
            Text("Faded 😀").Opacity(0.5f),                        // the node's opacity fades emoji too
            Text("Secondary 😀").Foreground(FluentColors.TextFillColorSecondary), // the colour's alpha does not
            TextField(() => Message, v => Message = v).TestId("message")
        );
}
// endsnippet: emoji
