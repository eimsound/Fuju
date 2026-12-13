using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// Drawing through transforms of any affine kind and clips in their own frames on <see cref="WgpuRenderer"/>, read back
/// against geometry transformed on the CPU (<see cref="TransformChecks"/>), with the scene read from storage buffers and
/// from data textures, on Vulkan and on GL.
/// </summary>
[TestClass]
public sealed class WgpuTransformTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws(string backend) =>
        TransformChecks.QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers(string backend) =>
        TransformChecks.ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void ClipsInDifferentFramesConfineWhatTheyHoldTogether(string backend) =>
        TransformChecks.ClipsInDifferentFramesConfineWhatTheyHoldTogether(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored(string backend) =>
        TransformChecks.WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem(string backend) =>
        TransformChecks.TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames(string backend) =>
        TransformChecks.APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames(() => OffscreenRenderer.Create(backend));
}
