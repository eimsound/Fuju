using Fuju.Graphics;

namespace Fuju.Imaging;

/// <summary>
/// An image from <see cref="ImageCache"/> that a node draws in its own paint, from <see cref="ImageCache.Load"/>: it
/// holds the decoded image, which the cache does not evict while it is held, until it is disposed.
/// </summary>
/// <remarks>
/// The node is repainted when the image is ready or has failed; until then <see cref="Bitmap"/> is <c>null</c> and the
/// node draws what it draws without it. All members are used on the UI thread.
/// </remarks>
public sealed class ImageHandle : IDisposable
{
    private readonly Node _within;
    private readonly CancellationTokenSource _cancel = new();
    private ImageRendition? _rendition;

    internal ImageHandle(ImageSource source, Node within, WindowHost host, Size size)
    {
        Source = source;
        _within = within;

        // A window opened outside App.Run leaves the caller's context in place between frames.
        // Use the window's scope so acquiring the image and invalidating paint run together on its UI thread.
        Scope.Activation activation = host.RootScope.Enter();
        try
        {
            _ = Run(host, size);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    /// <summary>The image.</summary>
    public ImageSource Source { get; }

    /// <summary>
    /// The decoded image, in pixels at the window's scale, once it is ready; <c>null</c> while it loads, when it failed
    /// and once the handle is disposed. An animated image's first frame.
    /// </summary>
    public Bitmap? Bitmap => _rendition?.Frames[0];

    /// <summary>Whether the image is ready to draw.</summary>
    public bool IsLoaded => _rendition is not null;

    /// <summary>Why the image could not be read or decoded, or <c>null</c>.</summary>
    public Exception? Error { get; private set; }

    /// <summary>Whether the handle was disposed.</summary>
    public bool IsDisposed { get; private set; }

    private async Task Run(WindowHost host, Size size)
    {
        try
        {
            while (true)
            {
                ImageRendition rendition = await ImageCache.LoadAsync(Source, host, size, _cancel.Token);
                if (IsDisposed)
                    return;
                if (rendition.IsEvicted)
                    continue; // Evicted before it could be taken (memory was short): read it again.
                ImageCache.Acquire(rendition);
                _rendition = rendition;
                break;
            }
        }
        catch (OperationCanceledException) when (IsDisposed)
        {
            return;
        }
        catch (Exception e)
        {
            if (IsDisposed)
                return;
            Error = e;
        }

        _within.InvalidatePaint();
    }

    /// <summary>Gives the image back to the cache, or cancels its load; the bitmap must not be drawn after this.</summary>
    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        _cancel.Cancel();
        _cancel.Dispose();
        if (_rendition is { } rendition)
        {
            _rendition = null;
            ImageCache.Release(rendition);
        }
    }
}
