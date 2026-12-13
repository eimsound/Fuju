using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// How <see cref="D3D11Renderer"/> samples a colour sprite turned, mirrored, straight or opaque (<see cref="SpriteChecks"/>).
/// </summary>
[TestClass]
public sealed class D3D11SpriteTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw(string adapter) =>
        SpriteChecks.ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw(string adapter) =>
        SpriteChecks.ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu(string adapter) =>
        SpriteChecks.StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu(() => OffscreenRenderer.Create(adapter));
}
