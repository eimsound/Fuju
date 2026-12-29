using Fuju;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Windows;

public static class TitleBars
{
    public static Window Create() =>
        // snippet: custom-title-bar
        new Window("Browser", new Size(900, 600), () =>
            Column(
                Row(
                    Text("Browser").Grow().WindowDrag().TestId("caption"),
                    Text("—").Padding(8).WindowButton(FrameHit.MinimizeButton),
                    Text("□").Padding(8).WindowButton(FrameHit.MaximizeButton),
                    Text("✕").Padding(8).WindowButton(FrameHit.CloseButton)
                ).Height(32),
                Text("Page").Grow()
            ))
        {
            TitleBar = TitleBarStyle.Custom,
        };
        // endsnippet: custom-title-bar

    public static Window Tall() =>
        // snippet: window-buttons-offset
        new Window("Browser", new Size(900, 600), () =>
            Column(
                Row(Text("Browser").Grow().WindowDrag().TestId("caption")).Height(52),
                Text("Page").Grow()
            ))
        {
            TitleBar = TitleBarStyle.Custom,
            // macOS's traffic lights 12 points further in and 11 down: centred in the 52-point bar.
            WindowButtonsOffset = new Point(12, 11),
        };
        // endsnippet: window-buttons-offset

    public static Window Fluent(AppWindow window, Signal<string> search, Signal<string> page) =>
        // snippet: fluent-title-bar
        new Window("Notes", new Size(900, 600), () =>
            Column(
                TitleBar("Notes", Slot(() => page.Value),
                        icon: Glyphs.Clock,
                        content: TextField(() => search.Value, v => search.Value = v).Placeholder("Search").MaxWidth(360),
                        leftHeader: Button("File", () => { }))
                    .ContentAlignment(Align.Stretch)
                    .TitleVisible(() => window.Size.Width >= 640),
                Text("Page").Grow()
            ))
        {
            TitleBar = TitleBarStyle.Custom,
            Control = window,
        };
        // endsnippet: fluent-title-bar

    public static Window OwnLayout() =>
        // snippet: caption-buttons
        new Window("Player", new Size(900, 600), () =>
            Column(
                Row(
                    Text("Player").Padding(16, 0).AlignSelf(Align.Center).Grow(),
                    CaptionButtons()
                ).AlignItems(Align.Stretch).Height(56).WindowDrag(),
                Text("Page").Grow()
            ))
        {
            TitleBar = TitleBarStyle.Custom,
        };
        // endsnippet: caption-buttons
}
