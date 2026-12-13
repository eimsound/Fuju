using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// Drawing through transforms of any affine kind and clips in their own frames on <see cref="D3D11Renderer"/>, read back
/// against geometry transformed on the CPU (<see cref="TransformChecks"/>).
/// </summary>
[TestClass]
public sealed class D3D11TransformTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws(string adapter) =>
        TransformChecks.QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers(string adapter) =>
        TransformChecks.ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ClipsInDifferentFramesConfineWhatTheyHoldTogether(string adapter) =>
        TransformChecks.ClipsInDifferentFramesConfineWhatTheyHoldTogether(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored(string adapter) =>
        TransformChecks.WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem(string adapter) =>
        TransformChecks.TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames(string adapter) =>
        TransformChecks.APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames(() => OffscreenRenderer.Create(adapter));
}
