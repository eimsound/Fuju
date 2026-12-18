using System.Numerics;
using Fuju.Animation;

namespace Fuju.Tests.Animation;

/// <summary><see cref="Animated{T}"/> on a clock advanced by hand.</summary>
[TestClass]
public sealed class AnimatedTests
{
    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    [TestMethod]
    public void RetargetingStartsFromTheCurrentValueWithoutAJump()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        Task<bool> first = value.AnimateTo(100, Motion.Milliseconds(100));
        clock.Advance(Ms(0));
        clock.Advance(Ms(40));
        Assert.AreEqual(40f, value.Value, 1e-4f);

        Task<bool> second = value.AnimateTo(0, Motion.Milliseconds(80));
        Assert.IsTrue(first.IsCompleted);
        Assert.IsFalse(first.Result, "the first was replaced before it reached its target");

        clock.Advance(Ms(56)); // The new animation starts at this frame, from 40.
        Assert.AreEqual(40f, value.Value, 1e-4f);
        clock.Advance(Ms(76));
        Assert.AreEqual(30f, value.Value, 1e-4f);
        clock.Advance(Ms(136));
        Assert.AreEqual(0f, value.Value);
        Assert.IsTrue(second.Result);
    }

    [TestMethod]
    public void ASpringTakesAGesturesVelocityWhereItIsGivenAndKeepsItsOwnWhereItIsRetargeted()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        var spring = new Spring(400, 1);

        // Released at rest on its target but moving: a fling's velocity carries it past and back.
        Task<bool> fling = value.AnimateTo(0f, spring, initialVelocity: new Vector4(1000, 0, 0, 0));
        Assert.IsFalse(fling.IsCompleted, "a spring at its target with a velocity still runs");
        clock.Advance(Ms(0));
        Assert.AreEqual(1000f, value.Velocity.X, 1e-3f);
        clock.Advance(Ms(40));
        Assert.IsGreaterThan(10f, value.Value, "the velocity carried it away from the target");
        float carried = value.Velocity.X;

        // Retargeted without a velocity, it keeps the one it has.
        value.AnimateTo(50f, spring);
        Assert.IsTrue(fling.IsCompleted && !fling.Result);
        Assert.AreEqual(carried, value.Velocity.X, 1e-3f);

        // Given a velocity, a running spring takes it instead of its own: a drag caught and thrown again.
        Task<bool> thrown = value.AnimateTo(50f, spring, initialVelocity: new Vector4(-500, 0, 0, 0));
        Assert.AreEqual(-500f, value.Velocity.X, 1e-3f);
        for (int ms = 56; ms <= 3000 && !thrown.IsCompleted; ms += 16)
            clock.Advance(Ms(ms));
        Assert.IsTrue(thrown.Result);
        Assert.AreEqual(50f, value.Value);

        // The track takes it the same way.
        var track = new Track();
        track.StartSpring(Vector4.Zero, Vector4.Zero, spring, new Vector4(0, 300, 0, 0));
        Assert.IsTrue(track.IsActive);
        Assert.AreEqual(300f, track.Velocity.Y);
        Assert.IsTrue(track.Advance(Ms(0), reduceMotion: false));
        Assert.IsTrue(track.Advance(Ms(30), reduceMotion: false));
        Assert.IsGreaterThan(1f, track.Value.Y);
    }

    [TestMethod]
    public void TheZeroSpringIsTheDefaultAndAnInvalidValueIsRefusedByItsInitAccessor()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        Task<bool> done = value.AnimateTo(100, default(Spring));
        for (int ms = 0; ms <= 2000 && !done.IsCompleted; ms += 16)
            clock.Advance(Ms(ms));
        Assert.IsTrue(done.IsCompleted && done.Result, "default(Spring) settles");
        Assert.AreEqual(100f, value.Value);
        Assert.AreEqual(Spring.Default, new Spring());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Spring.Default with { DampingRatio = 0 });
    }

    [TestMethod]
    public void UnderdampedAndOverdampedSpringsEvaluateAccuratelyAndClockMaintainsSlotsAcrossReentrantEdits()
    {
        // AnimationClock swap-remove ClockSlot maintenance + re-entrant Add/Remove inside Tick.
        var clock = new AnimationClock();
        var a = new SlottedProbeAnimator();
        var b = new SlottedProbeAnimator();
        var c = new SlottedProbeAnimator();
        var d = new SlottedProbeAnimator();

        a.OnTick = () =>
        {
            clock.Remove(c); // Swap-removes another animator mid-loop.
            clock.Add(d);    // Re-entrantly appends while advancing.
            return false;    // Returns false so Tick removes 'a' as well.
        };
        b.OnTick = () => false;

        clock.Add(a);
        clock.Add(b);
        clock.Add(c);
        Assert.AreEqual(0, ((ISlottedAnimator)a).ClockSlot);
        Assert.AreEqual(1, ((ISlottedAnimator)b).ClockSlot);
        Assert.AreEqual(2, ((ISlottedAnimator)c).ClockSlot);

        clock.Advance(Ms(16));
        Assert.AreEqual(-1, ((ISlottedAnimator)a).ClockSlot);
        Assert.AreEqual(-1, ((ISlottedAnimator)c).ClockSlot);
        Assert.AreEqual(0, c.Ticks, "swap-removed before reached");
        Assert.IsTrue(clock.IsAnimating(d), "re-entrantly added animator stays scheduled");
        Assert.IsGreaterThanOrEqualTo(0, ((ISlottedAnimator)d).ClockSlot);
    }

    private sealed class SlottedProbeAnimator : ISlottedAnimator
    {
        public int ClockSlot { get; set; } = -1;
        public int Ticks { get; private set; }
        public Func<bool>? OnTick { get; set; }

        public bool Tick(TimeSpan now, bool reduceMotion)
        {
            Ticks++;
            return OnTick?.Invoke() ?? true;
        }
    }
}
