using Fuju.Graphics;
using Fuju.Wgpu.Interop;
using static Fuju.Wgpu.Interop.WebGpu;

namespace Fuju.Wgpu;

/// <summary>Moving to a new device after a loss: what <c>IWindowEvents.OnRendererReset</c> answers.</summary>
public sealed unsafe partial class WgpuRenderer
{
    private int _generation;

    /// <summary>
    /// Called after the renderer moved to a new device, when every texture's contents are undefined; the window sets it
    /// to report <c>IWindowEvents.OnRendererReset</c>. It may be called from inside any member.
    /// </summary>
    internal Action? ContentsLost { get; set; }

    /// <summary>The number of times the renderer moved to a new device.</summary>
    internal int DeviceRecoveries { get; private set; }

    /// <summary>
    /// If the context's device was lost, has the context make a new one; if the context is on another device than this
    /// renderer, moves to it. Returns whether it moved.
    /// </summary>
    private bool EnsureDevice()
    {
        if (_context.IsLost)
            _context.Recover();
        if (_context.Generation == _generation)
            return false;
        MoveToNewDevice();
        return true;
    }

    /// <summary>
    /// Releases everything this renderer made on the old device and makes it again on the new one: buffers and bind
    /// groups now, offscreen and path targets when next needed, the surface's configuration at the next frame, and every texture
    /// under its identifier, with its size, format and mipmaps but empty. Then reports the reset.
    /// </summary>
    private void MoveToNewDevice()
    {
        ReleaseImportDevice(deviceLost: true);
        for (int kind = 0; kind < WgpuContext.KindCount; kind++)
        {
            ReleaseGroup(ref _kindGroups[kind]);
            ReleaseArray(ref _arrays[kind]);
        }

        ReleaseGroup(ref _blurGroup);
        ReleaseGroup(ref _effectGroup);
        ReleaseArray(ref _clips);
        ReleasePathObjects(); // The path targets come back, empty, with the next frame that has a path.
        if (!_uniformBuffer.IsNull)
            wgpuBufferRelease(_uniformBuffer);
        _uniformBuffer = default;
        _uniformCapacity = 0;
        for (int i = 0; i < _targetCount; i++)
            ReleaseTarget(ref _targets[i]);
        _targetCount = 0;
        ReleaseGroup(ref _dummyCompositeGroup);
        _dummyCompositeCoverageGeneration = 0;
        ReleaseGroup(ref _dummyGroup);
        if (!_dummyView.IsNull)
            wgpuTextureViewRelease(_dummyView);
        if (!_dummyTexture.IsNull)
            wgpuTextureRelease(_dummyTexture);
        _dummyView = default;
        _dummyTexture = default;
        ReleaseOffscreenTarget();
        ReleaseKept(ref _frame); // Drawn whole again on the new device.
        ReleaseKept(ref _keptOffscreen);
        if (_configured && !_surface.IsNull)
            wgpuSurfaceUnconfigure(_surface);
        _configured = false;

        _generation = _context.Generation;
        _dirtyMipCount = 0;
        _dirtyVideoCount = 0;
        for (int i = 1; i < _textureCount; i++)
        {
            ref TextureEntry entry = ref _textures[i];
            if (entry.Texture.IsNull)
                continue; // A free identifier.
            if (entry.VideoMatrix is not null)
            {
                TextureEntry video = new()
                {
                    Width = entry.Width, Height = entry.Height, Format = entry.Format, WgpuFormat = entry.WgpuFormat, VideoMatrix = entry.VideoMatrix,
                    VideoFormat = entry.VideoFormat, IsExternal = entry.IsExternal,
                };
                ReleaseTexture(ref entry);
                entry = video;
                CreateVideoObjects(ref entry);
                continue;
            }
            bool mipmapped = entry.LevelViews is not null;
            TextureEntry kept = new() { Width = entry.Width, Height = entry.Height, Format = entry.Format, WgpuFormat = entry.WgpuFormat, IsExternal = entry.IsExternal };
            ReleaseTexture(ref entry);
            entry = kept;
            CreateTextureObjects(ref entry, mipmapped);
        }

        for (int kind = 0; kind < WgpuContext.KindCount; kind++)
            Grow(ref _arrays[kind], MinimumElements, Stride(kind));
        Grow(ref _clips, MinimumElements, ClipStride);
        EnsureUniformCapacity(MinimumUniformBytes);
        CreateBindGroups(allKinds: true, grownKinds: 0);
        if (!_surface.IsNull)
            ChooseSurfaceFormat();
        _context.ThrowIfFailed("moving to a new device");
        DeviceRecoveries++;
        _movedSinceFrame = true;
        ContentsLost?.Invoke();
    }

    private bool _movedSinceFrame;

    /// <summary>
    /// Whether the renderer moved to a new device since its last frame (in a texture call, say): its textures came back
    /// empty and may not all have been written again yet, so the frame is dropped.
    /// </summary>
    private bool TakeMoved()
    {
        bool moved = _movedSinceFrame;
        _movedSinceFrame = false;
        return moved;
    }
}
