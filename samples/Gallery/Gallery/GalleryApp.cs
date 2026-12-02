namespace Gallery;

/// <summary>The gallery application. Its entry point, which starts the platform the build targets, is generated from [Main].</summary>
[Main]
public sealed class GalleryApp : App
{
    private AppState? _state;

    /// <summary>The application's state, once the main window has been described.</summary>
    public AppState State => _state ?? throw new InvalidOperationException("The gallery has not started.");

    /// <inheritdoc/>
    /// <remarks>
    /// Called once the application runs, so the settings (Fuju's <see cref="AppSettings"/>) are read from where the system
    /// keeps them: the page shown last, the theme, the backdrop.
    /// </remarks>
    protected override Window MainWindow()
    {
        var state = new AppState();
        _state = state;
        state.Settings.Apply();

        return new("Fuju Gallery", new Size(1280, 840), () => new GalleryShell(state))
        {
            TitleBar = TitleBarStyle.Custom,
            WindowButtonsOffset = GalleryTokens.WindowButtonsOffset(GalleryTokens.TitleBarHeight), // macOS: the traffic lights centred in the bar.
            Backdrop = Backdrops.ForWindow(state.Settings.WindowBackdrop),
            MinSize = new Size(640, 480),
            PlacementKey = "main",
        };
    }
}
