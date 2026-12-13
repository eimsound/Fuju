using Fuju.Apple.Metal;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>How <see cref="MetalRenderer"/> paints the images of colour paths (<see cref="ImageBrushChecks"/>).</summary>
[TestClass]
public sealed class MetalImageBrushTests
{
    [TestMethod]
    public void ImagesAreDrawnAsTheSoftwareRendererDrawsThem() =>
        ImageBrushChecks.ImagesAreDrawnAsTheSoftwareRendererDrawsThem(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void ATextureThatIsNotThereAndAnEmptySourcePaintNothing() =>
        ImageBrushChecks.ATextureThatIsNotThereAndAnEmptySourcePaintNothing(MetalRenderer.CreateOffscreen);
}
