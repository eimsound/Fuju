namespace Fuju.Tests.Desktop;

/// <summary>Files and folders at local paths: reading, replacing, listing, creating, and keeping them across runs.</summary>
[TestClass]
public sealed class StorageItemTests
{
    private string _root = null!;

    [TestInitialize]
    public void CreateFolder()
    {
        _root = Path.Combine(Path.GetTempPath(), "fuju-storage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_root, recursive: true);

    [TestMethod]
    public async Task AFileIsReadAndItsContentReplaced()
    {
        string path = Path.Combine(_root, "notes.txt");
        await File.WriteAllTextAsync(path, "a longer first content");
        FileItem file = FileItem.FromPath(path);
        Assert.AreEqual("notes.txt", file.Name);
        Assert.AreEqual(path, file.LocalPath);
        Assert.IsTrue(file.CanWrite);

        Assert.AreEqual("a longer first content", await file.ReadAllTextAsync());
        await file.WriteAllTextAsync("short");
        Assert.AreEqual("short", await File.ReadAllTextAsync(path), "Writing replaces the content.");
    }

    [TestMethod]
    public async Task AFolderListsItsItemsAndCreatesFiles()
    {
        Directory.CreateDirectory(Path.Combine(_root, "sub"));
        await File.WriteAllTextAsync(Path.Combine(_root, "a.txt"), "a");
        var folder = (FolderItem)StorageItem.FromPath(_root + Path.DirectorySeparatorChar);
        Assert.AreEqual(Path.GetFileName(_root), folder.Name, "A trailing separator is not part of the name.");

        FileItem created = await folder.CreateFileAsync("b.txt");
        await created.WriteAllTextAsync("b");
        Assert.AreEqual("b", await (await folder.CreateFileAsync("b.txt")).ReadAllTextAsync(), "An existing file is returned as it is.");

        var names = new List<string>();
        await foreach (StorageItem item in folder.GetItemsAsync())
            names.Add((item is FolderItem ? "folder " : "file ") + item.Name);
        names.Sort(StringComparer.Ordinal);
        CollectionAssert.AreEqual(new[] { "file a.txt", "file b.txt", "folder sub" }, names);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => folder.CreateFileAsync("../escape.txt"));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => folder.CreateFileAsync(".."));
    }

    [TestMethod]
    public async Task ARememberedItemIsRestoredWhileItExists()
    {
        string path = Path.Combine(_root, "with space é.txt");
        await File.WriteAllTextAsync(path, "x");
        string fileToken = FileItem.FromPath(path).Remember()!;
        string folderToken = FolderItem.FromPath(_root).Remember()!;

        StorageItem? file = await StorageItem.RestoreAsync(fileToken);
        Assert.IsInstanceOfType<FileItem>(file);
        Assert.AreEqual(path, file.LocalPath);
        Assert.IsInstanceOfType<FolderItem>(await StorageItem.RestoreAsync(folderToken));

        File.Delete(path);
        Assert.IsNull(await StorageItem.RestoreAsync(fileToken), "A file that has gone restores as nothing.");
        Assert.IsNull(await StorageItem.RestoreAsync("unknown:token"), "A token no platform knows restores as nothing.");
    }
}
