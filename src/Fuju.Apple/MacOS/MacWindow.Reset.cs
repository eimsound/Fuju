namespace Fuju.Apple.MacOS;

/// <summary>A renderer reset: the window's renderer lost its textures' contents (only simulated on Metal; see <see cref="Metal.MetalRenderer.SimulateContentsLoss"/>).</summary>
internal sealed partial class MacWindow
{
    /// <summary>Set as the renderer's <see cref="Metal.MetalRenderer.ContentsLost"/>: tells the core, which writes its textures again.</summary>
    private void OnRendererReset()
    {
        if (!_closed)
            _events.OnRendererReset();
    }
}
