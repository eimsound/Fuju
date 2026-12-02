using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// A renderer that lost its textures' contents (<see cref="Platform.IWindowEvents.OnRendererReset"/>): the core writes
/// again everything it draws, and the next frame looks as a fresh window's.
/// </summary>
[TestClass]
public sealed class RendererResetTests
{
    private static readonly Color Red = Color.Rgb(220, 30, 30);
    private static readonly Color Blue = Color.Rgb(30, 60, 220);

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
