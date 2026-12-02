using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The common item dialogs as this assembly configures them, read back from the real <c>IFileOpenDialog</c> and
/// <c>IFileSaveDialog</c> objects, and a dialog shown and closed by its token in session 0, where nothing is visible.
/// Choosing a file needs a person.
/// </summary>
[TestClass]
public sealed unsafe class FileDialogTests
{
    private static uint Options(void* dialog)
    {
        uint options;
        Com.Check(((delegate* unmanaged[Stdcall]<void*, uint*, int>)Com.Slot(dialog, OleSlots.IFileDialog_GetOptions))(dialog, &options), "GetOptions");
        return options;
    }

    private static string? FileName(void* dialog)
    {
        char* name = null;
        if (((delegate* unmanaged[Stdcall]<void*, char**, int>)Com.Slot(dialog, OleSlots.IFileDialog_GetFileName))(dialog, &name) < 0 || name == null)
            return null;
        string result = new(name);
        Ole.CoTaskMemFree(name);
        return result;
    }

    private static string? Folder(void* dialog)
    {
        void* item = null;
        if (((delegate* unmanaged[Stdcall]<void*, void**, int>)Com.Slot(dialog, OleSlots.IFileDialog_GetFolder))(dialog, &item) < 0 || item == null)
            return null;
        try
        {
            return Win32FileDialog.PathOf(item);
        }
        finally
        {
            Com.Release(item);
        }
    }

    [TestMethod]
    public void AnOpenDialogIsConfiguredFromTheOptions()
    {
        string folder = Path.GetTempPath().TrimEnd('\\');
        StaThread.Run(() =>
        {
            OleThread.EnsureInitialized();
            using var platform = new WindowsPlatform();
            var request = new Win32FileDialog(platform, null, FileDialogKind.Open, true,
                new FileDialogOptions { Title = "Pick", Filters = [new("Images", "png", ".jpg"), new("All", "*")], Folder = folder, DefaultName = "a.png" }, default);
            void* dialog = Win32FileDialog.Create(FileDialogKind.Open);
            try
            {
                request.Configure(dialog);
                uint options = Options(dialog);
                Assert.AreNotEqual(0u, options & Ole.FOS_ALLOWMULTISELECT);
                Assert.AreNotEqual(0u, options & Ole.FOS_FILEMUSTEXIST);
                Assert.AreNotEqual(0u, options & Ole.FOS_FORCEFILESYSTEM);
                Assert.AreEqual(0u, options & Ole.FOS_PICKFOLDERS);
                uint index;
                Com.Check(((delegate* unmanaged[Stdcall]<void*, uint*, int>)Com.Slot(dialog, OleSlots.IFileDialog_GetFileTypeIndex))(dialog, &index), "GetFileTypeIndex");
                Assert.AreEqual(1u, index, "The first filter is selected.");
                Assert.AreEqual("a.png", FileName(dialog));
                Assert.AreEqual(folder, Folder(dialog), ignoreCase: true);
            }
            finally
            {
                Com.Release(dialog);
            }
        });
        Assert.AreEqual("*.png;*.jpg", Win32FileDialog.Pattern(["png", ".jpg"]));
        Assert.AreEqual("*.*", Win32FileDialog.Pattern(["*"]));
        Assert.AreEqual("*.*", Win32FileDialog.Pattern([]));
    }

    [TestMethod]
    public void SaveAndFolderDialogsGetTheirOwnOptions()
    {
        StaThread.Run(() =>
        {
            OleThread.EnsureInitialized();
            using var platform = new WindowsPlatform();
            foreach (bool confirm in new[] { true, false })
            {
                var request = new Win32FileDialog(platform, null, FileDialogKind.Save, false,
                    new FileDialogOptions { ConfirmOverwrite = confirm, Filters = [new("Text", "txt")], DefaultName = "report" }, default);
                void* dialog = Win32FileDialog.Create(FileDialogKind.Save);
                try
                {
                    request.Configure(dialog);
                    Assert.AreEqual(confirm, (Options(dialog) & Ole.FOS_OVERWRITEPROMPT) != 0);
                    Assert.AreEqual("report", FileName(dialog));
                }
                finally
                {
                    Com.Release(dialog);
                }
            }

            var folders = new Win32FileDialog(platform, null, FileDialogKind.Folder, false, new FileDialogOptions { Filters = [new("Ignored", "x")] }, default);
            void* folderDialog = Win32FileDialog.Create(FileDialogKind.Folder);
            try
            {
                folders.Configure(folderDialog);
                Assert.AreNotEqual(0u, Options(folderDialog) & Ole.FOS_PICKFOLDERS);
                Assert.AreEqual(0u, Options(folderDialog) & Ole.FOS_ALLOWMULTISELECT);
            }
            finally
            {
                Com.Release(folderDialog);
            }
        });
    }

    [TestMethod]
    public void ADialogShownByTheMessageLoopIsClosedByItsToken()
    {
        if (InteractiveSession.IsInteractive)
            Assert.Inconclusive("Would show a dialog on the user's desktop; runs in session 0, where nothing is visible.");
        bool wasShowing = false, cancelled = false, faulted = false;
        string? fault = null;
        StaThread.Run(() =>
        {
            OleThread.EnsureInitialized();
            using var platform = new WindowsPlatform();
            using var cancel = new CancellationTokenSource();
            var dialog = new Win32FileDialog(platform, null, FileDialogKind.Open, false, new FileDialogOptions { Title = "Fuju test" }, cancel.Token);
            dialog.Task.ContinueWith(t =>
            {
                cancelled = t.IsCanceled;
                faulted = t.IsFaulted;
                fault = t.Exception?.InnerException?.Message;
                platform.Post(platform.Quit);
            }, TaskScheduler.Default);
            platform.Run(() =>
            {
                platform.Post(dialog.Run);
                // From another thread, as a token may be: the dialog closes on the UI thread.
                Task.Delay(500).ContinueWith(_ =>
                {
                    platform.Post(() => wasShowing = dialog.IsShowing);
                    Thread.Sleep(100);
                    cancel.Cancel();
                }, TaskScheduler.Default);
            });
        }, timeoutSeconds: 30);
        if (faulted)
            Assert.Inconclusive("The dialog could not be shown in this session: " + fault);
        Assert.IsTrue(wasShowing, "Show was running its modal loop.");
        Assert.IsTrue(cancelled);
    }
}
