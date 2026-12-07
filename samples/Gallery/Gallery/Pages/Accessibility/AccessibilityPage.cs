using Fuju.Accessibility;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("accessibility", "Names, roles and live regions", PageGroup.Accessibility, Icon = nameof(FluentIcons.Accessibility20Regular),
    Description = "What assistive technologies see: the built-in controls describe themselves; these modifiers name what has no text, describe, relate, hide decoration, announce changes and add actions. Check them with VoiceOver on macOS, Narrator on Windows and Orca on Linux.",
    Keywords = "accessibility a11y screen reader voiceover narrator orca name role description label heading live region announce action semantics hidden")]
public sealed partial class AccessibilityPage : Component
{
    protected override Node Build() => Column(
            Example<Names>("accessibility-names", "Names and descriptions", "An icon-only button needs a name; a field takes its name from the label beside it and its description from the hint under it."),
            Example<Structure>("accessibility-structure", "Headings and regions", "Screen readers list headings and jump between them; a named region is a landmark."),
            Example<Hidden>("accessibility-hidden", "Decoration hidden", "The stars are drawn and still react, but a screen reader reads only the sentence."),
            Example<LiveRegions>("accessibility-live", "Live regions", "Changes are read while focus stays where it is: politely, or interrupting for what is urgent."),
            Example<CustomActions>("accessibility-actions", "Custom actions", "What a context menu or a swipe does for a pointer user, offered under a name (VoiceOver's actions rotor, Narrator's Shift+F10 menu)."),
            Example<CustomControl>("accessibility-custom", "A custom control", "A rating drawn from plain nodes: Adjustable gives it the slider role, the arrow keys and the range; Semantics adds the spoken value."),
            Example<Announce>("accessibility-announce", "Announcing without a node", "A message read once (\"Saved\"), from the window."),
            Section("Checking with a screen reader"),
            Note("macOS: VoiceOver (Cmd+F5); VO+Right reads in order, VO+U lists headings and landmarks, VO+Cmd+Space opens the actions. The Accessibility Inspector (Xcode) audits the window."),
            Note("Windows: Narrator (Win+Ctrl+Enter); Caps Lock+Right reads in order, H moves by heading, Shift+F10 lists actions. Accessibility Insights for Windows runs the automated checks."),
            Note("Linux: Orca (Super+Alt+S) over AT-SPI; Insert+Right reads in order, H moves by heading."),
            Note("The Semantic tree page shows the same tree these tools see, read from the gallery itself."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Names : Component
    {
        [State] public partial int Deleted { get; set; }
        [State] public partial string Email { get; set; } = "";

        protected override Node Build()
        {
            TextNode label = Text("Email address");
            TextNode hint = Text("We never share it.").Color(FluentColors.TextFillColorSecondary);
            return Column(
                Row(
                    Stack(Icon(FluentIcons.Delete20Regular).Width(20).Height(20))
                        .Padding(6)
                        .CornerRadius(FluentMetrics.ControlCornerRadius)
                        .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
                        .FocusVisible(s => s.FocusVisual())
                        .Clickable(() => Deleted++)
                        .AccessibleName("Delete")
                        .ToolTip("Delete")
                        .TestId("accessibility-delete"),
                    Text(() => $"Deleted {Deleted} times")).Gap(12).AlignItems(Align.Center),
                Column(
                    label,
                    TextField(() => Email, v => Email = v).Width(280).LabelledBy(label).DescribedBy(hint).TestId("accessibility-email"),
                    hint).Gap(4))
                .Gap(16);
        }
    }

    [Example]
    public sealed partial class Structure : Component
    {
        protected override Node Build() => Column(
            Text("Order summary").FontSize(18).Heading(2),
            Column(
                Text("Shipping").FontSize(15).Heading(3),
                Text("Arrives Tuesday."))
                .Role(SemanticRole.Region).AccessibleName("Shipping details"),
            Column(
                Text("Payment").FontSize(15).Heading(3),
                Text("Paid by card."))
                .Role(SemanticRole.Region).AccessibleName("Payment details"))
            .Gap(8);
    }

    [Example]
    public sealed partial class Hidden : Component
    {
        protected override Node Build() => Row(
            Row(
                Icon(FluentIcons.Star16Filled).Color(FluentColors.SystemFillColorCaution),
                Icon(FluentIcons.Star16Filled).Color(FluentColors.SystemFillColorCaution),
                Icon(FluentIcons.Star16Filled).Color(FluentColors.SystemFillColorCaution),
                Icon(FluentIcons.Star16Regular)).Gap(2).AccessibilityHidden(),
            Text("Rated 3 out of 4 by reviewers"))
            .Gap(8)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class LiveRegions : Component
    {
        [State] public partial int Results { get; set; }
        [State] public partial bool Offline { get; set; }

        protected override Node Build() => Column(
            Row(
                Button("Find more", () => Results += 3),
                Text(() => $"{Results} results").LiveRegion().TestId("accessibility-results")).Gap(12).AlignItems(Align.Center),
            Row(
                ToggleSwitch("Connection lost", () => Offline, v => Offline = v),
                Text(() => Offline ? "You are offline. Changes are not saved." : "")
                    .Color(FluentColors.SystemFillColorCritical)
                    .LiveRegion(LiveRegion.Assertive)
                    .TestId("accessibility-offline")).Gap(12).AlignItems(Align.Center))
            .Gap(12);
    }

    [Example]
    public sealed partial class CustomActions : Component
    {
        public StateList<string> Messages { get; } = new(["Lunch on Friday?", "Your order has shipped", "Meeting notes"]);
        [State] public partial string Last { get; set; } = "";

        protected override Node Build() => Column(
            For(() => Messages, m => m, m =>
                Row(Text(m).Grow(), Text("Right-click or use the actions menu").Color(FluentColors.TextFillColorTertiary))
                    .Padding(12, 8)
                    .Background(FluentColors.SubtleFillColorSecondary)
                    .CornerRadius(FluentMetrics.ControlCornerRadius)
                    .Selectable(() => false, () => Last = "Opened " + m)
                    .AccessibleAction("Archive", () => { Messages.Remove(m); Last = "Archived " + m; })
                    .AccessibleAction("Reply", () => Last = "Replying to " + m)
                    .TestId("accessibility-message:" + m)),
            Text(() => Last).TestId("accessibility-last-action"),
            Button("Restore the messages", () => { Messages.Clear(); Messages.Add("Lunch on Friday?"); Messages.Add("Your order has shipped"); Messages.Add("Meeting notes"); }))
            .Gap(6);
    }

    [Example]
    public sealed partial class CustomControl : Component
    {
        [State] public partial double Rating { get; set; } = 3;

        protected override Node Build()
        {
            var stars = Row().Gap(4);
            for (int i = 1; i <= 5; i++)
            {
                int value = i;
                stars.Add(Icon(() => Rating >= value ? FluentIcons.Star20Filled : FluentIcons.Star20Regular)
                    .Color(FluentColors.SystemFillColorCaution)
                    .Width(20).Height(20));
            }

            return Row(
                stars
                    .Padding(4)
                    .CornerRadius(FluentMetrics.ControlCornerRadius)
                    .FocusVisible(s => s.FocusVisual())
                    .Adjustable(() => Rating, v => Rating = v, minimum: 0, maximum: 5, smallChange: 1, largeChange: 1)
                    .Semantics(s => s.Value($"{Rating} of 5 stars"))
                    .AccessibleName("Rating")
                    .TestId("accessibility-rating"),
                Text(() => $"{Rating} of 5 — focus it and use the arrow keys"))
                .Gap(12)
                .AlignItems(Align.Center);
        }
    }

    [Example]
    public sealed partial class Announce : Component
    {
        [State] public partial int Saves { get; set; }

        protected override Node Build() => Row(
            Button("Save", () =>
            {
                Saves++;
                AppWindow.Current.Announce("Saved " + Saves + " times");
            }).TestId("accessibility-announce-button"),
            Text(() => Saves == 0 ? "Nothing announced yet" : $"Announced \"Saved {Saves} times\""))
            .Gap(12)
            .AlignItems(Align.Center);
    }
}
