using Fuju.Apple.Metal;
using Fuju.Graphics;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// Drawing through transforms of any affine kind and clips in their own frames on <see cref="MetalRenderer"/>, read back
/// against geometry transformed on the CPU (<see cref="TransformChecks"/>).
/// </summary>
[TestClass]
public sealed class MetalTransformTests
{
    [TestMethod]
    public void QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws() =>
        TransformChecks.QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers() =>
        TransformChecks.ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void ClipsInDifferentFramesConfineWhatTheyHoldTogether() =>
        TransformChecks.ClipsInDifferentFramesConfineWhatTheyHoldTogether(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored() =>
        TransformChecks.WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem() =>
        TransformChecks.TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames() =>
        TransformChecks.APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames(MetalRenderer.CreateOffscreen);
}
