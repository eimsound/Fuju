using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class SceneTests
{
    [TestMethod]
    public void PrimitiveLayoutsMatchTheShaderContract()
    {
        unsafe
        {
            Assert.AreEqual(96, sizeof(Quad));
            Assert.AreEqual(64, sizeof(MonoSprite));
            Assert.AreEqual(128, sizeof(ClipRect));
            Assert.AreEqual(32, sizeof(DrawTransform));
            var clip = default(ClipRect);
            byte* at = (byte*)&clip;
            Assert.AreEqual(0, (int)((byte*)&clip.Bounds - at));
            Assert.AreEqual(16, (int)((byte*)&clip.CornerRadii - at));
            Assert.AreEqual(32, (int)((byte*)&clip.Transform - at));
            Assert.AreEqual(64, (int)((byte*)&clip.Shape - at));
            Assert.AreEqual(80, (int)((byte*)&clip.Frame - at));
            Assert.AreEqual(112, (int)((byte*)&clip.Outer - at));
            var t = default(DrawTransform);
            byte* tt = (byte*)&t;
            Assert.AreEqual(16, (int)((byte*)&t.OffsetX - tt));
        }
    }
}
