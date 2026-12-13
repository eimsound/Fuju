namespace Fuju;

/// <summary>
/// Built-in strings displayed or reported to assistive technologies by Fuju's controls. Replace
/// <see cref="Current"/> with an instance that overrides the properties you want to localise; any omitted properties
/// fall back to their English defaults. Reading <see cref="Current"/> inside a reactive binding or semantic describer
/// updates live when the table is replaced.
/// </summary>
public sealed class ControlStrings
{
    private static readonly Signal<ControlStrings> s_current = new(new());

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
        get => s_current.Value;
        set => s_current.Value = value ?? throw new ArgumentNullException(nameof(value));
    }

    internal static ControlStrings CurrentUntracked => s_current.Peek();

    /// <summary>The default close button label on info bars and short-form dialogs (<c>"Close"</c>).</summary>
    public string Close { get; init; } = "Close";

    /// <summary>The accessible name of a tab's close button (<c>"Close Tab"</c>).</summary>
    public string CloseTab { get; init; } = "Close Tab";

    /// <summary>The accessible name of a tab strip's add button (<c>"Add New Tab"</c>).</summary>
    public string AddNewTab { get; init; } = "Add New Tab";

    /// <summary>The accessible name of a tab strip's button that scrolls its tabs back (<c>"Scroll tab list backward"</c>).</summary>
    public string ScrollTabListBackward { get; init; } = "Scroll tab list backward";

    /// <summary>The accessible name of a tab strip's button that scrolls its tabs forward (<c>"Scroll tab list forward"</c>).</summary>
    public string ScrollTabListForward { get; init; } = "Scroll tab list forward";

    /// <summary>The accessible name of a text box's clear button (<c>"Delete"</c>).</summary>
    public string Delete { get; init; } = "Delete";

    /// <summary>The edit menu's item that cuts the selected text (<c>"Cut"</c>).</summary>
    public string Cut { get; init; } = "Cut";

    /// <summary>The edit menu's item that copies the selected text (<c>"Copy"</c>).</summary>
    public string Copy { get; init; } = "Copy";

    /// <summary>The edit menu's item that pastes text (<c>"Paste"</c>).</summary>
    public string Paste { get; init; } = "Paste";

    /// <summary>The edit menu's item that undoes the last edit (<c>"Undo"</c>).</summary>
    public string Undo { get; init; } = "Undo";

    /// <summary>The edit menu's item that selects all the text (<c>"Select All"</c>).</summary>
    public string SelectAll { get; init; } = "Select All";

    /// <summary>The accessible name of a password box's reveal button (<c>"Show Password"</c>).</summary>
    public string ShowPassword { get; init; } = "Show Password";

    /// <summary>The toggle switch's default label while on (<c>"On"</c>).</summary>
    public string ToggleOn { get; init; } = "On";

    /// <summary>The toggle switch's default label while off (<c>"Off"</c>).</summary>
    public string ToggleOff { get; init; } = "Off";

    /// <summary>The role description announced for a toggle switch (<c>"toggle switch"</c>).</summary>
    public string ToggleSwitchRole { get; init; } = "toggle switch";

    /// <summary>The accessible status description of an indeterminate progress bar or ring (<c>"Busy"</c>).</summary>
    public string ProgressBusy { get; init; } = "Busy";

    /// <summary>The accessible status description of a paused progress bar (<c>"Paused"</c>).</summary>
    public string ProgressPaused { get; init; } = "Paused";

    /// <summary>The accessible status description of an errored progress bar (<c>"Error"</c>).</summary>
    public string ProgressError { get; init; } = "Error";

    /// <summary>The accessible description of a column sorted ascending (<c>"Sorted ascending"</c>).</summary>
    public string SortedAscending { get; init; } = "Sorted ascending";

    /// <summary>
    /// What a screen reader hears for an invalid field that names no error message (<c>"Invalid entry"</c>), on the
    /// systems whose adapters read no invalid state.
    /// </summary>
    public string InvalidEntry { get; init; } = "Invalid entry";

    /// <summary>What a screen reader hears for the current item of a set (<c>"Current"</c>), where the system reads no current state.</summary>
    public string CurrentItem { get; init; } = "Current";

    /// <summary>What a screen reader hears for the current page (<c>"Current page"</c>), where the system reads no current state.</summary>
    public string CurrentPage { get; init; } = "Current page";

    /// <summary>What a screen reader hears for the current step (<c>"Current step"</c>), where the system reads no current state.</summary>
    public string CurrentStep { get; init; } = "Current step";

    /// <summary>What a screen reader hears for the current location (<c>"Current location"</c>), where the system reads no current state.</summary>
    public string CurrentLocation { get; init; } = "Current location";

    /// <summary>What a screen reader hears for the current date, today (<c>"Current date"</c>), where the system reads no current state.</summary>
    public string CurrentDate { get; init; } = "Current date";

    /// <summary>What a screen reader hears for the current time (<c>"Current time"</c>), where the system reads no current state.</summary>
    public string CurrentTime { get; init; } = "Current time";

    /// <summary>The name of the list of a text's annotations in the web page's mirror (<c>"Annotations"</c>).</summary>
    public string TextAnnotations { get; init; } = "Annotations";

    /// <summary>What a screen reader hears for a spelling error on text (<c>"Spelling error"</c>).</summary>
    public string AnnotationSpellingError { get; init; } = "Spelling error";

    /// <summary>What a screen reader hears for a grammar error on text (<c>"Grammar error"</c>).</summary>
    public string AnnotationGrammarError { get; init; } = "Grammar error";

    /// <summary>What a screen reader hears for a search match on text (<c>"Search match"</c>).</summary>
    public string AnnotationSearchMatch { get; init; } = "Search match";

    /// <summary>What a screen reader hears for a suggestion on text (<c>"Suggestion"</c>).</summary>
    public string AnnotationSuggestion { get; init; } = "Suggestion";

    /// <summary>What a screen reader hears for an error on text, a compiler's or a checker's (<c>"Error"</c>).</summary>
    public string AnnotationError { get; init; } = "Error";

    /// <summary>What a screen reader hears for a warning on text (<c>"Warning"</c>).</summary>
    public string AnnotationWarning { get; init; } = "Warning";

    /// <summary>What a screen reader hears for a remark on text (<c>"Information"</c>).</summary>
    public string AnnotationInformation { get; init; } = "Information";

    /// <summary>The accessible description of a column sorted descending (<c>"Sorted descending"</c>).</summary>
    public string SortedDescending { get; init; } = "Sorted descending";

    /// <summary>The default label of a navigation back button (<c>"Back"</c>).</summary>
    public string Back { get; init; } = "Back";

    /// <summary>The default label of a navigation settings item (<c>"Settings"</c>).</summary>
    public string Settings { get; init; } = "Settings";

    /// <summary>The accessible name of a navigation view's toggle button (<c>"Toggle navigation"</c>).</summary>
    public string NavigationToggle { get; init; } = "Toggle navigation";

    /// <summary>The default accessible name or placeholder of a search input (<c>"Search"</c>).</summary>
    public string Search { get; init; } = "Search";

    /// <summary>The accessible name of a command bar overflow button (<c>"More"</c>).</summary>
    public string More { get; init; } = "More";

    /// <summary>The accessible name of a number box's increment button (<c>"Increase"</c>).</summary>
    public string Increase { get; init; } = "Increase";

    /// <summary>The accessible name of a number box's decrement button (<c>"Decrease"</c>).</summary>
    public string Decrease { get; init; } = "Decrease";

    /// <summary>The accessible name of a pager's first-page button (<c>"First"</c>).</summary>
    public string First { get; init; } = "First";

    /// <summary>The accessible name of a pager's previous button (<c>"Previous"</c>).</summary>
    public string Previous { get; init; } = "Previous";

    /// <summary>The accessible name of a pager's next button (<c>"Next"</c>).</summary>
    public string Next { get; init; } = "Next";

    /// <summary>The accessible name of a pager's last-page button (<c>"Last"</c>).</summary>
    public string Last { get; init; } = "Last";

    /// <summary>The label shown before the page selector in <c>PagerControl</c> (<c>"Page"</c>).</summary>
    public string Page { get; init; } = "Page";

    /// <summary>The word joining the page selector and total page count in <c>PagerControl</c> (<c>"of"</c>).</summary>
    public string Of { get; init; } = "of";

    /// <summary>The accessible label for a clear action (<c>"Clear"</c>).</summary>
    public string Clear { get; init; } = "Clear";

    /// <summary>The accessible name of a window's minimise button (<c>"Minimize"</c>).</summary>
    public string Minimize { get; init; } = "Minimize";

    /// <summary>The accessible name of a window's maximise button (<c>"Maximize"</c>).</summary>
    public string Maximize { get; init; } = "Maximize";

    /// <summary>The accessible name of a window's restore button (<c>"Restore"</c>).</summary>
    public string Restore { get; init; } = "Restore";

    /// <summary>The accessible name of a semantic zoom toggle button when zooming in (<c>"Zoom in"</c>).</summary>
    public string ZoomIn { get; init; } = "Zoom in";

    /// <summary>The accessible name of a semantic zoom toggle button when zooming out (<c>"Zoom out"</c>).</summary>
    public string ZoomOut { get; init; } = "Zoom out";

    /// <summary>The role description announced for a semantic zoom (<c>"semantic zoom"</c>).</summary>
    public string SemanticZoomRole { get; init; } = "semantic zoom";

    /// <summary>The accessible name of a date or time picker flyout's accept button (<c>"Accept"</c>).</summary>
    public string Accept { get; init; } = "Accept";

    /// <summary>A calendar date picker's placeholder while no date is selected (<c>"Pick a date"</c>).</summary>
    public string PickADate { get; init; } = "Pick a date";

    /// <summary>The accessible name of a colour picker's saturation and value spectrum (<c>"Color spectrum"</c>).</summary>
    public string ColorSpectrum { get; init; } = "Color spectrum";

    /// <summary>The accessible name of a colour picker's preview swatch (<c>"Color preview"</c>).</summary>
    public string ColorPreview { get; init; } = "Color preview";

    /// <summary>The label and accessible name of a colour picker's hexadecimal input (<c>"Hex"</c>).</summary>
    public string Hex { get; init; } = "Hex";

    /// <summary>The accessible name of a colour picker's hue slider (<c>"Hue"</c>).</summary>
    public string Hue { get; init; } = "Hue";

    /// <summary>The accessible name of a colour picker's red input (<c>"Red"</c>).</summary>
    public string Red { get; init; } = "Red";

    /// <summary>The accessible name of a colour picker's green input (<c>"Green"</c>).</summary>
    public string Green { get; init; } = "Green";

    /// <summary>The accessible name of a colour picker's blue input (<c>"Blue"</c>).</summary>
    public string Blue { get; init; } = "Blue";

    /// <summary>The accessible name of a colour picker's alpha slider and input (<c>"Alpha"</c>).</summary>
    public string Alpha { get; init; } = "Alpha";

    /// <summary>The label shown above a colour picker's red input (<c>"R"</c>).</summary>
    public string RedShort { get; init; } = "R";

    /// <summary>The label shown above a colour picker's green input (<c>"G"</c>).</summary>
    public string GreenShort { get; init; } = "G";

    /// <summary>The label shown above a colour picker's blue input (<c>"B"</c>).</summary>
    public string BlueShort { get; init; } = "B";

    /// <summary>The label shown above a colour picker's alpha input (<c>"A"</c>).</summary>
    public string AlphaShort { get; init; } = "A";
}
