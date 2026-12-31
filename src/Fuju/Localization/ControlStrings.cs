namespace Fuju;

/// <summary>
/// Built-in strings displayed or reported to assistive technologies by Fuju's controls. Replace
/// <see cref="Current"/> with an instance that overrides the properties you want to localise; any omitted properties
/// fall back to their English defaults. Reading <see cref="Current"/> inside a reactive binding or semantic describer
/// updates live when the table is replaced.
/// </summary>
public sealed class ControlStrings
{
    private static readonly Signal<ControlStrings?> s_current = new(null);
    private readonly ControlText.Snapshot _text;
    private readonly bool _localized;

    /// <summary>Creates a custom table. Properties not set in its initializer use their English values.</summary>
    public ControlStrings()
    {
    }

    internal ControlStrings(UiLocale locale)
    {
        _text = ControlText.For(locale);
        _localized = true;
    }

    /// <summary>The label after the page selector, including the total number of pages.</summary>
    public string PageCount(int count) => _localized ? _text.PageCount(count) : $"{Of} {count}";

    /// <summary>
    /// What a screen reader says after an item's name once the user moved it among its siblings, a table's column or a
    /// list's item (<c>"Moved to position 2 of 5"</c>): given the position, from 1, and how many there are.
    /// </summary>
    public Func<int, int, string> MovedToPosition
    {
        get => field ?? (_localized ? _text.MovedToPosition : static (position, count) => $"Moved to position {position} of {count}");
        init;
    }

    /// <summary>The default English strings.</summary>
    public static ControlStrings English => s_english;
    private static readonly ControlStrings s_english = new();

    /// <summary>
    /// The active strings table. Setting it replaces the built-in control strings for open and future windows without
    /// rebuilding trees.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public static ControlStrings Current
    {
        get => s_current.Value ?? UiLocale.Current.Controls;
        set => s_current.Value = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Resumes following the language of each subtree after a custom table was set.</summary>
    public static void UseLocale() => s_current.Value = null;

    /// <summary>The control strings for these preferences, using the application's languages and overrides.</summary>
    public static ControlStrings For(UiLocale locale)
    {
        ArgumentNullException.ThrowIfNull(locale);
        return locale.Resolve(locale).Controls;
    }

    /// <summary>The strings at a mounted node, for example in a synchronous context menu handler.</summary>
    public static ControlStrings At(Node node) => s_current.Value ?? UiLocale.At(node).Controls;

    /// <summary>The default close button label on info bars and short-form dialogs (<c>"Close"</c>).</summary>
    public string Close { get => field ?? _text.Close; init; }

    /// <summary>The accessible name of a tab's close button (<c>"Close Tab"</c>).</summary>
    public string CloseTab { get => field ?? _text.CloseTab; init; }

    /// <summary>The accessible name of a tab strip's add button (<c>"Add New Tab"</c>).</summary>
    public string AddNewTab { get => field ?? _text.AddNewTab; init; }

    /// <summary>The accessible name of a tab strip's button that scrolls its tabs back (<c>"Scroll tab list backward"</c>).</summary>
    public string ScrollTabListBackward { get => field ?? _text.ScrollTabListBackward; init; }

    /// <summary>The accessible name of a tab strip's button that scrolls its tabs forward (<c>"Scroll tab list forward"</c>).</summary>
    public string ScrollTabListForward { get => field ?? _text.ScrollTabListForward; init; }

    /// <summary>The accessible name of a text box's clear button (<c>"Delete"</c>).</summary>
    public string Delete { get => field ?? _text.Delete; init; }

    /// <summary>The edit menu's item that cuts the selected text (<c>"Cut"</c>).</summary>
    public string Cut { get => field ?? _text.Cut; init; }

    /// <summary>The edit menu's item that copies the selected text (<c>"Copy"</c>).</summary>
    public string Copy { get => field ?? _text.Copy; init; }

    /// <summary>The edit menu's item that pastes text (<c>"Paste"</c>).</summary>
    public string Paste { get => field ?? _text.Paste; init; }

    /// <summary>The edit menu's item that undoes the last edit (<c>"Undo"</c>).</summary>
    public string Undo { get => field ?? _text.Undo; init; }

    /// <summary>The edit menu's item that selects all the text (<c>"Select All"</c>).</summary>
    public string SelectAll { get => field ?? _text.SelectAll; init; }

    /// <summary>The accessible name of a password box's reveal button (<c>"Show Password"</c>).</summary>
    public string ShowPassword { get => field ?? _text.ShowPassword; init; }

    /// <summary>The toggle switch's default label while on (<c>"On"</c>).</summary>
    public string ToggleOn { get => field ?? _text.ToggleOn; init; }

    /// <summary>The toggle switch's default label while off (<c>"Off"</c>).</summary>
    public string ToggleOff { get => field ?? _text.ToggleOff; init; }

    /// <summary>The role description announced for a toggle switch (<c>"toggle switch"</c>).</summary>
    public string ToggleSwitchRole { get => field ?? _text.ToggleSwitchRole; init; }

    /// <summary>The accessible status description of an indeterminate progress bar or ring (<c>"Busy"</c>).</summary>
    public string ProgressBusy { get => field ?? _text.ProgressBusy; init; }

    /// <summary>The accessible status description of a paused progress bar (<c>"Paused"</c>).</summary>
    public string ProgressPaused { get => field ?? _text.ProgressPaused; init; }

    /// <summary>The accessible status description of an errored progress bar (<c>"Error"</c>).</summary>
    public string ProgressError { get => field ?? _text.ProgressError; init; }

    /// <summary>The accessible description of a column sorted ascending (<c>"Sorted ascending"</c>).</summary>
    public string SortedAscending { get => field ?? _text.SortedAscending; init; }

    /// <summary>
    /// What a screen reader hears for an invalid field that names no error message (<c>"Invalid entry"</c>), on the
    /// systems whose adapters read no invalid state.
    /// </summary>
    public string InvalidEntry { get => field ?? _text.InvalidEntry; init; }

    /// <summary>What a screen reader hears for the current item of a set (<c>"Current"</c>), where the system reads no current state.</summary>
    public string CurrentItem { get => field ?? _text.CurrentItem; init; }

    /// <summary>What a screen reader hears for the current page (<c>"Current page"</c>), where the system reads no current state.</summary>
    public string CurrentPage { get => field ?? _text.CurrentPage; init; }

    /// <summary>What a screen reader hears for the current step (<c>"Current step"</c>), where the system reads no current state.</summary>
    public string CurrentStep { get => field ?? _text.CurrentStep; init; }

    /// <summary>What a screen reader hears for the current location (<c>"Current location"</c>), where the system reads no current state.</summary>
    public string CurrentLocation { get => field ?? _text.CurrentLocation; init; }

    /// <summary>What a screen reader hears for the current date, today (<c>"Current date"</c>), where the system reads no current state.</summary>
    public string CurrentDate { get => field ?? _text.CurrentDate; init; }

    /// <summary>What a screen reader hears for the current time (<c>"Current time"</c>), where the system reads no current state.</summary>
    public string CurrentTime { get => field ?? _text.CurrentTime; init; }

    /// <summary>The name of the list of a text's annotations in the web page's mirror (<c>"Annotations"</c>).</summary>
    public string TextAnnotations { get => field ?? _text.TextAnnotations; init; }

    /// <summary>What a screen reader hears for a spelling error on text (<c>"Spelling error"</c>).</summary>
    public string AnnotationSpellingError { get => field ?? _text.AnnotationSpellingError; init; }

    /// <summary>What a screen reader hears for a grammar error on text (<c>"Grammar error"</c>).</summary>
    public string AnnotationGrammarError { get => field ?? _text.AnnotationGrammarError; init; }

    /// <summary>What a screen reader hears for a search match on text (<c>"Search match"</c>).</summary>
    public string AnnotationSearchMatch { get => field ?? _text.AnnotationSearchMatch; init; }

    /// <summary>What a screen reader hears for a suggestion on text (<c>"Suggestion"</c>).</summary>
    public string AnnotationSuggestion { get => field ?? _text.AnnotationSuggestion; init; }

    /// <summary>What a screen reader hears for an error on text, a compiler's or a checker's (<c>"Error"</c>).</summary>
    public string AnnotationError { get => field ?? _text.AnnotationError; init; }

    /// <summary>What a screen reader hears for a warning on text (<c>"Warning"</c>).</summary>
    public string AnnotationWarning { get => field ?? _text.AnnotationWarning; init; }

    /// <summary>What a screen reader hears for a remark on text (<c>"Information"</c>).</summary>
    public string AnnotationInformation { get => field ?? _text.AnnotationInformation; init; }

    /// <summary>The accessible description of a column sorted descending (<c>"Sorted descending"</c>).</summary>
    public string SortedDescending { get => field ?? _text.SortedDescending; init; }

    /// <summary>The default label of a navigation back button (<c>"Back"</c>).</summary>
    public string Back { get => field ?? _text.Back; init; }

    /// <summary>The default label of a navigation settings item (<c>"Settings"</c>).</summary>
    public string Settings { get => field ?? _text.Settings; init; }

    /// <summary>The accessible name of a navigation view's toggle button (<c>"Toggle navigation"</c>).</summary>
    public string NavigationToggle { get => field ?? _text.NavigationToggle; init; }

    /// <summary>The default accessible name or placeholder of a search input (<c>"Search"</c>).</summary>
    public string Search { get => field ?? _text.Search; init; }

    /// <summary>The accessible name of a command bar overflow button (<c>"More"</c>).</summary>
    public string More { get => field ?? _text.More; init; }

    /// <summary>The accessible name of a breadcrumb bar, the navigation region it is (<c>"Breadcrumb"</c>).</summary>
    public string Breadcrumb { get => field ?? _text.Breadcrumb; init; }

    /// <summary>The accessible name of a number box's increment button (<c>"Increase"</c>).</summary>
    public string Increase { get => field ?? _text.Increase; init; }

    /// <summary>The accessible name of a number box's decrement button (<c>"Decrease"</c>).</summary>
    public string Decrease { get => field ?? _text.Decrease; init; }

    /// <summary>The accessible name of a pager's first-page button (<c>"First"</c>).</summary>
    public string First { get => field ?? _text.First; init; }

    /// <summary>The accessible name of a pager's previous button (<c>"Previous"</c>).</summary>
    public string Previous { get => field ?? _text.Previous; init; }

    /// <summary>The accessible name of a pager's next button (<c>"Next"</c>).</summary>
    public string Next { get => field ?? _text.Next; init; }

    /// <summary>The accessible name of a pager's last-page button (<c>"Last"</c>).</summary>
    public string Last { get => field ?? _text.Last; init; }

    /// <summary>The label shown before the page selector in <c>PagerControl</c> (<c>"Page"</c>).</summary>
    public string Page { get => field ?? _text.Page; init; }

    /// <summary>The word joining the page selector and total page count in <c>PagerControl</c> (<c>"of"</c>).</summary>
    public string Of { get => field ?? _text.Of; init; }

    /// <summary>The accessible label for a clear action (<c>"Clear"</c>).</summary>
    public string Clear { get => field ?? _text.Clear; init; }

    /// <summary>The accessible name of a window's minimise button (<c>"Minimize"</c>).</summary>
    public string Minimize { get => field ?? _text.Minimize; init; }

    /// <summary>The accessible name of a window's maximise button (<c>"Maximize"</c>).</summary>
    public string Maximize { get => field ?? _text.Maximize; init; }

    /// <summary>The accessible name of a window's restore button (<c>"Restore"</c>).</summary>
    public string Restore { get => field ?? _text.Restore; init; }

    /// <summary>The accessible name of a semantic zoom toggle button when zooming in (<c>"Zoom in"</c>).</summary>
    public string ZoomIn { get => field ?? _text.ZoomIn; init; }

    /// <summary>The accessible name of a semantic zoom toggle button when zooming out (<c>"Zoom out"</c>).</summary>
    public string ZoomOut { get => field ?? _text.ZoomOut; init; }

    /// <summary>The role description announced for a semantic zoom (<c>"semantic zoom"</c>).</summary>
    public string SemanticZoomRole { get => field ?? _text.SemanticZoomRole; init; }

    /// <summary>The accessible name of a date or time picker flyout's accept button (<c>"Accept"</c>).</summary>
    public string Accept { get => field ?? _text.Accept; init; }

    /// <summary>A calendar date picker's placeholder while no date is selected (<c>"Pick a date"</c>).</summary>
    public string PickADate { get => field ?? _text.PickADate; init; }

    /// <summary>The accessible name of a colour picker's saturation and value spectrum (<c>"Color spectrum"</c>).</summary>
    public string ColorSpectrum { get => field ?? _text.ColorSpectrum; init; }

    /// <summary>The accessible name of a colour picker's preview swatch (<c>"Color preview"</c>).</summary>
    public string ColorPreview { get => field ?? _text.ColorPreview; init; }

    /// <summary>The label and accessible name of a colour picker's hexadecimal input (<c>"Hex"</c>).</summary>
    public string Hex { get => field ?? _text.Hex; init; }

    /// <summary>The accessible name of a colour picker's hue slider (<c>"Hue"</c>).</summary>
    public string Hue { get => field ?? _text.Hue; init; }

    /// <summary>The accessible name of a colour picker's saturation slider (<c>"Saturation"</c>).</summary>
    public string Saturation { get => field ?? _text.Saturation; init; }

    /// <summary>The accessible name of a colour picker's brightness slider (<c>"Brightness"</c>).</summary>
    public string Brightness { get => field ?? _text.Brightness; init; }

    /// <summary>The accessible name of a colour picker's red input (<c>"Red"</c>).</summary>
    public string Red { get => field ?? _text.Red; init; }

    /// <summary>The accessible name of a colour picker's green input (<c>"Green"</c>).</summary>
    public string Green { get => field ?? _text.Green; init; }

    /// <summary>The accessible name of a colour picker's blue input (<c>"Blue"</c>).</summary>
    public string Blue { get => field ?? _text.Blue; init; }

    /// <summary>The accessible name of a colour picker's alpha slider and input (<c>"Alpha"</c>).</summary>
    public string Alpha { get => field ?? _text.Alpha; init; }

    /// <summary>The label shown above a colour picker's red input (<c>"R"</c>).</summary>
    public string RedShort { get => field ?? _text.RedShort; init; }

    /// <summary>The label shown above a colour picker's green input (<c>"G"</c>).</summary>
    public string GreenShort { get => field ?? _text.GreenShort; init; }

    /// <summary>The label shown above a colour picker's blue input (<c>"B"</c>).</summary>
    public string BlueShort { get => field ?? _text.BlueShort; init; }

    /// <summary>The label shown above a colour picker's alpha input (<c>"A"</c>).</summary>
    public string AlphaShort { get => field ?? _text.AlphaShort; init; }
}
