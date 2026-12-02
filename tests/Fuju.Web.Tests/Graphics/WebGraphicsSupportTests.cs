using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Web.Graphics;

namespace Fuju.Web.Tests.Graphics;

[TestClass]
public sealed class WebGraphicsSupportTests
{
    [TestMethod]
    public unsafe void YuvUniformsLayoutMatchesWgslUniformAlignment()
    {
        Assert.AreEqual(64, sizeof(Shaders.YuvUniforms));
    }

    [TestMethod]
    public void TextureTableTracksExternalAndVideoFlagsAndValidatesDimensions()
    {
        var table = new TextureTable();
        int regular = table.Add(new PixelSize(32, 32), TextureFormat.Alpha8, maxTextureSize: 2048);
        int video = table.Add(new PixelSize(640, 360), TextureFormat.Rgba8Premultiplied, maxTextureSize: 2048, isVideo: true);
        int external = table.Add(new PixelSize(1280, 720), TextureFormat.Rgba8Premultiplied, maxTextureSize: 2048, isExternal: true);

        Assert.IsTrue(table.At(regular).Live);
        Assert.IsFalse(table.At(regular).IsVideo);
        Assert.IsFalse(table.At(regular).IsExternal);

        Assert.IsTrue(table.At(video).IsVideo);
        Assert.IsTrue(table.At(external).IsExternal);

        table.Remove(new TextureId((uint)video));
        Assert.IsFalse(table.IsLive((uint)video));
        int reused = table.Add(new PixelSize(16, 16), TextureFormat.Rgba8, maxTextureSize: 2048);
        Assert.AreEqual(video, reused);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            table.Add(new PixelSize(4096, 16), TextureFormat.Rgba8, maxTextureSize: 2048));
    }

    [TestMethod]
    public void BrowserExternalImageDescriptorAndPopupPositionerMathWorkTogether()
    {
        var descriptor = new ExternalTextureDescriptor(
            ExternalTextureKind.BrowserExternalImage,
            handle: 42,
            width: 320,
            height: 240,
            pixelFormat: ExternalTexturePixelFormat.Rgba8Premultiplied);
        Assert.IsTrue(descriptor.IsValid);
        Assert.AreEqual(ExternalTextureKind.BrowserExternalImage, descriptor.Kind);

        var request = new PopupRequest(
            Anchor: new Rect(100, 50, 80, 30),
            Size: new Size(120, 90),
            Side: PopupSide.Below,
            Alignment: PopupAlignment.Leading)
        {
            Margin = 8,
            Opaque = false,
        };
        PopupPlacement placed = PopupPositioner.Place(
            request,
            anchor: new Rect(110, 70, 80, 30),
            workArea: new Rect(0, 0, 800, 600),
            unitsPerLogicalPixel: 1f);
        Assert.AreEqual(PopupSide.Below, placed.Side);
        Assert.AreEqual(new Rect(110, 100, 120, 90), placed.Bounds);
    }
}
