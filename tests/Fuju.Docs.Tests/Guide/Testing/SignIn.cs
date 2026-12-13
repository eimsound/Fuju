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
            TextField(() => User, v => User = v).AccessibleName("User name").TestId("user"),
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
    public StateList<int> Messages { get; } = [.. Enumerable.Range(1, 30)];

    protected override Node Build() =>
        ScrollView(
            Column(
                For(() => Messages, id => id, id =>
                    Row(Text($"Message {id}").Grow(), Button("Delete", () => Messages.Remove(id)))
                        .Gap(8).Padding(8).TestId($"message:{id}"))
            ).Gap(4)
        ).Height(200);
}
// endsnippet: mailbox

// snippet: picker
public sealed partial class ColourPicker : Component
{
    [State] public partial string Colour { get; set; } = "Red";

    protected override Node Build() =>
        ComboBox(() => Colour, v => Colour = v, ["Red", "Green", "Blue", "Grey"])
            .AccessibleName("Colour").TestId("colour");
}
// endsnippet: picker

// snippet: preferences
// Where the application keeps what the user saved: outside the window, so a test reads it from here.
public sealed class PreferenceStore
{
    public string Email { get; set; } = "";
    public bool Newsletter { get; set; }
    public string Language { get; set; } = "English";
    public double FontSize { get; set; } = 14;
}

public sealed partial class Preferences(PreferenceStore store) : Component
{
    [State] public partial string Email { get; set; } = store.Email;
    [State] public partial bool Newsletter { get; set; } = store.Newsletter;
    [State] public partial string? Language { get; set; } = store.Language;
    [State] public partial double FontSize { get; set; } = store.FontSize;
    [State] public partial int Theme { get; set; }
    [State] public partial bool IsSaved { get; set; }

    private bool IsEmailValid => Email.Contains('@');

    protected override Node Build() =>
        Column(
            TextField(() => Email, v => Email = v).Header("Email").TestId("email")
                .Validation(() => Email.Length == 0 || IsEmailValid ? Validation.None : Validation.Error("Enter an email address")),
            ToggleSwitch("Newsletter", () => Newsletter, v => Newsletter = v).TestId("newsletter"),
            ComboBox(() => Language, v => Language = v, ["English", "French", "German"])
                .AccessibleName("Language").TestId("language"),
            NumberBox(() => FontSize, v => FontSize = v, minimum: 8, maximum: 32)
                .AccessibleName("Font size").TestId("font-size"),
            RadioButtons(() => Theme, v => Theme = v, "System", "Light", "Dark").AccessibleName("Theme").TestId("theme"),
            AccentButton("Save", Save).Enabled(() => IsEmailValid).TestId("save"),
            Show(() => IsSaved, () => Text("Saved"))
        ).Padding(16).Gap(8);

    private void Save()
    {
        store.Email = Email;
        store.Newsletter = Newsletter;
        store.Language = Language ?? "";
        store.FontSize = FontSize;
        IsSaved = true;
    }
}
// endsnippet: preferences

// snippet: meter
// A level the application draws itself, changing on every frame while it records.
public sealed partial class LevelMeter : Component
{
    [State] public partial float Level { get; set; }

    protected override Node Build() =>
        Canvas(c => c.FillRect(new Rect(0, 0, c.Size.Width * Level, c.Size.Height), c.Foreground))
            .Height(8).AlignSelf(Align.Stretch).AccessibleName("Level");
}
// endsnippet: meter
