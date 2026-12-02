using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("inline-content", "Inline code and objects", PageGroup.Text, Icon = nameof(FluentIcons.Code20Regular), Order = 7,
    Description = "Spans with a background and padding, as inline code is drawn, wrapped across lines and mixed with right-to-left text; and nodes placed in running text: icons, a button and a badge, aligned on the baseline, centred or at the line's edges, selected and copied as one character.",
    Keywords = "inline code background padding corner radius span highlight inline object icon image button badge baseline alignment selection copy alternative text fffc")]
public sealed partial class InlineContentPage : Component
{
    protected override Node Build() => Column(
            Note("A span's background is drawn under its text and links, with its padding inside, and the selection is drawn over it. An inline object is a node that is one character of the text: lines break around it and grow to fit it, and copying gives its alternative text."),
            Example<InlineCode>("inline-code", "Inline code", "Change the width: a span that wraps draws a box on each line, with its padding only at its two ends."),
            Example<Highlights>("inline-highlights", "Backgrounds and right-to-left text", "A span that right-to-left text splits draws one box per piece. The colours are tracked: the button changes them without laying the text out again."),
            Example<Objects>("inline-objects", "Inline objects", "An icon centred on the text, a button on the baseline, and a badge whose own text sits on the line's baseline. Select across them and copy: each gives its alternative text."),
            Example<Alignments>("inline-alignments", "Alignments", "A tall box sets the line's height; the small boxes are placed on the baseline, raised from it, centred, at the top and at the bottom."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class InlineCode : Component
    {
        private static readonly FontFamily Mono = new("Cascadia Mono", "Consolas", "Menlo", "DejaVu Sans Mono");

        private static TextSpan Code(string text) =>
            Span(text).Font(Mono)
                .Color(FluentColors.InlineCodeForeground)
                .Background(FluentColors.InlineCodeBackground)
                .CornerRadius(4)
                .Padding(4);

        protected override Node Build() => Text(
                Span("Install the package with "),
                Code("dotnet add package Fuju"),
                Span(", then call "),
                Code("App.Run(new MainWindow())"),
                Span(" from "),
                Code("Main"),
                Span(". A long command such as "),
                Code("dotnet publish -c Release -r osx-arm64 -p:PublishAot=true"),
                Span(" wraps like any other text."))
            .Wrap()
            .Selectable();
    }

    [Example]
    public sealed partial class Highlights : Component
    {
        // Ours: two translucent highlighter colours for the example, a yellow and a teal.
        private static readonly Color Yellow = Color.Argb(0x66FFB900);
        private static readonly Color Teal = Color.Argb(0x6600B7C3);

        [State] public partial bool Warm { get; set; }

        protected override Node Build() => Column(
                Text(
                    Span("The words "),
                    Span("שלום עולם mean hello world").Background(() => Warm ? Yellow : Teal).CornerRadius(3).Padding(2),
                    Span(" in Hebrew."))
                    .Wrap()
                    .Selectable(),
                Button("Change the colour", () => Warm = !Warm))
            .Gap(12)
            .AlignItems(Align.Start);
    }

    [Example]
    public sealed partial class Objects : Component
    {
        [State] public partial int Undone { get; set; }

        protected override Node Build() => Column(
                Text(
                    Span("Press "),
                    InlineObject(Icon(FluentIcons.Save20Regular).Width(16).Height(16), "Save").Alignment(InlineAlignment.Center),
                    Span(" to keep your changes, or "),
                    InlineObject(Button("Undo", () => Undone++), "Undo"),
                    Span(" them. This build is "),
                    InlineObject(Text("PREVIEW").FontSize(10).FontWeight(600).Color(FluentColors.TextOnAccentFillColorPrimary)
                        .Padding(6, 2).Background(FluentColors.AccentFillColorDefault).CornerRadius(4), "preview"),
                    Span(".")).Wrap().Selectable(),
                Text(() => $"Undone {Undone} times").Color(FluentColors.TextFillColorSecondary))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Alignments : Component
    {
        private static Node Box(float size) =>
            Column().Width(size).Height(size).Background(FluentColors.AccentFillColorDefault).CornerRadius(2);

        protected override Node Build() => Text(
                Span("Tall "),
                InlineObject(Box(40), "tall"),
                Span(" baseline "),
                InlineObject(Box(10), "baseline"),
                Span(" raised "),
                InlineObject(Box(10), "raised").BaselineOffset(6),
                Span(" centre "),
                InlineObject(Box(10), "centre").Alignment(InlineAlignment.Center),
                Span(" top "),
                InlineObject(Box(10), "top").Alignment(InlineAlignment.Top),
                Span(" bottom "),
                InlineObject(Box(10), "bottom").Alignment(InlineAlignment.Bottom))
            .Wrap()
            .Selectable();
    }
}
