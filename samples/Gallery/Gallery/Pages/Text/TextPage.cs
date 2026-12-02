using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("text", "Text and typography", PageGroup.Text, Icon = nameof(FluentIcons.TextFont20Regular), Order = 1,
    Description = "The Fluent type ramp, weights, wrapping, line limits and alignment; rich text with spans and links; text the user can select and copy; and text in several scripts and directions.",
    Keywords = "text typography font type ramp weight wrap ellipsis align justify justified rich span link hyperlink selectable copy script bidi arabic hebrew emoji")]
public sealed partial class TextPage : Component
{
    protected override Node Build() => Column(
            Example<TypeRamp>("text-ramp", "The type ramp", "FluentTextStyles, as WinUI's TextBlock styles."),
            Example<Weights>("text-weights", "Weights and slant"),
            Example<Wrapping>("text-wrapping", "Wrapping, line limits and alignment", "Change the width: the paragraph wraps, the two-line one ends with an ellipsis."),
            Example<Justified>("text-justified", "Justified text", "Every wrapped line but a paragraph's last is stretched edge to edge: at the spaces, and between the characters of Chinese and Japanese."),
            Example<RichText>("text-rich", "Rich text and links", "Spans with their own weight, colour and decorations; links are Tab stops and open with Enter."),
            Example<SelectableText>("text-selectable", "Selectable text", "Drag to select, double-click a word, triple-click a paragraph, then copy."),
            Example<Scripts>("text-scripts", "Scripts and directions", "Each paragraph takes its direction from its first strong character, and states its language so that every system draws the ideographs the same way. Emoji have a page of their own, Emoji and colour fonts."),
            Example<OwnFont>("text-own-font", "A font of the application's own", "Loaded from an embedded resource with FontFamily.FromResource. The gallery's font draws every letter as a block, regular and bold, so that the face in use is plain to see."),
            Example<Languages>("text-language", "The language of text", "The same ideographs in Japanese, Simplified Chinese, Traditional Chinese and Korean: .Language(...) chooses the forms."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class TypeRamp : Component
    {
        protected override Node Build() => Column(
            Text("Display").TextStyle(FluentTextStyles.Display),
            Text("Title large").TextStyle(FluentTextStyles.TitleLarge),
            Text("Title").TextStyle(FluentTextStyles.Title),
            Text("Subtitle").TextStyle(FluentTextStyles.Subtitle),
            Text("Body large").TextStyle(FluentTextStyles.BodyLarge),
            Text("Body strong").TextStyle(FluentTextStyles.BodyStrong),
            Text("Body").TextStyle(FluentTextStyles.Body),
            Text("Caption").TextStyle(FluentTextStyles.Caption))
            .Gap(4);
    }

    [Example]
    public sealed partial class Weights : Component
    {
        protected override Node Build() => Wrap(
            Text("Light 300").FontWeight(300),
            Text("Regular 400").FontWeight(400),
            Text("Semibold 600").FontWeight(600),
            Text("Bold 700").FontWeight(700),
            Text("Italic").Italic(),
            Text("Secondary colour").Color(FluentColors.TextFillColorSecondary),
            Text("Accent colour").Color(FluentColors.AccentTextFillColorPrimary))
            .Gap(24, 8);
    }

    [Example]
    public sealed partial class Wrapping : Component
    {
        private const string Paragraph = "Fuju lays text out with the platform's shaping and its own line breaking: lines break between words where the Unicode rules allow, and a word too long for the line is broken between characters.";

        [State] public partial double Width { get; set; } = 360;

        protected override Node Build() => Column(
            Row(Text("Width"), Slider(() => Width, v => Width = v, 160, 600, 10).Width(240).AccessibleName("Width")).Gap(12).AlignItems(Align.Center),
            Column(
                Text(Paragraph).Wrap(),
                Text(Paragraph).Wrap().MaxLines(2).Color(FluentColors.TextFillColorSecondary),
                Text("Centred").TextAlign(TextAlignment.Center),
                Text("At the end edge").TextAlign(TextAlignment.End))
            .Gap(12)
            .AlignItems(Align.Stretch)
            .Width(() => (float)Width)
            .Padding(8)
            .Border(1, FluentColors.CardStrokeColorDefault))
            .Gap(12);
    }

    [Example]
    public sealed partial class Justified : Component
    {
        [State] public partial double BoxWidth { get; set; }

        public Justified() => BoxWidth = 360;

        protected override Node Build() => Column(
            Row(Text("Width"), Slider(() => BoxWidth, v => BoxWidth = v, 160, 600, 10).Width(240).AccessibleName("Width")).Gap(12).AlignItems(Align.Center),
            Column(
                Text("Justified text fills each line from the start edge to the end edge by widening the spaces between words. The last line of a paragraph keeps its natural spacing and stands at the start.")
                    .Wrap().TextAlign(TextAlignment.Justify),
                Text("日本語の文章は、文字と文字の間を少しずつ広げて行の端まで揃えます。中文也是这样：每个字之间的距离稍微加大，使每一行两端对齐。")
                    .Wrap().TextAlign(TextAlignment.Justify),
                Text("עברית מיושרת לשני הצדדים: המרווחים בין המילים גדלים, והשורה האחרונה נשארת בהתחלה.")
                    .Wrap().TextAlign(TextAlignment.Justify))
            .Gap(12)
            .AlignItems(Align.Stretch)
            .Width(() => (float)BoxWidth)
            .Padding(8)
            .Border(1, FluentColors.CardStrokeColorDefault))
            .Gap(12);
    }

    [Example]
    public sealed partial class RichText : Component
    {
        [State] public partial int Opened { get; set; }

        protected override Node Build() => Column(
            Text(
                Span("Rich text mixes "), Span("bold").Bold(), Span(", "), Span("italic").Italic(), Span(", "),
                Span("underlined").Underline(), Span(", "), Span("struck").Strikethrough(), Span(", "),
                Span("coloured").Color(FluentColors.AccentTextFillColorPrimary), Span(" and "), Span("larger").FontSize(20),
                Span(" spans, and "), Hyperlink("a link", () => Opened++), Span(" in the middle of a sentence that wraps."))
                .Wrap(),
            Text(() => $"The link was opened {Opened} times").Color(FluentColors.TextFillColorSecondary).TestId("text-link-count"))
            .Gap(8);
    }

    [Example]
    public sealed partial class SelectableText : Component
    {
        protected override Node Build() => Column(
            Text("Select this paragraph, or a word of it, and copy it with the system's copy key. Selectable text is not a Tab stop; links inside it are.")
                .Wrap().Selectable(),
            Text(Span("Error code "), Span("0x80070005").Bold(), Span(": selectable and a Tab stop, for keyboard users who must copy it."))
                .Wrap().Selectable().TabStop(true))
            .Gap(12);
    }

    [Example]
    public sealed partial class Scripts : Component
    {
        protected override Node Build() => Column(
            Text("English: The quick brown fox jumps over the lazy dog."),
            Text("Ελληνικά: Γαζέες καὶ μυρτιὲς δὲν θὰ βρῶ πιὰ στὸ χρυσαφὶ ξέφωτο."),
            Text("Русский: Съешь же ещё этих мягких французских булок."),
            Text("日本語：いろはにほへと ちりぬるを、漢字とカタカナも。").Language("ja"),
            Text("中文：我能吞下玻璃而不伤身体。").Language("zh-Hans"),
            Text("한국어: 다람쥐 헌 쳇바퀴에 타고파.").Language("ko"),
            Text("हिन्दी: ऋषियों को सताने वाले दुष्ट राक्षसों के राजा रावण का सर्वनाश।"),
            Text("ไทย: เป็นมนุษย์สุดประเสริฐเลิศคุณค่า"),
            Text("עברית: דג סקרן שט בים מאוכזב ולפתע מצא חברה."),
            Text("العربية: نص حكيم له سر قاطع وذو شأن عظيم، مكتوب على ثوب أخضر."),
            Text("Mixed: the word שלום (peace) and the number 123 in one line."),
            Text("Emoji: 👋 🎉 🧑‍💻 🇯🇵 (more on the Emoji page)"))
            .Gap(6);
    }

    [Example]
    public sealed partial class OwnFont : Component
    {
        // Loaded once, when the class is first used; the file is an EmbeddedResource of the gallery.
        private static readonly FontFamily Blocks = FontFamily.FromResource(typeof(OwnFont).Assembly, "Gallery.Fonts.GalleryBlocks.ttc");

        protected override Node Build() => Column(
            Text("Regular in Gallery Blocks").Font(Blocks),
            Text("Bold in Gallery Blocks").Font(Blocks).FontWeight(700),
            Text("Gallery Blocks, then the interface font for é and 中").Font(Blocks).Color(FluentColors.TextFillColorSecondary))
            .Gap(8);
    }

    [Example]
    public sealed partial class Languages : Component
    {
        private const string Han = "直 骨 角 写 次 今 令";

        protected override Node Build() => Column(
            Row(Text("ja").Width(72), Text(Han).Language("ja")).Gap(12),
            Row(Text("zh-Hans").Width(72), Text(Han).Language("zh-Hans")).Gap(12),
            Row(Text("zh-Hant").Width(72), Text(Han).Language("zh-Hant")).Gap(12),
            Row(Text("ko").Width(72), Text(Han).Language("ko")).Gap(12))
            .FontSize(20)
            .Gap(8);
    }
}
