using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// <see cref="MacAppearance"/> reading and observer registration on the main thread.
/// </summary>
[TestClass]
public sealed class AppearanceTests
{
    [TestMethod]
    public void ReadReturnsValidAppearanceInvariantsAndPlatformMatches()
    {
        SystemAppearance direct = default;
        SystemAppearance viaPlatform = default;
        nint observerClass = 0;

        MainThread.Invoke(() =>
        {
            direct = MacAppearance.Read();
            observerClass = MacAppearance.ObserverClass;
            using var platform = new ApplePlatform();
            viaPlatform = platform.Appearance;
        }, TimeSpan.FromSeconds(30));

        Assert.AreEqual(direct, viaPlatform);
        Assert.AreNotEqual((nint)0, observerClass);
        Assert.AreEqual(0f, direct.TextScale);
        Assert.IsNull(direct.HighContrastColors);
        Assert.IsTrue(direct.ScrollBars is ScrollBarMode.AutoHide or ScrollBarMode.AlwaysBeside);
        if (direct.AccentColor is { } accent)
        {
            Assert.IsTrue(accent.R is >= 0f and <= 1f && accent.G is >= 0f and <= 1f && accent.B is >= 0f and <= 1f);
            Assert.AreEqual(1f, accent.A, 1e-4f);
        }
    }

    [TestMethod]
    public void ObserveAndOptionsChangedWireAndTearDownSafely()
    {
        MainThread.Invoke(() =>
        {
            Action? previous = MacAppearance.OptionsChanged;
            int optionChanges = 0;
            MacAppearance.OptionsChanged = () => optionChanges++;
            try
            {
                using var platform = new ApplePlatform();
                platform.ObserveAppearance(() => { });
                platform.ObserveAppearance(null);
                Assert.AreEqual(0, optionChanges);
            }
            finally
            {
                MacAppearance.OptionsChanged = previous;
            }
        }, TimeSpan.FromSeconds(30));
    }
}
