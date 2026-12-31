using Fuju.Typography;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Typography;

/// <summary>
/// Rasterises colour glyphs one after another on a thread of the pool, with a <see cref="ColorGlyphRasterizer"/> of its own:
/// Direct2D takes about 4 ms over an emoji it has not drawn at a size before.
/// </summary>
/// <remarks>
/// One thread at a time: Direct2D and DirectWrite serialise drawing on several. The pool's threads are in COM's
/// multithreaded apartment, as the WIC factory needs, and the rasteriser's single-threaded Direct2D factory is only ever
/// used by the one item that runs. DirectWrite's factory and faces, which the text system shares with this one, may be
/// used on any thread; <see cref="Dispose"/> returns only when nothing here uses them any more.
/// </remarks>
internal sealed unsafe class ColorGlyphQueue(ColorGlyphRasterizer rasterizer) : IDisposable
{
    private readonly Queue<Item> _items = new();
    private bool _running;
    private bool _disposed;

    private sealed class Item
    {
        // Completed off the lock and off the thread that rasterises.
        public readonly TaskCompletionSource<ColorGlyphBitmap> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public nint Face;
        public int FaceId;
        public ushort Glyph;
        public float EmSize;
        public float SubpixelX;
        public float SubpixelY;
        public Color Foreground;
    }

    /// <summary>Rasterises a glyph after those asked for before; see <see cref="ColorGlyphRasterizer.Rasterize"/>. The task is cancelled if the queue is disposed first.</summary>
    public Task<ColorGlyphBitmap> Rasterize(IDWriteFontFace5* face, int faceId, ushort glyph, float emSize, float subpixelX, float subpixelY, Color foreground)
    {
        var item = new Item { Face = (nint)face, FaceId = faceId, Glyph = glyph, EmSize = emSize, SubpixelX = subpixelX, SubpixelY = subpixelY, Foreground = foreground };
        lock (_items)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _items.Enqueue(item);
            if (!_running)
            {
                _running = true;
                ThreadPool.UnsafeQueueUserWorkItem(static queue => queue.Run(), this, preferLocal: false);
            }
        }

        return item.Completion.Task;
    }

    private void Run()
    {
        while (true)
        {
            Item? item;
            lock (_items)
            {
                if (!_items.TryDequeue(out item))
                {
                    _running = false;
                    Monitor.PulseAll(_items);
                    return;
                }
            }

            try
            {
                item.Completion.SetResult(rasterizer.Rasterize((IDWriteFontFace5*)item.Face, item.FaceId, item.Glyph, item.EmSize, item.SubpixelX, item.SubpixelY, item.Foreground));
            }
            catch (Exception e)
            {
                item.Completion.SetException(e); // Thrown where the glyph is drawn, as rasterising it there would.
            }
        }
    }

    /// <summary>Cancels what has not started, waits for the glyph being drawn and releases the rasteriser.</summary>
    public void Dispose()
    {
        lock (_items)
        {
            if (_disposed)
                return;
            _disposed = true;
            while (_items.TryDequeue(out Item? item))
                item.Completion.SetCanceled();
            while (_running)
                Monitor.Wait(_items);
        }

        rasterizer.Dispose();
    }
}
