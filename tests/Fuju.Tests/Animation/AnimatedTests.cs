using Fuju.Animation;

namespace Fuju.Tests.Animation;

/// <summary><see cref="Animated{T}"/> on a clock advanced by hand.</summary>
[TestClass]
public sealed class AnimatedTests
{
    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    [TestMethod]
    public void ALinearTweenHasExactValuesAtEachFrame()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        Task<bool> done = value.AnimateTo(100, Motion.Milliseconds(100));
        Assert.IsTrue(clock.IsRunning);

        clock.Advance(Ms(1000)); // The first frame starts it: it shows the starting value.
        Assert.AreEqual(0f, value.Value);
        clock.Advance(Ms(1025));
        Assert.AreEqual(25f, value.Value, 1e-4f);
        clock.Advance(Ms(1050));
        Assert.AreEqual(50f, value.Value, 1e-4f);
        Assert.IsFalse(done.IsCompleted);
        clock.Advance(Ms(1100));
        Assert.AreEqual(100f, value.Value, "it ends exactly on its target");
        Assert.IsTrue(done.IsCompleted);
        Assert.IsTrue(done.Result, "it reached its target");
        Assert.IsFalse(clock.IsRunning, "nothing runs at rest");
    }

    [TestMethod]
    public void DirectionRelativeInsetsInterpolatePerSide()
    {
        var clock = new AnimationClock();
        Animated<Insets> padding = Animated.Create(new Insets(0), clock);
        padding.AnimateTo(new Insets(Start: 8, Top: 4, End: 0, Bottom: 2), Motion.Milliseconds(100));
        clock.Advance(Ms(0));
        clock.Advance(Ms(50));
        Assert.AreEqual(new Insets(4, 2, 0, 1), padding.Value);
    }

    [TestMethod]
    public void AnEasedTweenFollowsItsCurve()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        value.AnimateTo(1, Motion.Milliseconds(100, Easing.FastOutSlowIn));
        clock.Advance(Ms(0));
        clock.Advance(Ms(50));
        Assert.AreEqual(Easing.FastOutSlowIn.Evaluate(0.5f), value.Value, 1e-6f);
        Assert.IsGreaterThan(0.8f, value.Value, "fast out: most of the way at half time");
    }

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
    public void StoppingSnappingAndCancellingCompleteWithFalse()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        Task<bool> stopped = value.AnimateTo(10, Motion.Milliseconds(100));
        clock.Advance(Ms(0));
        clock.Advance(Ms(50));
        value.Stop();
        Assert.IsFalse(stopped.Result);
        Assert.AreEqual(5f, value.Value, 1e-4f, "it stays where it was");
        Assert.IsFalse(clock.IsRunning);

        Task<bool> snapped = value.AnimateTo(10, Motion.Milliseconds(100));
        value.SnapTo(3);
        Assert.IsFalse(snapped.Result);
        Assert.AreEqual(3f, value.Value);

        using var cancellation = new CancellationTokenSource();
        Task<bool> cancelled = value.AnimateTo(10, Motion.Milliseconds(100), cancellation.Token);
        clock.Advance(Ms(200));
        cancellation.Cancel();
        Assert.IsFalse(cancelled.Result);
        Assert.IsFalse(clock.IsRunning);
    }

    [TestMethod]
    public void ReducedMotionJumpsToTheEndAtTheNextFrame()
    {
        var clock = new AnimationClock { ReducesMotion = true };
        Animated<float> value = Animated.Create(0f, clock);
        Task<bool> done = value.AnimateTo(100, Motion.Milliseconds(500));
        clock.Advance(Ms(16));
        Assert.AreEqual(100f, value.Value);
        Assert.IsTrue(done.Result);

        Task<bool> spring = value.AnimateTo(0, Spring.Default);
        clock.Advance(Ms(32));
        Assert.AreEqual(0f, value.Value);
        Assert.IsTrue(spring.Result);
    }

    [TestMethod]
    public void ASpringSettlesOnItsTargetAndKeepsItsVelocityWhenRetargeted()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        Task<bool> first = value.AnimateTo(100, new Spring(400, 1));
        double t = 0;
        clock.Advance(Ms(t));
        float previous = 0;
        for (int i = 0; i < 6; i++)
        {
            t += 16;
            clock.Advance(Ms(t));
            Assert.IsGreaterThan(previous, value.Value, "moving towards the target");
            previous = value.Value;
        }

        // Critically damped from rest: x(t) = 100 - 100 (1 + w t) e^(-w t), w = 20.
        double w = 20, s = 0.096;
        Assert.AreEqual(100 - 100 * (1 + w * s) * Math.Exp(-w * s), value.Value, 1e-3);

        // A new target behind it: the value carries on forwards for a moment before turning, without a jump.
        float at = value.Value;
        value.AnimateTo(0, new Spring(400, 1));
        t += 16;
        clock.Advance(Ms(t));
        Assert.AreEqual(at, value.Value, 1e-4f, "it starts where it was");
        t += 4;
        clock.Advance(Ms(t));
        Assert.IsGreaterThan(at, value.Value, "the velocity it had carries it on");
        Assert.IsFalse(first.Result);

        while (clock.IsRunning)
        {
            t += 16;
            clock.Advance(Ms(t));
            Assert.IsLessThan(10_000, t, "the spring settles");
        }

        Assert.AreEqual(0f, value.Value);
    }

    [TestMethod]
    public void KeyframesPassThroughEachValueOnItsOwnCurve()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        var frames = new Keyframes<float>(Ms(100)).At(0.5f, 10).At(1, 30);
        Task<bool> done = value.Play(frames);
        clock.Advance(Ms(0));
        clock.Advance(Ms(25));
        Assert.AreEqual(5f, value.Value, 1e-4f);
        clock.Advance(Ms(50));
        Assert.AreEqual(10f, value.Value, 1e-4f);
        clock.Advance(Ms(75));
        Assert.AreEqual(20f, value.Value, 1e-4f);
        clock.Advance(Ms(100));
        Assert.AreEqual(30f, value.Value);
        Assert.IsTrue(done.Result);
    }

    [TestMethod]
    public void RepeatedKeyframesLoopFromTheirLastValueUntilStopped()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(5f, clock);
        var frames = new Keyframes<float>(Ms(100)).At(0.5f, 50).At(1, 0);
        Task<bool> loop = value.Repeat(frames);
        clock.Advance(Ms(0));
        clock.Advance(Ms(25));
        Assert.AreEqual(27.5f, value.Value, 1e-4f, "the first cycle starts from the current value");
        clock.Advance(Ms(125));
        Assert.AreEqual(25f, value.Value, 1e-4f, "later cycles start from the last keyframe");
        clock.Advance(Ms(1050));
        Assert.AreEqual(50f, value.Value, 1e-3f, "cycles are counted from the start");
        Assert.IsTrue(clock.IsRunning);

        value.Stop();
        Assert.IsFalse(loop.Result);
        Assert.AreEqual(50f, value.Value, 1e-3f);

        clock.ReducesMotion = true;
        Task<bool> reduced = value.Repeat(frames);
        clock.Advance(Ms(1066));
        Assert.AreEqual(0f, value.Value, "under reduced motion it ends on the last keyframe");
        Assert.IsTrue(reduced.Result);
        Assert.IsFalse(clock.IsRunning);
    }

    [TestMethod]
    public void ColoursInterpolateInPremultipliedSrgb()
    {
        var clock = new AnimationClock();
        Animated<Color> value = Animated.Create(new Color(1, 1, 1, 0), clock); // Transparent white.
        value.AnimateTo(new Color(1, 0, 0, 1), Motion.Milliseconds(100));
        clock.Advance(Ms(0));
        clock.Advance(Ms(50));

        // Premultiplied: (1, 1, 1, 0) is (0, 0, 0, 0); halfway to (1, 0, 0, 1) is (0.5, 0, 0, 0.5), which is red at half alpha.
        StyleTestColors.AssertClose(new Color(1, 0, 0, 0.5f), value.Value);

        value.SnapTo(Color.Rgb(0, 0, 0));
        value.AnimateTo(Color.Rgb(255, 255, 255), Motion.Milliseconds(100));
        clock.Advance(Ms(200));
        clock.Advance(Ms(250));
        StyleTestColors.AssertClose(new Color(0.5f, 0.5f, 0.5f, 1), value.Value, "the midpoint of the sRGB encoding, not of linear light");
    }

    [TestMethod]
    public void AnAnimationFrameAllocatesNothing()
    {
        var clock = new AnimationClock();
        Animated<Color> color = Animated.Create(Color.Black, clock);
        Animated<float> number = Animated.Create(0f, clock);
        color.AnimateTo(Color.White, Motion.Milliseconds(100_000));
        number.AnimateTo(1, Spring.Default);
        clock.Advance(Ms(0));
        clock.Advance(Ms(1));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 2; i < 102; i++)
            clock.Advance(Ms(i));
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [TestMethod]
    public void EasingCurvesMatchAnIndependentSolution()
    {
        // Solve x(t) = 0.3 by bisection on the same Bézier, independently of Easing's own solver.
        static double B(double t, double p1, double p2) => 3 * (1 - t) * (1 - t) * t * p1 + 3 * (1 - t) * t * t * p2 + t * t * t;
        foreach ((Easing easing, double x1, double y1, double x2, double y2) in new[]
        {
            (Easing.FastOutSlowIn, 0.0, 0.0, 0.0, 1.0),
            (Easing.SlowOutFastIn, 1.0, 0.0, 1.0, 1.0),
            (Easing.PointToPoint, 0.55, 0.55, 0.0, 1.0),
        })
        {
            foreach (double x in new[] { 0.1, 0.3, 0.5, 0.9 })
            {
                double lo = 0, hi = 1;
                for (int i = 0; i < 60; i++)
                {
                    double mid = (lo + hi) / 2;
                    if (B(mid, x1, x2) < x)
                        lo = mid;
                    else
                        hi = mid;
                }

                Assert.AreEqual(B((lo + hi) / 2, y1, y2), easing.Evaluate((float)x), 1e-4);
            }
        }

        Assert.AreEqual(0.3f, Easing.Linear.Evaluate(0.3f));
        Assert.AreEqual(0f, Easing.FastOutSlowIn.Evaluate(-1));
        Assert.AreEqual(1f, Easing.FastOutSlowIn.Evaluate(2));
    }

    [TestMethod]
    public void UnderdampedAndOverdampedSpringsEvaluateAccuratelyAndClockMaintainsSlotsAcrossReentrantEdits()
    {
        // Underdamped spring (zeta < 1): overshoots target 100 before settling.
        Spring bouncy = Spring.Bouncy; // Stiffness=380, DampingRatio=0.6
        float w0 = MathF.Sqrt(bouncy.Stiffness);
        float zeta = bouncy.DampingRatio;
        float wd = w0 * MathF.Sqrt(1f - zeta * zeta);
        float tPeak = MathF.PI / wd; // Half-period of first overshoot peak.
        bouncy.Evaluate(-100f, 0f, tPeak, out float xUnder, out float vUnder);
        Assert.IsGreaterThan(0f, xUnder, "underdamped spring overshoots past target (x > 0 for x0 = -100)");
        float expectedUnder = -100f * MathF.Exp(-zeta * w0 * tPeak) * (MathF.Cos(wd * tPeak) + zeta / MathF.Sqrt(1f - zeta * zeta) * MathF.Sin(wd * tPeak));
        Assert.AreEqual(expectedUnder, xUnder, 1e-4f);
        Assert.AreEqual(0f, vUnder, 0.5f, "velocity crosses zero near overshoot peak");

        // Overdamped spring (zeta > 1): creeps monotonically without overshoot.
        var overdamped = new Spring(400f, 1.5f);
        float prev = 0f;
        for (int step = 1; step <= 20; step++)
        {
            float ts = step * 0.03f;
            overdamped.Evaluate(-100f, 0f, ts, out float xOver, out _);
            float pos = 100f + xOver;
            Assert.IsLessThanOrEqualTo(100f + 1e-4f, pos, "overdamped spring never overshoots target");
            Assert.IsGreaterThan(prev, pos, "overdamped spring increases monotonically");
            prev = pos;
        }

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

internal static class StyleTestColors
{
    public static void AssertClose(Color expected, Color actual, string message = "") =>
        Fuju.Tests.Styling.StyleTestSupport.AssertColor(expected, actual, message, 1e-3f);
}
