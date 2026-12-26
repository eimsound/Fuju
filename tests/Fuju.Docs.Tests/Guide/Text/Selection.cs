using Fuju;
using static Fuju.UI;

namespace TextGuide;

// snippet: area
public sealed class ReleaseNotes : Component
{
    protected override Node Build() =>
        ScrollView(
            Column(
                Text("Version 2").FontSize(20),
                Text(Span("Text can now be selected across paragraphs: see "), Hyperlink("the guide", () => { }), Span(".")).Wrap(),
                Text("Copy any part of these notes as one piece of text.").Wrap(),
                Button("Download", () => { }),
                Column(Text("Sponsored")).SelectionArea(false)
            ).Gap(8).SelectionArea()
        );
}
// endsnippet: area

// snippet: participant
public sealed class Swatch(string name) : ISelectionParticipant
{
    public int Length => 1;                                         // one position: before it (0) or after it (1)

    public int HitTest(Point point) => point.X < 12 ? 0 : 1;

    public int GetRects(int start, int end, Span<Rect> rects)
    {
        if (end <= start)
            return 0;
        rects[0] = new Rect(0, 0, 24, 24);
        return 1;
    }

    public void SetSelection(int start, int end) { }               // where it would draw its own highlight

    public void GetContent(int start, int end, SelectionContent content) => content.Append(name);
}

public sealed class Palette : Component
{
    protected override Node Build() =>
        Column(
            Text("Accent"),
            Stack().Width(24).Height(24).Background(Color.Rgb(0, 120, 212)).SelectionParticipant(new Swatch("#0078D4")),
            Text("Used for links and the focus ring.")
        ).SelectionArea();
}
// endsnippet: participant

// snippet: joined
public sealed class Note(string title, string body) : Component
{
    // Selectable on its own, and part of the page's selection where the page has one.
    protected override Node Build() =>
        Column(Text(title).FontSize(20), Text(body).Wrap())
            .SelectionArea(SelectionAreaMode.Joined);
}

public sealed class NotesPage : Component
{
    protected override Node Build() =>
        Column(
            Text("Today"),
            new Note("Shopping", "Eggs and flour."),
            Text("Tomorrow")
        ).SelectionArea();
}
// endsnippet: joined

// snippet: content
public sealed class Recipe : Component
{
    protected override Node Build() =>
        Column(
            Text("Ingredients").FontSize(20),
            Column(Text("2 eggs"), Text("100 g flour"))
                .SelectionContent((part, content) =>
                {
                    if (!part.IsWhole)
                        return false;                               // a part copies as plain text
                    content.Append("- 2 eggs\n- 100 g flour");
                    content.Set("text/markdown", "- 2 eggs\n- 100 g flour");
                    return true;
                })
        ).SelectionArea();
}
// endsnippet: content

// snippet: list
public sealed record ChatMessage(int Id, string Author, string Body);

public sealed partial class Conversation(StateList<ChatMessage> messages) : Component
{
    [State] public partial string Notice { get; set; } = "";

    protected override Node Build()
    {
        Node list = List(() => messages, m => m.Id, m => Column(Text(m.Author).FontSize(12), Text(m.Body).Wrap()).Gap(4))
            .SelectionText(m => m.Author + "\n" + m.Body)
            .Gap(12)
            .Grow()
            .SelectionArea();
        SelectionArea area = SelectionArea.Of(list)!;
        area.SelectionChanged += change =>
        {
            Notice = area.Selection switch
            {
                { IsIncomplete: true } => "Some selected messages were removed.",
                null when change.Reason == SelectionChangeReason.Evicted => "All selected messages were removed.",
                { } range => $"From message {range.Anchor.ItemKey} to message {range.Focus.ItemKey}",
                null => ""
            };
        };
        return Column(list, Text(() => Notice).LiveRegion());
    }
}
// endsnippet: list
