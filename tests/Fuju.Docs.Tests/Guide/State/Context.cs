using Fuju;
using static Fuju.UI;

namespace State;

// snippet: context-key
public sealed partial class Account : Observable
{
    [State] public partial string Name { get; set; } = "";
}

public static class Session
{
    // The key: what is handed down, and the value where nothing provides it.
    public static readonly ContextKey<Account?> Account = new(null);
}

public sealed partial class MailShell : Component
{
    [State] public partial Account? SignedIn { get; set; }

    protected override Node Build() =>
        Column(new Header(), new MailList())
            .Provide(Session.Account, () => SignedIn);
}

public sealed class Header : Component
{
    // No parameter to thread through: the header reads what its ancestors provide.
    protected override Node Build() =>
        Text(() => Session.Account.Get()?.Name ?? "Signed out").TestId("who");
}
// endsnippet: context-key

public sealed class MailList : Component
{
    protected override Node Build() => Text("Inbox");
}
