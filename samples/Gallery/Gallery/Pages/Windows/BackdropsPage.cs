using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("backdrops", "Backdrops and materials", PageGroup.Windows, Icon = nameof(FluentIcons.Blur20Regular),
    Description = "What shows behind a window or a popup: the solid colour, nothing, or one of each system's materials, stated per system in that system's own words (Backdrop). Mica and acrylic on Windows, vibrancy and Liquid Glass on macOS, the compositor's blur on Linux; and the in-app blur of a node.",
    Keywords = "backdrop material mica mica alt acrylic vibrancy liquid glass blur transparent translucent visual effect")]
public sealed partial class BackdropsPage : Component
{
    protected override Node Build() => Column(
            SystemNote(SystemName, true, "Each backdrop states a material per system, and only this system's part applies here: "
                + (OperatingSystem.IsWindows() ? "Mica, Mica Alt and Acrylic with its tint."
                    : OperatingSystem.IsMacOS() ? "the vibrancy materials and Liquid Glass."
                    : OperatingSystem.IsIOS() ? "behind popups, UIKit's blur materials and Liquid Glass; the window itself shows the solid colour."
                    : OperatingSystem.IsAndroid() ? "none yet."
                    : "the compositor's blur, where it offers one, with Fuju's acrylic tint painted over it.")
                + " The other systems' materials show the solid colour."),
            Example<WindowBackdrops>("backdrops-window", "Window backdrops",
                "Each button opens a small window with one material behind its content; move it over something colourful. Check each in light, dark and high contrast (where the material gives way to the solid colour)."),
            Example<PopupBackdrops>("backdrops-popup", "Popup materials",
                "Popups with a material behind their content, as the system's own menus and flyouts have; the framework's flyouts, menus and tooltips use FlyoutStyles.FlyoutBackdrop, MenuBackdrop and ToolTipStyles.Backdrop. Look at the edge highlight next to Fluent's 1 px border."),
            Example<NodeBlur>("backdrops-node", "A blur inside the window", "BackdropBlur blurs what the window drew behind a node: the same on every system, drawn by Fuju's renderer."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    /// <summary>A backdrop to try, with the system it is for.</summary>
    public sealed record Choice(string Name, string System, Backdrop Backdrop);

    /// <summary>The window backdrops, per system.</summary>
    public static readonly Choice[] WindowChoices =
    [
        new("Mica", "Windows", new Backdrop { Windows = WindowsBackdrop.Mica }),
        new("Mica Alt", "Windows", new Backdrop { Windows = WindowsBackdrop.MicaAlt }),
        new("Acrylic", "Windows", new Backdrop { Windows = WindowsBackdrop.Acrylic }),
        new("Acrylic, tinted red", "Windows", new Backdrop { Windows = WindowsBackdrop.Acrylic with { AcrylicTint = new MaterialTint(Color.Hex(0xC42B1C), 0.3f, 0.6f) } }),
        new("Window background", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.WindowBackground) }),
        new("Under window background", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.UnderWindowBackground) }),
        new("Sidebar", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Sidebar) }),
        new("Titlebar", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Titlebar) }),
        new("Header view", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.HeaderView) }),
        new("Sheet", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Sheet) }),
        new("Menu", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Menu) }),
        new("Popover", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Popover) }),
        new("HUD window", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.HUDWindow) }),
        new("Full-screen UI", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.FullScreenUI) }),
        new("Tool tip", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.ToolTip) }),
        new("Content background", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.ContentBackground) }),
        new("Under page background", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.UnderPageBackground) }),
        new("Selection", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Selection) }),
        new("Liquid Glass", "macOS", new Backdrop { MacOS = MacBackdrop.Glass() }),
        new("Liquid Glass, clear", "macOS", new Backdrop { MacOS = MacBackdrop.Glass(MacGlassStyle.Clear) }),
        new("Liquid Glass, tinted", "macOS", new Backdrop { MacOS = MacBackdrop.Glass(MacGlassStyle.Regular, Color.Hex(0x0078D4)) }),
        new("Blur", "Linux", new Backdrop { Linux = LinuxBackdrop.Blur }),
        new("Transparent", "Every system", Backdrop.Transparent),
        new("Solid", "Every system", Backdrop.Solid),
    ];

    /// <summary>The popup materials, per system.</summary>
    public static readonly Choice[] PopupChoices =
    [
        new("Flyout (the framework's)", "Every system", FlyoutStyles.FlyoutBackdrop),
        new("Menu (the framework's)", "Every system", FlyoutStyles.MenuBackdrop),
        new("Tooltip (the framework's)", "Every system", ToolTipStyles.Backdrop),
        new("Acrylic", "Windows", new Backdrop { Windows = WindowsBackdrop.Acrylic }),
        new("Popover", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Popover) }),
        new("Menu", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Menu) }),
        new("HUD window", "macOS", new Backdrop { MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.HUDWindow) }),
        new("Liquid Glass", "macOS", new Backdrop { MacOS = MacBackdrop.Glass() }),
        new("Liquid Glass, clear", "macOS", new Backdrop { MacOS = MacBackdrop.Glass(MacGlassStyle.Clear) }),
        new("Blur", "Linux", new Backdrop { Linux = LinuxBackdrop.Blur }),
    ];

    /// <summary>Whether a choice is for the system the gallery runs on.</summary>
    public static bool Applies(Choice choice) => choice.System == "Every system" || choice.System == SystemName;

    [Example]
    public sealed partial class WindowBackdrops : Component
    {
        [State] public partial string? Open { get; set; }

        protected override Node Build() => Column(
                For(() => new[] { "Windows", "macOS", "Linux", "Every system" }, s => s, system => Column(
                    Text(system + (system == SystemName || system == "Every system" ? "" : " (shows the solid colour here)")).TextStyle(FluentTextStyles.BodyStrong),
                    Wrap(For(() => WindowChoices.Where(c => c.System == system), c => c.Name, c => Fuju.UI.Row(
                            ToggleButton(c.Name, () => Open == c.Name, v => Open = v ? c.Name : null).TestId("backdrop-window:" + c.Name),
                            ShowWindow(() => Open == c.Name,
                                new Window(c.Name, new Size(360, 240), () => Column(
                                        Text(c.Name).TextStyle(FluentTextStyles.Subtitle),
                                        Text(c.System + ". Nothing is painted behind this text, so the material shows.").Wrap(),
                                        Button("A button on the material", () => { }))
                                    .Padding(24).Gap(12))
                                {
                                    Backdrop = c.Backdrop,
                                },
                                closed: () => Open = null))))
                    .Gap(8, 8))
                    .Gap(8)))
            .Gap(16);
    }

    [Example]
    public sealed partial class PopupBackdrops : Component
    {
        [State] public partial string? Open { get; set; }

        protected override Node Build() => Wrap(
                For(() => PopupChoices, c => c.Name, c =>
                {
                    StackLayout button = Button(c.Name + (Applies(c) ? "" : " (" + c.System + ")"), () => Open = c.Name).TestId("backdrop-popup:" + c.Name);
                    return Fuju.UI.Row(
                        button,
                        ShowPopup(() => Open == c.Name,
                            () => Column(
                                    Text(c.Name).TextStyle(FluentTextStyles.BodyStrong),
                                    Text("Behind this text: " + (Applies(c) ? "the material." : "the solid fallback, as on a system without it.")).Wrap())
                                .Gap(8)
                                .Padding(16)
                                .Width(260)
                                .Background(FlyoutStyles.Background)
                                .Border(1, FlyoutStyles.Border)
                                .CornerRadius(FluentMetrics.OverlayCornerRadius)
                                .Elevation(FluentElevation.Flyout),
                            new PopupOptions
                            {
                                Anchor = button,
                                Gap = 4,
                                Margin = FlyoutStyles.SurfaceMargin,
                                Backdrop = c.Backdrop,
                                Dismissed = () => Open = null,
                            }));
                }))
            .Gap(8, 8);
    }

    [Example]
    public sealed partial class NodeBlur : Component
    {
        [State] public partial float Radius { get; set; } = 12;

        protected override Node Build() => Column(
                Stack(
                    Wrap(For(() => Enumerable.Range(0, 24), i => i, i =>
                        Stack().Width(40).Height(40).CornerRadius(20).Background(Color.Hex((uint)(0x0078D4 + i * 0x0A1F07) & 0xFFFFFF)))).Gap(8, 8),
                    Stack(Text("Blurred behind").TextStyle(FluentTextStyles.Subtitle))
                        .AlignItems(Align.Center)
                        .Width(220).Height(80)
                        .AlignSelf(Align.Center)
                        .CornerRadius(FluentMetrics.OverlayCornerRadius)
                        .Background(FluentColors.LayerOnAcrylicFillColorDefault)
                        .BackdropBlur(() => Radius))
                    .Width(400).Height(140).Clip(),
                Fuju.UI.Row(Text(() => $"Radius {Radius:0}"), Slider(() => Radius, v => Radius = (float)v, 0, 40).Width(200)).Gap(12).AlignItems(Align.Center))
            .Gap(12);
    }
}
