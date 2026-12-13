using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>How <see cref="WgpuRenderer"/> clips a layer effect's last pass by its composite's whole chain of clip entries (<see cref="EffectClipChecks"/>), on Vulkan and on GL.</summary>
[TestClass]
public sealed class WgpuEffectClipTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void ALayerEffectIsClippedByTheWholeChainOfItsClipEntries(string backend) =>
        EffectClipChecks.ALayerEffectIsClippedByTheWholeChainOfItsClipEntries(() => OffscreenRenderer.Create(backend));
}
