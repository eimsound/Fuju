using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>How <see cref="D3D11Renderer"/> refuses a frame of the other format for a video texture (<see cref="VideoChecks"/>).</summary>
[TestClass]
public sealed class D3D11VideoTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void AVideoTextureOfTheOtherFormatRefusesAFrame(string adapter) =>
        VideoChecks.AVideoTextureOfTheOtherFormatRefusesAFrame(() => OffscreenRenderer.Create(adapter));
}
