using Fuju.Graphics;
using Fuju.Imaging;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class ImageOrientationTests
{
    [TestMethod]
    public void EachOrientationIsTheExifOneOfItsNumberAndCombinesAsTheDecodersTurnsCombine()
    {
        // Three by two pixels, all different: what the decoder's EXIF turn makes of them is what an orientation shows.
        const int width = 3, height = 2;
        byte[] pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)(i * 7 + 1);

        for (uint a = 0; a < 8; a++)
        {
            var first = (ImageOrientation)a;
            Assert.AreEqual(first, ImageOrientations.FromExif(first.ToExif()));
            Assert.AreEqual(first.SwapsAxes(), ImagePixels.SwapsAxes(first.ToExif()));
            Assert.AreEqual(ImageOrientation.Normal, first.Then(first.Inverse()), $"{first} undone");
            byte[] once = ImagePixels.Orient(pixels, width, height, first.ToExif());
            (int w1, int h1) = first.SwapsAxes() ? (height, width) : (width, height);
            for (uint b = 0; b < 8; b++)
            {
                var second = (ImageOrientation)b;
                byte[] twice = ImagePixels.Orient(once, w1, h1, second.ToExif());
                byte[] combined = ImagePixels.Orient(pixels, width, height, first.Then(second).ToExif());
                CollectionAssert.AreEqual(twice, combined, $"{first} then {second} is {first.Then(second)}");
            }
        }

        Assert.AreEqual(ImageOrientation.Normal, ImageOrientations.FromExif(0));
        Assert.AreEqual(ImageOrientation.Normal, ImageOrientations.FromExif(9));
    }

    [TestMethod]
    public void ACameraTurnIsAQuarterTurnPerNinetyDegreesAndAFrontCameraMirrorsWhatTheTurnShows()
    {
        Assert.AreEqual(ImageOrientation.Normal, ImageOrientations.FromRotation(0));
        Assert.AreEqual(ImageOrientation.Rotate90, ImageOrientations.FromRotation(90));
        Assert.AreEqual(ImageOrientation.Rotate180, ImageOrientations.FromRotation(180));
        Assert.AreEqual(ImageOrientation.Rotate270, ImageOrientations.FromRotation(270));
        Assert.AreEqual(ImageOrientation.Rotate270, ImageOrientations.FromRotation(-90));
        Assert.AreEqual(ImageOrientation.Rotate90, ImageOrientations.FromRotation(450));
        Assert.AreEqual(ImageOrientation.FlipHorizontal, ImageOrientations.FromRotation(0, mirrored: true));
        // Turned clockwise, the stored left column is the top row; mirrored, it reads from the left: rows become columns.
        Assert.AreEqual(ImageOrientation.Transpose, ImageOrientations.FromRotation(90, mirrored: true));
        Assert.AreEqual(ImageOrientation.Transverse, ImageOrientations.FromRotation(270, mirrored: true));
        Assert.AreEqual(ImageOrientation.FlipVertical, ImageOrientations.FromRotation(180, mirrored: true));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ImageOrientations.FromRotation(45));
    }

    [TestMethod]
    public void AFitPlacesTheTurnedPictureAsAnImageNodeDoesAndCropsWhereItIsStored()
    {
        // A 640 by 480 frame turned a quarter turn is 480 wide and 640 high: filling a 300 by 300 box, it is scaled to
        // 300 by 400 and a hundred units are cut off its height, which is the frame's width as stored.
        var stored = new Size(640, 480);
        var box = new Rect(10, 20, 300, 300);
        TextureFit fill = ImageOrientations.Fit(stored, ImageOrientation.Rotate90, box, Stretch.UniformToFill);
        Assert.AreEqual(box, fill.Bounds);
        Near(new Rect(80, 0, 480, 480), fill.Source);

        // Aligned to the start: the top of what is shown, which a clockwise quarter turn takes from the stored left.
        TextureFit top = ImageOrientations.Fit(stored, ImageOrientation.Rotate90, box, Stretch.UniformToFill, vertical: Align.Start);
        Near(new Rect(0, 0, 480, 480), top.Source);

        // Mirrored across, the stored left shows on the right: aligned to the end it is what shows.
        TextureFit right = ImageOrientations.Fit(stored, ImageOrientation.FlipHorizontal, new Rect(0, 0, 100, 100), Stretch.UniformToFill, horizontal: Align.End);
        Near(new Rect(0, 0, 480, 480), right.Source);

        // Uniform shows the whole frame, letterboxed in the box.
        TextureFit whole = ImageOrientations.Fit(stored, ImageOrientation.Rotate270, box, Stretch.Uniform);
        Near(new Rect(0, 0, 640, 480), whole.Source);
        Near(new Rect(47.5f, 20, 225, 300), whole.Bounds);

        Assert.IsTrue(ImageOrientations.Fit(default, ImageOrientation.Normal, box, Stretch.Fill).IsEmpty);
        Assert.IsTrue(ImageOrientations.Fit(stored, ImageOrientation.Normal, default, Stretch.Fill).IsEmpty);
    }

    private static void Near(Rect expected, Rect actual)
    {
        const float tolerance = 0.01f;
        if (Math.Abs(expected.X - actual.X) > tolerance || Math.Abs(expected.Y - actual.Y) > tolerance
            || Math.Abs(expected.Width - actual.Width) > tolerance || Math.Abs(expected.Height - actual.Height) > tolerance)
            Assert.Fail($"expected {expected}, got {actual}");
    }
}
