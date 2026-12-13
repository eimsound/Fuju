using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>How <see cref="D3D11Renderer"/> paints the images of colour paths (<see cref="ImageBrushChecks"/>).</summary>
[TestClass]
public sealed class D3D11ImageBrushTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ImagesAreDrawnAsTheSoftwareRendererDrawsThem(string adapter) =>
        ImageBrushChecks.ImagesAreDrawnAsTheSoftwareRendererDrawsThem(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ATextureThatIsNotThereAndAnEmptySourcePaintNothing(string adapter) =>
        ImageBrushChecks.ATextureThatIsNotThereAndAnEmptySourcePaintNothing(() => OffscreenRenderer.Create(adapter));
}
