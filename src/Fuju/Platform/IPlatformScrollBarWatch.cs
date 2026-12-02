namespace Fuju.Platform;

/// <summary>
/// Optional for an <see cref="IPlatform"/> whose "always show scroll bars" setting (<see cref="SystemAppearance.ScrollBars"/>)
/// takes code of its own to read or watch: Windows' registry watcher, macOS's scroller style and its notification.
/// </summary>
/// <remarks>
/// The core calls <see cref="WatchScrollBars"/> once, the first time something that shows a scroll bar asks a window for
/// the setting. Watching starts there rather than with <see cref="IPlatform.ObserveAppearance"/>, so that an application
/// without scrolling carries none of the watching code: Native AOT removes an interface member no code calls.
/// Until it is called, a platform may report <see cref="ScrollBarMode.AutoHide"/>; when the call changes what it reports,
/// it calls the appearance callback. A platform whose setting costs nothing to read (Linux, the web) need not implement it.
/// </remarks>
public interface IPlatformScrollBarWatch
{
    /// <summary>
    /// From now on, report changes of the scroll-bar setting through the appearance callback given to
    /// <see cref="IPlatform.ObserveAppearance"/>, while one is set. UI thread only.
    /// </summary>
    void WatchScrollBars();
}
