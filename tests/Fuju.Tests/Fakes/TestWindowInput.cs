global using Fuju.Testing;

namespace Fuju.Tests.Fakes;

/// <summary>The framework's tests address points by their coordinates; these forward to Fuju.Testing's window.</summary>
internal static class TestWindowInput
{
    public static void Move(this TestWindow window, float x, float y) => window.Move(new Point(x, y));

    public static void Down(this TestWindow window, float x, float y) => window.Down(new Point(x, y));

    public static void Up(this TestWindow window, float x, float y) => window.Up(new Point(x, y));

    public static void Click(this TestWindow window, float x, float y) => window.Click(new Point(x, y));

    /// <summary>Clicks a node's centre, from the last layout.</summary>
    public static void Click(this TestWindow window, Node node) => window.Click(UITest.CenterOf(node));

    public static void Scroll(this TestWindow window, float x, float y, float deltaX, float deltaY, bool precise = true) =>
        window.Scroll(new Point(x, y), deltaX, deltaY, precise);

    private const Fuju.Platform.DragEffects All = Fuju.Platform.DragEffects.Copy | Fuju.Platform.DragEffects.Move | Fuju.Platform.DragEffects.Link;

    public static Fuju.Platform.DragEffects DragEnter(this TestWindow window, Fuju.Platform.IPlatformDragData data, float x, float y,
        Fuju.Platform.DragEffects allowed = All, Fuju.KeyModifiers modifiers = Fuju.KeyModifiers.None) =>
        window.DragEnter(data, new Point(x, y), allowed, modifiers);

    public static Fuju.Platform.DragEffects DragOver(this TestWindow window, float x, float y,
        Fuju.Platform.DragEffects allowed = All, Fuju.KeyModifiers modifiers = Fuju.KeyModifiers.None) =>
        window.DragOver(new Point(x, y), allowed, modifiers);

    public static Fuju.Platform.DragEffects DropAt(this TestWindow window, float x, float y,
        Fuju.Platform.DragEffects allowed = All, Fuju.KeyModifiers modifiers = Fuju.KeyModifiers.None) =>
        window.DropAt(new Point(x, y), allowed, modifiers);

    extension(TestPlatform platform)
    {
        /// <summary>The fake image decoder Harness gives the platform, unless a test set another.</summary>
        public FakeImageDecoder? FakeDecoder => platform.ImageDecoder as FakeImageDecoder;
    }
}
