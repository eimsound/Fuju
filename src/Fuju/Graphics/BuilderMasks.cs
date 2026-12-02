using Fuju.Typography;

namespace Fuju.Graphics;

/// <summary>
/// The masks a <see cref="PathBuilder"/> was painted into (<see cref="PaintContext.FillPath(PathBuilder, Point, float, Color)"/>):
/// slots of a window's glyph atlas that belong to the builder and are redrawn in place each time it is painted again, so
/// that a shape rebuilt every frame takes the same atlas memory frame after frame and allocates nothing.
/// </summary>
/// <remarks>
/// <para>
/// Redrawing a slot in place is safe because whoever paints the builder paints afresh: the sprites it drew from the slot
/// before are not in the scene being painted (a node that replays does not paint, and one that paints replays nothing of
/// its own), and a texture update takes effect only for frames not yet submitted (<see cref="IRenderer.UpdateTexture"/>).
/// That is why a builder must be painted by one node only. A builder painted more than once in a frame takes another slot
/// for each further mask, kept for the next frames as the first is.
/// </para>
/// <para>
/// A slot is taken with some room to grow, and given back for a larger one when a mask outgrows it. Slots belong to one
/// window's atlas: painted in another window, the builder gives its slots back and takes new ones. A slot goes when the
/// atlas evicts it (unused for the eviction age and drawn by neither the frame being painted nor the previous one) or
/// with the atlas.
/// </para>
/// </remarks>
internal sealed class BuilderMasks : IAtlasClient
{
    private Slot[] _slots = new Slot[2];
    private AtlasAllocator? _allocator;
    private int _count;

    private struct Slot
    {
        public int Index;
        public int Width;   // the slot's size, which a mask may fill only in part
        public int Height;
        public uint Frame;  // the allocator's frame the slot was last drawn in
    }

    /// <summary>The number of slots held, for tests.</summary>
    internal int Count => _count;

    /// <summary>Uploads a mask into a slot of the builder's in the atlas and returns where it is drawn from.</summary>
    /// <param name="atlas">The window's glyph atlas.</param>
    /// <param name="bitmap">The mask; at least one pixel.</param>
    /// <param name="padded">A buffer for the mask with a clear border, reused between calls.</param>
    /// <returns>The mask's entry; zero width if no slot could be had.</returns>
    public GlyphEntry Draw(GlyphAtlas atlas, GlyphBitmap bitmap, ref byte[] padded)
    {
        AtlasAllocator allocator = atlas.Allocator;
        if (!ReferenceEquals(allocator, _allocator))
        {
            ReleaseAll();
            _allocator = allocator;
        }

        int width = bitmap.Width, height = bitmap.Height;
        uint frame = allocator.Frame;
        int chosen = -1, smaller = -1;
        for (int i = 0; i < _count; i++)
        {
            ref Slot s = ref _slots[i];
            if (s.Frame == frame)
                continue; // Drawn already in this frame: the sprite from it is in the scene.
            if (s.Width >= width && s.Height >= height)
            {
                chosen = i;
                break;
            }

            smaller = i;
        }

        if (chosen < 0)
        {
            if (smaller >= 0)
            {
                chosen = smaller;
                allocator.Free(_slots[chosen].Index);
            }
            else
            {
                if (_count == _slots.Length)
                    Array.Resize(ref _slots, _slots.Length * 2);
                chosen = _count++;
            }

            // A quarter more each way, so that a shape whose extent changes a little every frame keeps its slot.
            int limit = allocator.PageSize - AtlasAllocator.Spacing;
            int slotWidth = width > limit ? width : Math.Min(limit, width + (width / 4) + 2);
            int slotHeight = height > limit ? height : Math.Min(limit, height + (height / 4) + 2);
            int index = allocator.Allocate(slotWidth, slotHeight, this);
            if (index < 0)
            {
                _slots[chosen] = _slots[--_count];
                _slots[_count] = default;
                return new GlyphEntry(default, default, bitmap.Left, bitmap.Top, 0, 0, -1);
            }

            _slots[chosen] = new Slot { Index = index, Width = slotWidth, Height = slotHeight };
        }

        ref Slot slot = ref _slots[chosen];
        slot.Frame = frame;
        allocator.Touch(slot.Index);
        TextureId texture = allocator.TextureOf(slot.Index);
        Rect area = allocator.SourceOf(slot.Index);

        // The mask, with one clear column and row after it where the slot has them, so that nothing of an earlier,
        // larger mask lies next to it.
        int w = Math.Min(slot.Width, width + 1), h = Math.Min(slot.Height, height + 1);
        if (padded.Length < w * h)
            padded = new byte[Math.Max(w * h, padded.Length * 2)];
        Span<byte> pixels = padded.AsSpan(0, w * h);
        ReadOnlySpan<byte> coverage = bitmap.Coverage;
        for (int y = 0; y < h; y++)
        {
            Span<byte> row = pixels.Slice(y * w, w);
            if (y < height)
            {
                coverage.Slice(y * width, width).CopyTo(row);
                if (w > width)
                    row[width] = 0;
            }
            else
            {
                row.Clear();
            }
        }

        atlas.Renderer.UpdateTexture(texture, (int)area.X, (int)area.Y, w, h, pixels);
        return new GlyphEntry(texture, new Rect(area.X, area.Y, width, height), bitmap.Left, bitmap.Top, width, height, slot.Index);
    }

    void IAtlasClient.Evicted(int slot)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_slots[i].Index == slot)
            {
                _slots[i] = _slots[--_count];
                _slots[_count] = default;
                return;
            }
        }
    }

    /// <summary>Gives every slot back to the atlas it came from, unless that atlas is gone.</summary>
    private void ReleaseAll()
    {
        if (_allocator is { IsDisposed: false } allocator)
        {
            for (int i = 0; i < _count; i++)
                allocator.Free(_slots[i].Index);
        }

        Array.Clear(_slots);
        _count = 0;
    }
}
