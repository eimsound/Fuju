using Fuju;
using static Fuju.UI;

namespace HotReload;

// snippet: survives
public sealed partial class Tally(string name) : Component
{
    [State] public partial int Count { get; set; }          // state: kept by an edit of Build()

    protected override Node Build() =>                      // runs again after every edit
        Row(
            Text(() => $"{name}: {Count}"),
            Button("+", () => Count++)).Gap(8);
}
// endsnippet: survives

// snippet: panel
public sealed partial class Panel : Component
{
    protected override Node Build() =>
        Column(
            new Tally("Apples"),                            // after an edit of Panel: a new Tally,
            new Tally("Pears"));                            // with the old one's Count copied in
}
// endsnippet: panel
