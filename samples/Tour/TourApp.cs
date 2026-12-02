using Fuju;
using static Fuju.UI;

namespace TourSample;

// The entry point (Main, which creates the platform the build targets and calls App.Run) is generated.
[Main]
sealed class TourApp : App
{
    protected override Window MainWindow() => Window("Fuju tour", new Size(560, 420), () => new Tour());
}
