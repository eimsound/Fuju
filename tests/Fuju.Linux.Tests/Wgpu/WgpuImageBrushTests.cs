using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>How <see cref="WgpuRenderer"/> paints the images of colour paths (<see cref="ImageBrushChecks"/>), on Vulkan and on GL.</summary>
[TestClass]
public sealed class WgpuImageBrushTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void ImagesAreDrawnAsTheSoftwareRendererDrawsThem(string backend) =>
        ImageBrushChecks.ImagesAreDrawnAsTheSoftwareRendererDrawsThem(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void ATextureThatIsNotThereAndAnEmptySourcePaintNothing(string backend) =>
        ImageBrushChecks.ATextureThatIsNotThereAndAnEmptySourcePaintNothing(() => OffscreenRenderer.Create(backend));
}
