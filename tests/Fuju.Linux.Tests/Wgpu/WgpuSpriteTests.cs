using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// How <see cref="WgpuRenderer"/> samples a colour sprite turned, mirrored, straight or opaque (<see cref="SpriteChecks"/>), with
/// the scene read from storage buffers and from data textures, on Vulkan and on GL.
/// </summary>
[TestClass]
public sealed class WgpuSpriteTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw(string backend) =>
        SpriteChecks.ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw(string backend) =>
        SpriteChecks.ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu(string backend) =>
        SpriteChecks.StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu(() => OffscreenRenderer.Create(backend));
}
