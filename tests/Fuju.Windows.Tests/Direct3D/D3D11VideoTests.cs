using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>How <see cref="D3D11Renderer"/> turns NV12 and YUY2 frames into RGB (<see cref="VideoChecks"/>).</summary>
[TestClass]
public sealed class D3D11VideoTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void AVideoFrameIsConvertedAsTheSoftwareRendererConvertsIt(string adapter) =>
        VideoChecks.AVideoFrameIsConvertedAsTheSoftwareRendererConvertsIt(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void AVideoTextureOfTheOtherFormatRefusesAFrame(string adapter) =>
        VideoChecks.AVideoTextureOfTheOtherFormatRefusesAFrame(() => OffscreenRenderer.Create(adapter));
}
