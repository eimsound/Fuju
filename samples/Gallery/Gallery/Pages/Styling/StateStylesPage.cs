using System.Globalization;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("state-styles", "State styles and effects", PageGroup.Styling, Icon = nameof(FluentIcons.CursorHover20Regular), Order = 1,
    Description = "Paint properties that change while a node is hovered, pressed, focused or disabled, shared Style objects, a style chosen by state, and the paint-only effects: elevation, opacity, translation, scale and backdrop blur.",
    Keywords = "style hover pressed focused focus visible disabled shared style opacity translate scale elevation shadow blur backdrop layer")]
public sealed partial class StateStylesPage : Component
{
    protected override Node Build() => Column(
            Example<Layers>("state-styles-layers", "State layers on a plain node", "Hover, press, Tab to it, and disable it. Later layers win per property; while disabled only the base and the disabled layer apply."),
            Example<SharedStyle>("state-styles-shared", "A shared style", "One frozen Style, with its layers and a transition, applied to several nodes."),
            Example<StyleByState>("state-styles-dynamic", "A style chosen by state", "Style(() => ...) swaps whole styles when state changes."),
            Example<Effects>("state-styles-effects", "Paint-only effects", "Opacity draws the subtree into a layer; translation and scale move only the painting, not the layout or the hit area."),
            Example<Blur>("state-styles-blur", "Backdrop blur", "BackdropBlur blurs what is painted behind the node, inside its rounded bounds."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Layers : Component
    {
        [State] public partial bool Allowed { get; set; } = true;
        [State] public partial int Clicks { get; set; }

        protected override Node Build() => Row(
            Stack(Text(() => $"Clicked {Clicks} times"))
                .AlignItems(Align.Center)
                .Width(180).Height(56)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Background(FluentColors.ControlFillColorDefault)
                .Border(1, FluentColors.ControlStrokeColorDefault)
                .Hover(s => s.Background(FluentColors.ControlFillColorSecondary).BorderColor(FluentColors.AccentFillColorDefault))
                .Pressed(s => s.Background(FluentColors.ControlFillColorTertiary).Foreground(FluentColors.TextFillColorSecondary))
                .FocusVisible(s => s.FocusVisual())
                .Disabled(s => s.Background(FluentColors.ControlFillColorDisabled).Foreground(FluentColors.TextFillColorDisabled))
                .Clickable(() => Clicks++)
                .Enabled(() => Allowed)
                .AccessibleName("A plain clickable node"),
            CheckBox("Enabled", () => Allowed, v => Allowed = v))
            .Gap(24)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class SharedStyle : Component
    {
        /// <summary>Defined once, frozen on first use, shared by every node that applies it.</summary>
        private static readonly Style Tile = new Style()
            .Background(FluentColors.CardBackgroundFillColorDefault)
            .Border(1, FluentColors.CardStrokeColorDefault)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .Padding(new Insets(16))
            .Hover(s => s.Background(FluentColors.CardBackgroundFillColorSecondary).BorderColor(FluentColors.AccentFillColorDefault))
            .Pressed(s => s.Scale(0.97f))
            .FocusVisible(s => s.FocusVisual())
            .Transition(StyleProperties.Colors | StyleProperties.Scale, FluentMotion.ControlFast);

        [State] public partial string Last { get; set; } = "none";

        protected override Node Build() => Column(
            Row(
                Stack(Text("Mail")).Style(Tile).Clickable(() => Last = "Mail"),
                Stack(Text("Calendar")).Style(Tile).Clickable(() => Last = "Calendar"),
                Stack(Text("People")).Style(Tile).Clickable(() => Last = "People")).Gap(12),
            Text(() => "Last opened: " + Last))
            .Gap(12);
    }

    [Example]
    public sealed partial class StyleByState : Component
    {
        private static readonly Style Selected = new Style()
            .Background(FluentColors.AccentFillColorDefault).Foreground(FluentColors.TextOnAccentFillColorPrimary)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .FocusVisible(s => s.FocusVisual());

        private static readonly Style Unselected = new Style()
            .Background(FluentColors.SubtleFillColorTransparent).Foreground(FluentColors.TextFillColorPrimary)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .FocusVisible(s => s.FocusVisual());

        [State] public partial int Choice { get; set; }

        protected override Node Build() => Row(
            Option(0, "Day"), Option(1, "Week"), Option(2, "Month"))
            .Gap(4);

        private Node Option(int index, string label) =>
            Stack(Text(label))
                .Padding(12, 6)
                .Style(() => Choice == index ? Selected : Unselected)
                .Selectable(() => Choice == index, () => Choice = index);
    }

    [Example]
    public sealed partial class Effects : Component
    {
        [State] public partial double Opacity { get; set; } = 100;
        [State] public partial double Offset { get; set; }
        [State] public partial double Zoom { get; set; } = 100;

        protected override Node Build() => Row(
            Stack(
                Stack(Text("Card"))
                    .AlignItems(Align.Center)
                    .Width(120).Height(80)
                    .Background(FluentColors.SolidBackgroundFillColorTertiary)
                    .CornerRadius(FluentMetrics.OverlayCornerRadius)
                    .Elevation(FluentElevation.Flyout)
                    .Opacity(() => (float)(Opacity / 100))
                    .Translate(() => new Point((float)Offset, 0))
                    .Scale(() => (float)(Zoom / 100)))
                .AlignItems(Align.Center)
                .Width(260).Height(160),
            Column(
                Labelled("Opacity", Slider(() => Opacity, v => Opacity = v, 0, 100)),
                Labelled("Translation", Slider(() => Offset, v => Offset = v, -60, 60)),
                Labelled("Scale", Slider(() => Zoom, v => Zoom = v, 50, 150)))
                .Gap(8)
                .Grow())
            .Gap(24)
            .AlignItems(Align.Center);

        private static Node Labelled(string label, SliderNode slider) =>
            Column(Text(label).TextStyle(FluentTextStyles.Caption), slider.AccessibleName(label)).Gap(2);
    }

    [Example]
    public sealed partial class Blur : Component
    {
        [State] public partial double Radius { get; set; } = 12;

        protected override Node Build() => Column(
            Stack(
                Row(
                    Stack().Width(60).Height(120).Background(Color.Hex(0xE81123)),
                    Stack().Width(60).Height(120).Background(Color.Hex(0xFFB900)),
                    Stack().Width(60).Height(120).Background(Color.Hex(0x107C10)),
                    Stack().Width(60).Height(120).Background(Color.Hex(0x0078D4)),
                    Stack().Width(60).Height(120).Background(Color.Hex(0x881798))),
                Stack(Text("Frosted"))
                    .AlignItems(Align.Center)
                    .Width(180).Height(72)
                    .CornerRadius(FluentMetrics.OverlayCornerRadius)
                    .Background(FluentColors.LayerOnAcrylicFillColorDefault)
                    .BackdropBlur(() => (float)Radius)
                    .Border(1, FluentColors.SurfaceStrokeColorFlyout))
                .AlignItems(Align.Center),
            Row(Text("Radius"), Slider(() => Radius, v => Radius = v, 0, 40).AccessibleName("Blur radius").Width(240),
                Text(() => Radius.ToString("F0", CultureInfo.InvariantCulture))).Gap(12).AlignItems(Align.Center))
            .Gap(12);
    }
}
