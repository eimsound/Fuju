using Fuju.Theming;
using static Fuju.UI;

namespace Gallery;

/// <summary>The building blocks of a page: examples beside their code, section headings, notes.</summary>
public static class Examples
{
    /// <summary>When set by tests, <see cref="Delay"/> and <see cref="Pause"/> return right away instead of sleeping.</summary>
    public static bool InstantDelays { get; set; }

    /// <summary>Waits <paramref name="milliseconds"/>, or returns immediately when <see cref="InstantDelays"/> is set.</summary>
    public static Task Delay(int milliseconds, CancellationToken cancellationToken = default) =>
        Task.Delay(InstantDelays ? Math.Min(milliseconds, 1) : milliseconds, cancellationToken);

    /// <summary>Sleeps the current thread for <paramref name="milliseconds"/>, or skips sleeping when <see cref="InstantDelays"/> is set.</summary>
    public static void Pause(int milliseconds)
    {
        if (!InstantDelays && milliseconds > 0)
            Thread.Sleep(milliseconds);
    }

    /// <summary>
    /// An example and the code that produces it: <typeparamref name="T"/> runs in the upper area, its source (generated
    /// from the class itself) shows below. The card's test identifier is <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The card's test identifier, unique on its page.</param>
    /// <param name="title">The heading above the card.</param>
    /// <param name="note">A sentence under the heading, or <see langword="null"/>.</param>
    public static Node Example<T>(string id, string title, string? note = null)
        where T : Node, IExample, new()
    {
        return Column(
            Text(title).TextStyle(FluentTextStyles.BodyStrong).Heading(3),
            note is null ? Spacer().Height(0) : Text(note).Wrap().Color(FluentColors.TextFillColorSecondary),
            Column(
                new T().AlignSelf(Align.Stretch).Padding(16).Background(GalleryTokens.ExampleBackground),
                ExampleCode.Of(id, T.SourceCode, AppState.Key.Get()?.Settings.ShowsSource ?? true))
            .Border(1, GalleryTokens.PageBorder)
            .CornerRadius(FluentMetrics.OverlayCornerRadius)
            .Clip())
        .Gap(8)
        .TestId(id);
    }

    /// <summary>A heading between groups of examples.</summary>
    public static TextNode Section(string title) => Text(title).TextStyle(FluentTextStyles.Subtitle).Heading(2).Padding(0, 12, 0, 0);

    /// <summary>A paragraph of explanation.</summary>
    public static TextNode Note(string text) => Text(text).Wrap().Color(FluentColors.TextFillColorSecondary);

    /// <summary>
    /// A note for a page or example that is about one system's feature: says which system it is for and what the others
    /// do instead. Shown on every system, emphasised on the others.
    /// </summary>
    public static Node SystemNote(string system, bool applies, string text) =>
        InfoBar(applies ? InfoBarSeverity.Informational : InfoBarSeverity.Warning,
            applies ? system + " feature" : "Not on this system",
            text);

    /// <summary>The name of the system the gallery runs on.</summary>
    public static string SystemName => OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsLinux() ? "Linux"
        : OperatingSystem.IsIOS() ? "iOS" : OperatingSystem.IsAndroid() ? "Android" : "this system";

    /// <summary>Whether the gallery runs on a phone or tablet system.</summary>
    public static bool IsMobile => OperatingSystem.IsIOS() || OperatingSystem.IsAndroid();

    /// <summary>
    /// The note on a page whose examples open second windows: emphasised where this window's system opens none
    /// (<see cref="WindowHost.CanOpenWindows"/>).
    /// </summary>
    public static Node SecondWindowsNote() =>
        SystemNote("Desktop, iPad and multi-window Android", WindowHost.Current?.CanOpenWindows ?? !IsMobile,
            "Second windows open on macOS, Windows and Linux; on an iPad, each in a window scene of its own; and on Android where the system shows applications side by side (a tablet, a foldable, split screen), each in a task of its own beside this one. On an iPhone, and on an Android phone showing one application, an application has one window, so the examples here that open one open nothing.");
}
