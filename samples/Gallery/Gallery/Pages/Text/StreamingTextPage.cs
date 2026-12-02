using System.Runtime.CompilerServices;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("streaming-text", "Streaming text", PageGroup.Text, Icon = nameof(FluentIcons.ChatSparkle20Regular), Order = 6,
    Description = "Rich text that grows as it arrives: each piece of a streamed answer is appended to a span or added as a span of its own, and only the new text is laid out. A selection in what came before stays, and the link at the end keeps its focus while text is added.",
    Keywords = "stream streaming append span rich text markdown answer chat token incremental selection link")]
public sealed partial class StreamingTextPage : Component
{
    protected override Node Build() => Column(
            Note("A text node's spans can change after it is made: Append adds to a span's text, AppendSpan adds a span, and SetSpans, InsertSpans, RemoveSpans and ReplaceSpans change the list. The node stays the same node and lays out only what the change reaches."),
            Example<Answer>("streaming-answer", "A streamed answer", "Press Ask: words arrive one by one, the emphasised ones as bold spans of their own. Select some of the answer while it grows: the selection stays. The link at the end asks again."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Answer : Component
    {
        private const string Reply = "Leaves are green because of *chlorophyll*, which they use to make food from sunlight. " +
            "As the days grow shorter the tree stops making it, and the *yellow* and *orange* pigments that were there all along show through. " +
            "Some trees also make *red* pigments in autumn, from the sugars left in the leaf.";

        [State] public partial int Run { get; set; }

        protected override Node Build() => Column(
                Button("Ask", () => Run++).TestId("streaming-ask"),
                Dynamic(() => Run == 0 ? null : Streamed(Run)))
            .Gap(12)
            .AlignItems(Align.Stretch);

        private Node Streamed(int run)
        {
            TextSpan reply = Span("");
            TextNode text = Text(Span("Why do leaves change colour in autumn?\n").SemiBold(), reply).Wrap().Selectable();
            Inbox.Consume(Pieces(), piece =>
            {
                if (piece is null)
                {
                    text.AppendSpan(Hyperlink("Ask again", () => Run = run + 1));
                }
                else if (piece.StartsWith('*'))
                {
                    // An emphasised word is a span of its own; the text after it goes to a new plain span.
                    text.AppendSpan(Span(piece.Replace("*", "", StringComparison.Ordinal)).SemiBold());
                    reply = Span("");
                    text.AppendSpan(reply);
                }
                else
                {
                    reply.Append(piece);
                }
            });
            return text;
        }

        /// <summary>The reply word by word, then null for its end.</summary>
        private static async IAsyncEnumerable<string?> Pieces([EnumeratorCancellation] CancellationToken ct = default)
        {
            foreach (string word in Reply.Split(' '))
            {
                await Delay(70, ct);
                yield return word + " ";
            }

            yield return null;
        }
    }
}
