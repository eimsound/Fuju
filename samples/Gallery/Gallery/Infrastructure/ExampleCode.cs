using Fuju.Accessibility;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Gallery;

/// <summary>
/// The foot of an example card: a strip with a code toggle and a copy button, and the example's source below it while
/// the toggle is on. It is the gallery's own and deliberately not an expander, so that it is not taken for the control
/// the Expander page shows: no header row to click, no chevron and no sliding. The strip holds two small buttons, and
/// the code appears and goes at once.
/// </summary>
public static class ExampleCode
{
    /// <summary>
    /// The foot of an example card for a piece of source. Its toggle's test identifier is <c>code-toggle:</c> and its
    /// copy button's <c>code-copy:</c>, each followed by the card's.
    /// </summary>
    /// <param name="card">The test identifier of the example's card.</param>
    /// <param name="source">The example's source code.</param>
    /// <param name="shown">Whether the code shows at first.</param>
    public static Node Of(string card, string source, bool shown)
    {
        var open = new Signal<bool>(shown);
        return Column(
            Row(
                CodeToggle(() => open.Value, v => open.Value = v).TestId("code-toggle:" + card),
                Spacer(),
                StripButton(FluentIcons.Copy16Regular, "Copy").Clickable(async () =>
                {
                    // The clipboard is the window's, reached from the click like everything else the window offers.
                    AppWindow window = AppWindow.Current;
                    if (window.Clipboard is { } clipboard && await clipboard.SetTextAsync(source))
                        window.Announce("Copied");
                }).TestId("code-copy:" + card))
            .AlignItems(Align.Center)
            .Padding(8, 6),
            Show(() => open.Value, () => CodeView.Of(source)))
        .AlignItems(Align.Stretch)
        .Background(GalleryTokens.CodeBackground)
        .Border(new Insets(0, 1, 0, 0), GalleryTokens.PageBorder);
    }

    /// <summary>The code toggle: a small button that stays lit, in the accent colour, while the code shows.</summary>
    private static RowLayout CodeToggle(Func<bool> isOn, Action<bool> setOn) =>
        StripButton(FluentIcons.Code16Regular, "Code")
            .Style(() => isOn() ? s_on : null)
            .Checkable(isOn, setOn)
            .Role(SemanticRole.Button) // A button with the Toggle pattern, as the toggle button is.
            .AccessibleName("Show code")
            .ToolTip("Show or hide the source code");

    private static readonly Style s_on = new Style()
        .Background(FluentColors.SubtleFillColorSecondary)
        .Foreground(FluentColors.AccentTextFillColorPrimary);

    /// <summary>A small subtle button with an icon and a label, as in a command bar.</summary>
    private static RowLayout StripButton(VectorPath icon, string label) =>
        Row(Icon(icon).Width(16).Height(16), Text(label))
            .AlignItems(Align.Center)
            .Gap(6)
            .Padding(8, 4)
            .MinHeight(28)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .Pressed(s => s.Background(FluentColors.SubtleFillColorTertiary).Foreground(FluentColors.TextFillColorSecondary))
            .FocusVisible(s => s.FocusVisual());
}
