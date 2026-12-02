using Fuju;

namespace FujuApp;

/// <summary>The application. Its entry point, which starts the platform the build targets, is generated from [Main].</summary>
[Main]
public sealed class MainApp : App
{
    protected override Window MainWindow() => Window("FujuApp", new Size(480, 320), () => new Counter());
}
