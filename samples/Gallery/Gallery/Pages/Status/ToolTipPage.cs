using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("tooltip", "Tooltip", PageGroup.Status, Icon = nameof(FluentIcons.Comment20Regular),
    Description = "WinUI's ToolTipService: rest the pointer on a control (or reach it with Tab) and a tooltip opens above it, on the system's popup material where there is one.",
    Keywords = "tooltip tool tip hover hint help popup")]
public sealed partial class ToolTipPage : Component
{
    protected override Node Build() => Column(
            Example<TextTips>("tooltip-text", "Text tooltips",
                "On buttons, an icon and plain text; a long tip wraps."),
            Example<RichTips>("tooltip-rich", "Tooltips with content of their own"),
            Example<OverContent>("tooltip-backgrounds", "Over varied content",
                "Rest on each swatch: the tooltip's material and border against light, dark, saturated and busy backgrounds."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class TextTips : Component
    {
        protected override Node Build() => Row(
            Button("Save", () => { }).ToolTip("Save the document (Ctrl+S)"),
            Icon(FluentIcons.Info20Regular).Width(20).Height(20).Focusable().AccessibleName("Information")
                .ToolTip("Icons are decoration until they are named; this one is named and has a tip."),
            Text("Hover this text").ToolTip("Tooltips work on any node, not only on controls."),
            Button("Disabled", () => { }).Enabled(false).ToolTip("A disabled control takes no pointer input, so this tip never opens."),
            Button("Long", () => { }).ToolTip("A tooltip wraps its text when it is long, so that it stays readable at the width WinUI gives tooltips, which is 320 pixels at most."))
            .Gap(12)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class RichTips : Component
    {
        protected override Node Build() => Row(
            Button("Weather", () => { }).ToolTip(() => Column(
                    Row(Icon(FluentIcons.WeatherSunny20Regular).Width(20).Height(20), Text("Sunny, 24 °C").TextStyle(FluentTextStyles.BodyStrong)).Gap(8).AlignItems(Align.Center),
                    Text("Light wind from the west.").Color(FluentColors.TextFillColorSecondary))
                .Gap(4)),
            Button("Shortcuts", () => { }).ToolTip(() => Column(
                    Text("Ctrl+C  Copy"), Text("Ctrl+V  Paste"), Text("Ctrl+Z  Undo")).Gap(2)))
            .Gap(12);
    }

    [Example]
    public sealed partial class OverContent : Component
    {
        private static Node Swatch(string name, Color colour, Color text) =>
            Stack(Text(name).Color(text))
                .AlignItems(Align.Center)
                .Width(120).Height(64)
                .Background(colour)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Focusable()
                .AccessibleName(name)
                .ToolTip("A tooltip over " + name.ToLowerInvariant() + ".");

        protected override Node Build() => Wrap(
            Swatch("White", Color.White, Color.Black),
            Swatch("Black", Color.Black, Color.White),
            Swatch("Red", Color.Hex(0xE81123), Color.White),
            Swatch("Yellow", Color.Hex(0xFFD800), Color.Black),
            Swatch("Blue", Color.Hex(0x0063B1), Color.White))
            .Gap(12, 12);
    }
}
