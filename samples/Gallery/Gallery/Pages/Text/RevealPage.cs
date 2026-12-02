using Fuju.Animation;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("text-reveal", "Revealing text", PageGroup.Text, Icon = nameof(FluentIcons.TextEffects20Regular), Order = 6,
    Description = "New text revealed with an effect as it arrives: a fade, a fade and rise, and an effect of the page's own, one grapheme cluster, word or line after another, over emoji, right-to-left text, styled spans and a link, in selectable text.",
    Keywords = "reveal text effect fade rise stagger stream streaming typing animation appear cluster grapheme word line emoji reduced motion")]
public sealed partial class RevealPage : Component
{
    protected override Node Build() => Column(
            Note("TextNode.Reveal plays an effect on a range of a text node's text: each grapheme cluster is drawn as the effect says until its time is up, and then as the text always is. Only the drawing moves: clicks, the caret, the selection and links stay where the text is laid out. With reduced motion the text appears at once."),
            Example<Streamed>("reveal-stream", "Streamed text", "Each button streams the same answer a few words at a time and reveals each piece with an effect. Select text while it streams: the selection keeps its place and colour, and the selected letters take the effect too."),
            Example<Units>("reveal-units", "Word by word, line by line", "The whole paragraph revealed as one range, staggered by word or by line instead of by cluster. Resize the window while it runs: the lines are numbered as the text wraps."),
            Example<Styled>("reveal-styled", "Styles, links and emoji", "The whole paragraph revealed at once with a stagger: the bold and underlined spans, the link and the emoji take the effect, and the underline follows its letters."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Streamed : Component
    {
        private const string Answer = "Text in Fuju is drawn by Fuju itself 😀, so new words can appear as they arrive: each piece of this answer is revealed with the effect you chose, emoji 🚀🌈 and flags 🇯🇵 included. שלום עולם 🌍 is right to left, so its letters appear from the right. A long answer wraps, and the effect carries on from line to line.";

        private static readonly TextEffect Fade = TextEffects.Fade(Motion.Milliseconds(300, Easing.FastOutSlowIn), TimeSpan.FromMilliseconds(12));
        private static readonly TextEffect Rise = TextEffects.FadeAndRise(Motion.Milliseconds(350, Easing.FastOutSlowIn), 8, TimeSpan.FromMilliseconds(12));
        private static readonly TextEffect Drop = new DropIn();

        private TextNode _answer = null!;

        private async Task Stream(TextEffect effect, CancellationToken cancellationToken)
        {
            _answer.Content = "";
            int at = 0;
            while (at < Answer.Length)
            {
                // A few words at a time, as a streamed answer arrives.
                int next = at;
                for (int words = 0; words < 3 && next < Answer.Length; words++)
                {
                    int space = Answer.IndexOf(' ', next + 1);
                    next = space < 0 ? Answer.Length : space + 1;
                }

                _answer.Content = Answer.Substring(0, next);
                _answer.Reveal(at, next, effect);
                at = next;
                await Delay(80, cancellationToken);
            }
        }

        protected override Node Build() => Column(
            Row(
                Button("Fade", ct => Stream(Fade, ct)),
                Button("Fade and rise", ct => Stream(Rise, ct)),
                Button("Drop in (custom)", ct => Stream(Drop, ct)))
            .Gap(8),
            _answer = Text("").Wrap().Selectable().FontSize(16).TestId("reveal-answer"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Units : Component
    {
        private static readonly TextEffect ByWord = TextEffects.FadeAndRise(Motion.Milliseconds(350, Easing.FastOutSlowIn), 8, TimeSpan.FromMilliseconds(70), TextEffectUnit.Word);
        private static readonly TextEffect ByLine = TextEffects.FadeAndRise(Motion.Milliseconds(500, Easing.FastOutSlowIn), 12, TimeSpan.FromMilliseconds(250), TextEffectUnit.Line);

        private TextNode _text = null!;

        protected override Node Build() => Column(
            Row(
                Button("Word by word", () => _text.Reveal(0, _text.Content.Length, ByWord)),
                Button("Line by line", () => _text.Reveal(0, _text.Content.Length, ByLine)))
            .Gap(8),
            _text = Text("A word comes with the punctuation and the white space after it, so a comma appears with its word, and an emoji 🎉 after a space is a word. A line is a line the text is laid out on, so a paragraph that wraps comes in one line after another, and right-to-left text such as שלום עולם comes in from the right.")
                .Wrap().Selectable().FontSize(16).TestId("reveal-units-text"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Styled : Component
    {
        private static readonly TextEffect Rise = TextEffects.FadeAndRise(Motion.Milliseconds(400, Easing.FastOutSlowIn), 12, TimeSpan.FromMilliseconds(8));

        private TextNode _text = null!;

        protected override Node Build() => Column(
            Button("Reveal", () => _text.Reveal(0, _text.Content.Length, Rise)),
            _text = Text(
                    Span("Spans keep their style: "),
                    Span("bold").Bold(),
                    Span(", "),
                    Span("underlined").Underline(),
                    Span(", "),
                    Span("accented").Color(FluentColors.AccentTextFillColorPrimary),
                    Span(", a "),
                    Hyperlink("link that still works", () => Toast.Show("The link was clicked.")),
                    Span(" and emoji 🎉👩🏽‍🚀.")
                ).Wrap().Selectable().FontSize(16).TestId("reveal-styled-text"))
            .Gap(12)
            .AlignItems(Align.Start);
    }

    /// <summary>
    /// An effect of the page's own: each cluster drops into place from half its size above, shrinking from 1.4 times its
    /// size, and turns from the accent colour to its own.
    /// </summary>
    private sealed class DropIn : TextEffect
    {
        private static readonly TimeSpan Each = TimeSpan.FromMilliseconds(400);
        private static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(15);

        public override TimeSpan GetDuration(in TextEffectCounts counts) => Each + (Stagger * Math.Max(0, counts.Clusters - 1));

        public override void Apply(in TextEffectContext context, ref TextEffectState state)
        {
            TimeSpan mine = context.Elapsed - (Stagger * context.Index);
            float t = Easing.FastOutSlowIn.Evaluate((float)(mine / Each));
            Color own = context.Color;
            Color accent = Color.Rgb(0, 120, 212);
            state.Opacity = t;
            state.Scale = 1.4f - (0.4f * t);
            state.Translation = new Point(0, -0.5f * context.FontSize * (1 - t));
            state.Color = new Color(
                accent.R + ((own.R - accent.R) * t),
                accent.G + ((own.G - accent.G) * t),
                accent.B + ((own.B - accent.B) * t),
                own.A);
        }
    }
}
