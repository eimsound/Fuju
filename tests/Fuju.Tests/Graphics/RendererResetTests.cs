using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// A renderer that lost its textures' contents (<see cref="Platform.IWindowEvents.OnRendererReset"/>): the core writes
/// again everything it draws, glyphs, path masks, images and an animated image's current frame, and the next frame
/// looks exactly as before, layers and blurs included.
/// </summary>
[TestClass]
public sealed class RendererResetTests
{
    private static readonly Color Red = Color.Rgb(220, 30, 30);
    private static readonly Color Green = Color.Rgb(20, 180, 60);
    private static readonly Color Blue = Color.Rgb(30, 60, 220);

    [TestMethod]
    public void EverythingDrawnIsWrittenAgainAndTheFrameLooksAsBefore()
    {
        ImageNode still = null!, animated = null!;
        using Harness ui = Harness.Open(() => Column(
            Text("Glyphs come back").Color(Blue),
            Icon(Glyphs.Add).Width(16).Height(16),
            still = Image(ImageSource.FromBytes(FakeImageDecoder.Encode(12, 10, (0, Red)), "still")).Width(24).Height(20),
            animated = Image(ImageSource.FromBytes(FakeImageDecoder.Encode(8, 8, (100, Red), (100, Green), (100, Blue)), "anim")).Width(16).Height(16),
            Stack(Stack().Width(20).Height(10).Background(Red), Text("in a layer")).Background(Green).Opacity(0.6f),
            Stack(Text("blurred behind")).Padding(4).BackdropBlur(3).Background(Color.Rgb(255, 255, 255).WithAlpha(0.3f)))
            .Padding(8).Gap(4), 220, 260);
        ui.PumpUntil(() => still.LoadState == ImageLoadState.Loaded && animated.LoadState == ImageLoadState.Loaded);
        ui.Window.Wait(TimeSpan.FromMilliseconds(150)); // Into the animation's second frame.
        ui.Pump();
        Assert.AreEqual(1, animated.FrameIndex, "mid-play");
        Assert.IsGreaterThan(0, ui.Scene.LayerComposites.Length, "a layer and a blur");
        byte[] before = ui.Renderer.Capture().Bytes;

        ui.Window.SimulateRendererReset();
        Assert.IsTrue(ui.Window.FramePending, "the reset asks for a frame");
        ui.Window.Frame();
        Assert.AreEqual(1, ui.Host.RendererResets);
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, "nothing replays: the last scene's slots are forgotten");
        Assert.AreEqual(1, animated.FrameIndex, "still the same frame");
        CollectionAssert.AreEqual(before, ui.Renderer.Capture().Bytes, "the same pixels");

        // And it keeps playing.
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        ui.Pump();
        Assert.AreEqual(2, animated.FrameIndex);
    }

    [TestMethod]
    public void ALossInTheMiddleOfAFrameIsFollowedByAFrameThatWritesEverythingAgain()
    {
        var label = new Signal<string>("Before");
        using Harness ui = Harness.Open(() => Column(Text(() => label.Value).Color(Blue), Text("Unchanged").Color(Red),
            Icon(Glyphs.Add).Width(16).Height(16)).Padding(8), 160, 100);

        // The next frame rasterises new glyphs; the first upload loses every texture's contents, mid-frame.
        ui.Window.SimulateRendererResetAtNextUpload();
        label.Value = "Afterwards";
        ui.Settle();
        Assert.AreEqual(1, ui.Host.RendererResets);
        byte[] after = ui.Renderer.Capture().Bytes;

        using Harness fresh = Harness.Open(() => Column(Text("Afterwards").Color(Blue), Text("Unchanged").Color(Red),
            Icon(Glyphs.Add).Width(16).Height(16)).Padding(8), 160, 100);
        CollectionAssert.AreEqual(fresh.Renderer.Capture().Bytes, after, "a frame followed that wrote everything again");
    }

    [TestMethod]
    public void WithoutTheResetTheLostContentsWouldShow()
    {
        using Harness ui = Harness.Open(() => Column(Text("Glyphs")).Padding(8), 120, 60);
        byte[] before = ui.Renderer.Capture().Bytes;
        ui.Renderer.LoseContents();
        CollectionAssert.AreNotEqual(before, ui.Renderer.Capture().Bytes, "the test pattern shows through what is not written again");
    }
}
