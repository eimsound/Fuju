using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// The system's requests to open files with the application (<see cref="App.OnOpenFiles"/>), delivered through the test
/// platform as a platform delivers them: held until the application has started, then in the main window's scope.
/// </summary>
[TestClass]
public sealed class OpenFilesTests
{
    private sealed class DocumentApp : App
    {
        public readonly List<string> Calls = [];

        protected override Window MainWindow() => new("Main", () => Text("Main"));

        protected override void OnStarted() => Calls.Add("started");

        protected override void OnWindowReopened() => Calls.Add("reopened");

        protected override void OnOpenFiles(StorageItem[] items)
        {
            string names = string.Join(",", items.Select(item => item.Name));
            Calls.Add("open " + names + " in " + AppWindow.Current.Title + ", windows " + HasOpenWindows);
        }
    }

    [TestMethod]
    public void FilesGivenAtLaunchArriveOnceAfterOnStartedAndLaterOnesAtOnceInTheMainWindowsScope()
    {
        var platform = new TestPlatform();
        var app = new DocumentApp();
        platform.RequestOpenFromSystem(FileItem.FromPath(Path.Combine(Path.GetTempPath(), "a.md")), FolderItem.FromPath(Path.GetTempPath()));
        platform.Script = p =>
        {
            Assert.IsTrue(p.ObservesOpenRequests);
            Assert.HasCount(2, app.Calls, "the files the application started with arrived once");
            p.RequestOpenFromSystem(FileItem.FromPath(Path.Combine(Path.GetTempPath(), "b.md")));
            Assert.HasCount(1, p.Windows, "an open window is used as it is");
            p.Windows[0].RequestClose();
        };
        App.Run(app, platform);
        Assert.IsFalse(platform.ObservesOpenRequests, "stopped when the application ends");
        string temp = new DirectoryInfo(Path.GetTempPath()).Name;
        CollectionAssert.AreEqual(new[] { "started", "open a.md," + temp + " in Main, windows True", "open b.md in Main, windows True" }, app.Calls);
    }

    [TestMethod]
    public void FilesGivenWhileNoWindowIsOpenOpenTheMainWindowAgainFirst()
    {
        var platform = new TestPlatform { BehavesAsMacOS = true };
        var app = new DocumentApp();
        platform.Script = p =>
        {
            p.Windows[0].RequestClose();
            Assert.IsFalse(app.HasOpenWindows, "the application runs on without a window");
            p.RequestOpenFromSystem(FileItem.FromPath(Path.Combine(Path.GetTempPath(), "c.md")));
            Assert.HasCount(2, p.Windows);
            Assert.IsFalse(p.Windows[1].IsClosed, "the main window opened again from its description");
            Assert.AreEqual(1, p.Windows[1].Activations, "and came to the front");
            _ = app.Quit();
            p.DrainPosted();
        };
        App.Run(app, platform);
        CollectionAssert.AreEqual(new[] { "started", "reopened", "open c.md in Main, windows True" }, app.Calls);
    }
}
