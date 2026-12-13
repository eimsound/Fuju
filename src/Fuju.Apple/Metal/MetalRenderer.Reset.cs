using Fuju.Apple.Interop;
using Fuju.Graphics;

namespace Fuju.Apple.Metal;

/// <summary>Losing textures' contents: what the core's renderer reset (<c>IWindowEvents.OnRendererReset</c>) answers.</summary>
/// <remarks>
/// Metal on Apple silicon does not lose its device (an external GPU's removal, on Intel Macs only, is the one case, and
/// this renderer does not support those machines), so nothing here runs in an application: the renderer keeps no copy
/// of its textures and never reports a reset. <see cref="SimulateContentsLoss"/> exists so that the core's reset path is
/// tested on a real renderer: every texture is replaced by a new, empty one under its identifier, as a renderer that
/// moved to a new device does, and <see cref="ContentsLost"/> is called.
/// </remarks>
public sealed unsafe partial class MetalRenderer
{
    /// <summary>
    /// Called when every texture's contents were lost; the window sets it to report <c>IWindowEvents.OnRendererReset</c>.
    /// </summary>
    internal Action? ContentsLost { get; set; }

    /// <summary>Replaces every texture by an empty one of the same size, format and mipmaps, and calls <see cref="ContentsLost"/>.</summary>
    internal void SimulateContentsLoss()
    {
        ThrowIfDisposed();

        // Frames in flight may still read the textures being replaced.
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].CommandBuffer != 0)
                Msg.Void(_slots[i].CommandBuffer, Sel.WaitUntilCompleted);
        }

        _uploadCount = 0; // Uploads not yet copied went to the textures being replaced.
        _keptOffscreenValid = false; // Kept frames drew from them: the next frames are drawn whole.
        ForgetDrawables();
        for (int i = 1; i < _textureCount; i++)
        {
            ref TextureEntry entry = ref _textures[i];
            if (!entry.Live)
                continue;
            ObjC.Release(entry.Handle);
            if (entry.IsExternal)
            {
                ReleaseYuv(ref entry);
                entry.Handle = 0;
                continue;
            }
            if (entry.IsVideo)
            {
                ObjC.Release(entry.Luma);
                ObjC.Release(entry.Chroma);
                CreateVideoObjects(ref entry);
                continue;
            }
            nuint pixelFormat = entry.Format == TextureFormat.Alpha8 ? MTL.PixelFormatR8Unorm : MTL.PixelFormatRGBA8Unorm;
            entry.Handle = NewTextureObject(pixelFormat, entry.Width, entry.Height, entry.Mipmapped);
        }

        ContentsLost?.Invoke();
    }
}
