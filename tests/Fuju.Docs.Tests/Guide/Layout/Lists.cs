using Fuju;
using static Fuju.UI;

namespace LayoutGuide;

public static class Lists
{
    // snippet: scroll
    public static Node Article(string[] paragraphs) =>
        Column(
            Text("Release notes").FontSize(20),
            ScrollView(
                Column(For(() => paragraphs, p => p, p => Text(p))).Gap(8)
            ).Grow().TestId("scroll")
        ).Padding(16).Gap(12);
    // endsnippet: scroll
}

// snippet: message
public sealed partial class Message : Observable
{
    public required int Id { get; init; }

    public required string Subject { get; init; }

    [State] public partial bool IsStarred { get; set; }
}
// endsnippet: message

// snippet: inbox
public sealed partial class Inbox : Component
{
    public StateList<Message> Messages { get; } = [];

    protected override Node Build() =>
        Column(
            Text("Inbox").FontSize(20),
            List(() => Messages, message => message.Id, message =>
                Row(
                    Text(message.Subject),
                    Spacer(),
                    Text(() => message.IsStarred ? "Starred" : ""),
                    Button("Star", () => message.IsStarred = !message.IsStarred)
                ).Gap(8).AlignItems(Align.Center)
            ).Grow()
        );
}
// endsnippet: inbox

// snippet: row-state
// Wrong: the row keeps its own state, which is lost whenever the row scrolls out of the list.
public sealed partial class MessageRow : Component
{
    private readonly Message _message;

    public MessageRow(Message message) => _message = message;

    [State] public partial bool IsStarred { get; set; }

    protected override Node Build() =>
        Row(
            Text(_message.Subject),
            Spacer(),
            Text(() => IsStarred ? "Starred" : ""),
            Button("Star", () => IsStarred = !IsStarred)
        ).Gap(8).AlignItems(Align.Center);
}
// endsnippet: row-state

public sealed partial class ForgetfulInbox : Component
{
    public StateList<Message> Messages { get; } = [];

    protected override Node Build() =>
        Column(List(() => Messages, message => message.Id, message => new MessageRow(message)).Grow());
}
