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
            Assert.AreEqual(48, sizeof(ClipRect));
            Assert.AreEqual(16, sizeof(DrawTransform));
        }
    }
}
