namespace Fuju.Windows.Win32;

/// <summary>A renderer reset: the window's renderer moved to a new device and its textures lost their contents.</summary>
internal sealed partial class Win32Window
{
    /// <summary>Set as the renderer's <see cref="Direct3D.D3D11Renderer.ContentsLost"/>: tells the core, which writes its textures again.</summary>
    private void OnRendererReset()
    {
        if (!_closed)
            _events.OnRendererReset();
    }
}
