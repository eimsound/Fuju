using Fuju;
using static Fuju.UI;

namespace Testing;

// snippet: component
public sealed partial class SignIn : Component
{
    [State] public partial string User { get; set; } = "";
    [State] public partial bool IsSignedIn { get; set; }

    protected override Node Build() =>
        Column(
            TextField(() => User, v => User = v).TestId("user"),
            Button("Sign in", () => IsSignedIn = User.Length > 0).TestId("sign-in"),
            Show(() => IsSignedIn,
                () => Text(() => $"Welcome, {User}").TestId("welcome")
                    .Exit(s => s.Opacity(0)))
        ).Padding(16).Gap(8);
}

public sealed class SignInApp : App
{
    protected override Window MainWindow() => Window("Sign in", new Size(320, 200), () => new SignIn());
}
// endsnippet: component

// snippet: clock
// The clock comes in through the constructor: the system's in the application, the test's clock in a test.
public sealed partial class Reminder(TimeProvider clock) : Component
{
    [State] public partial bool IsDue { get; set; }

    protected override Node Build() =>
        Column(
            Button("Remind me in 5 s", async ct =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), clock, ct);
                IsDue = true;
            }),
            Text("Time is up").Visible(() => IsDue).TestId("due")
        );
}

// The application hands its clock down; its entry point passes TimeProvider.System.
public sealed class ReminderApp(TimeProvider clock) : App
{
    protected override Window MainWindow() => Window("Reminder", new Size(320, 200), () => new Reminder(clock));
}
// endsnippet: clock

// snippet: mailbox
// A long list of messages, each a card with the same buttons: "Delete" is not unique in the window, only in a card.
public sealed partial class Mailbox : Component
{
    public StateList<string> Subjects { get; } = [.. Enumerable.Range(1, 30).Select(i => "Message " + i)];

    protected override Node Build() =>
        ScrollView(
            Column(
                For(() => Subjects, s => s, subject =>
                    Row(Text(subject).Grow(), Button("Delete", () => Subjects.Remove(subject)))
                        .Gap(8).Padding(8).TestId(subject))
            ).Gap(4)
        ).Height(200);
}
// endsnippet: mailbox

// snippet: picker
public sealed partial class ColourPicker : Component
{
    [State] public partial string Colour { get; set; } = "Red";

    protected override Node Build() =>
        ComboBox(() => Colour, v => Colour = v, ["Red", "Green", "Blue", "Grey"]).TestId("colour");
}
// endsnippet: picker
