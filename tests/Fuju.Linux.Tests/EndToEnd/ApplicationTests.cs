using CounterFixture;

using Fuju.Linux.Tests.Windowing;
using Fuju.Platform;
using TourFixture;

namespace Fuju.Linux.Tests.EndToEnd;

/// <summary>
/// The counter and tour samples' own components through the whole Linux stack: <see cref="LinuxPlatform"/> with its
/// own text system and image decoder, real windows on headless sway (Wayland) and Xvfb (X11), input from the virtual
/// devices (Wayland) and XTEST (xdotool), and the pixels the compositor or X server actually shows.
/// </summary>
[TestClass]
public sealed class ApplicationTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>A display server, its input, and a platform connected to it.</summary>
    internal sealed class Desktop : IDisposable
    {
        private readonly Injector? _input;

        public Desktop(string backend)
        {
            if (backend == "wayland")
            {
                var sway = new Sway();
                Server = sway;
                _input = new Injector(sway);
                _input.Extent(Sway.Width, Sway.Height);
                Platform = new LinuxPlatform(null, LinuxBackend.Wayland, sway.ConnectionName);
            }
            else
            {
                Server = new Xvfb();
                Platform = new LinuxPlatform(null, LinuxBackend.X11, Server.ConnectionName);
            }
        }

        public DisplayServer Server { get; }

        public LinuxPlatform Platform { get; }

        public bool IsWayland => _input is not null;

        public WindowHost Open(Window window)
        {
            WindowHost host = WindowHost.Open(Platform, window);
            var linux = (Fuju.Linux.Platform.LinuxWindow)host.Window;
            Pump(() => !linux.IsThrottled && (!IsWayland || host.Window.IsFocused), "the window did not show its first frame");
            Settle(80);
            return host;
        }

        /// <summary>Runs the event loop for a while, so that frames are drawn and shown.</summary>
        public void Settle(int milliseconds = 80) => Platform.Pump(static () => false, milliseconds);

        public void Pump(Func<bool> condition, string what) => Assert.IsTrue(Platform.Pump(condition, 5000), what);

        public void Click(Point point)
        {
            int x = (int)MathF.Round(point.X), y = (int)MathF.Round(point.Y);
            if (_input is not null)
            {
                _input.Click(x, y);
            }
            else
            {
                ((Xvfb)Server).XDoTool($"mousemove {x} {y}");
                ((Xvfb)Server).XDoTool("click 1");
            }
        }

        /// <summary>Types lower-case ASCII letters.</summary>
        public void Type(string letters)
        {
            if (_input is null)
            {
                ((Xvfb)Server).XDoTool("type " + letters);
                return;
            }

            // evdev codes of the letters, by QWERTY position.
            const string rows = "qwertyuiop" + "asdfghjkl" + "zxcvbnm";
            foreach (char c in letters)
            {
                int i = rows.IndexOf(c, StringComparison.Ordinal);
                uint code = i < 10 ? (uint)(16 + i) : i < 19 ? (uint)(30 + i - 10) : (uint)(44 + i - 19);
                _input.Tap(code);
            }
        }

        /// <summary>Turns the wheel down by notches over a point.</summary>
        public void Wheel(Point point, int notches)
        {
            int x = (int)MathF.Round(point.X), y = (int)MathF.Round(point.Y);
            if (_input is not null)
            {
                _input.Move(x, y);
                for (int i = 0; i < notches; i++)
                {
                    _input.Send("axis v 15 wheel 120");
                    _input.Send("frame");
                }
            }
            else
            {
                ((Xvfb)Server).XDoTool($"mousemove {x} {y}");
                for (int i = 0; i < notches; i++)
                    ((Xvfb)Server).XDoTool("click 5");
            }
        }

        public (int Width, int Height, byte[] Rgb) Screenshot() =>
            Server is Sway sway ? sway.Screenshot() : ((Xvfb)Server).Screenshot();

        public void Dispose()
        {
            Platform.Dispose();
            _input?.Dispose();
            Server.Dispose();
        }
    }

    internal static Point Origin(Node node)
    {
        float x = 0, y = 0;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    internal static Point Center(Node node)
    {
        Point origin = Origin(node);
        return new Point(origin.X + (node.Size.Width / 2), origin.Y + (node.Size.Height / 2));
    }

    internal static (byte R, byte G, byte B) Pixel((int Width, int Height, byte[] Rgb) shot, float x, float y)
    {
        int i = (((int)y * shot.Width) + (int)x) * 3;
        return (shot.Rgb[i], shot.Rgb[i + 1], shot.Rgb[i + 2]);
    }

    /// <summary>Dark pixels (text in the light theme) inside a rectangle of the screenshot.</summary>
    internal static int Ink((int Width, int Height, byte[] Rgb) shot, float left, float top, float right, float bottom)
    {
        int count = 0;
        for (int y = Math.Max(0, (int)top); y < Math.Min(shot.Height, (int)MathF.Ceiling(bottom)); y++)
        {
            for (int x = Math.Max(0, (int)left); x < Math.Min(shot.Width, (int)MathF.Ceiling(right)); x++)
            {
                int i = ((y * shot.Width) + x) * 3;
                if (shot.Rgb[i] < 0x80 && shot.Rgb[i + 1] < 0x80 && shot.Rgb[i + 2] < 0x80)
                    count++;
            }
        }

        return count;
    }

    internal static int Ink((int Width, int Height, byte[] Rgb) shot, Node node)
    {
        Point o = Origin(node);
        return Ink(shot, o.X, o.Y, o.X + node.Size.Width, o.Y + node.Size.Height);
    }

    private static long Fingerprint((int Width, int Height, byte[] Rgb) shot, Node node)
    {
        Point o = Origin(node);
        long hash = 17;
        for (int y = (int)o.Y; y < (int)(o.Y + node.Size.Height); y++)
        {
            for (int x = (int)o.X; x < (int)(o.X + node.Size.Width); x++)
            {
                var p = Pixel(shot, x, y);
                hash = (hash * 31) + ((p.R << 16) | (p.G << 8) | p.B);
            }
        }

        return hash;
    }

    private static Node Find(Node root, Func<Node, bool> match)
    {
        if (match(root))
            return root;
        foreach (Node child in root.Children)
        {
            Node? found = TryFind(child, match);
            if (found is not null)
                return found;
        }

        throw new AssertFailedException("node not found");
    }

    private static Node? TryFind(Node root, Func<Node, bool> match)
    {
        if (match(root))
            return root;
        foreach (Node child in root.Children)
        {
            Node? found = TryFind(child, match);
            if (found is not null)
                return found;
        }

        return null;
    }

    [TestMethod]
    [DataRow("wayland")]
    [DataRow("x11")]
    public void TheCounterShowsItsLabelAndCountsClicks(string backend)
    {
        using var desktop = new Desktop(backend);
        Counter? counter = null;
        WindowHost host = desktop.Open(new Window("Counter", new Size(300, 160), () => counter = new Counter()));
        Node label = Find(host.Root!, n => n is TextNode);
        var shot = desktop.Screenshot();
        int ink = Ink(shot, label);
        Assert.IsGreaterThan(150, ink, $"the label \"Clicked 0 times\" is drawn ({ink} dark pixels)");
        long before = Fingerprint(shot, label);

        // The buttons are the row's children: "-" then "+".
        Node row = label.Parent!.Children[1];
        Point plus = Center(row.Children[1]);
        desktop.Click(plus);
        desktop.Pump(() => counter!.Count == 1, "the click on + counted");
        desktop.Click(plus);
        desktop.Pump(() => counter!.Count == 2, "the second click counted");
        desktop.Settle();
        Assert.AreNotEqual(before, Fingerprint(desktop.Screenshot(), label), "the label shows the new count");
        host.Close();
    }

    [TestMethod]
    [DataRow("wayland")]
    [DataRow("x11")]
    public void TheTourDrawsEveryScriptAndItsImages(string backend)
    {
        using var desktop = new Desktop(backend);
        Tour? tour = null;
        WindowHost host = desktop.Open(new Window("Tour", new Size(560, 420), () => tour = new Tour()));
        desktop.Pump(() => tour!.Picture!.Size.Width > 0, "laid out");
        var pngNode = (ImageNode)tour!.Picture!;
        var jpegNode = (ImageNode)pngNode.Parent!.Children[1];
        desktop.Pump(() => pngNode.LoadState == ImageLoadState.Loaded && jpegNode.LoadState == ImageLoadState.Loaded, "images did not load");
        desktop.Settle();
        var shot = desktop.Screenshot();

        Node line = Find(host.Root!, n => n is TextNode t && t.Content == Tour.Scripts);
        Point o = Origin(line);
        int bins = 0;
        const int count = 8;
        float width = line.Size.Width;
        for (int i = 0; i < count; i++)
        {
            if (Ink(shot, o.X + (width * i / count), o.Y, o.X + (width * (i + 1) / count), o.Y + line.Size.Height) > 10)
                bins++;
        }

        Assert.IsGreaterThanOrEqualTo(7, bins, $"every part of the line \"{Tour.Scripts}\" has ink ({bins} of {count})");

        Point p = Origin(tour!.Picture!);
        var red = Pixel(shot, p.X + 12, p.Y + 15);
        var green = Pixel(shot, p.X + 36, p.Y + 15);
        var blue = Pixel(shot, p.X + 12, p.Y + 32);
        Assert.IsTrue(red.R > 200 && red.G < 60 && red.B < 60, $"the PNG's red quadrant, got {red}");
        Assert.IsTrue(green.G > 100 && green.R < 60 && green.B < 60, $"the PNG's green quadrant, got {green}");
        Assert.IsTrue(blue.B > 200 && blue.R < 60 && blue.G < 60, $"the PNG's blue quadrant, got {blue}");
        Node jpeg = tour.Picture!.Parent!.Children[1];
        Point j = Origin(jpeg);
        var jpegRed = Pixel(shot, j.X + 12, j.Y + 15);
        Assert.IsTrue(jpegRed.R > 200 && jpegRed.G < 70 && jpegRed.B < 70, $"the JPEG's red quadrant, got {jpegRed}");
        host.Close();
    }

    [TestMethod]
    [DataRow("wayland")]
    [DataRow("x11")]
    public void TheTourTakesTypedTextAndScrollsItsList(string backend)
    {
        using var desktop = new Desktop(backend);
        Tour? tour = null;
        WindowHost host = desktop.Open(new Window("Tour", new Size(560, 420), () => tour = new Tour()));
        desktop.Click(Center(tour!.NameField!));
        desktop.Settle(100);
        desktop.Type("ada");
        desktop.Pump(() => tour.Name == "ada", $"typed into the field (has \"{tour.Name}\")");
        desktop.Settle();
        var shot = desktop.Screenshot();
        Assert.IsGreaterThan(40, Ink(shot, tour.NameField!), "the field shows the text");

        var scroller = (Scroller)Find(tour.Rows!, n => n is Scroller);
        long before = Fingerprint(shot, tour.Rows!);
        desktop.Wheel(Center(tour.Rows!), 3);
        desktop.Pump(() => scroller.ScrollOffset.Y > 0, "the wheel scrolled the list");
        desktop.Settle(100);
        Assert.AreNotEqual(before, Fingerprint(desktop.Screenshot(), tour.Rows!), "the list shows other rows");
        host.Close();
    }

    [TestMethod]
    [DataRow("wayland")]
    [DataRow("x11")]
    public void TheTourOpensAPopupAndASecondWindow(string backend)
    {
        using var desktop = new Desktop(backend);
        Tour? tour = null;
        WindowHost host = desktop.Open(new Window("Tour", new Size(560, 420), () => tour = new Tour()));
        desktop.Click(Center(tour!.MenuButton!));
        desktop.Pump(() => desktop.Platform.Windows.Count == 2, "the popup's surface opened");
        desktop.Settle(100);
        var shot = desktop.Screenshot();
        Point below = Origin(tour.MenuButton!);
        int ink = Ink(shot, below.X, below.Y + tour.MenuButton!.Size.Height + 2, below.X + 120, below.Y + tour.MenuButton.Size.Height + 90);
        // On X11 the popup is a depth-32 override-redirect window, and Xvfb has no compositing manager to blend it into
        // the root window that xwd reads, so its pixels are checked only on Wayland; the click below proves it on both.
        if (desktop.IsWayland)
            Assert.IsGreaterThan(40, ink, $"the popup below the button shows its items ({ink} dark pixels)");

        // Its first item, "Open", is just below the anchor; clicking it chooses and closes the popup.
        desktop.Click(new Point(below.X + 30, below.Y + tour.MenuButton.Size.Height + 24));
        desktop.Pump(() => tour.Chosen == "open", $"the popup's item was clicked (chose {tour.Chosen})");
        desktop.Pump(() => desktop.Platform.Windows.Count == 1, "the popup closed");

        desktop.Click(Center(tour.SettingsButton!));
        desktop.Pump(() => desktop.Platform.Windows.Count == 2, "the settings window opened");
        desktop.Settle(100);
        Assert.IsTrue(tour.SettingsOpen);
        host.Close();
    }
}
