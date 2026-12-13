using Fuju;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

// The folder's natural namespace, Text, would hide UI.Text in every file that imports Fuju.UI statically.
namespace TextGuide;

// snippet: labels
public sealed partial class Inbox : Component
{
    [State] public partial int Unread { get; set; }

    protected override Node Build() =>
        Column(
            Text("Inbox"),                                    // fixed
            Text(() => $"{Unread} unread").TestId("unread")   // tracked: re-runs when Unread changes
        );
}
// endsnippet: labels

public sealed class Fonts : Component
{
    protected override Node Build() =>
        Column(
            // snippet: fonts
            Text("Settings").TextStyle(FluentTextStyles.Title),
            Text("Bold body").FontWeight(700),
            Text("Larger").FontSize(20),
            Text("Code").Font(new FontFamily("Cascadia Code", "Menlo", "Consolas")),
            Text("Quote").Font(new FontFamily("Georgia")).Italic()
            // endsnippet: fonts
        );
}

// snippet: features
public sealed class Scores : Component
{
    protected override Node Build() =>
        Column(
            Text("Scores").FontFeatures(FontFeatures.SmallCaps).LetterSpacing(0.05f),
            Text("1,024  98  7,310"),
            Text("x => x != 0").Font(new FontFamily("Cascadia Code", "monospace")).FontFeatures(FontFeatures.NoLigatures),
            Text("Condensed").FontVariations(FontVariations.Width(75) + FontVariations.Weight(650))
        )
        // Figures of one width for everything in the column: numbers line up and keep their place as they change.
        .FontFeatures(FontFeatures.TabularFigures + FontFeatures.SlashedZero);
}
// endsnippet: features

// snippet: own-font
public static class AppFonts
{
    // Loaded once, before any text that uses it is laid out; the file is an EmbeddedResource of the project.
    public static readonly FontFamily Brand = FontFamily.FromResource(typeof(AppFonts).Assembly, "TextGuide.Fonts.BrandSans.ttc");
}

public sealed class Welcome : Component
{
    protected override Node Build() =>
        Column(
            Text("Welcome").Font(AppFonts.Brand).FontWeight(700).FontSize(28),
            Text("Set in the application's own typeface").Font(AppFonts.Brand)
        );
}
// endsnippet: own-font

// snippet: language
public sealed class Greetings : Component
{
    protected override Node Build() =>
        Column(
            Text("直す").Language("ja"),         // the Japanese forms of the ideographs
            Text("直接").Language("zh-Hans"),    // the Simplified Chinese forms
            Text("直接").Language("zh-Hant")     // the Traditional Chinese forms
        );
}
// endsnippet: language

// snippet: culture
public sealed class Price(decimal amount) : Component
{
    // "C" formats with the current culture: the user's currency once culture data is on (see the page).
    protected override Node Build() => Text(amount.ToString("C"));
}
// endsnippet: culture

public sealed class Inherited : Component
{
    // snippet: inherited
    protected override Node Build() =>
        Column(
            Text("Caption one"),
            Text("Caption two"),
            Text("Warning").Color(FluentColors.SystemFillColorCaution)
        ).FontSize(12).Foreground(FluentColors.TextFillColorSecondary);
    // endsnippet: inherited
}

public sealed class Wrapping : Component
{
    protected override Node Build() =>
        Column(
            // snippet: wrapping
            Text("A long description that wraps between words at the width it is given.").Wrap().Width(120),
            Text("A long title cut short with an ellipsis").MaxLines(1).Width(120),
            Text("First line\nSecond line"),
            Text("Right-aligned in a left-to-right layout").TextAlign(TextAlignment.End).Width(400)
            // endsnippet: wrapping
        );
}

public sealed class Justified : Component
{
    protected override Node Build() =>
        Column(
            // snippet: justified
            Text("A paragraph set flush with both edges, as in a book or a newspaper column: its last line stays at the start.")
                .Wrap().TextAlign(TextAlignment.Justify).Width(200)
            // endsnippet: justified
        ).AlignItems(Align.Start);
}
