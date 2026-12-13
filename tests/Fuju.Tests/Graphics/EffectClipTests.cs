using Fuju.Graphics;
using Fuju.Testing;
using Fuju.TestSupport;

namespace Fuju.Tests.Graphics;

/// <summary>A layer effect's last pass clipped by the whole chain of its composite's clip entries, in the software renderer (<see cref="EffectClipChecks"/>).</summary>
[TestClass]
public sealed class EffectClipTests
{
    [TestMethod]
    public void PixelsOutsideTheTurnedOuterClipAreUntouchedAndPixelsInsideAreBlended()
    {
        using var software = new SoftwareRenderer();
        foreach (bool replace in new[] { false, true })
        {
            Scene scene = EffectClipChecks.BuildScene(replace);
            byte[] pixels = new byte[EffectClipChecks.Size * EffectClipChecks.Size * 4];
            software.RenderToPixels(scene, new PixelSize(EffectClipChecks.Size, EffectClipChecks.Size), Color.Transparent, pixels);
            byte[] backdrop = [pixels[0], pixels[1], pixels[2], pixels[3]];
            int inside = 0, outside = 0;
            for (int y = 0; y < EffectClipChecks.Size; y++)
            {
                for (int x = 0; x < EffectClipChecks.Size; x++)
                {
                    float depth = EffectClipChecks.DepthInsideClips(x, y);
                    if (MathF.Abs(depth) < 1.5f)
                        continue;
                    int i = (y * EffectClipChecks.Size + x) * 4;
                    bool changed = false, differs = false;
                    for (int c = 0; c < 4; c++)
                        differs |= Math.Abs(pixels[i + c] - backdrop[c]) > 1;
                    changed = differs;
                    if (depth > 0)
                    {
                        inside++;
                        Assert.IsTrue(changed, $"{(replace ? "Operator" : "Blend")}: pixel ({x}, {y}) inside both clips is blended");
                    }
                    else
                    {
                        outside++;
                        Assert.IsFalse(changed, $"{(replace ? "Operator" : "Blend")}: pixel ({x}, {y}) outside a clip is untouched");
                    }
                }
            }

            Assert.IsTrue(inside > 500 && outside > 500, "The scene has pixels in and out of the clips.");
        }
    }
}
