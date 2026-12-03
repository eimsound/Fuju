using Fuju;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: open-files
public sealed class MarkdownApp : App
{
    public readonly Signal<string> Title = new("Untitled");
    public readonly Signal<string> Body = new("");

    protected override Window MainWindow() =>
        new("Markdown", () => Column(
            Text(() => Title.Value).TestId("title"),
            Text(() => Body.Value).TestId("body")));

    // The files the application was started with, and those the system gives it while it runs.
    protected override void OnOpenFiles(StorageItem[] items)
    {
        if (items[0] is FileItem file)
            _ = OpenAsync(file);
    }

    private async Task OpenAsync(FileItem file)
    {
        Title.Value = file.Name;
        Body.Value = await file.ReadAllTextAsync(); // Resumes in the main window's scope.
    }
}
// endsnippet: open-files
