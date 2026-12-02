using Fuju.Animation;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Animation;

/// <summary>Which clock an <see cref="Animated{T}"/> takes when it is created before its component has a window.</summary>
[TestClass]
public sealed class AnimatedClockTests
{
    private sealed class Drawer : Component
    {
        // Created with the component, before it has a window: no clock yet.
        public readonly Animated<float> Width = Animated.Create(0f);

        protected override Node Build() => Text("drawer").Width(() => Width.Value);
    }

    [TestMethod]
    public void AValueCreatedInAFieldInitializerTakesTheClockOfItsFirstBinding()
    {
        var drawer = new Drawer();
        Assert.IsNull(drawer.Width.Clock);
        using var h = Harness.Open(() => drawer);
        Assert.AreSame(h.Host.Clock, drawer.Width.Clock);

        // Started outside any scope (a synchronous click handler), it still animates instead of jumping.
        _ = drawer.Width.AnimateTo(240, Motion.Milliseconds(200));
        Assert.IsTrue(drawer.Width.IsRunning);
        Assert.AreEqual(0f, drawer.Width.Value);
    }

    [TestMethod]
    public void AValueNoWindowHasReadJumps()
    {
        Animated<float> loose = Animated.Create(0f);
        _ = loose.AnimateTo(10, Motion.Milliseconds(200));
        Assert.AreEqual(10f, loose.Value);
        Assert.IsNull(loose.Clock);
    }
}
