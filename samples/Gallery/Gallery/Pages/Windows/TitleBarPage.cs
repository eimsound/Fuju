using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("title-bar", "Custom title bar", PageGroup.Windows, Icon = nameof(FluentIcons.PanelTopExpand20Regular),
    Description = "A window whose content reaches its top edge and draws its own title bar: WindowDrag marks the drag area, WindowButton the minimise, maximise and close buttons. The system keeps moving, snapping, its window menu and double-click. The gallery's own title bar is one: try it first.",
    Keywords = "title bar custom chrome caption drag snap layouts traffic lights decorations window buttons")]
public sealed partial class TitleBarPage : Component
{
    protected override Node Build() => Column(
            SecondWindowsNote(),
            Note("This window's own title bar is custom: drag it, double-click it, right-click it for the window menu. On Windows 11, hover its maximise button for snap layouts. On macOS the system draws the traffic lights at the left, centred in the bar by WindowButtonsOffset, and the gallery keeps clear of them; on Windows and Linux the gallery draws the three buttons itself."),
            Example<CustomWindow>("title-bar-window", "A second window with a custom title bar", "A taller bar with a search box in it; the box and the button stay ordinary content inside the drag area. On macOS, WindowButtonsOffset moves the traffic lights further in and centres them in the bar; the switch beside it moves them while the window is open."),
            SystemNote("Windows", OperatingSystem.IsWindows(), "Windows: hovering the maximise button opens snap layouts; Alt+Space opens the window menu."),
            SystemNote("macOS", OperatingSystem.IsMacOS(), "macOS: WindowButtonsOffset centres the traffic lights in the gallery's taller title bar; the title bar keeps clear of them through AppWindow.TitleBarInsets, and draws no buttons of its own because AppWindow.SystemDrawsWindowButtons is true."),
            SystemNote("Linux", OperatingSystem.IsLinux(), "Linux: on GNOME (client-side decorations) the window draws its frame; on KDE the compositor may add its own decorations. Check both."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class CustomWindow : Component
    {
        [State] public partial bool Open { get; set; }
        [State] public partial string Search { get; set; } = "";
        [State] public partial bool MoveButtons { get; set; } = true;

        private const float BarHeight = 56;

        // 10 points further in and 13 down: centred in the bar, as far from the leading edge as from the top.
        private static readonly Point ButtonsOffset = GalleryTokens.WindowButtonsOffset(BarHeight);

        private readonly AppWindow _window = new() { WindowButtonsOffset = ButtonsOffset }; // What the window opens with.

        protected override Node Build() => Row(
                ToggleSwitch("Custom title bar window", () => Open, v => Open = v).TestId("title-bar-switch"),
                ToggleSwitch("Move the traffic lights (macOS)", () => MoveButtons, v =>
                {
                    MoveButtons = v;
                    _window.WindowButtonsOffset = v ? ButtonsOffset : default;
                }).TestId("title-bar-buttons-switch"),
                ShowWindow(() => Open,
                    new Window("Custom title bar", new Size(560, 320), () => Column(
                            Row(
                                Text("My app").TextStyle(FluentTextStyles.BodyStrong)
                                    .Padding(() => new Insets(16 + _window.TitleBarInsets.Start, 0, 16 + _window.TitleBarInsets.End, 0)),
                                Spacer(),
                                TextField(() => Search, v => Search = v).Placeholder("Search").Width(200),
                                Spacer(),
                                Show(() => !_window.SystemDrawsWindowButtons, () => Row(
                                    Caption(FluentIcons.Subtract16Regular, FrameHit.MinimizeButton, _window.Minimize),
                                    Caption(FluentIcons.Maximize16Regular, FrameHit.MaximizeButton,
                                        () => { if (_window.State == WindowState.Maximized) _window.Restore(); else _window.Maximize(); }),
                                    Caption(FluentIcons.Dismiss16Regular, FrameHit.CloseButton, () => _ = _window.Close()))))
                            .Height(BarHeight)
                            .AlignItems(Align.Center)
                            .Background(FluentColors.SolidBackgroundFillColorSecondary)
                            .WindowDrag()
                            .TestId("title-bar-drag"),
                            Text(() => Search.Length == 0 ? "Content starts below the bar." : "Searching for " + Search).Padding(24))
                        .AlignItems(Align.Stretch))
                    {
                        TitleBar = TitleBarStyle.Custom,
                        Control = _window,
                    },
                    closed: () => Open = false))
            .Gap(12);

        private static StackLayout Caption(VectorPath icon, FrameHit role, Action click) =>
            Stack(Icon(icon).Width(16).Height(16))
                .AlignItems(Align.Center)
                .Width(46).Height(BarHeight)
                .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
                .WindowButton(role)
                .Clickable(click);
    }
}
