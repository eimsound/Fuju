using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("command-bar-flyout", "Command bar flyout", PageGroup.Overlays, Icon = nameof(FluentIcons.TextBulletListSquare20Regular),
    Description = "WinUI's CommandBarFlyout: a compact row of primary icon/toggle buttons above an expandable secondary menu.",
    Keywords = "command bar flyout toolbar context menu popup primary secondary")]
public sealed partial class CommandBarFlyoutPage : Component
{
    protected override Node Build() => Column(
            Example<PrimaryAndSecondary>("command-bar-flyout-standard", "Standard flyout",
                "Click the button to open primary formatting and editing commands alongside an expandable menu of secondary actions."),
            Example<ContextAndTransient>("command-bar-flyout-context", "Context flyout in Transient mode",
                "Right-click the card (or press Shift+F10 when focused) to open the compact primary row; click More or press Down to expand secondary actions."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class PrimaryAndSecondary : Component
    {
        [State] public partial bool IsBold { get; set; }
        [State] public partial bool IsItalic { get; set; }
        [State] public partial string LastAction { get; set; } = "None";

        protected override Node Build() => Column(
                Button("Open CommandBarFlyout").CommandBarFlyout(
                    [
                        AppBarToggleButton("Bold", () => IsBold, v => IsBold = v, Glyphs.Checkmark),
                        AppBarToggleButton("Italic", () => IsItalic, v => IsItalic = v, Glyphs.Clock),
                        AppBarSeparator(),
                        AppBarButton("Copy", () => LastAction = "Copied", FluentIcons.Copy16Regular),
                        AppBarButton("Paste", () => LastAction = "Pasted", FluentIcons.ClipboardPaste16Regular),
                    ],
                    [
                        AppBarButton("Rename", () => LastAction = "Renamed", FluentIcons.Rename16Regular),
                        AppBarButton("Delete", () => LastAction = "Deleted", FluentIcons.Delete16Regular),
                    ],
                    placement: FlyoutPlacement.BottomStart),
                Text(() => $"Bold: {IsBold}, Italic: {IsItalic}, Last action: {LastAction}")
                    .TextStyle(FluentTextStyles.Body))
            .Gap(12);
    }

    [Example]
    public sealed partial class ContextAndTransient : Component
    {
        [State] public partial string LastAction { get; set; } = "Right-click the card";

        protected override Node Build() => Column(
                Stack(Text("Secondary-click or long-press here for Transient CommandBarFlyout"))
                    .Padding(20)
                    .Focusable()
                    .Border(1, FluentColors.CardStrokeColorDefault)
                    .CornerRadius(FluentMetrics.ControlCornerRadius)
                    .CommandBarContextFlyout(
                        [
                            AppBarButton("Cut", () => LastAction = "Cut", FluentIcons.Cut16Regular),
                            AppBarButton("Copy", () => LastAction = "Copy", FluentIcons.Copy16Regular),
                        ],
                        [
                            AppBarButton("Refresh", () => LastAction = "Refreshed", FluentIcons.ArrowClockwise16Regular),
                            AppBarButton("Properties", () => LastAction = "Properties"),
                        ],
                        showMode: CommandBarFlyoutShowMode.Transient),
                Text(() => LastAction).TextStyle(FluentTextStyles.Body))
            .Gap(12);
    }
}
