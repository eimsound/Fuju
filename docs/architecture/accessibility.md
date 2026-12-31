# The semantic model

What an element of the semantic tree can say, how each system receives it, and what it does not yet reach. How the
tree is built, kept current and sent is in [Accessibility](layout-and-input.md#accessibility) (the mechanism); the
adapters that connect it to the systems are in [Accessibility adapters](platforms.md#accessibility-adapters). The
types are in `src/Fuju/Accessibility/`; the guide for application authors is
[`guide/accessibility.md`](../guide/accessibility.md).

The model follows WAI-ARIA 1.2 and its accessibility API mappings (Core-AAM, Graphics-AAM, HTML-AAM): a role with its
states and properties, a name and a description, relations to other elements, actions. The systems' own models (UI
Automation, NSAccessibility, AT-SPI, Android's `AccessibilityNodeInfo`, UIAccessibility) are reached through AccessKit,
whose schema is ARIA's; the web reaches ARIA itself, through a hidden DOM mirror (`WebAccessibility`). A concept is in
the model when one of the six systems can say it, even if AccessKit's adapters drop it today: an application describes
what it means once, and each adapter that learns to say it says it without a change to the application. Where each
part reaches today is under "What a control can count on", which a control's author reads before relying on any part
beyond the role, name, value and the common states.

## What an element carries

- **A role** (`SemanticRole`): one of controls (button, check box, switch, slider, text inputs, combo boxes, tabs, menu
  items), containers (group, list, list box, tree, table, grid, row group, tab list, menu, toolbar, dialog), landmarks
  (banner, main, navigation, complementary, content info, search, form, region), document structure (article, feed,
  figure, caption, blockquote, code, emphasis, strong, mark, deletion, insertion, suggestion, comment, note, term,
  definition, time, math), live regions (alert, status, log, timer, marquee), graphics (Graphics-AAM's document,
  object and symbol: a chart, a chart's series, a data point), and application, terminal, title bar, video and audio.
  The table below gives each role on each system. A role is chosen for what the systems make of it, as
  [Accessibility](layout-and-input.md#accessibility) says under "What a role promises"; `.RoleDescription(...)` says
  more where no role fits (a rating control is a slider described as "rating").
- **Text**: a name, a description, a value, a placeholder, a role description, a state description, a keyboard
  shortcut, a URL. A name or description may come from other elements (`LabelledBy`, `DescribedBy`): the texts of the
  targets joined in order.
- **States**: disabled, read only, required, invalid, modal, busy, hidden, multiselectable, visited, toggled (with
  mixed), selected, expanded, the orientation, the popup it opens, the text direction, and the *current item*
  (`SemanticCurrent`: the page, step, location, date or time a set of links or tabs is at, ARIA's `aria-current`).
- **A range**: value, minimum, maximum, step and the larger jump, for sliders, spin buttons, progress bars and meters.
- **A place in a collection**: position and size of its set, a level, a table's rows and columns, a row's index, a
  cell's row, column and spans, and a column header's sort direction (`SortDirection`). Positions are in the whole
  source, so a virtualised list or table that shows a few rows of many says where each is
  (`AVirtualisedTableAndATreeGiveCountsAndPositionsOfTheWholeSource`).
- **Relations** (`SemanticRelation`): labelled by, described by, controls, details, error message, flows to, active
  descendant. Each is a list of nodes, kept in the order given (labelled by and described by join their targets' texts
  in it); error message and active descendant take one. A target that is not an element stands for the first element
  inside it. What an element contains, and the popup it opened, are said by the tree's structure rather than a
  relation: an element is inside the element of the node it is built in, and a popup's content is inside the element
  that opened it. That is what ARIA's `aria-owns` does in a browser, and what AccessKit's own `owns` property asks for
  only where the structure cannot say it, which in a Fuju tree is nowhere; so the model has neither owns nor popup for. A relation is written only to an element already sent, and an element that
  relates to others is sent again when an element appears or goes, so that AccessKit, which aborts on a relation to an
  unknown node, never holds a dangling one and gets each relation once its target exists
  (`RelationsCustomActionsAndVirtualItemsFollowTheTree`).
- **Actions** (`SemanticActions`): click, focus, blur, expand, collapse, increment, decrement, set value, replace the
  selected text, set the selection, scroll in four directions, scroll into view, show the context menu; and **custom
  actions**, each a name and an identifier (`SemanticCustomAction`): what a swipe, a context menu or a button that shows
  on hover does for a pointer user ("Delete", "Archive"). A describer offers them with `SemanticsBuilder.CustomAction`
  (identifiers 0 and up, handed back in `SemanticActionRequest.CustomAction` to the describer's `Perform`); an
  application's `.AccessibleAction(name, handler)` takes negative identifiers, so the two never meet on one element.
- **A live region**: polite or assertive, atomic or not. Alert is assertive and status and log are polite without being
  told, as ARIA's roles imply; an explicit setting wins
  (`RolesThatAreLiveRegionsAreLiveWithoutBeingToldAndAnExplicitSettingWins`).
- **Text runs**: lines of text with their characters, words and the selection, from a text field, selectable text, or
  any node that draws text itself (see "Text a node draws itself" below).

### Items: elements that are not nodes

A node that draws many things itself (a chart's points, a map's markers, a diagram's shapes) exposes them as
**items** (`SemanticItems`, attached by `Node.SemanticItems` or `.SemanticItems(items)`). The node lists the items
under it, and under each item, by keys of its choosing (`GetChildren`); describes each as a node is described
(`Describe`, with the same `SemanticsBuilder`); says where each is in its own coordinates (`GetBounds`); and carries
out actions on them (`Perform`). The tree makes a record of kind `Item` for each, a child of the node's element after
its nodes' elements, under the item's parent item.

- **Identity.** A key is the item's identity: the same key in the next listing is the same element, so an assistive
  technology keeps its place on a point while the series around it changes; a key that comes back after it was gone is
  a new element (`ANodesItemsAreElementsUnderItKeptCurrentWithTheStateTheyRead`).
- **Tracked.** `Describe` and `GetBounds` run in the item's own computation, so state they read describes the item again
  when it changes. The keys are listed again when the node's element is looked at again: after
  `SemanticItems.Invalidate`, `Node.InvalidateSemantics` or a change of the node's own accessibility data. The node's
  layout describes its items again, since their bounds follow it.
- **Geometry.** An item's bounds are relative to its parent (the node's element or the parent item), so they follow the
  node through scrolling and any transform as a node's children do (`AnItemIsWhereItsNodeIsScrolledAndScaled`).
- **Focus and actions.** While the node has the keyboard focus, the item `FocusedItem` names has it for assistive
  technologies (a chart's point that the arrow keys reach). An action on an item goes to `Perform` first, in the
  node's handler scope; an unhandled focus focuses the node and an unhandled scroll into view brings the node into view;
  a disabled node takes only focus and scrolling (`AnItemsActionsReachTheItemsAndFocusGoesToTheNodeAndTheFocusedItem`).
- **Cost.** Items cost what elements cost. A node with very many lists those near the view, or groups the rest (a
  thousand points as ten ranges), with each listed item's place in the whole, as a virtualised list does. Nothing runs
  while no assistive technology is attached, and a steady frame allocates nothing
  (`ChurnWithItemsKeepsTheTreeConsistentAndSteadyFramesAllocateNothing`).

### Text a node draws itself

A node exposes the text it draws as **text runs** through a `SemanticText`, from `Node.SemanticText` or
`.SemanticText(text)`. The core's text boxes and selectable text use one over their `TextLayout`. An editor that draws
its own lines (the code editor, a terminal) writes one over its own layout.

- **Lines.** The text is a `TextSource`: paragraphs whose indices count across the whole text. These are the indices
  of the selection (`SemanticsBuilder.TextSelection`) and of requests to select or replace text. A paragraph is shown
  as one line or more (`LineCount`, `LineStart`), and each line is one run. The node supplies geometry only, in its own
  coordinates: where a line is (`LineBounds`) and where a character is across it (`CharacterBounds`). The core finds
  characters (grapheme clusters) and words with the rules its caret moves by (`TextBoundaries`). A screen reader's next
  word is therefore the caret's next word, and an editor writes no text segmentation of its own
  (`AnEditorsLinesInViewAndTheCaretsLineAreRunsWithItsCharactersAndWords`).
- **Identity and cost.** A run is keyed by its paragraph, its line and its place in the line (see "Long lines"), so a
  line keeps its element while it stays exposed.
  A run is sent again only when its text or geometry changed. Reading lines that did not change allocates nothing
  (`ALineKeepsItsElementWhileItStaysExposedAndReadingUnchangedLinesAllocatesNothing`). The lines are read after the
  node's layout, after the selection changes, and after `SemanticText.Invalidate`, which an editor calls when it scrolls
  or edits without a layout.
- **Long lines.** AccessKit finds a run's word starts by a byte index, so a run holds at most 255 characters. A longer
  line (minified code, a paragraph that does not wrap) is cut at its last word start before that point into runs
  linked along the line (`previous_on_line`, `next_on_line`), which AccessKit reads as one line. Each run is placed
  where its characters are (`ALineLongerThanARunCanBeIsRunsChainedAlongItCutAtWordStarts`,
  `ALineLongerThanARunCanBeIsWrittenAsRunsLinkedAlongTheLine`).
- **Large documents.** A document of a hundred thousand lines exposes the paragraphs it names in `ExposedParagraphs`
  (those in and near the view), plus the paragraphs holding the selection's two ends wherever they are. The caret is
  therefore always in a line the system knows, and a selection far out of view still has both ends
  (`AnEditorsSelectionFarOutOfViewIsWrittenInTheLinesOfItsEnds`).

What this cannot say follows from AccessKit's text model, in which a text range covers only runs present in the tree:

- A screen reader reads and searches the exposed lines. Reading past them moves the caret, and the application
  scrolls to follow it, so the next lines are exposed, as in a browser's virtualised editor. A "say all" of the whole
  document and a search of text never exposed do not reach the system.
- A run has no absolute line number. A screen reader that announces "line 4,032" counts the runs it has, so editors
  that matter here say the line in the element's value or a status bar.

**Annotations.** A `SemanticText` also gives what was found on ranges of its text (`GetAnnotations`, for each exposed
paragraph): a `TextAnnotation` is a range in whole-text indices, a kind (spelling error, grammar error, search match,
suggestion, and a diagnostic's error, warning and information) and a note (a diagnostic's message). They are read with
the lines, so a checker that finishes or a search that changes calls `Invalidate`.

- **Runs are cut at an annotation's edges**, moved back to a character's start, so that every annotation over a run
  is over the whole of it. The parts of a line are linked along it as a long line's are, and a word an edge cuts starts
  in one run and goes on in the next. Annotations may overlap: a run carries each one over it. Reading annotated lines
  that did not change allocates nothing
  (`AnAnnotatedLineIsRunsCutAtTheAnnotationsEdgesEachCarryingThoseOverIt`).
- **AccessKit** has four flags for a run, spelling error, grammar error, search match and suggestion, and the writer
  sets them (`AnAnnotatedRunCarriesTheFlagAccessKitHasForItsKind`). No adapter reads them yet (#847), and AccessKit has
  no concept for a diagnostic or for a note, so on the systems an editor still says a diagnostic in an announcement or
  the element's description. When a released AccessKit reads the flags, they are heard with no change to an editor.
- **Fuju.Testing** reads them from the tree (`AccessibleElement.TextAnnotations`, `AnnotatedText`):
  `Expect(...).HasAnnotation(kind, text, note)`, and `Audit` fails on a diagnostic without a note.
- **The web page's mirror** holds an editor's text in a field, whose text is plain, and ARIA marks no range of a
  field's text. The annotations of the exposed lines are a list after the field ("Spelling error: teh", "Error: foo
  (No such name)", the kinds' words from `ControlStrings`), which the field names as its details (`aria-details`)
  (`AFieldsAnnotationsAreAListItNamesAsItsDetails`).

## Roles on each system

The role each system receives: the web mirror's ARIA role, the AccessKit role `AccessKitWriter.Role` writes, and what
AccessKit's adapters make of it (accesskit 0.25.2: UI Automation's control type with the ARIA role it reports in
`AriaRole`, from `accesskit_windows` 0.35.3; the NSAccessibility role and subrole, from `accesskit_macos` 0.27.3; the
AT-SPI role, from `accesskit_atspi_common` 0.21.2; Android's class name, from `accesskit_android` 0.10.0; iOS's traits,
from `accesskit_ios` 0.3.0). "or" is a choice the adapter makes from the element's state (a toggle button is a check
box on macOS). `View` is Android's plain `android.view.View`; "—" is none. `GivesEveryRoleAnAriaRoleUnlessItIsGenericOnPurpose` checks the web column and `TheBindingsMatchTheHeader` the
AccessKit numbering.

| `SemanticRole` | ARIA (web) | AccessKit | UI Automation (ARIA role) | macOS (subrole) | AT-SPI | Android | iOS traits |
|---|---|---|---|---|---|---|---|
| None | — | GenericContainer | Group (generic) | AXUnknownRole | Section | View | — |
| GenericContainer | — | GenericContainer | Group (generic) | AXUnknownRole | Section | View | — |
| Window | region | Window | Window (region) | AXGroupRole | Frame | View | — |
| Group | group | Group | Group (group) | AXGroupRole (AXApplicationGroup) | Panel | View | — |
| Label | — | Label | Text | AXStaticTextRole | Label | TextView | StaticText |
| Heading | heading | Heading | Text (heading) | Heading | Heading | View | Header |
| Paragraph | paragraph | Paragraph | Group (paragraph) | AXGroupRole | Paragraph | View | — |
| Image | img | Image | Image (img) | AXImageRole | Image | ImageView | Image |
| Button | button | Button | Button (button) | AXCheckBoxRole or AXButtonRole | ToggleButton or Button | ToggleButton or Button | Button |
| DefaultButton | button | DefaultButton | Button (button) | AXButtonRole | Button | View | Button |
| Link | link | Link | Hyperlink (link) | AXLinkRole | Link | View | Link |
| CheckBox | checkbox | CheckBox | CheckBox (checkbox) | AXCheckBoxRole | CheckBox | CheckBox | Button |
| Switch | switch | Switch | Button (switch) | AXCheckBoxRole (AXSwitchSubrole) | ToggleButton | ToggleButton | Button |
| RadioButton | radio | RadioButton | RadioButton (radio) | AXRadioButtonRole | RadioButton | RadioButton | Button |
| RadioGroup | radiogroup | RadioGroup | Group (radiogroup) | AXRadioGroupRole | Panel | RadioGroup | — |
| Slider | slider | Slider | Slider (slider) | AXSliderRole | Slider | SeekBar | Adjustable |
| SpinButton | spinbutton | SpinButton | Spinner (spinbutton) | AXIncrementorRole | SpinButton | View | Adjustable |
| ProgressIndicator | progressbar | ProgressIndicator | ProgressBar (progressbar) | AXProgressIndicatorRole | ProgressBar | ProgressBar | — |
| Meter | meter | Meter | ProgressBar (meter) | AXLevelIndicatorRole (AXMeter) | LevelBar | ProgressBar | — |
| TextInput | textbox | TextInput | Edit (textbox) | AXTextFieldRole | Entry | EditText | — |
| MultilineTextInput | textbox | MultilineTextInput | Edit (textbox) | AXTextAreaRole | Entry | EditText | — |
| PasswordInput | textbox | PasswordInput | Edit (textbox) | AXTextFieldRole (AXSecureTextFieldSubrole) | PasswordText | EditText | — |
| SearchInput | searchbox | SearchInput | Edit (searchbox) | AXTextFieldRole (AXSearchFieldSubrole) | Entry | EditText | SearchField |
| NumberInput | spinbutton | NumberInput | Edit (textbox) | AXTextFieldRole | Entry | EditText | — |
| ComboBox | combobox | ComboBox | ComboBox (combobox) | AXPopUpButtonRole | ComboBox | Spinner | — |
| EditableComboBox | combobox | EditableComboBox | ComboBox (combobox) | AXComboBoxRole | ComboBox | Spinner | — |
| List | list | List | List (list) | AXListRole | List | ListView | — |
| ListItem | listitem | ListItem | ListItem (listitem) | AXGroupRole | ListItem | View | — |
| ListBox | listbox | ListBox | List (listbox) | AXListRole | ListBox | ListView | — |
| ListBoxOption | option | ListBoxOption | ListItem (option) | AXStaticTextRole | ListItem | View | — |
| Table | table | Table | Table (table) | AXTableRole | Table | GridView | — |
| Grid | grid | Grid | DataGrid (grid) | AXTableRole | Table | GridView | — |
| Row | row | Row | DataItem (row) | AXRowRole | TableRow | View | — |
| Cell | cell | Cell | DataItem (cell) | AXCellRole | TableCell | View | — |
| GridCell | gridcell | GridCell | DataItem (gridcell) | AXCellRole | TableCell | View | — |
| ColumnHeader | columnheader | ColumnHeader | DataItem (columnheader) | AXCellRole | ColumnHeader | View | — |
| RowHeader | rowheader | RowHeader | DataItem (rowheader) | AXCellRole | RowHeader | View | — |
| Tree | tree | Tree | Tree (tree) | AXOutlineRole | Tree | View | — |
| TreeItem | treeitem | TreeItem | TreeItem (treeitem) | AXRowRole (AXOutlineRowSubrole) | TreeItem | View | — |
| TreeGrid | treegrid | TreeGrid | DataGrid (treegrid) | AXTableRole | TreeTable | GridView | — |
| TabList | tablist | TabList | Tab (tablist) | AXTabGroupRole | PageTabList | TabWidget | — |
| Tab | tab | Tab | TabItem (tab) | AXRadioButtonRole (AXTabButtonSubrole) | PageTab | View | Button |
| TabPanel | tabpanel | TabPanel | Pane (tabpanel) | AXGroupRole (AXTabPanel) | ScrollPane | View | — |
| Menu | menu | Menu | Menu (menu) | AXMenuRole | Menu | View | — |
| MenuBar | menubar | MenuBar | MenuBar (menubar) | AXMenuBarRole | MenuBar | View | — |
| MenuItem | menuitem | MenuItem | MenuItem (menuitem) | AXMenuItemRole | MenuItem | MenuItem | — |
| MenuItemCheckBox | menuitemcheckbox | MenuItemCheckBox | CheckBox (menuitemcheckbox) | AXMenuItemRole | CheckMenuItem | MenuItem | Button |
| MenuItemRadio | menuitemradio | MenuItemRadio | RadioButton (menuitemradio) | AXMenuItemRole | RadioMenuItem | MenuItem | Button |
| Toolbar | toolbar | Toolbar | ToolBar (toolbar) | AXToolbarRole | ToolBar | View | — |
| Tooltip | tooltip | Tooltip | ToolTip (tooltip) | AXGroupRole (AXUserInterfaceTooltip) | ToolTip | View | — |
| Dialog | dialog | Dialog | Pane or Window (dialog) | AXWindowRole (AXDialogSubrole) | Dialog | android.app.Dialog | — |
| AlertDialog | alertdialog | AlertDialog | Pane or Window (alertdialog) | AXWindowRole (AXDialogSubrole) | Alert | View | — |
| Alert | alert | Alert | Text (alert) | AXGroupRole (AXApplicationAlert) | Notification | View | — |
| Status | status | Status | StatusBar (status) | AXGroupRole (AXApplicationStatus) | StatusBar | View | — |
| ScrollView | region | ScrollView | Pane (region) | AXUnknownRole | Panel | ListView | — |
| ScrollBar | scrollbar | ScrollBar | ScrollBar (scrollbar) | AXScrollBarRole | ScrollBar | View | — |
| Splitter | separator | Splitter | Separator (separator) | AXSplitterRole | Separator | View | — |
| Pane | region | Pane | Pane (region) | AXUnknownRole | Panel | View | — |
| Document | document | Document | Document (document) | AXGroupRole (AXDocument) | DocumentFrame | View | — |
| Form | form | Form | Group (form) | AXGroupRole (AXLandmarkForm) | Form | View | — |
| Navigation | navigation | Navigation | Group (navigation) | AXGroupRole (AXLandmarkNavigation) | Landmark | View | — |
| Region | region | Region | Group (region) | AXGroupRole (AXLandmarkRegion) | Landmark | View | — |
| Main | main | Main | Group (main) | AXGroupRole (AXLandmarkMain) | Landmark | View | — |
| Canvas | img | Canvas | Image (img) | AXImageRole | Canvas | ImageView | — |
| DisclosureTriangle | button | DisclosureTriangle | Button | AXButtonRole | ToggleButton | View | Button |
| TextRun | — | TextRun | Custom | AXUnknownRole | Static | View | — |
| Banner | banner | Banner | Group (banner) | AXGroupRole (AXLandmarkBanner) | Landmark | View | — |
| ContentInfo | contentinfo | ContentInfo | Group (contentinfo) | AXGroupRole (AXLandmarkContentInfo) | Landmark | View | — |
| Complementary | complementary | Complementary | Group (complementary) | AXGroupRole (AXLandmarkComplementary) | Landmark | View | — |
| Search | search | Search | Group (search) | AXGroupRole (AXLandmarkSearch) | Landmark | View | — |
| Article | article | Article | Group (article) | AXGroupRole (AXDocumentArticle) | Article | View | — |
| Feed | feed | Feed | Group (feed) | AXUnknownRole (AXApplicationGroup) | Panel | View | — |
| Figure | figure | Figure | Group (figure) | AXGroupRole | Panel | View | — |
| Caption | caption | Caption | Text (caption) | AXGroupRole | Caption | View | — |
| Blockquote | blockquote | Blockquote | Group (blockquote) | AXGroupRole | BlockQuote | View | — |
| Code | code | Code | Text (code) | AXGroupRole (AXCodeStyleGroup) | Static | View | — |
| Emphasis | emphasis | Emphasis | Text (emphasis) | AXGroupRole (AXEmphasisStyleGroup) | Static | View | — |
| Strong | strong | Strong | Text (strong) | AXGroupRole (AXStrongStyleGroup) | Static | View | — |
| Mark | mark | Mark | Text (marker) | AXGroupRole | Static | View | — |
| Deletion | deletion | ContentDeletion | Group (deletion) | AXGroupRole (AXDeleteStyleGroup) | ContentDeletion | View | — |
| Insertion | insertion | ContentInsertion | Group (insertion) | AXGroupRole (AXInsertStyleGroup) | ContentInsertion | View | — |
| Suggestion | suggestion | Suggestion | Group (suggestion) | AXGroupRole | Section | View | — |
| Comment | comment | Comment | Group (comment) | AXGroupRole | Section | View | — |
| Note | note | Note | Group (note) | AXGroupRole (AXDocumentNote) | Comment | View | — |
| Term | term | Term | ListItem (term) | AXGroupRole (AXTerm) | DescriptionTerm | View | — |
| Definition | definition | Definition | Group (definition) | AXGroupRole (AXDefinition) | DescriptionValue | View | — |
| Time | time | Time | Text (time) | AXGroupRole (AXTimeGroup) | Static | View | — |
| Math | math | Math | Group (math) | AXGroupRole (AXDocumentMath) | Math | View | — |
| RowGroup | rowgroup | RowGroup | Group (rowgroup) | AXGroupRole | Panel | View | — |
| Log | log | Log | Group (log) | AXGroupRole (AXApplicationLog) | Log | View | — |
| Timer | timer | Timer | Pane (timer) | AXGroupRole (AXApplicationTimer) | Timer | View | — |
| Marquee | marquee | Marquee | Text (marquee) | AXGroupRole (AXApplicationMarquee) | Marquee | View | — |
| GraphicsDocument | graphics-document | GraphicsDocument | Document (graphics-document) | AXGroupRole (AXDocument) | DocumentFrame | View | — |
| GraphicsObject | graphics-object | GraphicsObject | Pane (graphics-object) | AXGroupRole | Panel | View | — |
| GraphicsSymbol | graphics-symbol | GraphicsSymbol | Image (graphics-symbol) | AXImageRole | Image | View | — |
| Application | application | Application | Pane (application) | AXGroupRole (AXWebApplication) | Embedded | View | — |
| Terminal | document | Terminal | Document (document) | AXTextAreaRole | Terminal | View | — |
| TitleBar | group | TitleBar | Pane (group) | AXStaticTextRole | TitleBar | View | — |
| Video | group | Video | Group (group) | AXGroupRole | Video | View | — |
| Audio | group | Audio | Group (group) | AXGroupRole | Audio | View | — |

Two of AccessKit's mappings are wrong, and Fuju's native library patches both (`native/patches/README.md`): on macOS a
heading's role was the string `Heading` rather than `AXHeading`, and on Windows a mark's ARIA role `marker` rather than
`mark`; the table gives the patched roles. Android and iOS distinguish few roles: most document, landmark and graphics
roles reach them as plain views, and neither adapter reads a role description, so only the name and the value carry
the meaning there.

## What reaches each system

What each part of the model reaches, by system, with AccessKit's adapters at the versions above. "Name" means the
adapter folds the relation into the element's name; "—" means the adapter drops it. *Description* in italics is
Fuju's own doing: `AccessKitWriter` sends every part in its own property, for the adapters that read it now or will,
and also says in the description, in words in the user's language (`ControlStrings`), what no adapter on that system
reads as a property. It adds nothing a system already receives as a property (the current item and the sort on
Windows), so nothing is said twice, and it changes only the description, never the name or the value. Android's
adapter reads no description, so none of it reaches Android.

| Part of the model | Web | Windows | macOS | Linux (AT-SPI) | Android | iOS |
|---|---|---|---|---|---|---|
| Role, name, states toggled, selected, expanded, disabled | yes | yes | yes | yes | yes; a check box's or switch's change of state is not announced (#861) | yes |
| Value | yes | yes | yes | a number (a range's), and a text field's text; no other text | yes, as the view's text | yes |
| Description | `aria-description` | yes | yes | yes | — | yes |
| Role description | `aria-roledescription` | yes | yes | yes | — | — |
| Labelled by | `aria-labelledby` | name (#882) | name | name (#882) | name | name |
| Described by | `aria-describedby` | *description* (#882) | *description* | *description* (#882) | — | *description* |
| Invalid, error message | `aria-invalid`, `aria-errormessage` | *description* | *description* | *description* (#858) | — | *description* |
| State description | `aria-description` | *description* | *description* | *description* | — | *description* |
| Current item | `aria-current` | ARIA properties | *description* | *description* (#865) | — | *description* |
| Sort direction | `aria-sort` | ARIA properties | *description* | *description* | — | *description* |
| Language | `lang`, where it differs from the element around it | culture of elements and text | text runs only | text runs only | — | elements |
| Controls | `aria-controls` | ControllerFor | linked elements | `ControllerFor` relation | — | — |
| Details, flows to | `aria-details`, `aria-flowto` | — | — | — | — | — |
| Active descendant | `aria-activedescendant` | effective focus | effective focus | effective focus | effective focus | effective focus |
| Custom actions | a button each, named by `aria-actions` | — | — | — | — (#846) | — |
| Heading level, tree item level | `aria-level` | yes | — | — | — | — |
| Position and size of a set | `aria-posinset`, `aria-setsize` | yes | — | object attributes | — | — |
| Keyboard shortcut | `aria-keyshortcuts` | — (#867) | — (#867) | — (#867) | — (#867) | — (#867) |
| Table and grid size, row and column index and span | `aria-rowcount`, `aria-colindex` and the rest | — (#29, #31) | — | — | — | — |
| Live regions | `aria-live` (and the roles that imply it) | name changes announced | name changes announced | name changes announced | name changes announced | name changes announced |
| Text runs: text, selection, caret | the field itself; read only, with its exposed lines, when it gives only those | text pattern | text attributes | Text interface | text and selection of edit texts | value only |
| Text annotations | a list the field names with `aria-details` | — (#847) | — (#847) | — (#847) | — (#847) | — (#847) |
| Items | elements | elements | elements | elements | elements | elements |

Fuju.Testing reads every row as the model has it, not as folded. Sources, at the pinned versions: Android sets its
content description from the label alone and never reads `description()` or `role_description` (`accesskit_android`
0.10.0, `src/node.rs`); iOS reads no `role_description`; AT-SPI's Value interface is numeric, and AccessKit's `main` adds
a text value only after 0.21.x (`f0a9cb9`, unreleased); Windows reads `row_index_text` and `column_index_text` into
ARIA properties, but Fuju gives positions as numbers, which no adapter reads. The numbers are AccessKit's open issues
for the gap (`github.com/AccessKit/accesskit/issues/<number>`): #846 custom actions on Android, #847 a run's spelling
and grammar errors (its search match and suggestion flags are read by no adapter either), #858 the invalid state
on AT-SPI, #861 Android's announcement of states, #865 the current item on AT-SPI, #867 the keyboard shortcut, #871 row and column counts and
indices on every adapter, #882 the label and description relations themselves on AT-SPI and UI Automation (the text
arrives, the link to the element does not), and #10, #29 and #31 tables (computed table information, and UI
Automation's table and grid patterns).

The web page's mirror writes a shortcut as `aria-keyshortcuts`, which a browser passes on and never acts on: the text
(`"Ctrl+S"`, read as the system menus read an accelerator) becomes modifiers and a key by the names key events use
(`Control+S`; `Meta+S` on an Apple system, where `Ctrl` stands for the primary modifier), and a text that is not
modifiers and one key is not written. An access key is a shortcut like any other (`"Alt+F"`): the mirror sets no
`accesskey`, which the browser would act on itself, with a modifier of its own, by clicking the mirror
(`WritesAShortcutAsAriaKeyShortcutsWithThePagesPrimaryModifier`).

What the mirror leaves out has no place in ARIA or would make the browser act: a link's URL (an `href` would have the
browser follow the link itself, beside the application's own action), the visited state (a browser decides it from
its history), a range's step and jump (a native slider's step is `any`, so that it does not round the value), and
scroll offsets (the mirror's elements are placed where the scrolled content is).

The language of an element is the one its text is drawn in (`Node.LanguageAt`), sent whenever one is stated: by the
application (`.Language`, `Window.Language`, a describer's `SemanticsBuilder.Language`) or by the interface language
the window chose. An element named by the text folded into it takes that text's language when all of it states the
same one, and each text run repeats its owner's. A change re-describes the subtree (`SemanticTree.OnLanguageChanged`,
from `Node.InvalidateInheritedText`). An application that never states a language carries none of the lookup
(`TextLanguage.Resolver`). macOS and AT-SPI read it from text runs only (AT-SPI's accessible locale is always empty in
AccessKit), and Android's adapter reads none.

How the writer adds to the description, in order: an invalid element's error message, or "Invalid entry" when it
names none; then its state description; then its description, or the text of what describes it; then, except on
Windows, what is current ("Current page") and how a header sorts ("Sorted ascending"); joined with ", ". An error
message that is also the description is said once, and a description that repeats the name is dropped, as everywhere.
The state description follows the web page's mirror: a toggled element's is not said, since the toggled state says it
(a switch's "On", or a toggle switch's own "Dark"). What is added is heard as part of the description: a screen reader
cannot query it as a state. Fuju does not fold into the name (where Android would hear it) or the value: voice control
and switch access match the name, and a longer one would be heard on every visit.

### What a control can count on

Setting something in the model does not make every system say it. For someone writing a control:

- **Everywhere:** the role (as each system distinguishes it, see the table of roles), the name, the value, the states
  toggled, selected, expanded and disabled, the active descendant, live regions, text runs and items. These carry a
  control on their own: a control must be usable with them alone.
- **Everywhere but Android:** the description and the text of a described-by relation, and, in words in the
  description, the state description, the invalid state and its error message, the current item and a header's sort
  direction (on Windows these last two as states). On Android, put what matters in the name or the value.
- **On some systems:** the role description (not Android or iOS), the language (not Android; on macOS and Linux only
  that of text runs), controls (Windows, macOS, Linux), heading and tree
  levels (Windows), the position and size of a set (Windows, Linux).
- **Only the web page's mirror and Fuju.Testing:** custom actions, details, flows to, the keyboard shortcut,
  annotations on text, and a table's or grid's counts, row and column indices and spans. A custom action must also be reachable another way (a keyboard shortcut, a context
  menu, a button), and a table must make sense read row by row: a screen reader can't move by row or column or say
  where a cell is.

These are limits of AccessKit's released adapters (the version is pinned in `native/fetch.sh`), not of the systems,
most of which have a place for each. Fuju does not patch the adapters to add what they lack and does not ask
AccessKit for it: a cell of the table closes when a released AccessKit says it and Fuju moves to that version, and the
writer then stops adding it in words on that system, with no change to an application. Three things can't be said in
words: custom actions (a screen reader has to be able to perform them, not hear them), moving through a table by row
and column, and the relations other than "controls" (a screen reader has to move to the target). What Fuju can do with
what AccessKit releases, it does in its own code: the words added to the description, and lines longer than a run can
hold (see "Text a node draws itself"). The only patches to the adapters (`native/patches/README.md`) fix two wrong role
names. The guide lists the same gaps for application writers, as known issues.

## What the model does not say yet

- **Text beyond the exposed lines.** See "Text a node draws itself" above.
- **Table semantics on the systems.** Tables and grids carry their counts and positions, which only the web receives
  (see above).
