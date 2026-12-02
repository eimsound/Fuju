using Fuju;
using static Fuju.UI;

namespace State;

// snippet: effect
public sealed class Preferences
{
    public string LastSearch { get; set; } = "";
}

public sealed partial class SearchBox(Preferences preferences) : Component
{
    [State] public partial string Query { get; set; } = "";

    protected override Node Build()
    {
        // Runs now and again whenever Query changes; stops when the component unmounts.
        Effect.Start(() => preferences.LastSearch = Query);

        return TextField(() => Query, v => Query = v).TestId("query");
    }
}
// endsnippet: effect
