using Fuju;

namespace FujuApp;

/// <summary>The application. Its entry point, which starts Fuju.Web in the browser, is generated from [Main].</summary>
[Main]
public sealed class MainApp : App
{
    protected override Window MainWindow() => Window("FujuApp", () => new Counter());
}
