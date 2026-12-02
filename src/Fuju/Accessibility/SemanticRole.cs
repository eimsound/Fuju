namespace Fuju.Accessibility;

/// <summary>
/// What an element of the semantic tree is to assistive technologies: the role a screen reader announces and the
/// operations it offers. The set follows AccessKit's roles (and through them ARIA's), which each platform maps to
/// its own (NSAccessibility roles on macOS, UI Automation control types on Windows, AT-SPI roles on Linux, ARIA
/// roles on the web); the numbering is Fuju's own.
/// </summary>
/// <remarks>
/// A node gets a role from the behaviour that makes it a control (<c>.Clickable</c> makes a button,
/// <c>.Checkable</c> a check box, <c>.Adjustable</c> a slider), from the built-in node it is (text is a label, a
/// scroll container a scroll view, a lazy list a list), or from <c>.Role(...)</c>, which overrides both.
/// </remarks>
public enum SemanticRole : byte
{
    /// <summary>No role of its own: the element is not exposed, and its content is exposed as its parent's.</summary>
    None,

    /// <summary>A container without meaning of its own that groups its children for assistive technologies (exposed only when it has a name or takes focus).</summary>
    GenericContainer,

    /// <summary>A window's or popup's root.</summary>
    Window,

    /// <summary>A group of related controls with a name, such as a header and its settings.</summary>
    Group,

    /// <summary>Text that is not editable: the text a <c>Text</c> node shows.</summary>
    Label,

    /// <summary>A heading of a section; see <c>.Heading(level)</c>.</summary>
    Heading,

    /// <summary>A paragraph of text.</summary>
    Paragraph,

    /// <summary>An image with a meaning; images without a name are decoration and not exposed.</summary>
    Image,

    /// <summary>A button: a click (or Enter, Space, or an assistive technology's press) does something.</summary>
    Button,

    /// <summary>The button that Enter presses in a dialog.</summary>
    DefaultButton,

    /// <summary>A hyperlink.</summary>
    Link,

    /// <summary>A check box: on, off or mixed.</summary>
    CheckBox,

    /// <summary>A switch: on or off, as a toggle switch.</summary>
    Switch,

    /// <summary>One of a set of mutually exclusive options.</summary>
    RadioButton,

    /// <summary>A group of radio buttons.</summary>
    RadioGroup,

    /// <summary>A value in a range that the user sets: a slider.</summary>
    Slider,

    /// <summary>A value in a range that changes by steps: a number box with up and down buttons.</summary>
    SpinButton,

    /// <summary>Progress of an operation; determinate when it has a value.</summary>
    ProgressIndicator,

    /// <summary>A scalar measurement in a known range, such as a disk usage gauge.</summary>
    Meter,

    /// <summary>A single-line text field.</summary>
    TextInput,

    /// <summary>A multi-line text field.</summary>
    MultilineTextInput,

    /// <summary>A text field whose text is hidden.</summary>
    PasswordInput,

    /// <summary>A text field for a search.</summary>
    SearchInput,

    /// <summary>A number field.</summary>
    NumberInput,

    /// <summary>A combo box: a button or field that opens a list of choices.</summary>
    ComboBox,

    /// <summary>A combo box whose text can be edited.</summary>
    EditableComboBox,

    /// <summary>A list of items (a lazy <c>List</c>, or a <c>For</c> marked as a list).</summary>
    List,

    /// <summary>An item of a <see cref="List"/>.</summary>
    ListItem,

    /// <summary>A list of options to choose from.</summary>
    ListBox,

    /// <summary>An option of a <see cref="ListBox"/>.</summary>
    ListBoxOption,

    /// <summary>A table of data: rows of cells under column headers.</summary>
    Table,

    /// <summary>An interactive grid whose cells can be navigated.</summary>
    Grid,

    /// <summary>A row of a table, grid or tree grid.</summary>
    Row,

    /// <summary>A cell of a table.</summary>
    Cell,

    /// <summary>A cell of an interactive grid.</summary>
    GridCell,

    /// <summary>A header of a column.</summary>
    ColumnHeader,

    /// <summary>A header of a row.</summary>
    RowHeader,

    /// <summary>A tree of items that can be expanded and collapsed.</summary>
    Tree,

    /// <summary>An item of a <see cref="Tree"/>.</summary>
    TreeItem,

    /// <summary>A table whose rows form a tree.</summary>
    TreeGrid,

    /// <summary>A strip of tabs.</summary>
    TabList,

    /// <summary>A tab in a <see cref="TabList"/>.</summary>
    Tab,

    /// <summary>The content of the selected tab.</summary>
    TabPanel,

    /// <summary>A menu: a list of commands, usually in a popup.</summary>
    Menu,

    /// <summary>A bar of menus.</summary>
    MenuBar,

    /// <summary>A command of a menu.</summary>
    MenuItem,

    /// <summary>A command of a menu that is checked or not.</summary>
    MenuItemCheckBox,

    /// <summary>A command of a menu that is one of a set of exclusive choices.</summary>
    MenuItemRadio,

    /// <summary>A bar of controls.</summary>
    Toolbar,

    /// <summary>A text that describes another element, shown while the pointer rests on it.</summary>
    Tooltip,

    /// <summary>A dialog.</summary>
    Dialog,

    /// <summary>A dialog that reports something urgent and wants a response.</summary>
    AlertDialog,

    /// <summary>An urgent message (announced at once).</summary>
    Alert,

    /// <summary>Advisory information about the state of something (announced politely).</summary>
    Status,

    /// <summary>A container that scrolls its content.</summary>
    ScrollView,

    /// <summary>A scroll bar.</summary>
    ScrollBar,

    /// <summary>A divider between parts of the interface, which may be dragged to resize them (UI Automation's separator, ARIA's separator).</summary>
    Splitter,

    /// <summary>A pane: a part of a window with its own content.</summary>
    Pane,

    /// <summary>A document: content to be read rather than operated.</summary>
    Document,

    /// <summary>A form: a set of fields that are submitted together.</summary>
    Form,

    /// <summary>A region with links for navigating.</summary>
    Navigation,

    /// <summary>A region of a page that is important enough to be listed (it should have a name).</summary>
    Region,

    /// <summary>The main content of a window.</summary>
    Main,

    /// <summary>A region drawn by the application that assistive technologies cannot see into.</summary>
    Canvas,

    /// <summary>A button that shows and hides other content (a disclosure triangle).</summary>
    DisclosureTriangle,

    /// <summary>A run of text inside a text field or selectable text, one per line; created by the framework for text navigation, not for <c>.Role(...)</c>.</summary>
    TextRun,
}
