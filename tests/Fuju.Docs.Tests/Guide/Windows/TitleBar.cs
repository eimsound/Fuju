using Fuju;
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
}
