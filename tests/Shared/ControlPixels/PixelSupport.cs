using Fuju.Platform;
using Fuju.Theming;

namespace Fuju.Tests.ControlPixels;

/// <summary>
/// One offscreen window drawn by the platform's real renderer (Metal on macOS, Direct3D 11 on Windows, wgpu on Linux), for
/// the shared pixel tests, which compare one drawing with another. The tests are shared source across the platform test
/// projects and use only public API; each project's <c>OffscreenPlatform</c> and <c>Image</c> are the same shape.
/// </summary>
internal sealed class PixelUi : IDisposable
{
    public PixelUi(float scale, ThemeMode mode, LayoutDirection direction, Size size, Func<Node> content)
    {
        AppTheme.Mode = mode;
        Platform = new OffscreenPlatform { Scale = scale };
        Host = WindowHost.Open(Platform, new Window("Controls", size, () => content().Direction(direction)));
        Window = Platform.Windows[0];
        Window.Settle(400);
    }

    public OffscreenPlatform Platform { get; }

    public WindowHost Host { get; }

    public OffscreenWindow Window { get; }

    /// <summary>The window's pixels as last drawn.</summary>
    public Image Image => Window.Image;

    public void Dispose()
    {
        if (!Host.IsClosed)
            Window.Close();
        Platform.Dispose();
        AppTheme.Mode = ThemeMode.System;
    }
}
