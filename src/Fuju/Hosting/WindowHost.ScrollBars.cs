using Fuju.Platform;
using Fuju.Theming;

namespace Fuju;

public sealed partial class WindowHost
{
    private ScrollBarMode _scrollBars;

    /// <summary>
    /// Set by the first <see cref="ScrollBar"/> created: applies a change of <see cref="ScrollBars"/> to a window's
    /// scrolling containers. A window with none never needs it, and an application without scrolling carries none of it.
    /// </summary>
    internal static Action<WindowHost>? ScrollBarsChanged;

    /// <summary>How this window's scroll bars are shown: the system's setting, or the application's (<see cref="AppTheme.ScrollBars"/>).</summary>
    /// <remarks>A popup uses its owner's.</remarks>
    internal ScrollBarMode ScrollBars
    {
        get
        {
            // Read only by what shows a scroll bar (Scroller, the text editor), so the platform's reading and watching
            // of the setting are reached, and kept in a published application, only through here (IPlatformScrollBarWatch).
            (_appearance ?? TopLevel._appearance)?.WatchScrollBars();

            return Owner is { } owner ? owner.ScrollBars : _scrollBars;
        }
    }

    private void UpdateScrollBars()
    {
        // A popup has no appearance of its own: it takes its owner's, which tells it of a change.
        ScrollBarMode mode = Owner is { } owner ? owner._scrollBars : AppTheme.ResolveScrollBars(_appearance?.Appearance ?? default);
        if (mode == _scrollBars)
            return;
        _scrollBars = mode;
        ScrollBarsChanged?.Invoke(this);
        _extensions?.OnPopupsThemeChanged();
    }
}
