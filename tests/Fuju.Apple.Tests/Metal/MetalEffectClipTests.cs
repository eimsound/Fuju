using Fuju.Apple.Metal;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>How <see cref="MetalRenderer"/> clips a layer effect's last pass by its composite's whole chain of clip entries (<see cref="EffectClipChecks"/>).</summary>
[TestClass]
public sealed class MetalEffectClipTests
{
    [TestMethod]
    public void ALayerEffectIsClippedByTheWholeChainOfItsClipEntries() =>
        EffectClipChecks.ALayerEffectIsClippedByTheWholeChainOfItsClipEntries(MetalRenderer.CreateOffscreen);
}
