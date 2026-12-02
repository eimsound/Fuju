using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("emoji", "Emoji and colour fonts", PageGroup.Text, Icon = nameof(FluentIcons.Emoji20Regular), Order = 5,
    Description = "Colour emoji drawn by the system's emoji font: single emoji, skin tones, joined sequences, flags, keycaps and the presentation selectors; emoji inside wrapped, selectable, right-to-left and shortened text and in a text field; at several sizes and faded with the node's opacity.",
    Keywords = "emoji colour color font glyph skin tone zwj family flag keycap variation selector presentation fe0f fe0e grapheme cluster caret opacity")]
public sealed partial class EmojiPage : Component
{
    protected override Node Build() => Column(
            Note("Emoji are drawn in colour by the system's emoji font (Apple Color Emoji on macOS, Segoe UI Emoji on Windows, Noto Color Emoji on Linux), so they look as they do in the system's own applications. They are drawn at full opacity whatever the alpha of the text colour, as WinUI and Core Text draw them; the node's opacity fades them."),
            Example<Single>("emoji-single", "Single emoji"),
            Example<SkinTones>("emoji-skin-tones", "Skin tones", "A hand followed by each of the five skin tone modifiers: each pair is one glyph."),
            Example<Sequences>("emoji-sequences", "Joined sequences", "People, families and flags joined with ZERO WIDTH JOINER (U+200D): each sequence is one glyph and one caret stop."),
            Example<Flags>("emoji-flags", "Flags", "Pairs of regional indicator letters, and a subdivision flag written with tag characters."),
            Example<Keycaps>("emoji-keycaps", "Keycaps", "A digit, # or * followed by U+FE0F and COMBINING ENCLOSING KEYCAP (U+20E3)."),
            Example<Presentation>("emoji-presentation", "Text and emoji presentation", "The same character alone, with VARIATION SELECTOR-16 (U+FE0F, emoji presentation: in colour) and with VARIATION SELECTOR-15 (U+FE0E, text presentation: an outline in the text colour)."),
            Example<InText>("emoji-in-text", "Emoji in text", "Change the width: lines break between emoji, never inside a sequence, and the shortened line ends with an ellipsis after a whole sequence. The second paragraph is selectable; the third is right to left."),
            Example<InField>("emoji-field", "In a text field", "The arrow keys step over a whole sequence, Backspace deletes one, a click never lands inside one."),
            Example<Sizes>("emoji-sizes", "Sizes", "From 12 to 64 pixels: sharp at every size and scale, the bitmap fonts' strikes scaled down, never up."),
            Example<Faded>("emoji-opacity", "Opacity", "The node's opacity fades emoji with the text. The text colour's own alpha does not: the secondary text colour is translucent, its emoji are not."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Single : Component
    {
        protected override Node Build() => Text("😀 😂 🥰 😎 🤔 🙃 👍 👋 🎉 🔥 ⭐ 🍕 🐱 🌍 🚀 💡 ✅ ❌")
            .FontSize(24).Wrap();
    }

    [Example]
    public sealed partial class SkinTones : Component
    {
        protected override Node Build() => Column(
            Text("👋 👋🏻 👋🏼 👋🏽 👋🏾 👋🏿").FontSize(24),
            Text("👍 👍🏻 👍🏼 👍🏽 👍🏾 👍🏿").FontSize(24))
            .Gap(8);
    }

    [Example]
    public sealed partial class Sequences : Component
    {
        protected override Node Build() => Column(
            Text("👨‍👩‍👧‍👦 👩‍👩‍👦 👨‍👨‍👧‍👧 👩‍👧").FontSize(24),
            Text("🧑‍💻 👩🏽‍🚀 🧑🏿‍🔬 👨🏻‍🍳 🏃‍♀️ 🧑‍🤝‍🧑").FontSize(24),
            Text("🏳️‍🌈 🏳️‍⚧️ 🏴‍☠️ ❤️‍🔥 🐻‍❄️").FontSize(24))
            .Gap(8);
    }

    [Example]
    public sealed partial class Flags : Component
    {
        protected override Node Build() => Column(
            Text("🇯🇵 🇫🇷 🇩🇪 🇺🇦 🇧🇷 🇨🇦 🇺🇳 🇪🇺 🏴󠁧󠁢󠁳󠁣󠁴󠁿").FontSize(24),
            SystemNote("Windows", OperatingSystem.IsWindows(),
                "Segoe UI Emoji has no flags: on Windows a flag shows as its two letters (JP, FR, ...), as it does in Windows' own applications. That is the system font's behaviour, not a fault; macOS and Linux draw the flags."))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Keycaps : Component
    {
        protected override Node Build() => Text("0️⃣ 1️⃣ 2️⃣ 3️⃣ 4️⃣ 5️⃣ 6️⃣ 7️⃣ 8️⃣ 9️⃣ #️⃣ *️⃣ 🔟").FontSize(24).Wrap();
    }

    [Example]
    public sealed partial class Presentation : Component
    {
        private static Node Triple(string character, string name) => Row(
            Text(name).Width(120),
            Text(character).FontSize(24).Width(48),
            Text(character + "️").FontSize(24).Width(48),
            Text(character + "︎").FontSize(24).Width(48))
            .AlignItems(Align.Center);

        protected override Node Build() => Column(
            Row(Text("").Width(120), Text("Alone").Width(48), Text("FE0F").Width(48), Text("FE0E").Width(48))
                .Opacity(0.7f),
            Triple("❤", "Heart"),
            Triple("☺", "Smiling face"),
            Triple("✈", "Aeroplane"),
            Triple("☀", "Sun"),
            Triple("©", "Copyright"))
            .Gap(4);
    }

    [Example]
    public sealed partial class InText : Component
    {
        private const string Mixed = "Emoji sit in running text 😀 like words: a family 👨‍👩‍👧‍👦 is one cluster, a flag 🇯🇵 too, and a run of them 🎉🎉🎉🧑‍💻🧑‍💻🏳️‍🌈🏳️‍🌈👍🏽👍🏽 wraps between sequences, never inside one.";

        [State] public partial double BoxWidth { get; set; }

        public InText() => BoxWidth = 320;

        protected override Node Build() => Column(
            Row(Text("Width"), Slider(() => BoxWidth, v => BoxWidth = v, 120, 600, 10).Width(240).AccessibleName("Width")).Gap(12).AlignItems(Align.Center),
            Column(
                Text(Mixed).Wrap(),
                Text("Select across these: 👩🏽‍🚀 rockets 🚀, 🏳️‍🌈 flags and 1️⃣ keycaps. Double-click a word, drag over the emoji.")
                    .Wrap().Selectable().TestId("emoji-selectable"),
                Text("שלום 👋 עולם 🌍 — مرحبا 😀 بالعالم 🎉").Wrap(),
                Text("A single line that is cut short 👨‍👩‍👧‍👦🧑‍💻🏳️‍🌈🇯🇵1️⃣👍🏽😀🎉🔥⭐🍕🐱🌍🚀💡").MaxLines(1).TestId("emoji-ellipsis"))
            .Gap(12)
            .AlignItems(Align.Stretch)
            .Width(() => (float)BoxWidth)
            .Padding(8)
            .Border(1, FluentColors.CardStrokeColorDefault))
            .Gap(12);
    }

    [Example]
    public sealed partial class InField : Component
    {
        [State] public partial string Message { get; set; }

        public InField() => Message = "Hi 👋🏽 from the 👨‍👩‍👧‍👦 in 🇯🇵 1️⃣";

        protected override Node Build() => Column(
            TextField(() => Message, v => Message = v).Header("Message").Width(320).TestId("emoji-field-input"),
            Text(() => $"{Message.Length} UTF-16 code units").Color(FluentColors.TextFillColorSecondary))
            .Gap(8);
    }

    [Example]
    public sealed partial class Sizes : Component
    {
        private static Node At(float size) => Column(
            Text("😀👍🏽🏳️‍🌈").FontSize(size),
            Text($"{size:0} px").TextStyle(FluentTextStyles.Caption).Color(FluentColors.TextFillColorSecondary))
            .Gap(4);

        protected override Node Build() => Wrap(At(12), At(16), At(20), At(28), At(40), At(64))
            .Gap(24, 12)
            .AlignItems(Align.End);
    }

    [Example]
    public sealed partial class Faded : Component
    {
        [State] public partial double Level { get; set; }

        public Faded() => Level = 0.5;

        protected override Node Build() => Column(
            Row(Text("Opacity"), Slider(() => Level, v => Level = v, 0, 1, 0.05).Width(240).AccessibleName("Opacity")).Gap(12).AlignItems(Align.Center),
            Text("Faded 😀 👨‍👩‍👧‍👦 🏳️‍🌈 text").FontSize(24).Opacity(() => (float)Level).TestId("emoji-faded"),
            Text("Secondary colour 😀 👨‍👩‍👧‍👦 🏳️‍🌈, emoji opaque").FontSize(24).Color(FluentColors.TextFillColorSecondary))
            .Gap(12);
    }
}
