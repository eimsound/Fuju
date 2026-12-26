using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("selection-area", "Selection area", PageGroup.Text, Icon = nameof(FluentIcons.SelectAllOn20Regular), Order = 4,
    Description = "One selection across many texts, as on a web page: drag from one paragraph to another, double- or triple-click and drag on, Shift with the arrow keys, select all and copy; links and buttons inside keep their clicks, text boxes and excluded blocks stay out, a nested area selects on its own, a picture takes part, and a list copies as Markdown.",
    Keywords = "selection area select text copy clipboard drag paragraph word shift click select all selectable participant markdown scroll nested exclude eviction rolling trim key")]
public sealed partial class SelectionAreaPage : Component
{
    protected override Node Build() => Column(
            Note("Text inside .SelectionArea() is one selection, in the order of the tree, copied with a line break between texts. Text in controls that take a press (buttons, links, check boxes) and in text boxes is not part of it, nor a block marked .SelectionArea(false)."),
            Example<Article>("selection-article", "An article", "Drag across the paragraphs; hold the pointer below the box to scroll it while selecting. The link and the button keep their clicks; the sponsored block is left out."),
            Example<Nested>("selection-nested", "A nested area", "The quotation is an area of its own: a selection made in it is separate from the one around it, which passes over it."),
            Example<Joined>("selection-joined", "An area that joins the one around it", "The card is selectable wherever it is put: on the left it is an area of its own, on the right it is part of the page's area, so a drag runs from the text above it through it to the text below."),
            Example<Swatches>("selection-participant", "Something other than text", "Each colour chip takes part with .SelectionParticipant(...) and copies as its colour's code."),
            Example<Steps>("selection-content", "A container's own content", "Select the whole list and copy: it is copied as a Markdown list (with text/markdown for applications that take it); part of it copies as plain text."),
            Example<Conversation>("selection-list", "Through a long list", "Five hundred messages in a lazy list, which builds only those in view. Drag below the list to select while it scrolls, or select all: the copy has every message selected, including those not built."),
            Example<RollingRows>("selection-rolling", "A rolling list", "Drag up from a later row, then advance the list. Each step replaces the oldest five rows with five new ones. The status shows which part of your selection survives."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Article : Component
    {
        [State] public partial int Downloads { get; set; }

        protected override Node Build()
        {
            Node area = Column(
                    Text("Release notes").TextStyle(FluentTextStyles.Subtitle),
                    Text(Span("Version 2 lets the reader select across paragraphs. See "), Hyperlink("the guide", () => { }), Span(" for the details.")).Wrap(),
                    Text("A double click selects a word and a triple click a paragraph; dragging after either goes on by words or paragraphs.").Wrap(),
                    Row(Button("Download", () => Downloads++), Text(() => $"Downloaded {Downloads} times")).Gap(12).AlignItems(Align.Center),
                    TextField("Search the notes").AccessibleName("Search"),
                    Column(Text("Sponsored: this block is not part of the selection.").Wrap())
                        .Padding(8).Background(FluentColors.SubtleFillColorSecondary).SelectionArea(false),
                    Text("Shift with the arrow keys moves the selection's end from one paragraph into the next.").Wrap(),
                    Text("Ctrl+A (Cmd+A on macOS) selects everything in the area, and Ctrl+C copies it.").Wrap(),
                    Text("The end of the notes.").Wrap())
                .Gap(12)
                .AlignItems(Align.Stretch)
                .SelectionArea();
            return Column(
                    ScrollView(area.Padding(0, 0, 12, 0)).Height(220),
                    Row(
                        Button("Select all", () => SelectionArea.Of(area)?.SelectAll()),
                        Button("Clear", () => SelectionArea.Of(area)?.Clear()),
                        Button("Copy", () => SelectionArea.Of(area)?.Copy()))
                    .Gap(8))
                .Gap(12)
                .AlignItems(Align.Stretch);
        }
    }

    [Example]
    public sealed partial class Nested : Component
    {
        protected override Node Build() => Column(
                Text("The outer text before the quotation.").Wrap(),
                Column(
                        Text("“A quotation with a selection of its own.”").Wrap(),
                        Text("— Its author").Color(FluentColors.TextFillColorSecondary))
                    .Padding(12)
                    .Border(1, FluentColors.CardStrokeColorDefault)
                    .SelectionArea(),
                Text("The outer text after it.").Wrap())
            .Gap(12)
            .AlignItems(Align.Stretch)
            .SelectionArea();
    }

    [Example]
    public sealed partial class Joined : Component
    {
        private static Node Card() => Column(
                Text("Release 2").FontWeight(600),
                Text("Selection across paragraphs.").Wrap())
            .Gap(4)
            .Padding(12)
            .Border(1, FluentColors.CardStrokeColorDefault)
            .SelectionArea(SelectionAreaMode.Joined);

        protected override Node Build() => Row(
                Column(Text("On its own (no area around it):").Wrap(), Card()).Gap(12).AlignItems(Align.Stretch).Grow(),
                Column(Text("Inside an area, before the card.").Wrap(), Card(), Text("And after it.").Wrap())
                    .Gap(12)
                    .AlignItems(Align.Stretch)
                    .Grow()
                    .SelectionArea())
            .Gap(24);
    }

    [Example]
    public sealed partial class Swatches : Component
    {
        private sealed class Swatch(string code) : ISelectionParticipant
        {
            public int Length => 1;

            public int HitTest(Point point) => point.X < 12 ? 0 : 1;

            public int GetRects(int start, int end, Span<Rect> rects)
            {
                if (end <= start)
                    return 0;
                rects[0] = new Rect(0, 0, 24, 24);
                return 1;
            }

            public void SetSelection(int start, int end) { }

            public void GetContent(int start, int end, SelectionContent content) => content.Append(code);
        }

        private static Node Chip(string name, byte r, byte g, byte b, string code) => Row(
                Stack().Width(24).Height(24).CornerRadius(4).Background(Color.Rgb(r, g, b)).SelectionParticipant(new Swatch(code)),
                Text(name))
            .Gap(8)
            .AlignItems(Align.Center);

        protected override Node Build() => Column(
                Text("The accent colours"),
                Chip("Blue", 0, 120, 212, "#0078D4"),
                Chip("Green", 16, 124, 16, "#107C10"),
                Chip("Red", 196, 43, 28, "#C42B1C"))
            .Gap(8)
            .SelectionArea();
    }

    [Example]
    public sealed partial class Steps : Component
    {
        private static readonly string[] Items = ["Open the file", "Select the paragraphs", "Copy them"];

        protected override Node Build() => Column(
                Text("Steps"),
                Column(
                        Text("1. " + Items[0]),
                        Text("2. " + Items[1]),
                        Text("3. " + Items[2]))
                    .Gap(4)
                    .SelectionContent((part, content) =>
                    {
                        if (!part.IsWhole)
                            return false;
                        string markdown = "1. " + Items[0] + "\n2. " + Items[1] + "\n3. " + Items[2];
                        content.Append(markdown);
                        content.Set("text/markdown", markdown);
                        return true;
                    }),
                Text("After the list."))
            .Gap(8)
            .SelectionArea();
    }

    [Example]
    public sealed partial class Conversation : Component
    {
        private sealed record Message(int Id, string Author, string[] Paragraphs);

        private static readonly string[] Authors = ["Ada", "Grace", "Linus", "Margaret"];

        private static readonly string[] Sentences =
        [
            "The build is green again.",
            "I moved the list's estimate into the data, so the scroll bar stops jumping.",
            "Could you look at the copy from a selection that runs off the screen?",
            "Every message between the ends is in it, even the ones the list has not built.",
            "Let's keep the template as it is and add the text for whole messages.",
            "Done, and the test covers a selection that starts halfway through a message.",
        ];

        private static readonly Message[] Messages = CreateMessages(500);

        private static Message[] CreateMessages(int count)
        {
            var messages = new Message[count];
            for (int i = 0; i < count; i++)
            {
                var paragraphs = new string[1 + i % 3];
                for (int p = 0; p < paragraphs.Length; p++)
                    paragraphs[p] = $"{Sentences[(i + p) % Sentences.Length]} ({i + 1}.{p + 1})";
                messages[i] = new Message(i, Authors[i % Authors.Length], paragraphs);
            }
            return messages;
        }

        private static Node Bubble(Message message)
        {
            var children = new Node[message.Paragraphs.Length + 1];
            children[0] = Text(message.Author).TextStyle(FluentTextStyles.BodyStrong);
            for (int p = 0; p < message.Paragraphs.Length; p++)
                children[p + 1] = Text(message.Paragraphs[p]).Wrap();
            return Column(children)
                .Gap(4)
                .Padding(12, 8, 12, 8)
                .CornerRadius(8)
                .Background(FluentColors.CardBackgroundFillColorDefault)
                .Border(1, FluentColors.CardStrokeColorDefault);
        }

        protected override Node Build()
        {
            Node area = List(() => Messages, m => m.Id, Bubble)
                .SelectionText(m => m.Author + "\n" + string.Join("\n", m.Paragraphs))
                .Gap(8)
                .Height(320)
                .SelectionArea();
            return Column(
                    area,
                    Row(
                        Button("Select all", () => SelectionArea.Of(area)?.SelectAll()),
                        Button("Copy", () => SelectionArea.Of(area)?.Copy()))
                    .Gap(8))
                .Gap(12)
                .AlignItems(Align.Stretch);
        }
    }

    [Example]
    public sealed partial class RollingRows : Component
    {
        private readonly StateList<int> _rows = new(Enumerable.Range(1, 50));
        private int _next = 51;

        [State] public partial string Status { get; set; } = "No selection";

        private static string Line(int id) => $"Row {id}\t收到 🙂  Message received";

        private void Advance()
        {
            _rows.RemoveRange(0, 5);
            for (int i = 0; i < 5; i++)
                _rows.Add(_next++);
        }

        private static string Describe(SelectionPosition at) =>
            at.IsItemEnd ? $"row {at.ItemKey}, end" : $"row {at.ItemKey}, offset {at.Offset}";

        protected override Node Build()
        {
            Node list = List(() => _rows, id => id, id => Text(Line(id)).Padding(8, 4))
                .Height(200)
                .SelectionText(Line)
                .SelectionArea()
                .TabStop(true)
                .AccessibleName("Rolling messages")
                .TestId("rolling-list");
            SelectionArea area = SelectionArea.Of(list)!;
            area.SelectionChanged += change =>
            {
                if (area.Selection is { } range)
                {
                    string warning = range.IsIncomplete ? "Some selected rows were removed. " : "";
                    Status = $"{warning}From {Describe(range.Anchor)} to {Describe(range.Focus)}";
                }
                else
                {
                    Status = change.Reason == SelectionChangeReason.Evicted ? "All selected rows were removed." : "No selection";
                }
            };
            return Column(
                    list,
                    Wrap(
                        Button("Advance five rows", Advance).TestId("rolling-advance"),
                        Button("Select all", area.SelectAll).TestId("rolling-select"),
                        Button("Clear", area.Clear).TestId("rolling-clear"))
                    .Gap(8),
                    Text(() => Status).Wrap().LiveRegion().TestId("rolling-status"))
                .Gap(12)
                .AlignItems(Align.Stretch);
        }
    }
}
