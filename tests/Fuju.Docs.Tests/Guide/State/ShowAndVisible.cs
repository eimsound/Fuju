using Fuju;
using static Fuju.UI;

namespace State;

// snippet: show
public sealed partial class Details : Component
{
    [State] public partial bool IsExpanded { get; set; }

    protected override Node Build() =>
        Column(
            Button("Details", () => IsExpanded = !IsExpanded),
            Show(() => IsExpanded,
                then: () => new Notes(),
                otherwise: () => Text("Collapsed"))
        );
}
// endsnippet: show

public sealed partial class DetailsKept : Component
{
    [State] public partial bool IsExpanded { get; set; }

    protected override Node Build() =>
        Column(
            Button("Details", () => IsExpanded = !IsExpanded),
            // snippet: visible
            new Notes().Visible(() => IsExpanded)
            // endsnippet: visible
        );
}

// snippet: notes
public sealed partial class Notes : Component
{
    [State] public partial string Text { get; set; } = "";

    protected override Node Build() =>
        TextField(() => Text, v => Text = v).TestId("notes");
}
// endsnippet: notes
