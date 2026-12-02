using Fuju.Graphics;
using Fuju.Wgpu;

namespace Fuju.Tests.DamagePixels;

/// <summary>The shared damage tests on the wgpu renderer (the container's default adapter).</summary>
public sealed partial class DamageRenderingTests
{
    private static partial IRenderer CreateRenderer() => WgpuRenderer.CreateOffscreen();

    private static partial void RenderKept(IRenderer renderer, Scene scene, PixelSize size, Color clear, ReadOnlySpan<PixelRect> damage, Span<byte> rgba) =>
        ((WgpuRenderer)renderer).RenderKeptToPixels(scene, size, clear, damage, rgba);
}
