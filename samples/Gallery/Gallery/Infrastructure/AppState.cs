namespace Gallery;

/// <summary>
/// The state the whole gallery shares: the settings and where navigation is. One per run of the application (and one
/// per test).
/// </summary>
/// <remarks>
/// The shell provides it to everything below with <c>.Provide(AppState.Key, state)</c>; pages read it with
/// <see cref="Get"/> where they are built, so nothing reaches it through a static.
/// </remarks>
public sealed partial class AppState : Observable
{
    /// <summary>Creates the state, opening the page the settings remember.</summary>
    public AppState()
    {
        Settings = new Settings();
        Search = "";
        CurrentPage = PageRegistry.Find(Settings.LastPage) is { } page ? page.Id : "home";
    }

    /// <summary>What the shell hands down its subtree: the state of the gallery it shows.</summary>
    public static readonly ContextKey<AppState?> Key = new(null);

    /// <summary>The state provided above the code that runs now (a page's <c>Build</c>, its bindings, its items).</summary>
    /// <exception cref="InvalidOperationException">Nothing above provides one: the code is not inside the shell.</exception>
    public static AppState Get() =>
        Key.Get() ?? throw new InvalidOperationException("No AppState is provided above this code; the gallery shell provides it.");

    /// <summary>The settings.</summary>
    public Settings Settings { get; }

    /// <summary>The identifier of the page shown.</summary>
    [State] public partial string CurrentPage { get; private set; }

    /// <summary>The test identifier of the place on the page to show, or <see langword="null"/>.</summary>
    [State] public partial string? Anchor { get; set; }

    /// <summary>What is typed in the search box.</summary>
    [State] public partial string Search { get; set; }

    /// <summary>The pages visited before the current one, for the back button.</summary>
    public Stack<string> History { get; } = new();

    /// <summary>Whether there is a page to go back to.</summary>
    [State] public partial bool CanGoBack { get; private set; }

    /// <summary>Shows a page, optionally at the example with a test identifier.</summary>
    public void Navigate(string id, string? anchor = null)
    {
        if (PageRegistry.Find(id) is null)
            throw new ArgumentException("No page '" + id + "'.", nameof(id));
        Anchor = anchor;
        if (id == CurrentPage)
            return;
        History.Push(CurrentPage);
        CanGoBack = true;
        CurrentPage = id;
        Settings.LastPage = id;
    }

    /// <summary>Goes back to the previous page.</summary>
    public void GoBack()
    {
        if (History.Count == 0)
            return;
        Anchor = null;
        CurrentPage = History.Pop();
        CanGoBack = History.Count > 0;
        Settings.LastPage = CurrentPage;
    }
}
