using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>The file format and names of remembered placements (<see cref="PlacementStore"/>).</summary>
[TestClass]
public sealed class PlacementStoreTests
{
    [TestMethod]
    public void KeysBecomeSafeFileNames()
    {
        Assert.AreEqual("main", PlacementStore.FileName("main"));
        Assert.AreEqual("main.window_2-b", PlacementStore.FileName("main.window_2-b"));
        Assert.AreEqual("%2E.%2Fescape", PlacementStore.FileName("../escape"));
        Assert.AreEqual("a%20b%2Fc", PlacementStore.FileName("a b/c"));
        Assert.AreEqual("%C3%A9%F0%9F%98%80", PlacementStore.FileName("é😀"));
        Assert.AreEqual("%", PlacementStore.FileName(""));
    }

    [TestMethod]
    public void PlacementsRoundTripThroughTheirText()
    {
        SavedPlacement x11 = new() { HasPosition = true, X = -20, Y = 35, Width = 640, Height = 480, State = WindowState.Maximized };
        string text = PlacementStore.Format(x11);
        Assert.AreEqual("fuju-placement 1 -20 35 640 480 maximized\n", text);
        Assert.IsTrue(PlacementStore.TryParse(text, out SavedPlacement read));
        Assert.AreEqual(x11, read);

        SavedPlacement wayland = new() { Width = 300, Height = 200, State = WindowState.FullScreen };
        Assert.AreEqual("fuju-placement 1 - - 300 200 fullscreen\n", PlacementStore.Format(wayland));
        Assert.IsTrue(PlacementStore.TryParse(PlacementStore.Format(wayland), out read));
        Assert.AreEqual(wayland, read);

        Assert.IsFalse(PlacementStore.TryParse("", out _));
        Assert.IsFalse(PlacementStore.TryParse("fuju-placement 2 0 0 10 10 normal", out _), "a later version");
        Assert.IsFalse(PlacementStore.TryParse("fuju-placement 1 0 0 0 10 normal", out _), "no area");
        Assert.IsFalse(PlacementStore.TryParse("fuju-placement 1 0 0 10 10 sideways", out _));
    }
}
