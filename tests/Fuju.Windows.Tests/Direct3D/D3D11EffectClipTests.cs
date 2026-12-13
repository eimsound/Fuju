using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>How <see cref="D3D11Renderer"/> clips a layer effect's last pass by its composite's whole chain of clip entries (<see cref="EffectClipChecks"/>).</summary>
[TestClass]
public sealed class D3D11EffectClipTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ALayerEffectIsClippedByTheWholeChainOfItsClipEntries(string adapter) =>
        EffectClipChecks.ALayerEffectIsClippedByTheWholeChainOfItsClipEntries(() => OffscreenRenderer.Create(adapter));
}
