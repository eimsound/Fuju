using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// <see cref="SystemPermission"/>: the platform's channel answers before the component's source, a request is asked once
/// at a time and completes on the UI thread, and the status follows the system's announcements and the application's
/// becoming active, each change told once.
/// </summary>
[TestClass]
public sealed class PermissionTests
{
    /// <summary>A source that must not be reached while the platform answers.</summary>
    private sealed class Unreachable : PermissionSource
    {
        public override PermissionStatus Query() => throw new InvalidOperationException("the source was asked");

        public override Task<PermissionStatus> RequestAsync() => throw new InvalidOperationException("the source was asked");

        public override Uri? SettingsUri => throw new InvalidOperationException("the source was asked");
    }

    [TestMethod]
    public void ARequestIsAskedOnceAndItsAnswerFromAnyThreadIsToldOnceWithTheReturnToTheApplication()
    {
        var camera = new SystemPermission("camera", new Unreachable());
        var seen = new List<PermissionStatus>();
        using var ui = UITest.Mount(() =>
        {
            Effect.Start(() => seen.Add(camera.Status));
            return Stack().Width(10).Height(10);
        });
        CollectionAssert.AreEqual(new[] { PermissionStatus.NotDetermined }, seen);

        Task<PermissionStatus> first = camera.RequestAsync();
        Task<PermissionStatus> second = camera.RequestAsync();
        ui.RunUntilIdle();
        Assert.AreSame(first, second, "a request while another is open is the open one");
        CollectionAssert.AreEqual(new[] { "camera" }, ui.Platform.PermissionRequests, "the user is asked once");

        // The system's question takes the focus from the window, and the answer comes with it back, on another thread.
        ui.WindowFocused = false;
        Task.Run(() => ui.Platform.AnswerPermissionRequest("camera", PermissionStatus.Granted)).Wait();
        ui.RunUntil(() => first.IsCompleted);
        Assert.AreEqual(PermissionStatus.Granted, camera.Status, "the status has the answer when the request completes");
        ui.WindowFocused = true;
        Assert.IsTrue(first.IsCompletedSuccessfully);
        Assert.AreEqual(PermissionStatus.Granted, first.Result);
        CollectionAssert.AreEqual(new[] { PermissionStatus.NotDetermined, PermissionStatus.Granted }, seen, "told once");

        // A change the system announces is told at once; one it does not is read when the application becomes active.
        ui.Platform.SetPermission("camera", PermissionStatus.Denied);
        ui.RunUntilIdle();
        Assert.AreEqual(PermissionStatus.Denied, seen[^1]);
        ui.Platform.SetPermission("camera", PermissionStatus.Granted, announced: false);
        ui.RunUntilIdle();
        Assert.AreEqual(PermissionStatus.Denied, seen[^1], "not announced: not known yet");
        ui.WindowFocused = false;
        ui.WindowFocused = true;
        Assert.AreEqual(PermissionStatus.Granted, seen[^1], "read again when the application became active");

        Assert.IsTrue(camera.CanOpenSettings);
        Assert.IsTrue(camera.OpenSettingsAsync().Result);
        CollectionAssert.AreEqual(new[] { "camera" }, ui.Platform.OpenedPermissionSettings);
    }

    [TestMethod]
    public void AQuestionAnEndedTestLeftOpenIsForgottenAndAnAnswerGivenOnTheTestThreadArrivesWhenIdle()
    {
        // Kept for the application's run, as a component keeps its permission: one test ends with its question open.
        var microphone = new SystemPermission("microphone", new Unreachable());
        Task<PermissionStatus> left;
        using (var ended = UITest.Mount(() => Stack().Width(10).Height(10)))
        {
            left = microphone.RequestAsync();
            ended.RunUntilIdle();
        }

        using var ui = UITest.Mount(() => Stack().Width(10).Height(10));
        Task<PermissionStatus> asked = microphone.RequestAsync();
        Assert.AreNotSame(left, asked, "the next test asks anew");
        Assert.IsTrue(left.IsCanceled, "the question of the test that ended is given up");
        CollectionAssert.AreEqual(new[] { "microphone" }, ui.Platform.PermissionRequests);

        ui.Platform.AnswerPermissionRequest("microphone", PermissionStatus.Denied);
        ui.RunUntilIdle();
        Assert.IsTrue(asked.IsCompletedSuccessfully, "an answer on the test thread arrives when the UI thread runs");
        Assert.AreEqual(PermissionStatus.Denied, asked.Result);
        Assert.AreEqual(PermissionStatus.Denied, microphone.Status);
    }

    /// <summary>A source a test scripts: its status, what a request answers, and how often it was asked.</summary>
    private sealed class Scripted(PermissionStatus status) : PermissionSource
    {
        public PermissionStatus Status { get; set; } = status;

        public PermissionStatus Answer { get; set; } = PermissionStatus.Granted;

        public int Requests { get; private set; }

        public Uri? Settings { get; set; }

        public override PermissionStatus Query() => Status;

        public override Task<PermissionStatus> RequestAsync()
        {
            Requests++;
            return Task.FromResult(Status = Answer);
        }

        public override Uri? SettingsUri => Settings;

        public void Change(PermissionStatus status)
        {
            Status = status;
            NotifyChanged();
        }
    }

    [TestMethod]
    public void AKindFujuKnowsIsAnsweredByThePlatformsOwnSourceWhereTheSystemHasNoChannelByName()
    {
        var system = new Scripted(PermissionStatus.NotDetermined);
        var own = new Scripted(PermissionStatus.Restricted) { Settings = new Uri("test-settings:sensor") };
        var sensor = new SystemPermission("sensor", own);
        var location = new List<PermissionStatus>();
        var sensors = new List<PermissionStatus>();
        // As macOS, iOS and Linux: no channel by name, each framework asks for its own.
        var options = new TestOptions { PermissionSources = new() { ["location"] = system } };
        using var ui = UITest.Mount(() =>
        {
            Effect.Start(() => location.Add(SystemPermission.Location.Status));
            Effect.Start(() => sensors.Add(sensor.Status));
            return Stack().Width(10).Height(10);
        }, options);
        CollectionAssert.AreEqual(new[] { PermissionStatus.NotDetermined }, location);

        Task<PermissionStatus> asked = SystemPermission.Location.RequestAsync();
        ui.RunUntilIdle();
        Assert.AreEqual(PermissionStatus.Granted, asked.Result);
        Assert.AreEqual(1, system.Requests);
        Assert.AreEqual(PermissionStatus.Granted, location[^1]);

        // The source hears of a change (the user's switch in the system's settings) and tells the permission.
        system.Change(PermissionStatus.Denied);
        ui.RunUntilIdle();
        Assert.AreEqual(PermissionStatus.Denied, location[^1]);

        // A kind the platform has no source for is one the system asks nothing for.
        Assert.AreEqual(PermissionStatus.Granted, SystemPermission.Microphone.Status);

        // A component's own source answers for its permission, and its changes are followed the same way.
        Assert.AreEqual(PermissionStatus.Restricted, sensors[^1]);
        own.Change(PermissionStatus.Granted);
        ui.RunUntilIdle();
        Assert.AreEqual(PermissionStatus.Granted, sensors[^1]);
        Assert.IsFalse(SystemPermission.Microphone.CanOpenSettings, "no source, no page");
    }

    [TestMethod]
    public void ATestPlatformAnswersForTheKindsFujuKnowsByTheirNames()
    {
        using var ui = UITest.Mount(() => Stack().Width(10).Height(10));
        ui.Platform.AnswerPermissionRequests("camera", PermissionStatus.Granted);
        Assert.AreEqual(PermissionStatus.NotDetermined, SystemPermission.Camera.Status);
        Task<PermissionStatus> asked = SystemPermission.Camera.RequestAsync();
        ui.RunUntilIdle();
        Assert.AreEqual(PermissionStatus.Granted, asked.Result);
        CollectionAssert.AreEqual(new[] { "camera" }, ui.Platform.PermissionRequests);
    }
}
