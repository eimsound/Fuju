using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Imaging;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// The status item of a tray icon (<see cref="MacStatusItem"/>): created in the real menu bar and read back as AppKit
/// holds it (image, template flag, title, tool tip, menu, action), changed, and removed. It is never clicked and its menu
/// never opened.
/// </summary>
[TestClass]
public sealed class StatusItemTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    private static class Sel
    {
        internal static readonly nint Menu = ObjC.Sel("menu"u8);
        internal static readonly nint Image = ObjC.Sel("image"u8);
        internal static readonly nint ToolTip = ObjC.Sel("toolTip"u8);
        internal static readonly nint Action = ObjC.Sel("action"u8);
        internal static readonly nint Target = ObjC.Sel("target"u8);
        internal static readonly nint ImageScaling = ObjC.Sel("imageScaling"u8);
        internal static readonly nint IsTemplate = ObjC.Sel("isTemplate"u8);
        internal static readonly nint Size = ObjC.Sel("size"u8);
        internal static readonly nint ItemAtIndex = ObjC.Sel("itemAtIndex:"u8);
        internal static readonly nint Title = ObjC.Sel("title"u8);
        internal static readonly nint IsSeparatorItem = ObjC.Sel("isSeparatorItem"u8);
        internal static readonly nint ImagePosition = ObjC.Sel("imagePosition"u8);
    }

    private sealed class Events : ITrayIconEvents
    {
        public int Activations;
        public readonly List<MenuEntry> Chosen = [];

        public void OnActivated() => Activations++;

        public void OnMenuEntryChosen(MenuEntry entry) => Chosen.Add(entry);

        public void OnIconSizeChanged()
        {
        }
    }

    private static DecodedImage Square(int pixels)
    {
        byte[] rgba = new byte[pixels * pixels * 4];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = 255;
            rgba[i + 3] = 255;
        }

        return new DecodedImage(pixels, pixels, pixels, pixels, [new ImageFrame(rgba, 0)]);
    }

    private static void OnMain(Action action) => MainThread.Invoke(() =>
    {
        using (ObjC.AutoreleasePool())
            action();
    }, TestTimeout);

    private static string? Text(nint obj, nint sel) => Foundation.ToManaged(Msg.Id(obj, sel));

    [TestMethod]
    public void TheStatusItemHasTheImageToolTipAndMenuAndFollowsTheirChanges()
    {
        using var platform = new ApplePlatform();
        var events = new Events();
        OnMain(() =>
        {
            var tray = (IPlatformTrayIcons)platform;
            Assert.AreEqual(tray.TrayIconPixelSize.Height * MacStatusItem.MaxAspect, tray.TrayIconPixelSize.Width);
            Assert.AreEqual((int)Math.Ceiling(MacStatusItem.MaxHeight * tray.TrayIconScale), tray.TrayIconPixelSize.Height);

            var item = (MacStatusItem)tray.CreateTrayIcon(events);
            try
            {
                item.SetToolTip("Sync");
                item.SetTemplate(true);
                Assert.AreEqual(0, item.Item, "no status item before an image");

                item.SetImage(Square(32), new Size(16, 16));
                Assert.AreNotEqual(0, item.Item);
                nint button = item.Button;
                nint image = Msg.Id(button, Sel.Image);
                Assert.AreNotEqual(0, image);
                Assert.AreEqual(new CGSize(16, 16), Msg.Size(image, Sel.Size), "the natural size, in points");
                Assert.AreEqual(1, Msg.Bool(image, Sel.IsTemplate), "a template image");
                Assert.AreEqual("Sync", Text(button, Sel.ToolTip));
                Assert.AreEqual(0UL, (ulong)Msg.UInt(button, Sel.ImageScaling), "scaled down proportionally");
                Assert.AreEqual(MacStatusItem.Sel.Clicked, Msg.Id(button, Sel.Action));
                Assert.AreNotEqual(0, Msg.Id(button, Sel.Target));
                Assert.AreEqual(0, Msg.Id(item.Item, Sel.Menu), "no menu");

                item.OnClicked();
                Assert.AreEqual(1, events.Activations, "without a menu, a click activates");

                MenuEntry[] entries = [MenuFlyoutItem("Open", () => { }), MenuFlyoutSeparator(), MenuFlyoutItem("Quit", () => { })];
                item.SetMenu(entries);
                nint menu = Msg.Id(item.Item, Sel.Menu);
                Assert.AreNotEqual(0, menu);
                Assert.AreEqual(3, Msg.Int(menu, MacMenu.Sel.NumberOfItems));
                Assert.AreEqual("Open", Text(Msg.Id(menu, Sel.ItemAtIndex, 0L), Sel.Title));
                Assert.AreEqual(1, Msg.Bool(Msg.Id(menu, Sel.ItemAtIndex, 1L), Sel.IsSeparatorItem));
                Assert.AreEqual("Quit", Text(Msg.Id(menu, Sel.ItemAtIndex, 2L), Sel.Title));
                item.OnClicked();
                Assert.AreEqual(1, events.Activations, "with a menu, a click opens it and activates nothing");

                item.SetMenu([MenuFlyoutItem("Show", () => { })]);
                Assert.AreEqual(1, Msg.Int(Msg.Id(item.Item, Sel.Menu), MacMenu.Sel.NumberOfItems), "a new menu replaces the old");

                item.SetToolTip(null);
                Assert.IsNull(Text(button, Sel.ToolTip));
                item.SetTemplate(false);
                Assert.AreEqual(0, Msg.Bool(Msg.Id(button, Sel.Image), Sel.IsTemplate));

                item.SetImage(Square(144), new Size(72, 72));
                Assert.AreEqual(new CGSize(MacStatusItem.MaxHeight, MacStatusItem.MaxHeight), Msg.Size(Msg.Id(button, Sel.Image), Sel.Size),
                    "a tall image is scaled down to the tallest the menu bar takes");

                item.SetMenu(null);
                Assert.AreEqual(0, Msg.Id(item.Item, Sel.Menu));

                Assert.AreEqual((ulong)MacStatusItem.ImageOnly, (ulong)Msg.UInt(button, Sel.ImagePosition), "no title: the image alone");
                item.SetTitle("3");
                Assert.AreEqual("3", Text(button, Sel.Title));
                Assert.AreEqual((ulong)MacStatusItem.ImageLeading, (ulong)Msg.UInt(button, Sel.ImagePosition), "the image, then the title");
                item.SetImage(null, default);
                Assert.AreEqual(button, item.Button, "a title keeps the status item");
                Assert.AreEqual(0, Msg.Id(button, Sel.Image));
                Assert.AreEqual((ulong)MacStatusItem.NoImage, (ulong)Msg.UInt(button, Sel.ImagePosition), "the title alone");
                item.SetTitle(null);
                Assert.AreEqual(0, item.Item, "neither image nor title removes the status item");
                Assert.AreEqual(0, MacApplication.Instance.StatusItemCount);
                item.SetTitle("5");
                Assert.AreNotEqual(0, item.Item, "a title alone makes a status item");
                Assert.AreEqual(1, MacApplication.Instance.StatusItemCount);
                button = item.Button;
                Assert.AreEqual("5", Text(button, Sel.Title));
                Assert.AreEqual((ulong)MacStatusItem.NoImage, (ulong)Msg.UInt(button, Sel.ImagePosition));
                item.SetImage(Square(16), new Size(16, 16));
                Assert.AreEqual(button, item.Button, "the image joins the title on the same status item");
                Assert.AreEqual((ulong)MacStatusItem.ImageLeading, (ulong)Msg.UInt(button, Sel.ImagePosition));
                item.SetTitle(null);
                Assert.AreEqual("", Text(button, Sel.Title), "an empty title: the button's is never nil");
                Assert.AreEqual((ulong)MacStatusItem.ImageOnly, (ulong)Msg.UInt(button, Sel.ImagePosition));

                item.SetImage(null, default);
                Assert.AreEqual(0, item.Item, "no image removes the status item");
                Assert.AreEqual(0, MacApplication.Instance.StatusItemCount);
                item.SetImage(Square(16), new Size(16, 16));
                Assert.AreNotEqual(0, item.Item);
                Assert.IsNull(Text(item.Button, Sel.ToolTip), "the settings carry over to a new status item");
                Assert.AreEqual(1, MacApplication.Instance.StatusItemCount);
            }
            finally
            {
                item.Dispose();
            }

            Assert.AreEqual(0, item.Item, "disposing removes the status item");
            Assert.AreEqual(0, MacApplication.Instance.StatusItemCount);
            item.SetImage(Square(16), new Size(16, 16));
            Assert.AreEqual(0, item.Item, "nothing happens after disposal");
        });
    }
}
