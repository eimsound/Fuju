using Fuju.Graphics;
using Fuju.Input;
using Fuju.Linux.Tests.Windowing;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Linux.Tests.EndToEnd;

/// <summary>
/// The core's drag source and drop target (<c>.DragSource</c>, <c>.DropTarget</c>, <c>.OnDrop</c>) on a real window of
/// each backend: the core starts the platform's drag past its threshold with a drag image rendered by the wgpu
/// renderer, the platform delivers the drag back to the same window, and the drop target gets the source's object
/// without serialisation, as on the other desktops.
/// </summary>
[TestClass]
public sealed class DragDropApplicationTests
{
    private static readonly DataFormat Card = DataFormat.Custom("com.example.card");

    private sealed class CardModel;

    [TestMethod]
    [DataRow("wayland")]
    [DataRow("x11")]
    public void ADragWithinTheWindowHandsOverTheObjectAndMoves(string backend)
    {
        using DisplayServer server = backend == "wayland" ? new Sway() : new Xvfb();
        using Injector? input = server is Sway sway ? new Injector(sway) : null;
        input?.Extent(Sway.Width, Sway.Height);
        using LinuxPlatform platform = new(null, backend == "wayland" ? LinuxBackend.Wayland : LinuxBackend.X11, server.ConnectionName);

        var card = new CardModel();
        int serialised = 0;
        object? dropped = null;
        string? text = null;
        DragResult? result = null;
        WindowHost host = WindowHost.Open(platform, new Window("Drag", new Size(400, 200), () => Row(
            Stack().Width(100).Height(50).Background(Color.Rgb(200, 0, 0)).DragSource(
                () => new DragContent { Text = () => "Ace" }.Add(Card, () => card, _ => { serialised++; return [1]; }),
                r => result = r),
            Stack().Width(50).Height(50),
            Stack().Width(100).Height(50).DropTarget(DragEffects.Move | DragEffects.Copy, Card)
                .OnDrop(async e =>
                {
                    dropped = e.Data.GetLocal(Card);
                    text = await e.Data.GetTextAsync();
                }))));
        platform.Pump(static () => false, 150);

        int ox = 0, oy = 0;
        if (server is Xvfb x)
            (ox, oy, _, _) = x.Geometry(((Fuju.Linux.X11.X11Window)host.Window).Id);
        void Move(int px, int py)
        {
            if (input is not null)
                input.Move(ox + px, oy + py);
            else
                ((Xvfb)server).XDoTool("mousemove " + (ox + px) + " " + (oy + py));
            platform.Pump(static () => false, 40);
        }
        void Button(bool down)
        {
            if (input is not null)
                input.Button(Injector.BtnLeft, down);
            else
                ((Xvfb)server).XDoTool(down ? "mousedown 1" : "mouseup 1");
            platform.Pump(static () => false, 40);
        }

        Move(10, 10);
        Button(true);
        Move(40, 12);
        Move(170, 15);
        Move(175, 20);
        Button(false);
        Assert.IsTrue(platform.Pump(() => result is not null && text is not null, 5000), "the drag did not end with a drop; result " + result);
        Assert.AreSame(card, dropped, "the object, not its bytes");
        Assert.AreEqual("Ace", text);
        Assert.AreEqual(0, serialised, "nothing crosses a serialiser within the process");
        Assert.AreEqual(new DragResult(DragEffects.Move), result, "a move within the application");
        host.Close();
    }
}
