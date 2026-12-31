using Fuju;
using static Fuju.UI;

namespace Windows;

// snippet: area
public sealed partial class PictureViewer : Component
{
    [State] public partial bool FullScreen { get; set; }

    [State] public partial int Page { get; set; } = 1;

    protected override Node Build() =>
        Column(
            Text("Holiday pictures"),
            FullScreenArea(() => FullScreen, v => FullScreen = v,
                Column(
                    Text(() => $"Picture {Page}").Grow(),
                    Row(
                        Button("Next", () => Page++),
                        Button(() => FullScreen ? "Leave full screen" : "Full screen", () => FullScreen = !FullScreen)
                    ).Gap(8)
                ).Padding(() => FullScreen ? AppWindow.Current.SafeAreaInsets : default)
            ).Grow()
        ).Gap(8);
}
// endsnippet: area
