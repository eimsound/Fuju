# `Fuju`

Generated from Fuju, Fuju.Icons.Fluent by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`AbsoluteLayout`](#absolutelayout) | A container that positions each child by explicit edge offsets (`.Start`, `.Top`, `.End`, `.Bottom`, `.At`) and optional `.ZIndex` stacking order, as WinUI's `Canvas` panel does. Created with `UI.Absolute`. |
| [`Align`](#align) | How children are placed across a container's axis, on both axes of a `Fuju.StackLayout` or within a grid cell. Horizontally, start and end follow the layout direction. |
| [`App`](#app) | An application. Derive from it, describe the main window in `App.MainWindow`, and start it with `App.Run`. |
| [`AppLifecycle`](#applifecycle) | The application's lifecycle as its system reports it: whether the user can see it and is working with it, whether the system has suspended it (`AppLifecycle.State`), and the system's warnings that memory is short (`AppLifecycle.MemoryWarning`). Each window's own part is `AppWindow.IsOnScreen`. |
| [`AppSession`](#appsession) | A running application session started by `App.Start`, for platforms whose event loop is owned by the host rather than entered through `App.Run`. Disposing it tears down any open windows and restores process-wide state. |
| [`AppSettings`](#appsettings) | The application's settings: small typed values kept across runs in the place each system keeps them (see `Platform.IPlatformSettingsStore`), read and written as tracked state. |
| [`AppState`](#appstate) | Where the application stands with the user and the system (`AppLifecycle.State`), from the least present to the most: the values are ordered, so `State >= AppState.Inactive` asks whether a window can be seen. |
| [`AppWindow`](#appwindow) | An open window as application code sees it: its title, size, position and state as tracked state, and what the window offers the code inside it (closing it, the clipboard, announcements, its backdrop, its title bar, its layout direction and theme, focus). Reach it with `AppWindow.Current` from any code the framework runs for a window (a `Build`, a binding, any event handler, an `await` continuation), or with `AppWindow.Of`. |
| [`AsyncModifiers`](#asyncmodifiers) | Behaviours that start asynchronous work: `.Clickable(async () => ...)` and `.Clickable(command)`. |
| [`AwaitNode<T>`](#awaitnodet) | Shows the state of a `Fuju.Resource` as UI structure: one subtree while it loads, one when it failed, one for its value. Created with `UI.Await`. |
| [`Backdrop`](#backdrop) | What shows behind a window's content, or behind a popup's content shape: the solid colour, nothing (transparent), or a material of a particular system, stated for each system in that system's own vocabulary. |
| [`Background`](#background) | Runs work on the thread pool: `var result = await Background.Run(() => Compute(input));`. The code after the `await` is back on the UI thread. |
| [`BaselineGroup`](#baselinegroup) | Children placed side by side that align by their first line of text (`Align.Baseline`), gathered to find where each one goes: what a row, a line of a wrap and a row of a grid use, for a container of one's own to place children the same way. The group's top is at zero. |
| [`Binding<T>`](#bindingt) | Writes the value of a tracked function into a node, again whenever what it reads changes: what every `Func` form of a modifier is made of, for a node of one's own. The value and the write are given separately so that the write can be a static lambda and nothing is captured. |
| [`CanvasNode`](#canvasnode) | A node the application paints itself, with a callback that draws through a `Graphics.CanvasContext`: a chart, a gauge, a custom shape. Created with `UI.Canvas`. |
| [`CheckableBehaviour`](#checkablebehaviour) | What a checkable node is, for accessibility and tests: its current state and how it changes. Attached by `.Checkable(...)`, which keeps it in the node's interaction data (`Interaction.Semantics`). |
| [`CollapsibleNode`](#collapsiblenode) | Content that slides in and out by its height; see `UI.Collapsible`. |
| [`Color`](#color) | A colour with straight (non-premultiplied) alpha. Components are in the sRGB transfer curve and range from 0 to 1. |
| [`ColorPathBuilder`](#colorpathbuilder) | Builds a multi-colour or gradient `Fuju.VectorPath` from layered shapes and `Fuju.VectorPaint` fills. |
| [`ColumnLayout`](#columnlayout) | A container that places its children from top to bottom. Created with `UI.Column`. |
| [`Command`](#command) | An asynchronous action with tracked state: whether it is running, whether it can run, and how its last execution failed. Bound to a button (`Button("Save", Save)`), it enables and disables the button by itself. |
| [`CommandReentrancy`](#commandreentrancy) | What a `Fuju.Command` does when it is executed while it is already running. |
| [`Component`](#component) | A stateful piece of interface: state in properties, the subtree in `Component.Build`, inputs as constructor parameters. |
| [`Computation`](#computation) | A piece of code whose reads of state are tracked: a property binding, the condition of a `Show`, the source of a `For`, a `Dynamic` block, or an `Fuju.Effect`. |
| [`Constraints`](#constraints) | The sizes a parent allows a child to take: a minimum and a maximum on each axis, in logical pixels. A maximum may be `Single.PositiveInfinity`, meaning the axis is unbounded. |
| [`ContentSlot`](#contentslot) | What an application puts where a control shows a label, a header or a description: a text, a text that follows state, or any content. As the `Content` and `Header` of WinUI's controls. |
| [`ContextKey<T>`](#contextkeyt) | A value handed down a subtree: a node provides it with `.Provide(key, value)`, and any code below reads it with `ContextKey`, which follows the provided value as it changes. |
| [`ControlStrings`](#controlstrings) | Built-in strings displayed or reported to assistive technologies by Fuju's controls. Replace `ControlStrings.Current` with an instance that overrides the properties you want to localise; any omitted properties fall back to their English defaults. Reading `ControlStrings.Current` inside a reactive binding or semantic describer updates live when the table is replaced. |
| [`CornerRadii`](#cornerradii) | Four per-corner radii, in clockwise order starting at the top-left corner. They are physical and stay where they are in right-to-left layout; `Fuju.RelativeCornerRadii` are the start/end form, which mirrors. |
| [`CursorShape`](#cursorshape) | A pointer cursor the core asks a window for. The names follow the CSS `cursor` values where one exists. A platform without a matching system cursor shows `CursorShape.Arrow`. |
| [`DragDirection`](#dragdirection) | Which way along its axis a drag starts: `.Draggable(..., axis: Orientation.Vertical, direction: DragDirection.Forward)`. Physical, as a drag's positions are: x grows to the right in either layout direction. |
| [`DragDropModifiers`](#dragdropmodifiers) | Drag and drop: drop targets, drag sources, and the `DragOver` state style. Each modifier changes the node it is called on and returns it. |
| [`DragEventArgs`](#drageventargs) | One step of a drag that started on a node with `.Draggable(...)`. A node reuses one instance for every step, so the object is only valid during the handler call. |
| [`DragPhase`](#dragphase) | Where a drag is. |
| [`DragPointers`](#dragpointers) | The kinds of pointer a drag starts from: `.Draggable(..., pointers: DragPointers.Touch \| DragPointers.Pen)`. |
| [`DropBetweenEventArgs`](#dropbetweeneventargs) | A drop between the children of a container; see `UI.DropBetween`. |
| [`DropBetweenNode`](#dropbetweennode) | A container that takes drops between its children; see `UI.DropBetween`. |
| [`DynamicNode`](#dynamicnode) | Runs a block of ordinary code (`if`/`else`, `switch`) that returns a subtree, and runs it again, replacing the subtree, whenever state the block read changes. Created with `UI.Dynamic`. |
| [`Edges`](#edges) | Four per-side amounts in physical terms, left and right: what direction-relative `Fuju.Insets` (padding, border widths) resolve to in a layout direction. |
| [`Effect`](#effect) | A side effect that runs again whenever state it read changes. |
| [`FileItem`](#fileitem) | A file the user gave the application; see `Fuju.StorageItem`. |
| [`FilePicker`](#filepicker) | The system's file pickers: open one or several files, save a file, choose a folder. |
| [`FilePickerOptions`](#filepickeroptions) | What the open picker shows. Every property is optional. |
| [`FileType`](#filetype) | A kind of file a picker offers: a name the user sees, file extensions, and optionally media types for the systems that filter by type. The common kinds are predefined. |
| [`FillRule`](#fillrule) | How the inside of a path that crosses itself, or has contours inside one another, is decided. |
| [`FluentIconCatalog`](#fluenticoncatalog) | Every icon of `Fuju.FluentIcons` by name, for an application that lists icons or looks them up at run time: an icon picker, a browser of the set, icons named in data or settings. `FluentIconCatalog.Count` icons, each with its name (`FluentIconCatalog.NameAt`, sorted by ordinal comparison), found by name (`FluentIconCatalog.IndexOf`, `FluentIconCatalog.TryGet`, `FluentIconCatalog.Get`) and drawn as a path (`FluentIconCatalog.Get`). |
| [`FluentIcons`](#fluenticons) | Microsoft's Fluent UI System Icons, every icon of the official set, as paths for `UI.Icon`: `Icon(FluentIcons.Add20Regular)` and `Icon(FluentIcons.AddCircle20Color)`. |
| [`FlyoutBehaviour`](#flyoutbehaviour) | What a flyout attached with `.Flyout(...)` is, for accessibility and tests: whether it is open, and how to open and close it. It describes the target beside the target's own control behaviour (see `Node.AddSemanticBehaviour`). |
| [`FlyoutOptions`](#flyoutoptions) | How one flyout attached with `.Flyout(...)` opens and looks, where it differs from the design's flyouts: WinUI's `Flyout.Placement` and `Flyout.FlyoutPresenterStyle`. What is not set is the design's. |
| [`FlyoutPlacement`](#flyoutplacement) | Which side of its target a flyout opens on; start and end follow the target's layout direction. |
| [`FlyoutPlacements`](#flyoutplacements) | What a `Fuju.FlyoutPlacement` is as a popup's direction and alignment, for a control that opens a popup of its own. |
| [`FocusGroup`](#focusgroup) | Items that are one `Tab` stop, among which the arrow keys, `Home` and `End` move: a sidebar, a strip of tabs, a toolbar, a set of choices. The items join it wherever they are placed (`FocusGroup.Add`), also as a `For`, a `Show` or a lazy `List` makes and drops them. |
| [`FolderItem`](#folderitem) | A folder the user gave the application; see `Fuju.StorageItem`. |
| [`FolderPickerOptions`](#folderpickeroptions) | What the folder picker shows. Every property is optional. |
| [`ForNode`](#fornode) | Maps a tracked sequence to one node per item, matched by key. Created with `UI.For`. |
| [`ForNode<T, TKey>`](#fornodet-tkey) | A `Fuju.ForNode` over items of type `T` keyed by `TKey`. |
| [`FrameHit`](#framehit) | What a point of a window's content is to the system, for a custom title bar. |
| [`FullScreenAreaNode`](#fullscreenareanode) | Content that can fill the whole screen; see `UI.FullScreenArea`. |
| [`Glyphs`](#glyphs) | The icons the built-in controls draw, as paths for `UI.Icon`: `Icon(Glyphs.Checkmark)`. Each is an icon of Microsoft's Fluent UI System Icons, generated from the official release (see the remarks of each). |
| [`GradientStop`](#gradientstop) | A colour at a position along a gradient, as an SVG `<stop>` element. |
| [`GridLayout`](#gridlayout) | A container that places its children in the cells of columns and rows. Created with `UI.Grid(columns: [Auto, Star, 2 * Star, 120], ...)`. |
| [`GridTrack`](#gridtrack) | One column or row of a `Fuju.GridLayout`, written in the typed track syntax: `columns: [Auto, Star, 2 * Star, 120]` (with `using static Fuju.UI;`), where a number is a fixed size, `GridTrack.Auto` sizes to content, `GridTrack.Star` takes a share of the rest and `n * Star` takes `n` shares. `GridTrack.AtLeast` and `GridTrack.AtMost` limit any of them: `Star.AtLeast(100)`, `Auto.AtMost(240)`. |
| [`GridTrackKind`](#gridtrackkind) | How a grid track (a column or a row) gets its size. |
| [`GridViewNode<T, TKey>`](#gridviewnodet-tkey) | A virtualized scrolling grid of uniformly sized tiles with single or extended multi-selection, dynamic responsive columns, keyed container reuse, and full 2D keyboard navigation. Made by `UI.GridView`. |
| [`GridViewPresenter`](#gridviewpresenter) | How a grid view's tiles look: the tile's surface in each state and the mark on a selected one. The grid keeps what they do: layout, virtualization, selection, the keyboard and accessibility. |
| [`GridViewStyles`](#gridviewstyles) | The looks, colours, and dimensions of `UI.GridView`: tile surfaces, selection outline, corner checkmark badge, and typography/motion tokens. |
| [`HierarchyEntry<T>`](#hierarchyentryt) | One row of a `Fuju.HierarchyListNode`: an item at a depth, or the placeholder shown under an item whose children are loading. |
| [`HierarchyListNode<T, TKey>`](#hierarchylistnodet-tkey) | A lazy list over a hierarchy flattened to its visible rows: the roots, and under each expanded item its children, recursively. Only rows in or near the viewport get nodes, as with `List`. Created with `UI.HierarchyList`; the tree control is built on it. |
| [`HyperlinkSpan`](#hyperlinkspan) | A span that is a hyperlink: Fluent's hyperlink colours in every state, underlined, the pointing-hand cursor, a `Tab` stop, activated with a click, `Enter` or `Space`. Created with `UI.Hyperlink`. |
| [`IItemEntry`](#iitementry) | A description of one item of a control (a menu entry, a navigation item, a tab, a column) that lets the application change the node the control makes for it, with `.ItemContainer(...)`. |
| [`IOSBackdrop`](#iosbackdrop) | A material on iOS and iPadOS, in UIKit's vocabulary: a blur of a system material or Liquid Glass, with its options. |
| [`IOSBackdropKind`](#iosbackdropkind) | Which kind of iOS material an `Fuju.IOSBackdrop` is. |
| [`IOSBlurStyle`](#iosblurstyle) | `UIBlurEffectStyle`'s system materials, by Apple's names and values (iOS 27 SDK, `UIBlurEffect.h`): the styles that adapt to light and dark, from the thinnest to the thickest. The traditional styles and the always-light and always-dark variants are left out: the material takes the content's theme. |
| [`IOSGlassStyle`](#iosglassstyle) | `UIGlassEffectStyle`. |
| [`ISelectionParticipant`](#iselectionparticipant) | Content of a node of one's own that takes part in the selection of the `Fuju.SelectionArea` around it, as text does: an image, a formula, a chart with a caption. Attach it with `.SelectionParticipant(participant)`. |
| [`IShape`](#ishape) | A zero-allocation geometric shape description that resolves into a `Fuju.ShapeOutline` for a bounding size and layout direction. |
| [`IconNode`](#iconnode) | A vector icon: a `Fuju.VectorPath` filled with one colour or its own embedded colours and gradients. Created with `UI.Icon`. |
| [`IconSlot`](#iconslot) | What an application puts where a control shows an icon: a vector path, a path that follows state, an image, or any content. As WinUI's `IconElement`. |
| [`ImageLoadState`](#imageloadstate) | Where an image node is in loading its source. |
| [`ImageNode`](#imagenode) | An image: a raster or SVG `ImageNode.ImageSource`, loaded off the UI thread and drawn at the size shown. Created with `UI.Image`. |
| [`Inbox`](#inbox) | Consumes asynchronous streams on the UI thread. |
| [`Inbox<T>`](#inboxt) | An entry point for data produced on other threads: `Inbox` may be called from any thread, and the handler runs on the UI thread, once per item, in the order the items were sent. |
| [`InlineAlignment`](#inlinealignment) | Where an inline object (`Fuju.InlineObjectSpan`) is placed on its line, vertically. |
| [`InlineDocument`](#inlinedocument) | A document of text and tokens, such as mentions, files or tags. Editors share its content and undo history. Each editor supplies its own nodes for the tokens. A computation that reads the document runs again when it changes. |
| [`InlineFragment`](#inlinefragment) | An immutable sequence of text and tokens. A fragment keeps the values and alternative text independently of the document and its views. Each insertion creates new occurrences. |
| [`InlineObjectSpan`](#inlineobjectspan) | A node placed in the middle of a text: an image in a sentence, a formula, a small control. Created with `UI.InlineObject`. In the text it is one character, U+FFFC (OBJECT REPLACEMENT CHARACTER). |
| [`InlineSegment`](#inlinesegment) | A run of text or one token in an `Fuju.InlineFragment`. |
| [`InlineToken`](#inlinetoken) | An application value with alternative text for copying and screen readers. The same token can occur any number of times in an `Fuju.InlineDocument`. |
| [`InlineTokenContext`](#inlinetokencontext) | The token and removal action for one occurrence in one editor. The editor passes this context to the function that creates the node for that occurrence. |
| [`InputModifiers`](#inputmodifiers) | Chained modifiers for focus, the keyboard, scrolling and the cursor: each changes the node it is called on and returns it. |
| [`Insets`](#insets) | Four per-side amounts in direction-relative terms: start, top, end and bottom. Used for padding and border widths, which are resolved to physical `Fuju.Edges` from the node's `Fuju.LayoutDirection` when it is laid out and painted. |
| [`ItemMove`](#itemmove) | A move of the current item that a key asks for; see `ItemSource`. |
| [`ItemNavigator<TKey>`](#itemnavigatortkey) | Selecting items and moving among them: a selection, a current item, and what the pointer and the keyboard do to them, for items shown any way at all. A list view and a tree are this and a look; `.ItemNavigation(navigator)` gives it to a `List`, a `HierarchyList` or a `For` whose rows are the application's own. |
| [`ItemSelection<TKey>`](#itemselectiontkey) | The selection of a list, a table or a tree, by key: a set the object keeps, or the application's own state (`() => Selected, s => Selected = s`), and the anchor that `Shift` ranges start from. An `Fuju.ItemNavigator` drives one from the pointer and the keyboard. |
| [`ItemSource<TKey>`](#itemsourcetkey) | The items an `Fuju.ItemNavigator` moves over, by index: what they are, and which one lies in which direction from another. The lists have one of their own (`.ItemNavigation(...)`); an arrangement of items the core does not know, such as a board of columns, derives one. |
| [`Justify`](#justify) | How a container distributes the space its children leave free along its axis. |
| [`Key`](#key) | A logical key: what a key press means with the current layout. Either a `Fuju.NamedKey` or one Unicode character. It is a small value and is never a string, so reporting one allocates nothing. |
| [`KeyModifiers`](#keymodifiers) | Modifier keys and lock states. |
| [`Layout`](#layout) | The base class of containers. A container decides how its children are sized and placed by implementing `Layout.Arrange`. |
| [`LayoutChild`](#layoutchild) | One child being laid out by its container. |
| [`LayoutChildren`](#layoutchildren) | The children a container lays out during one call of `Arrange`. |
| [`LayoutDirection`](#layoutdirection) | The direction content flows in horizontally. Layout is written in terms of a start and an end edge; the direction decides which physical edge each one is. |
| [`LayoutPass`](#layoutpass) | One window's layout, as a node that measures itself sees it (`Node.MeasureContent`): it passes the pass to its children's `Node.Measure` and reads the direction it lays out in and the device pixel grid its results lie on (`LayoutPass.Grid`). |
| [`LinearLayout`](#linearlayout) | A container that places its children one after another along an axis. |
| [`LinuxBackdrop`](#linuxbackdrop) | A material on Linux, in the compositors' vocabulary: the background effect of `ext-background-effect-v1` (Wayland) or KWin's blur behind a window (`_KDE_NET_WM_BLUR_BEHIND_REGION`, X11). Neither has a tint; Fuju paints the acrylic tint over the blur. |
| [`ListItemContext`](#listitemcontext) | A row of a list view, for the `Fuju.ListPresenter` that draws it: its item and its state. The properties that change are tracked, so a style or a binding that reads them in a function follows them. |
| [`ListNode`](#listnode) | A lazily materialising, keyed, scrolling list: like `For`, it maps a tracked sequence to one node per item matched by key, but it creates only the items in or near its viewport. Created with `UI.List(source, key, template)`. |
| [`ListNode<T, TKey>`](#listnodet-tkey) | A `Fuju.ListNode` over items of type `T` keyed by `TKey`. |
| [`ListPresenter`](#listpresenter) | How the rows of the core's lists and trees look. The list view and the tree keep what a row does (clicks, the keyboard, selection, dragging, accessibility) and ask the presenter for a node to show it with. The design has one (`Design.Lists`); a list or a tree takes its own with `.ItemPresenter(...)`. |
| [`ListViewDropPosition`](#listviewdropposition) | Where a dragged list item is positioned relative to the hovered target row. |
| [`ListViewItemSemantics`](#listviewitemsemantics) | What a list view item is: an option (ARIA `option`; UI Automation's ListItem with SelectionItem) with its selected state, or a list item without one in a list that selects nothing, and its position in the whole list (`aria-posinset`, `aria-setsize`, `aria-selected`). |
| [`ListViewNode`](#listviewnode) | The non-generic base class of a `Fuju.ListViewNode`. |
| [`ListViewNode<T, TKey>`](#listviewnodet-tkey) | A virtualized Fluent 2 list view; see `UI.ListView`. |
| [`ListViewReorderEventArgs<T>`](#listviewreordereventargst) | Information about a proposed or completed list drag-reorder operation. |
| [`ListViewSemantics`](#listviewsemantics) | What a list view is: a list box (ARIA `listbox`; UI Automation's List control type with the Selection pattern) whose items are options, or, with `SelectionMode.None`, a plain list (ARIA `list`) of list items. |
| [`MacBackdrop`](#macbackdrop) | A material on macOS, in AppKit's vocabulary: a vibrancy material or Liquid Glass, with its options. |
| [`MacBackdropKind`](#macbackdropkind) | Which kind of macOS material a `Fuju.MacBackdrop` is. |
| [`MacBlendingMode`](#macblendingmode) | `NSVisualEffectBlendingMode`. |
| [`MacGlassStyle`](#macglassstyle) | `NSGlassEffectViewStyle`. |
| [`MacVisualEffectMaterial`](#macvisualeffectmaterial) | `NSVisualEffectMaterial`: AppKit's semantic vibrancy materials, by Apple's names and values (macOS 27 SDK, `NSVisualEffectView.h`; the deprecated appearance-based ones are left out). Apple asks that a material be chosen by its intended use, not by the colour it seems to give. |
| [`MacVisualEffectState`](#macvisualeffectstate) | `NSVisualEffectState`. |
| [`MainAttribute`](#mainattribute) | Marks the application class. The source generator emits the entry point of the platform the project is built for, which creates the platform and runs the application on it: a `Main` that calls `App.Run` on macOS, Windows and Linux, a `Main` that enters UIKit on iOS, the activity Android starts (`MainActivity`), and on the web a `Main` that starts the application and returns to the browser. |
| [`MaterialTint`](#materialtint) | The tint of Fluent's acrylic recipe (WinUI's `AcrylicBrush`: a luminosity blend with the tint colour at `MaterialTint.LuminosityOpacity`, then a colour blend with the tint colour at `MaterialTint.TintOpacity`), which a platform that composes the material itself applies over the blurred backdrop, and which the core paints over a bare blur. |
| [`MenuBarItem`](#menubaritem) | A top-level item of a `Fuju.MenuBarNode`: its title, the menu entries it opens, and whether it is enabled. Made by `UI.MenuBarItem` or directly. |
| [`MenuBarNode`](#menubarnode) | A horizontal bar of top-level menu items: WinUI's `MenuBar`. Made by `UI.MenuBar`. |
| [`MenuBehaviour`](#menubehaviour) | A menu attached with `.MenuFlyout(...)` or `.ContextMenu(...)`, for accessibility and tests: its entries, whether it is open, and how to open and close it. |
| [`MenuEntry`](#menuentry) | One entry of a menu: an item, a check or radio item, a separator, a header or a submenu. Made by `UI.MenuFlyoutItem` and its siblings. |
| [`MenuFlyoutHeaderEntry`](#menuflyoutheaderentry) | A header inside a menu: it names the entries after it, up to the next header or separator, and does nothing itself, so it is not clickable, takes no focus and traversal skips it. |
| [`MenuFlyoutItemEntry`](#menuflyoutitementry) | A menu item that runs an action. |
| [`MenuFlyoutItemNodes`](#menuflyoutitemnodes) | The nodes of a menu item: see `MenuPresenter.Item`. |
| [`MenuFlyoutOptions`](#menuflyoutoptions) | How one menu opens and looks, where it differs from the design's menus: WinUI's `MenuFlyout.Placement` and `MenuFlyout.MenuFlyoutPresenterStyle`. |
| [`MenuFlyoutSeparatorEntry`](#menuflyoutseparatorentry) | A line between groups of entries. |
| [`MenuFlyoutSubItemEntry`](#menuflyoutsubitementry) | An entry that opens a submenu (WinUI's `MenuFlyoutSubItem`). |
| [`MenuPresenter`](#menupresenter) | How the core's drawn menus look: a menu's surface, its items, separators and headers, where a submenu opens beside its item, and a menu bar's items. The core keeps what they do: the keyboard, type-ahead, submenu timing, invoking entries in the code that attached them, the system's own menus where it has them, and what assistive technology is told. |
| [`ModifierAttribute`](#modifierattribute) | Marks the fixed-value form of a modifier. The source generator adds the two other forms beside it: one that takes a tracked function (`System.Func`) and one that takes a `Fuju.Signal`. |
| [`Modifiers`](#modifiers) | Accessibility modifiers: what a node is to assistive technologies (screen readers, voice control, switch access). The built-in controls need none of them: their behaviours say what they are. |
| [`NamedKey`](#namedkey) | A key that does not produce a character, as the layout and the system interpret it. Modelled on the named `key` values of the W3C UI Events specification; each member's name is the value that specification uses. Keys that produce characters are `Fuju.Key`s holding the character. |
| [`Node`](#node) | An element of the interface tree. A node is created once and lives as long as it is on screen; updates change its properties and never rebuild it. |
| [`NodeColors`](#nodecolors) | The colours a node paints with, resolved: every theme token looked up in the theme in effect at the node, and the state styles of the states it is in applied (`Node.ResolvedColors`). |
| [`NodeInteraction`](#nodeinteraction) | A node's interaction state at one moment: `Node.GetInteraction`. |
| [`NotificationButton`](#notificationbutton) | A button of a `Fuju.SystemNotification`. |
| [`NotificationContent`](#notificationcontent) | What a `Fuju.SystemNotification` shows and does: a title, a text, a picture, buttons, and the actions that run when the user answers it. Described once; each system shows it in its own form. |
| [`Observable`](#observable) | The base class of every object with tracked state. A state property is written as `public int Count { get => Get(ref field); set => Set(ref field, value); }`. |
| [`Orientation`](#orientation) | The axis a wrapping container or a lazy list flows along. |
| [`OverflowEdge`](#overflowedge) | The end of an `Fuju.OverflowRowNode` that items leave from, and its overflow button stands at, when they do not all fit. |
| [`OverflowRowNode`](#overflowrownode) | A row that shows as many of its items as fit and hides the rest behind an overflow button. Created with `UI.OverflowRow`, whose `Fuju.OverflowRowNode` says which items are hidden. |
| [`OverflowRowNode<T>`](#overflowrownodet) | An `Fuju.OverflowRowNode` over items of type `T`. |
| [`PasswordMasking`](#passwordmasking) | How a password box masks what is typed into it; see `TextEditorNode.PasswordMasking`. |
| [`PathBuilder`](#pathbuilder) | Builds a `Fuju.VectorPath` command by command. Coordinates are absolute, in path units, x to the right and y down. |
| [`PermissionSource`](#permissionsource) | A component's own code for a permission on the system it runs on, where the system's framework has its own question and answer (AVFoundation's and CoreLocation's authorisation on Apple's systems, a desktop portal on Linux, a browser API whose use asks): `SystemPermission.Source`. |
| [`PermissionStatus`](#permissionstatus) | Where a `Fuju.SystemPermission` stands with the user and the system. |
| [`PixelGrid`](#pixelgrid) | The device pixel grid of a window in logical pixels: the multiples of `1 / ``PixelGrid.Scale`. Layout results lie on it: every node's size and its position relative to its parent are whole numbers of device pixels. |
| [`PixelRect`](#pixelrect) | A rectangle of whole device pixels, given by its top-left corner and its size. |
| [`PixelSize`](#pixelsize) | A size in whole device pixels. |
| [`Point`](#point) | A point in two-dimensional space. |
| [`PopupAlign`](#popupalign) | How a popup lines up with its anchor along the side it opens on. |
| [`PopupDirection`](#popupdirection) | The side of its anchor a popup opens on. Start and end follow the anchor's layout direction. |
| [`PopupNode`](#popupnode) | A popup that exists while a condition holds: a surface of its own, beside an anchor, that may extend past the window. Created with `UI.ShowPopup`. |
| [`PopupOptions`](#popupoptions) | How a popup opened with `UI.ShowPopup` is placed and dismissed. |
| [`PopupPresenter`](#popuppresenter) | How the core's popups look: the surface of a flyout (`.Flyout(...)`), of a menu and of a tooltip, the room they leave for their shadow, the material behind them and how they enter and leave. The core keeps what they do: where they open and stay on screen, how they are dismissed, where focus goes, what assistive technology is told. |
| [`PropertyBinding`](#propertybinding) | Binds a value that can change to an object, usually a node: what the modifier forms generated from a `Fuju.ModifierAttribute` method call. Hand-written modifiers outside this assembly can use it too. |
| [`RadioGroup`](#radiogroup) | Choices that behave as one group of radio buttons wherever they are placed: one `Tab` stop, the arrows moving focus and selection among them, disabled ones skipped. A design's radio buttons join one (`RadioGroup.Add`), in any container: |
| [`RadioMenuFlyoutItemEntry`](#radiomenuflyoutitementry) | A menu item of a group of which one is selected (WinUI's `RadioMenuFlyoutItem`), shown with a dot. |
| [`RangeBehaviour`](#rangebehaviour) | A value in a range that the keyboard adjusts: what `.Adjustable(...)` attaches, and what accessibility reads. Its stepping is WinUI's `RangeBase` and `Slider`: values snap to multiples of the step counted from zero, ties rounding down, and are clamped to the range. |
| [`Reactive`](#reactive) | Schedules and runs dirty computations. |
| [`Rect`](#rect) | An axis-aligned rectangle given by its top-left corner and its size. |
| [`RelativeCornerRadii`](#relativecornerradii) | Four per-corner radii in direction-relative terms: top-start, top-end, bottom-end and bottom-start, clockwise in left-to-right layout. They are to `Fuju.CornerRadii` what `Fuju.Insets` are to `Fuju.Edges`: a node resolves them to physical corners when it paints, from its `Fuju.LayoutDirection`, so a shape rounded on its start side (the first segment of a split button, the first tab) is rounded on the right in right-to-left layout. |
| [`RelativePanelLayout`](#relativepanellayout) | A container that positions and sizes its children using constraints relative to sibling nodes and the panel's own edges. Created with `UI.RelativePanel`. |
| [`RepeatBehaviour`](#repeatbehaviour) | The repeat behaviour (`.Repeating(...)`). Accessibility: the Invoke pattern, whose action is `RepeatBehaviour.Invoke` (one click). |
| [`Resource`](#resource) | Creates `Fuju.Resource` objects. |
| [`Resource<T>`](#resourcet) | Asynchronous derived data: the result of a load that runs again when its tracked inputs change, with tracked `Resource`, `Resource` and `Resource`. Created with `Resource.Create` or `Resource.Create`. |
| [`RowLayout`](#rowlayout) | A container that places its children from the start edge to the end edge: left to right, or right to left in mirrored layout. Created with `UI.Row`. |
| [`SaveFileOptions`](#savefileoptions) | What the save picker shows. Every property is optional. |
| [`Scope`](#scope) | An ownership scope for computations: a component, a `Show` branch and a `For` item each have one. Disposing a scope disposes every computation created in it and every scope nested in it, which removes all their subscriptions. |
| [`ScrollAlignment`](#scrollalignment) | Where scrolling puts something it brings into view. |
| [`ScrollAxes`](#scrollaxes) | The axes a scrolling container scrolls along. |
| [`ScrollBar`](#scrollbar) | One scroll bar of a `Fuju.Scroller`, in the Windows 11 look: an overlay along the container's end edge (vertical) or bottom (horizontal) that shows a thin indicator while the content moves or the pointer moves over the container, fades away when they stop, and expands into a full bar, with a track and arrows, while the pointer rests on it. Where the window's setting asks for bars that never hide (`ScrollBarMode.AlwaysShown`, `ScrollBarMode.AlwaysBeside`), the bar stays expanded instead, and beside the content in the second case. |
| [`ScrollBarColors`](#scrollbarcolors) | The colour tokens of the scroll bars, after WinUI's `ScrollBar_themeresources.xaml`: in light and dark the core's tokens for the Fluent tokens WinUI's keys name (the track, which WinUI fills with a brush of its own, has its own values), in high contrast the user's system colours. Set them in a theme to restyle every scroll bar. |
| [`ScrollBarMode`](#scrollbarmode) | How the system shows scroll bars: the user's "always show scroll bars" setting, together with where the system puts a bar that stays: over the content or beside it (`SystemAppearance.ScrollBars`). |
| [`ScrollBarPaint`](#scrollbarpaint) | What a `Fuju.ScrollBarPresenter` draws a scroll bar from. Positions are in the bar's own coordinates. |
| [`ScrollBarPresenter`](#scrollbarpresenter) | How scroll bars look: their size, the thumb, the track, the arrows, and when and how they expand and fade. The bar keeps what it does: following the content, dragging, paging, repeating a held arrow, the system's "always show scroll bars" setting and accessibility. |
| [`ScrollBarThumb`](#scrollbarthumb) | The draggable part of a `Fuju.ScrollBar`. |
| [`ScrollViewNode`](#scrollviewnode) | A scrolling container: shows its content through a viewport, clipped to its bounds, and scrolls it vertically, horizontally or both. Created with `UI.ScrollView(content)`. |
| [`ScrollZoomMode`](#scrollzoommode) | Whether a `Fuju.ScrollViewNode` lets the user zoom its content in and out. |
| [`Scroller`](#scroller) | The base of scrolling containers: `Fuju.ScrollViewNode`, the lazy list (`Fuju.ListNode`), and a node of your own that shows content it places or draws itself, such as a text editor's lines. It owns the scroll offset and extents, reacts to the wheel, the trackpad, fingers and the keyboard, glides, and shows scroll bars. Where the system bounces or stretches content a finger pulls past an edge, the scroll view and the lazy list show it. |
| [`SelectableBehaviour`](#selectablebehaviour) | What a selectable node is, for accessibility and tests: whether it is selected and how to select it. Attached by `.Selectable(...)`, kept in the node's interaction data (`Interaction.Semantics`). |
| [`SelectionArea`](#selectionarea) | A part of the tree with one text selection across all the text in it (`.SelectionArea()`), or a text node that is a selection of its own (`.Selectable()`): what code and tests use to read, change and copy the selection. |
| [`SelectionAreaMode`](#selectionareamode) | How a selection area (`.SelectionArea(mode)`) stands to an area around it. |
| [`SelectionContent`](#selectioncontent) | The content of a selection as it is copied: plain text, built by appending, and other formats by MIME type (`text/html`, `text/markdown`). `SelectionArea.GetContent` fills one; a participant (`ISelectionParticipant.GetContent`) and a container that supplies its own content (`.SelectionContent(...)`) write into it. It can be cleared and filled again. |
| [`SelectionCopyResult`](#selectioncopyresult) | The outcome of `SelectionArea.CopyAsync`. |
| [`SelectionIndicatorNode`](#selectionindicatornode) | Content with a bar on its selected item that slides to the next one selected: made by `UI.SelectionIndicator`. |
| [`SelectionIndicatorPresenter`](#selectionindicatorpresenter) | How a selection indicator (`UI.SelectionIndicator(...)`) looks and moves: the bar's size and colour, and the motion of its two ends. The core keeps what it does: finding the selected item, following it through layout and scrolling, the slide itself, and reduced motion. |
| [`SelectionMode`](#selectionmode) | How many items of a list, a table or a tree can be selected, and what a click does to the selection. |
| [`SelectionMovement`](#selectionmovement) | How far a keyboard movement goes inside a `Fuju.ISelectionParticipant`. |
| [`SelectionPart`](#selectionpart) | The part of a selection that lies inside a container that supplies its own content (`.SelectionContent(...)`): whether its whole subtree is selected, and otherwise the first and the last selected participants with their positions. |
| [`SelectionPosition`](#selectionposition) | A position in selectable content, independent of the lifetime of a list item's nodes. |
| [`SelectionRange`](#selectionrange) | A snapshot of a selection in its original direction, without reading the selected text. |
| [`Setting<T>`](#settingt) | One of the application's settings (see `Fuju.AppSettings`): a typed value kept across runs, tracked. |
| [`ShapeOutline`](#shapeoutline) | The resolved geometry produced by an `Fuju.IShape` for a layout box: either an analytic rounded rectangle, an immutable `Fuju.VectorPath`, or contours written into a caller-supplied `Fuju.PathBuilder`. |
| [`ShapeOutlineKind`](#shapeoutlinekind) | The kind of geometry held by a resolved `Fuju.ShapeOutline`. |
| [`Shapes`](#shapes) | Built-in `Fuju.IShape` implementations for rectangles, circles, capsules and vector paths. |
| [`ShowNode`](#shownode) | Creates a subtree while a condition holds and destroys it when the condition stops holding. Created with `UI.Show`. |
| [`Signal<T>`](#signalt) | A single tracked value as an object of its own, for the cases where one piece of state has to be passed around. State normally lives in properties of an `Fuju.Observable`. |
| [`Size`](#size) | A width and a height. |
| [`SpacerNode`](#spacernode) | An empty node that takes a share of a row's or column's free space. Created with `UI.Spacer`. |
| [`SplitGripNode`](#splitgripnode) | The grip that resizes a pane; see `UI.SplitGrip`. |
| [`SplitPanelNode`](#splitpanelnode) | A split panel; see `UI.SplitPanel`. |
| [`SplitPanelStyles`](#splitpanelstyles) | The look of a split panel's divider and of a `UI.SplitGrip`. |
| [`StackLayout`](#stacklayout) | A container that places its children on top of each other, later ones in front. Created with `UI.Stack`. |
| [`StateAttribute`](#stateattribute) | Makes a partial property a state property: the source generator supplies its implementation, `{ get => Get(ref field); set => Set(ref field, value); }`, the same body as a hand-written one. |
| [`StateList<T>`](#statelistt) | A list that reports changes. Every read (count, indexer, enumeration) is tracked as one dependency. |
| [`StorageItem`](#storageitem) | A file or folder the user gave the application: chosen in a `Fuju.FilePicker`, dropped on it, or kept from an earlier run (`StorageItem.Remember`). The application reads and writes it through the item, not through a path. |
| [`Stretch`](#stretch) | How an image fills its node's content box. The names and meanings are WinUI's `Stretch`. |
| [`StretchDirection`](#stretchdirection) | Which way a `Fuju.ViewboxNode` may scale its child relative to its natural size. |
| [`SystemMenuBar`](#systemmenubar) | The application's menus in the system's menu bar: on macOS, the menu bar at the top of the screen. |
| [`SystemNotification`](#systemnotification) | A notification shown by the system: in Notification Centre on macOS, as a toast in the notification centre on Windows, by the desktop's notification service on Linux, in the notification centre on iOS and the notification shade on Android. It has a title, a text, a picture, buttons, and an action that runs when the user activates it. |
| [`SystemPermission`](#systempermission) | A permission the user gives the application to reach something of theirs through the system: a camera, a microphone, the location, a sensor. The feature that uses the thing (a component, or the application) creates one per kind, with its own `Fuju.PermissionSource` for the systems whose frameworks ask, and keeps it for the application's run; Fuju provides the model and the channels only the framework has. Code reads `SystemPermission.Status` (tracked) before it uses what the permission covers. `SystemPermission.Notifications` is Fuju's own, for its `Fuju.SystemNotification`. |
| [`TableViewColumn<T>`](#tableviewcolumnt) | A column of a table; see `UI.TableViewColumn`. |
| [`TableViewColumnHeaderSemantics`](#tableviewcolumnheadersemantics) | What a table's header cell is: a column header (UI Automation HeaderItem, ARIA `columnheader`) with Invoke when the column sorts, and its sort state (`aria-sort`). |
| [`TableViewColumnMenuEventArgs`](#tableviewcolumnmenueventargs) | What a request for a column's menu carries; see `.OnColumnMenu(…)`. |
| [`TableViewColumnReorderedEventArgs`](#tableviewcolumnreorderedeventargs) | What a table reports when the user has moved a column (WinUI's `TableViewColumnReorderedEventArgs`); see `.ReorderColumns(…)`. |
| [`TableViewColumnResizedEventArgs`](#tableviewcolumnresizedeventargs) | What a table reports when the user has given a column another width; see `.OnColumnResized(…)`. |
| [`TableViewDensity`](#tableviewdensity) | How closely a table's header and rows are set (WinUI's `TableViewDensity`). |
| [`TableViewGridLines`](#tableviewgridlines) | Which lines a `UI.TableView` draws between its cells (WinUI's `TableViewGridLinesVisibility`). |
| [`TableViewGroupToggledEventArgs`](#tableviewgrouptoggledeventargs) | What a table reports when a group has been expanded or collapsed; see `.OnGroupToggled(…)`. |
| [`TableViewNode`](#tableviewnode) | The non-generic part of a table, for its internal parts and for accessibility. |
| [`TableViewNode<T, TKey>`](#tableviewnodet-tkey) | A table; see `UI.TableView`. |
| [`TableViewPresenter`](#tableviewpresenter) | How a table looks: its frame, rows, grid lines, current cell and header. The table keeps what they do: layout, virtualization, selection, sorting, the keyboard and accessibility. |
| [`TableViewRowPaint`](#tableviewrowpaint) | What a `Fuju.TableViewPresenter` draws a row from. |
| [`TableViewRowSemantics`](#tableviewrowsemantics) | What a table row is: a data item (UI Automation DataItem, ARIA `row`) at an index of the whole source (`aria-rowindex`, counted from 1 by ARIA, from 0 here, where the header row is 0), selected or not when the table selects; each of its cells carries the same selected state. |
| [`TableViewSemantics`](#tableviewsemantics) | What a table is, for accessibility and tests, kept in its interaction data (`Interaction.Semantics`): UI Automation's DataGrid control type with the Grid, Table and Selection patterns (ARIA's `grid`). |
| [`TableViewSort`](#tableviewsort) | A table's sort order: the columns it sorts by, the first deciding first. Immutable: clicking a header produces a new one (`TableViewSort.Toggle`), which the table reports through its sort binding. |
| [`TableViewSortColumn`](#tableviewsortcolumn) | One column of a table's sort: which column, and in which direction. A column that has an id (`TableViewColumn`) is named by it, so the sort keeps meaning the same column when the columns change; any other is named by its index among `TableViewNode`. |
| [`TextAlignment`](#textalignment) | How lines are placed across the width of their text: see `.TextAlign(...)`. |
| [`TextChange`](#textchange) | One change of a `Fuju.TextDocument`: the characters from `TextChange.Start`, `TextChange.RemovedLength` of them, were replaced by `TextChange.InsertedLength` new ones; in lines, the `TextChange.RemovedLines` lines from `TextChange.FirstLine` are now `TextChange.InsertedLines` lines. |
| [`TextDecorations`](#textdecorations) | Lines drawn with text: see `TextSpan.Underline` and `TextSpan.Strikethrough`. |
| [`TextDirection`](#textdirection) | How the base direction of each paragraph of a text is chosen: see `.TextDirection(...)`. |
| [`TextDocument`](#textdocument) | A plain-text document that text areas edit in place, for documents too large to rebuild as a string on every keystroke: `TextArea(document)`. It is tracked state, like a `Fuju.StateList`: a computation that reads it (`TextDocument.Text`, `TextDocument.Length`, `TextDocument.LineCount`, `TextDocument.GetText`...) runs again after every change; and it reports each change precisely through `TextDocument.TextChanged`, with the range and the lines replaced. |
| [`TextEditMenu`](#texteditmenu) | The commands a text offers, before they are shown: a text box's edit menu or edit bar, or a selection area's. What the function given to `.EditMenu(...)` receives, to add entries of its own or leave some out. |
| [`TextEditorNode`](#texteditornode) | The editor behind `UI.TextField`, `UI.TextArea` and `UI.PasswordBox`. It takes focus, typed text and input-method compositions, draws its text, selection, composition and a blinking caret, scrolls to keep the caret in view, and handles the platform's editing keys, the pointer and the clipboard. |
| [`TextEffect`](#texteffect) | How each grapheme cluster of a range revealed with `TextNode.Reveal` looks, as a function of the time since the reveal: its opacity, translation, scale and colour. Built-in effects are in `Fuju.TextEffects`. |
| [`TextEffectContext`](#texteffectcontext) | What a `Fuju.TextEffect` knows of one grapheme cluster at one moment. |
| [`TextEffectCounts`](#texteffectcounts) | The numbers of clusters, words and lines in a range revealed with a `Fuju.TextEffect`. |
| [`TextEffectState`](#texteffectstate) | How a `Fuju.TextEffect` draws one grapheme cluster: its opacity, translation, scale and colour. |
| [`TextEffectUnit`](#texteffectunit) | What a `Fuju.TextEffect` staggers by: each cluster, each word or each line of a range. |
| [`TextEffects`](#texteffects) | The built-in `Fuju.TextEffect`s, made from a motion and the distances you choose. |
| [`TextFieldEdit`](#textfieldedit) | An edit the user is making to a text field, offered to its `Fuju.TextInputTransformation` before it is applied: the text before, the text the edit proposes and the selection after it. The transformation may change the proposed text and selection, or reject the edit. |
| [`TextFieldPresenter`](#textfieldpresenter) | How the core's text fields look (`TextField`, `TextArea`, `PasswordBox`): the frame around the text, the header above it and the description below, a validation message, and the buttons inside the frame's end (clear, reveal, `EndButton`). The core keeps the editing: the caret and selection, input methods, the keyboard and the clipboard, undo, scrolling, what assistive technology is told. |
| [`TextInputTransformation`](#textinputtransformation) | Filters or rewrites what the user types, pastes, deletes or accepts from an input method in a text field before it changes the field's value: digits only, upper case, a pattern. Set it with `TextModifiers.InputTransformation`. |
| [`TextLine`](#textline) | Where a line of a node's text, its first or its last, is, as distances down from the node's top edge, in logical pixels: what a container aligns by (`Align.Baseline`, `Align.LastBaseline`) and what an inline object sits on. `TextLine.None` for a node without text. |
| [`TextModifiers`](#textmodifiers) | The modifiers of text nodes and text fields. |
| [`TextNode`](#textnode) | Text: one or more paragraphs, plain or with styled spans and links. Created with `UI.Text`. |
| [`TextOutputBuffer`](#textoutputbuffer) | The text a `Fuju.TextOutputTransformation` changes for display: the field's value, and the insertions and replacements to show in its place. |
| [`TextOutputTransformation`](#textoutputtransformation) | Changes how a single-line text field shows its value without changing the value: separators in a date or a phone number, grouping in a card number, a unit after an amount. Set it with `TextModifiers.OutputTransformation`. |
| [`TextSpan`](#textspan) | A stretch of a rich text paragraph with its own weight, slant, size, colour or decorations. Created with `UI.Span` and passed to `UI.Text(params TextSpan[])`; what it does not set it takes from the text node. |
| [`TextWrapping`](#textwrapping) | How text that is wider than its space continues: see `.Wrap(...)`. |
| [`TitleBarStyle`](#titlebarstyle) | Who draws a window's title bar. |
| [`ToggleMenuFlyoutItemEntry`](#togglemenuflyoutitementry) | A menu item with a check mark that a click turns on and off (WinUI's `ToggleMenuFlyoutItem`). |
| [`ToolTipBehaviour`](#tooltipbehaviour) | A tooltip attached with `.ToolTip(...)`, for accessibility and tests. Accessibility: while it shows, the owner's description is the tooltip's text, unless that text is the owner's name; the popup is a tooltip (role tooltip, not focusable). It describes the owner beside the owner's own control behaviour (see `Node.AddSemanticBehaviour`). |
| [`TrayIcon`](#trayicon) | An icon of the application in the system's tray: the status area of the menu bar on macOS, the notification area of the taskbar on Windows, the panel's tray of the desktops that host StatusNotifierItems on Linux. It has an image, a title, a tooltip, a menu and an action, each of which can change while it is shown. |
| [`TreeItemContext`](#treeitemcontext) | A row of a tree, for the `Fuju.ListPresenter` that draws it. |
| [`TreeViewDropPosition`](#treeviewdropposition) | Where a dragged tree item is positioned relative to the hovered target row. |
| [`TreeViewItemSemantics`](#treeviewitemsemantics) | What a tree item is: UI Automation's TreeItem with ExpandCollapse and SelectionItem, and its place in the hierarchy (Level, PositionInSet, SizeOfSet; ARIA's `aria-level`, `aria-posinset`, `aria-setsize`, `aria-expanded`). |
| [`TreeViewNode`](#treeviewnode) | The non-generic part of a tree, for its rows. |
| [`TreeViewNode<T, TKey>`](#treeviewnodet-tkey) | A tree; see `UI.TreeView`. |
| [`TreeViewReorderEventArgs<T>`](#treeviewreordereventargst) | Information about a proposed or completed tree drag-reorder operation. |
| [`TreeViewSemantics`](#treeviewsemantics) | What a tree is: UI Automation's Tree control type with the Selection pattern (ARIA `tree`). |
| [`TypeAhead`](#typeahead) | Moving to an item by typing the start of its text: the characters typed so far and the search for the item they lead to. A control that shows items keeps one and passes it each character typed. |
| [`UI`](#ui) | Factory functions for asynchronous work: `Await`. |
| [`UiDateFormats`](#uidateformats) | Gregorian dates and times for a locale, independent of the process culture. Month and weekday names, long dates and day periods use the interface language. Numeric dates and week starts use the region. |
| [`UiLocale`](#uilocale) | Language and formatting preferences for a window or a subtree. Provide a choice with `node.Provide(UiLocale.Key, choice)`. A signal lets the user change it while the window is open. |
| [`UriLauncher`](#urilauncher) | Opens a URI in the program the system has for it: a web address in the user's default browser, a `mailto:` address in the mail program. |
| [`Validation`](#validation) | A text box's validation: a state and the message shown below the box, as Fluent 2's `Field` shows its `validationMessage`. WinUI has no validation of its own; this is the Fluent 2 design. |
| [`ValidationState`](#validationstate) | What a text box's validation message says about its value; see `Fuju.Validation`. |
| [`VectorPaint`](#vectorpaint) | How a shape in a colour vector path is filled: a solid colour, a linear gradient, or a radial gradient, each with an optional opacity multiplier. |
| [`VectorPath`](#vectorpath) | An immutable vector shape: contours of straight lines and quadratic and cubic Bézier curves, filled with `PaintContext.FillPath` or stroked with `PaintContext.StrokePath` and drawn by `UI.Icon`. Built with a `Fuju.PathBuilder` or parsed from SVG path data with `VectorPath.Parse`. |
| [`ViewboxNode`](#viewboxnode) | A container that scales its single child uniformly to the space it is given. Created with `UI.Viewbox`. |
| [`Window`](#window) | Describes a window an application wants: its title, initial size and content. |
| [`WindowExtension`](#windowextension) | What a feature keeps per window, attached through a `Fuju.WindowExtensionSlot`, when it needs to hear about the window's frames and life: it overrides only the calls it uses. |
| [`WindowExtensionSlot<T>`](#windowextensionslott) | The key of something a feature keeps per window, such as the stack of a window's toasts: one static instance per feature (`static readonly WindowExtensionSlot<MyState> s_slot = new();`), read with `WindowHost.GetOrCreateExtension`. There is no global registry: a feature an application never uses leaves no slot and no type behind in a Native AOT binary. |
| [`WindowHost`](#windowhost) | The window's semantic tree: connecting it to the platform, flushing it after frames, popups' share in it. |
| [`WindowInputObserver`](#windowinputobserver) | A `Fuju.WindowExtension` that also hears of everything the user does in the window: the pointer, scrolling, a pinch, the keyboard, text and an input method, a drop, and an assistive technology's actions. It only listens: it cannot handle or stop an input, and what the application does by itself (scrolling, moving focus, setting a value) is not reported. It overrides only the calls it uses, and is attached as any extension is (`WindowHost.GetOrCreateExtension`). |
| [`WindowNode`](#windownode) | A desktop window that exists while a condition holds. Created with `UI.ShowWindow`. |
| [`WindowState`](#windowstate) | How a window is shown: normally, maximised, minimised or full screen. |
| [`WindowsBackdrop`](#windowsbackdrop) | A material on Windows, in Microsoft's vocabulary: which material and, for acrylic, its tint. |
| [`WindowsMaterial`](#windowsmaterial) | Windows' system backdrop materials (Windows 11), by Microsoft's names. |
| [`WrapLayout`](#wraplayout) | A container that places its children one after another along an axis and starts a new line when the next child would not fit. Created with `UI.Wrap`. |

## AbsoluteLayout

`sealed class AbsoluteLayout : Layout`

A container that positions each child by explicit edge offsets (`.Start`, `.Top`, `.End`, `.Bottom`, `.At`) and optional `.ZIndex` stacking order, as WinUI's `Canvas` panel does. Created with `UI.Absolute`.

**Constructors**

- `AbsoluteLayout()`: Creates an empty absolute layout container.

**Methods**

- `protected override Node? HitTestChildren(float lx, float ly)`: (Inherited documentation.)
- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)
- `void Add(Node child)`: Appends a child.


## Align

`enum Align : byte`

How children are placed across a container's axis, on both axes of a `Fuju.StackLayout` or within a grid cell. Horizontally, start and end follow the layout direction.

**Fields**

- `Baseline = 4`: By the first line of text (`Node.FirstLine`), across a row, a line of a horizontal wrap and a row of a grid: the baselines of the children that show text on one line, and a child without text (an icon, a box) centred on the middle of that line's letters. The group these children form (`Fuju.BaselineGroup`) is centred, as a whole, in a row, line or grid row taller than it. Where a container does not align by baselines (a column, a stack, horizontally in a grid) it is `Align.Start`.
- `Center = 1`: Centred.
- `End = 2`: At the end: the bottom, or horizontally the end edge (right, or left in mirrored layout).
- `LastBaseline = 5`: As `Align.Baseline`, but by the child's last line of text (`Node.LastLine`): a button, a total or a unit beside the end of a text of several lines. It joins the same group, so a child aligned by its last line and one aligned by its first can share a baseline. Where a container does not align by baselines it is `Align.End`, as in CSS.
- `Start = 0`: At the start: the top, or horizontally the start edge (left, or right in mirrored layout).
- `Stretch = 3`: Stretched to fill the available space, where it is bounded and known before the child is measured (each container says when that is).


## App

`abstract class App`

An application. Derive from it, describe the main window in `App.MainWindow`, and start it with `App.Run`.

**Constructors**

- `protected App()`

**Properties**

- `IImageDecoder? ImageDecoder { get; }`: The image decoder of the platform the application runs on (`IPlatform.ImageDecoder`), the very instance its own windows decode with, or `null` where that platform has none; for a platform package that shows the application on another platform (`App.OpenMainWindow`) and decodes its windows' images with the system's decoder. Reachable while the application runs, with or without a window open.
- `ITextSystem TextSystem { get; }`: The text system of the platform the application runs on, the very instance its own windows lay text out with, for a platform package that shows the application on another platform (`App.OpenMainWindow`) and measures with the system's fonts what its own text system lacks (Chinese, Japanese, Korean, emoji). Reachable while the application runs, with or without a window open.
- `bool HasOpenWindows { get; }`: Whether the application has a window open (shown or hidden): `false` while it runs without one, on macOS after its last window closed or kept alive by a tray icon elsewhere, and while no application runs. `App.OnLastWindowClosed` and `App.OnWindowReopened` are called when it changes. Not tracked.
- `bool ShowsInDock { get; set; }`: On macOS, whether the application is shown in the Dock, the application switcher (Cmd+Tab) and, while it is in front, the menu bar; `true` by default. Set it before the application runs (in the constructor) to start out of the Dock, or while it runs to change it. Out of the Dock (AppKit's accessory activation policy) the application has no Dock icon and no menu bar of its own, and the Dock's reopen request cannot come; its windows still show, and `AppWindow.Activate` still brings one to the front when the user asks through a tray icon or a notification. On Windows, Linux and the web, where an application is shown by its windows, setting it does nothing and it reads `true` while the application runs.
- `protected virtual bool QuitsWithLastWindow { get; }`: Whether the application ends when its last window closes on a system whose convention is to keep it running (macOS, where it otherwise stays in the Dock until the user quits it). Override it to return `true` for a utility that has nothing to do without its window. On Windows, Linux and the web the application ends with its last window either way, unless a shown `Fuju.TrayIcon` has `TrayIcon.KeepsApplicationRunning`. `false` by default.
- `static App Current { get; }`: The application that is running (inside `App.Run`).

**Events**

- `event Action? Ending`: Raised on the UI thread when the application ends, before the windows still open close, for a platform package that shows the application on another platform (`App.OpenMainWindow`) and tells its user so (a last message to a browser page while the connection is open) rather than that one window was closed.

**Methods**

- `Task<bool> Quit(int exitCode = 0)`: Asks every window to close as its close button would (each window's `Window.CanClose` or `Window.CanCloseAsync`, the most recently opened first, one at a time) and, if all agree, ends the application: the windows close and `App.Run` returns. If one refuses, nothing closes and the task's result is `false`. Quitting while a quit is being asked returns the same task. Cmd+Q and the Dock's Quit on macOS, and a log-off on Windows, come here when any window has a question to ask.
- `WindowHost OpenMainWindow(IPlatform platform)`: Opens the window `App.MainWindow` describes on another platform beside the application's own, for a platform package that shows the application somewhere else as well (in a browser, say); call it while the application runs, typically from `App.OnStarted`. The other platform runs its work on the UI thread through the main window's `AppWindow.Post` (on a platform without windows of its own, through that platform's `IPlatform.Post`), and its window has its own text system, clipboard, appearance and input.
- `protected abstract Window MainWindow()`: Describes the window the application opens at start.
- `protected static Window Window(string title, Func<Node> content)`: Describes a window of the default size.
- `protected static Window Window(string title, Size size, Func<Node> content)`: Describes a window.
- `protected virtual void OnLastWindowClosed()`: Called on the UI thread when the application's last window has closed and the application runs on without one (on macOS by default, elsewhere while a tray icon keeps it running); outside every window's code. The default does nothing. An application that lives in the menu bar sets `App.ShowsInDock` to `false` here.
- `protected virtual void OnOpenFiles(StorageItem[] items)`: Called on the UI thread when the system asks the application to open files or folders: those it was started with (a double-click in the file manager, "Open with", `open` on macOS, a document opened in the application on iOS or Android), once, right after `App.OnStarted`; and those it is given while it runs (a file dropped on its Dock icon or opened again in it on macOS, iOS and Android). The default does nothing.
- `protected virtual void OnStarted()`: Called once, on the UI thread, when the application has started: the platform is ready and the main window is open (its content built, its first frame not yet shown). Code here runs in the main window's scope, as its `Build` does: `AppWindow.Current` is the main window, and an `await` resumes on the UI thread for as long as the main window is open. The default does nothing.
- `protected virtual void OnUnhandledException(Exception exception)`: Called on the UI thread with an exception that escaped asynchronous work: an asynchronous event handler, an asynchronous stream consumed through `Inbox.Consume`, a callback registered on a scope's cancellation token. Cancellation of the work's own scope is not reported.
- `protected virtual void OnWindowReopened()`: Called on the UI thread when a window opens while the application had none: the main window opened again by `App.ShowMainWindow` or by a click on the Dock icon on macOS. It runs in the new main window's scope, before the window is brought to the front. The default does nothing.
- `static AppSession Start(App app, IPlatform platform)`: Starts an application session on a platform without entering a blocking event loop, for hosts whose lifecycle is driven by the operating system (Android `Activity`, iOS `UIScene`, the browser). Call `AppSession.OpenMainWindow` once the platform is ready to create surfaces, and dispose the returned session when the host ends.
- `static int Run(App app, IPlatform platform)`: Runs an application on a platform: opens its main window once the platform is ready and returns when the event loop ends, which happens when the last window closes (unless a shown `Fuju.TrayIcon` has `TrayIcon.KeepsApplicationRunning`) or when the platform is told to quit (`IPlatform.Quit`, or Cmd+Q on macOS). Windows still open at that point are closed and their trees torn down, and tray icons removed, before this method returns. On a platform without windows of its own (`IPlatform.HasWindows` is `false`) the application starts without a main window (see `App.OnStarted`) and runs until it quits or the platform's loop ends.
- `void ShowMainWindow()`: Brings the main window to the user: activates it (`AppWindow.Activate`) if it is open, shown or hidden, and otherwise opens it again from `App.MainWindow`, with the state the application keeps (its `Window.Control` and its components' own state are whatever the description gives), and brings it to the front. What a tray icon's "Show" and a click on the Dock icon do. On a platform without windows of its own (`IPlatform.HasWindows` is `false`) it does nothing.


## AppLifecycle

`static class AppLifecycle`

The application's lifecycle as its system reports it: whether the user can see it and is working with it, whether the system has suspended it (`AppLifecycle.State`), and the system's warnings that memory is short (`AppLifecycle.MemoryWarning`). Each window's own part is `AppWindow.IsOnScreen`.

**Properties**

- `static AppState State { get; }`: Where the application stands now: `AppState.Active` while one of its windows can be seen and has the keyboard focus, `AppState.Inactive` while one can be seen and none has it, `AppState.Background` while none can be seen, and `AppState.Suspended` while the system stops running it. Tracked; read on the UI thread. `AppState.Background` while no application or window runs.

**Events**

- `static event Action<bool>? MemoryWarning`: Raised on the UI thread when the system warns that memory is short, given whether the shortage is critical (the system is about to end applications to free memory). Give back what can be made again: caches, decoded images that are not shown, buffers kept for later. The core gives back the decoded images no node shows (half of them, or all of them when critical) before the handlers run.


## AppSession

`sealed class AppSession : IDisposable`

A running application session started by `App.Start`, for platforms whose event loop is owned by the host rather than entered through `App.Run`. Disposing it tears down any open windows and restores process-wide state.

**Constructors**

None that is public or protected.

**Properties**

- `int ExitCode { get; }`: The exit code passed to `App.Quit`, or zero.

**Methods**

- `void Dispose()`: Ends the session: raises `App.Ending`, tears down any open windows and restores process-wide state.
- `void OpenMainWindow()`: Opens the application's main window from `App.MainWindow` and calls `App.OnStarted` once the platform is ready. On a platform without windows of its own (`IPlatform.HasWindows` is `false`) it starts the application without one: it calls `App.OnStarted` outside every window. Calling it again does nothing.
- `void OpenNewWindow()`: Opens another window from `App.MainWindow`, beside the windows already open, for a system that asks the application for a new window of its own accord: the user opens a new window of the application from iPadOS's menus, or the system brings back a window the application did not ask for. Before the main window has opened it opens the main window, as `AppSession.OpenMainWindow` does. The window is one of the application's windows like any other: the application ends when the last of them closes. On a platform without windows of its own it opens nothing.


## AppSettings

`static class AppSettings`

The application's settings: small typed values kept across runs in the place each system keeps them (see `Platform.IPlatformSettingsStore`), read and written as tracked state.

**Methods**

- `static Setting<bool> Bool(string key, bool defaultValue = false)`: A setting holding a Boolean.
- `static Setting<double> Double(string key, double defaultValue = 0)`: A setting holding a number.
- `static Setting<int> Int(string key, int defaultValue = 0)`: A setting holding an integer.
- `static Setting<string> String(string key, string defaultValue = "")`: A setting holding a string.


## AppState

`enum AppState : byte`

Where the application stands with the user and the system (`AppLifecycle.State`), from the least present to the most: the values are ordered, so `State >= AppState.Inactive` asks whether a window can be seen.

**Fields**

- `Active = 3`: A window of the application can be seen and has the keyboard focus: the user is working with it.
- `Background = 1`: None of the application's windows can be seen: each is hidden, minimised, or occluded as the system reports it (`AppWindow.IsOnScreen`), or the application has none open. On iOS and Android, and in a browser, the system may suspend or end the application from here without further notice, so what must be kept is saved here.
- `Inactive = 2`: A window of the application can be seen, but none has the keyboard focus: another application is in front, or the system shows something over it (the control centre on iOS, the notification shade on Android).
- `Suspended = 0`: The system has stopped running the application's code, or is about to: the computer is going to sleep, or the browser freezes the page. Nothing of the application runs until it resumes.


## AppWindow

`sealed class AppWindow : Observable`

An open window as application code sees it: its title, size, position and state as tracked state, and what the window offers the code inside it (closing it, the clipboard, announcements, its backdrop, its title bar, its layout direction and theme, focus). Reach it with `AppWindow.Current` from any code the framework runs for a window (a `Build`, a binding, any event handler, an `await` continuation), or with `AppWindow.Of`.

**Constructors**

- `AppWindow()`: Creates a control, to give to a window with `Window.Control`.

**Properties**

- `Backdrop Backdrop { get; set; }`: What shows behind the content (see `Fuju.Backdrop`); tracked. Starts as `Window.Backdrop`; setting it changes the material while the window is open.
- `IClipboard? Clipboard { get; }`: The system clipboard, or `null` where the platform has none or the window is not open.
- `Insets KeyboardInsets { get; }`: The area along each edge of the window currently covered by an on-screen keyboard, in logical pixels, resolved for the window's `AppWindow.Direction`; tracked.
- `Insets SafeAreaInsets { get; }`: The area along each edge of the window obscured by system bars, display cutouts or rounded corners, in logical pixels, resolved for the window's `AppWindow.Direction`; tracked.
- `Insets TitleBarInsets { get; }`: With a custom title bar, how much of the title bar's start and end the system's own window buttons cover, which the application's title bar keeps clear of (macOS's traffic lights: start in left-to-right layout, end when mirrored); tracked, as it changes with full screen and the direction. Only `Insets.Start` and `Insets.End` are used. Zero where the application draws every button or the system draws the title bar.
- `LayoutDirection Direction { get; set; }`: The layout direction of the whole window: what its root inherits; tracked. Starts as `Window.Direction`; setting it lays the window out again, mirrored.
- `NativeGraphicsDevice GraphicsDevice { get; }`: The native graphics device backing this window while it is open, or `default` when unavailable.
- `NativeWindow? Native { get; }`: The window system's objects behind this window while it is open: a `Platform.Win32NativeWindow`, `Platform.AppKitNativeWindow`, `Platform.X11NativeWindow` or `Platform.WaylandNativeWindow`, for calling the system's own interfaces. `null` where the platform offers none (iOS, Android, the web, a test platform) and while the window is not open.
- `Node? FocusedNode { get; }`: The node that has focus in the window, if any. Not tracked.
- `Point Position { get; set; }`: The content's top-left corner, in logical pixels from the top-left of the primary screen's work area.
- `Point WindowButtonsOffset { get; set; }`: With a custom title bar, how far the system's own window buttons are moved from where the system puts them, in logical pixels: `Point.X` inward from the edge they sit at, `Point.Y` downward; tracked. Starts as `Window.WindowButtonsOffset`; setting it moves them while the window is open, and `AppWindow.TitleBarInsets` follows. On macOS it moves the traffic lights; elsewhere it does nothing.
- `Size MaxSize { get; set; }`: The largest content size the user may resize to; zero in a direction for no limit.
- `Size MinSize { get; set; }`: The smallest content size the user may resize to; zero in a direction for no limit.
- `Size Size { get; set; }`: The content size, in logical pixels.
- `Theme Theme { get; }`: The window's theme now: the application's theme (`Theming.AppTheme`) for the system's appearance; tracked, so a binding that reads it follows light, dark and high contrast. A subtree under `.Theme(...)` uses another.
- `TitleBarStyle TitleBar { get; }`: Who draws the title bar: `Window.TitleBar`, fixed when the window opens.
- `WindowState State { get; set; }`: Normal, maximised, minimised or full screen.
- `bool HasAssistiveTechnology { get; }`: Whether an assistive technology (a screen reader, voice control, switch access) reads the window; tracked. For what the accessibility tree cannot do by itself: leaving controls on screen that otherwise hide after a while, or offering a list beside a canvas.
- `bool IsAlwaysOnTop { get; set; }`: Whether the window stays above windows that are not.
- `bool IsFocused { get; }`: Whether the window has keyboard focus: it is the window that receives key presses. Not tracked.
- `bool IsOnScreen { get; }`: Whether the user can see the window now, as far as its system says; tracked. `false` while it is hidden (`AppWindow.IsVisible`), minimised, or occluded as the system reports it: covered whole or on a space that is not shown on macOS, cloaked on another virtual desktop or found occluded on Windows, suspended by a Wayland compositor or hidden by an X11 window manager, its scene or activity in the background on iOS and Android, its tab not shown on the web; and while it is not open. A window covered by others counts as seen on Windows and X11, which do not report it.
- `bool IsOpen { get; }`: Whether the window is open: the control is attached to a window that has not closed.
- `bool IsVisible { get; set; }`: Whether the window is on the screen; tracked. `false` while it is hidden with `AppWindow.Hide` (or opened hidden, `Window.Hidden`); setting it hides or shows the window, as `AppWindow.Hide` and `AppWindow.Show` do. Written before the window opens, it is what the window opens with.
- `bool SupportsVideoHardwareBuffers { get; }`: Whether this window's `Graphics.VideoTexture`s also take Android hardware buffers (`VideoTexture.Update`): on Android, where the renderer is on Vulkan.
- `bool SupportsVideoTexture { get; }`: Whether this window's renderer draws `Graphics.VideoTexture`s (on Linux and Android, wgpu's).
- `bool SystemDrawsWindowButtons { get; }`: Whether the system draws the window's buttons (close, minimise, maximise): always with the system's title bar, and with a custom one where the system keeps its own (macOS). Where it is `false`, a custom title bar draws them itself with `.WindowButton(...)`. `true` also where windows have no such buttons (Android, iOS), so that a custom title bar draws none there. Tracked.
- `nint NativeHandle { get; }`: The operating system's native handle for this window (`HWND` on Windows, `NSWindow` on macOS, the `wl_surface` under Wayland and the window's XID under X11), or `0` when unavailable or closed.
- `static AppWindow Current { get; }`: The window whose code is running now: the window of the current component's scope (its `Build`, its bindings and effects, an `await` continuation in it), else the window whose event is being handled. Every handler the framework invokes (a click, a key, a shortcut, a menu item, an accessibility action, a context request, a scroll) runs with one. In a popup's content it is the window that opened the popup. An `await` continuation keeps the original window after unmount, until that window closes. Use `AppWindow.TryGetCurrent` when the window may have closed.
- `string Title { get; set; }`: The title.

**Methods**

- `AccessibleElement? ReadAccessibility()`: The window's semantic tree as assistive technologies see it; see `WindowHost.ReadAccessibility`.
- `ExternalTexture CreateExternalTexture(in ExternalTextureDescriptor descriptor)`: Imports a native GPU surface into this window's renderer for zero-copy drawing.
- `IDisposable OnFrameTick(Func<long, bool> callback)`: Registers a frame-tick callback driven by the window's VSync animation loop.
- `IDisposable OnFrameTick(Func<long, bool> callback, float framesPerSecond)`: Registers a frame-tick callback for content that changes at a rate of its own (a video): while it is all that moves, the window asks the display for that many frames a second and no more, and a display that adapts its refresh rate slows down to match (see `IPlatformWindow.SetFrameRateHint`). While anything else moves too, the rate is what that needs, if more.
- `Task<bool> Close()`: Closes the window as its close button would: asks `Window.CanClose` or `Window.CanCloseAsync` first, and closes it if the answer is yes. The window's tree is torn down once the platform reports it closed.
- `TimeSpan RecommendedTimeout(TimeSpan original, TimeoutContent content)`: How long a message that goes away by itself (a snack bar, a toast, a status that clears) should stay: the user's accessibility timeout where the system has one and it is longer than `original` (on Android, by what the message shows; on Windows, "Dismiss notifications after"), else `original`, as on the other systems and in a window that is not open.
- `VideoTexture CreateVideoTexture(int width, int height, VideoPixelFormat format = VideoPixelFormat.Nv12)`: Creates a texture for video frames written as NV12 or YUY2 samples and turned into RGB on the GPU.
- `bool BeginWindowDrag()`: Asks the window system to move the window with the pointer press in progress, as a press on a node marked with `.WindowDrag()` or on the system's title bar does. Call it from a pointer handler while the press is held, once the pointer has moved far enough to tell a drag from a click, say. The call returns at once; the system moves the window until the press is released, with its own snapping, and the application receives no release for that press. When the platform accepts, the press is given to the system as `AppWindow.GivePressToSystem` gives it: no click follows, and nodes under the pointer receive a pointer cancel. macOS (`performWindowDragWithEvent:`), Windows (the title bar's move loop), X11 (`_NET_WM_MOVERESIZE`) and Wayland (`xdg_toplevel.move`) move the window; iOS, Android and the web have no such move, and the call does nothing there. Once the move ends `AppWindow.Position` is where the window went, except on Wayland, which does not report window positions.
- `bool GivePressToSystem()`: Gives the primary press in progress (a mouse button, a finger, a pen) to the window system, for an application that starts a system interaction with it itself, through `AppWindow.Native` (moving the window with the system's own call, say). The press ends on Fuju's side: no click follows, nodes under the pointer receive a pointer cancel, the platform lets go of any capture or grab it holds for the press, and the press's release, if the system still sends one, is not delivered. `AppWindow.BeginWindowDrag` gives the press in the same way.
- `bool MoveFocus(bool backward = false)`: Moves focus to the next (or previous) focusable node in traversal order, as `Tab` does.
- `bool SupportsExternalTexture(ExternalTextureKind kind)`: Reports whether this window's renderer can import external GPU surfaces of the given kind.
- `static AppWindow Of(Node node)`: The window a node is in (for a node in a popup, the window that opened the popup).
- `static AppWindow Of(Scope scope)`: The window a scope belongs to: the window of the component, `Show` branch or `For` item that owns it.
- `static bool TryGetCurrent(out AppWindow? window)`: Gives the window whose code is running now, as `AppWindow.Current` does, and says whether there is one: code that also runs outside every window asks here instead of catching `AppWindow.Current`'s exception.
- `ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat)`: The DRM format modifiers with which this window's renderer imports a `ExternalTextureKind.DmaBuf` of a format, for a component to offer its producer (PipeWire's format negotiation, say): on Linux, where the renderer is on Vulkan and the driver imports DMA-BUFs. Empty when it imports none.
- `void Activate()`: Brings the window to the front and gives it the keyboard focus: shows it first if it is hidden, and restores it if it is minimised. What the user is doing decides, by each system's rules for taking the focus: in response to the user's click on the application's tray icon, its notification, its Dock icon or its own content the window comes to the front; otherwise the system may only show it and draw the user's attention to it (Windows flashes its taskbar button, a Wayland compositor may mark it as wanting attention). Does nothing while the window is not open, except that a window that has not opened yet opens shown.
- `void Announce(string message, LiveRegion urgency = LiveRegion.Polite)`: Announces a message to assistive technologies (a screen reader reads it) without moving focus: "Saved", "3 results". Does nothing while no assistive technology is attached or the window is not open.
- `void Hide()`: Hides the window. It stays open: its content, state, size and position are kept, its code keeps running, and the application does not end because of it. It leaves the screen and the system's lists of windows (the taskbar, the window switcher, the Dock's window list), and its popups close. `AppWindow.Show` or `AppWindow.Activate` brings it back. Where the system cannot hide a window, it stays on the screen; see the guide's per-system table.
- `void Maximize()`: Maximises the window.
- `void Minimize()`: Minimises the window.
- `void Post(Action action)`: Queues an action to run on the UI thread. May be called from any thread. For native code that reports on threads of its own (an engine's event loop, a decoder), the action runs outside any component's scope. It can run for as long as the application runs, including after this window has closed.
- `void Restore()`: Restores the window to its normal state.
- `void Show()`: Shows a hidden window again where it was, with its size and state, without taking the keyboard focus from the window that has it. To bring it to the front and type into it, use `AppWindow.Activate`.
- `void ToggleFullScreen()`: Makes the window full screen, or restores it.


## AsyncModifiers

`static class AsyncModifiers`

Behaviours that start asynchronous work: `.Clickable(async () => ...)` and `.Clickable(command)`.

**Methods**

- `static T Clickable<T>(this T node, Command command) where T : Node`: Executes a command when the node is clicked, in the node's scope, and binds whether the node is enabled to `Command.CanExecute`.
- `static T Clickable<T>(this T node, Func<CancellationToken, Task> onClick) where T : Node`: Starts an asynchronous handler when the node is clicked, passing it a token that is cancelled when the node's scope is disposed. While it runs the node is disabled, so it cannot be re-entered; failures go to `App.OnUnhandledException`.
- `static T Clickable<T>(this T node, Func<Task> onClick) where T : Node`: Starts an asynchronous handler when the node is clicked. While it runs the node is disabled, so it cannot be re-entered; failures go to `App.OnUnhandledException`.


## AwaitNode<T>

`sealed class AwaitNode<T> : Node`

Shows the state of a `Fuju.Resource` as UI structure: one subtree while it loads, one when it failed, one for its value. Created with `UI.Await`.

**Constructors**

None that is public or protected.

**Properties**

- `Resource<T> Resource { get; }`: The resource whose state the node shows.
- `bool KeepsContentWhileReloading { get; set; }`: Whether the content stays while the resource loads again, instead of giving way to the loading subtree: a list that refreshes keeps its scroll position and focus until the new value comes, and beyond if the value is equal to the one shown. Another value rebuilds the content from it, and a failure shows the error subtree. The first load, and one after a failure, show the loading subtree. Off by default. Set with `.KeepContentWhileReloading()`.


## Backdrop

`readonly struct Backdrop : IEquatable<Backdrop>`

What shows behind a window's content, or behind a popup's content shape: the solid colour, nothing (transparent), or a material of a particular system, stated for each system in that system's own vocabulary.

**Properties**

- `IOSBackdrop IOS { get; init; }`: The material on iOS and iPadOS; none (the solid colour) by default.
- `LinuxBackdrop Linux { get; init; }`: The material on Linux; none (the solid colour) by default.
- `MacBackdrop MacOS { get; init; }`: The material on macOS; none (the solid colour) by default.
- `WindowsBackdrop Windows { get; init; }`: The material on Windows; none (the solid colour) by default.
- `bool IsSolid { get; }`: Whether no system has a material stated and it is not transparent: the solid colour everywhere.
- `bool IsTransparent { get; }`: Whether this is `Backdrop.Transparent`.
- `static Backdrop Solid { get; }`: The solid colour on every system: the window's background, or for a popup its content's own background.
- `static Backdrop Transparent { get; }`: Nothing, on every system: the surface is transparent and what is behind the window shows through where the content does not paint. Meaningful for windows; a popup's content paints its own background.

**Methods**

- `bool Equals(Backdrop other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Backdrop left, Backdrop right)`: Whether two backdrops differ.
- `static bool operator ==(Backdrop left, Backdrop right)`: Whether two backdrops are equal.


## Background

`static class Background`

Runs work on the thread pool: `var result = await Background.Run(() => Compute(input));`. The code after the `await` is back on the UI thread.

**Fields**

- `const string TrackingSwitch = "Fuju.Background.TrackPending"`: The runtime switch that turns on `Background.PendingCount`.

**Properties**

- `static int PendingCount { get; }`: The number of operations started with `Run` on the UI thread whose results have not been handed back to the UI thread yet. This includes work finishing after its caller unmounted. Read it on the UI thread.

**Methods**

- `static Task Run(Action work)`: Runs an action on the thread pool.
- `static Task Run(Action<CancellationToken> work)`: Runs an action on the thread pool, passing it the current scope's cancellation token.
- `static Task Run(Func<CancellationToken, Task> work)`: Runs asynchronous work on the thread pool, passing it the current scope's cancellation token.
- `static Task Run(Func<Task> work)`: Runs asynchronous work on the thread pool; its awaits stay on the thread pool.
- `static Task<T> Run<T>(Func<CancellationToken, T> work)`: Runs a function on the thread pool, passing it the current scope's cancellation token.
- `static Task<T> Run<T>(Func<CancellationToken, Task<T>> work)`: Runs asynchronous work on the thread pool, passing it the current scope's cancellation token.
- `static Task<T> Run<T>(Func<T> work)`: Runs a function on the thread pool and returns its result.
- `static Task<T> Run<T>(Func<Task<T>> work)`: Runs asynchronous work on the thread pool and returns its result.


## BaselineGroup

`struct BaselineGroup`

Children placed side by side that align by their first line of text (`Align.Baseline`), gathered to find where each one goes: what a row, a line of a wrap and a row of a grid use, for a container of one's own to place children the same way. The group's top is at zero.

**Constructors**

- `BaselineGroup(PixelGrid grid)`: Creates an empty group whose places are on a grid.

**Properties**

- `bool IsEmpty { get; }`: Whether no child has been added.
- `float Baseline { get; }`: The shared baseline, down from the group's top.
- `float Height { get; }`: The group's height: the lowest bottom of its children where `BaselineGroup.TopOf` puts them; zero when it is empty. Children whose heights are on the grid (every measured node's is) end exactly there.

**Methods**

- `float OffsetIn(float extent)`: How far down the group's top goes to centre the group in an extent taller than it: half the free space, rounded to the grid once, so that every child moves alike and distances inside the group do not change; zero when the extent is not taller than the group, which then stays at the top.
- `float TopOf(TextLine line, float height)`: Where the top of a child added with this line and height goes, down from the group's top.
- `void Add(TextLine line, float height)`: Adds a child, measured.


## Binding<T>

`sealed class Binding<T> : Computation`

Writes the value of a tracked function into a node, again whenever what it reads changes: what every `Func` form of a modifier is made of, for a node of one's own. The value and the write are given separately so that the write can be a static lambda and nothing is captured.

**Constructors**

None that is public or protected.

**Methods**

- `static void Start(object target, Func<T> value, Action<object, T> apply)`: Creates a binding in the current scope and applies it once immediately.


## CanvasNode

`sealed class CanvasNode : Node`

A node the application paints itself, with a callback that draws through a `Graphics.CanvasContext`: a chart, a gauge, a custom shape. Created with `UI.Canvas`.

**Constructors**

- `CanvasNode(Action<CanvasContext> paint)`: Creates a canvas that paints with a callback.

**Methods**

- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)
- `void Invalidate()`: Has the callback run again in the next frame, for a drawing that depends on data that is not tracked.


## CheckableBehaviour

`sealed class CheckableBehaviour : ISemanticBehaviour`

What a checkable node is, for accessibility and tests: its current state and how it changes. Attached by `.Checkable(...)`, which keeps it in the node's interaction data (`Interaction.Semantics`).

**Constructors**

None that is public or protected.

**Properties**

- `bool IsThreeState { get; }`: Whether the node cycles through the indeterminate state.
- `bool? State { get; }`: The state: checked, unchecked, or `null` for indeterminate. Reading it is tracked.

**Methods**

- `void SetState(bool? state)`: Sets a state directly, as the keypad's `+` and `-` do on a two-state checkbox.
- `void Toggle()`: Moves to the next state, as a click does: unchecked to checked; checked to indeterminate if the node has three states, else to unchecked; indeterminate to unchecked (WinUI's `ToggleButton.OnToggle`).


## CollapsibleNode

`sealed class CollapsibleNode : Layout, IAnimator`

Content that slides in and out by its height; see `UI.Collapsible`.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsExpanded { get; }`: Whether the content is expanded, or on its way there.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)


## Color

`readonly struct Color : IEquatable<Color>`

A colour with straight (non-premultiplied) alpha. Components are in the sRGB transfer curve and range from 0 to 1.

**Constructors**

- `Color(float R, float G, float B, float A)`: Creates a colour from components between 0 and 1.

**Properties**

- `float A { get; init; }`: The alpha component; 1 is opaque.
- `float B { get; init; }`: The blue component.
- `float G { get; init; }`: The green component.
- `float R { get; init; }`: The red component.
- `static Color Black { get; }`: Opaque black.
- `static Color Transparent { get; }`: Fully transparent.
- `static Color White { get; }`: Opaque white.

**Methods**

- `Color WithAlpha(float alpha)`: Returns this colour with a different alpha.
- `bool Equals(Color other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Color Argb(uint argb)`: Creates a colour from a `0xAARRGGBB` value, the order XAML's `#AARRGGBB` writes.
- `static Color Hex(uint rgb)`: Creates an opaque colour from a `0xRRGGBB` value.
- `static Color Rgb(byte r, byte g, byte b)`: Creates an opaque colour from 8-bit components.
- `static Color Rgba(byte r, byte g, byte b, byte a)`: Creates a colour from 8-bit components.

**Operators**

- `static bool operator !=(Color left, Color right)`: Whether two colours differ.
- `static bool operator ==(Color left, Color right)`: Whether two colours are equal.


## ColorPathBuilder

`sealed class ColorPathBuilder`

Builds a multi-colour or gradient `Fuju.VectorPath` from layered shapes and `Fuju.VectorPaint` fills.

**Constructors**

- `ColorPathBuilder()`

**Properties**

- `Rect ViewBox { get; set; }`: The `VectorPath.ViewBox` of the paths built; `VectorPath.DefaultViewBox` unless set.
- `bool MirroredWhenRightToLeft { get; set; }`: The `VectorPath.MirroredWhenRightToLeft` of the paths built.

**Methods**

- `ColorPathBuilder Add(PathBuilder shape, VectorPaint paint)`: Adds the shape currently held in `shape` painted with `paint`.
- `ColorPathBuilder Add(PathBuilder shape, params VectorPaint[] paints)`: Adds the shape currently held in `shape` painted with stacked `paints`.
- `ColorPathBuilder Add(VectorPath shape, VectorPaint paint)`: Adds a filled shape painted with `paint`.
- `ColorPathBuilder Add(VectorPath shape, params VectorPaint[] paints)`: Adds a filled shape painted with stacked `paints` composited over one another with shared coverage.
- `ColorPathBuilder Clear()`: Removes every shape added so far so the builder can be reused.
- `VectorPath ToPath()`: Produces an immutable multi-colour `Fuju.VectorPath` (`VectorPath.IsColor` is `true`).


## ColumnLayout

`sealed class ColumnLayout : LinearLayout`

A container that places its children from top to bottom. Created with `UI.Column`.

**Constructors**

- `ColumnLayout()`: Creates an empty column.

**Methods**

- `void Add(Node child)`: Appends a child.


## Command

`sealed class Command : Observable`

An asynchronous action with tracked state: whether it is running, whether it can run, and how its last execution failed. Bound to a button (`Button("Save", Save)`), it enables and disables the button by itself.

**Constructors**

- `Command(Func<CancellationToken, Task> execute, Func<bool>? canExecute = null, CommandReentrancy reentrancy = CommandReentrancy.Disallow)`: Creates a command whose action takes a cancellation token.
- `Command(Func<Task> execute, Func<bool>? canExecute = null, CommandReentrancy reentrancy = CommandReentrancy.Disallow)`: Creates a command.

**Properties**

- `CommandReentrancy Reentrancy { get; }`: What executing the command while it runs does.
- `Exception? Error { get; }`: How the last execution failed, or `null`. Tracked.
- `bool CanExecute { get; }`: Whether executing now would start an execution: the `canExecute` condition holds and, under `CommandReentrancy.Disallow`, the command is not running. Tracked.
- `bool IsRunning { get; }`: Whether an execution is running. Tracked.

**Methods**

- `Task ExecuteAsync()`: Starts an execution in the current scope if `Command.CanExecute` holds, and returns a task that completes when it ends. The task does not fail: a failure is in `Command.Error`.
- `void Cancel()`: Cancels every running execution through its token. Each ends when its action observes that.
- `void ClearError()`: Clears `Command.Error`.
- `void Execute()`: Starts an execution in the current scope if `Command.CanExecute` holds; otherwise does nothing.


## CommandReentrancy

`enum CommandReentrancy : byte`

What a `Fuju.Command` does when it is executed while it is already running.

**Fields**

- `Allow = 2`: Executions run side by side. `Command.IsRunning` is true while any of them runs.
- `CancelPrevious = 1`: Requests cancellation of the previous action and starts the next one immediately. The previous action still counts as running until it finishes, but its outcome is ignored. For searches and refreshes, where only the latest request matters.
- `Disallow = 0`: The new execution is ignored, and `Command.CanExecute` is false while the command runs, so a button bound to it is disabled. The default.


## Component

`abstract class Component : Node`

A stateful piece of interface: state in properties, the subtree in `Component.Build`, inputs as constructor parameters.

**Constructors**

- `protected Component()`: Creates a component, owned by the scope it is created in.

**Properties**

- `protected CancellationToken Unmounted { get; }`: A token cancelled when the current mount ends: when the component leaves the window's tree or is rebuilt. Pass it to work the component starts (`await Task.Delay(500, Unmounted)`), or register cleanup on it.

**Methods**

- `protected abstract Node Build()`: Creates the component's subtree. Reads here are not tracked.
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `void Rebuild()`: Discards the subtree and builds it again, keeping this instance and its state.


## Computation

`abstract class Computation : IDisposable`

A piece of code whose reads of state are tracked: a property binding, the condition of a `Show`, the source of a `For`, a `Dynamic` block, or an `Fuju.Effect`.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsDisposed { get; }`: Whether the computation has been disposed and will never run again.

**Methods**

- `void Dispose()`: Stops the computation and removes all its subscriptions.


## Constraints

`readonly struct Constraints : IEquatable<Constraints>`

The sizes a parent allows a child to take: a minimum and a maximum on each axis, in logical pixels. A maximum may be `Single.PositiveInfinity`, meaning the axis is unbounded.

**Constructors**

- `Constraints(float MinWidth, float MaxWidth, float MinHeight, float MaxHeight)`: Creates constraints.

**Properties**

- `Size Max { get; }`: The largest allowed size; infinite on unbounded axes.
- `Size Min { get; }`: The smallest allowed size.
- `bool HasBoundedHeight { get; }`: Whether the height has a finite maximum.
- `bool HasBoundedWidth { get; }`: Whether the width has a finite maximum.
- `bool IsTight { get; }`: Whether only one size satisfies the constraints.
- `float MaxHeight { get; init; }`: The largest allowed height; infinite for an unbounded height.
- `float MaxWidth { get; init; }`: The largest allowed width; infinite for an unbounded width.
- `float MinHeight { get; init; }`: The smallest allowed height.
- `float MinWidth { get; init; }`: The smallest allowed width.
- `static Constraints Unbounded { get; }`: No limit in either direction.

**Methods**

- `Constraints Deflate(in Edges edges)`: The constraints left for content inside the given edges. Neither minimum nor maximum goes below zero.
- `Constraints Loosen()`: The same constraints with zero minimums.
- `Constraints WithHeight(float height)`: Fixes the height to a value, clamped into the current range.
- `Constraints WithWidth(float width)`: Fixes the width to a value, clamped into the current range.
- `Size Constrain(Size size)`: The size nearest to a wanted size that satisfies the constraints.
- `bool Equals(Constraints other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Constraints Loose(Size max)`: Any size from zero up to a maximum.
- `static Constraints Tight(Size size)`: Exactly one size.

**Operators**

- `static bool operator !=(Constraints left, Constraints right)`: Whether two constraints differ.
- `static bool operator ==(Constraints left, Constraints right)`: Whether two constraints are equal.


## ContentSlot

`sealed class ContentSlot`

What an application puts where a control shows a label, a header or a description: a text, a text that follows state, or any content. As the `Content` and `Header` of WinUI's controls.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsText { get; }`: Whether it is a text, fixed or tracked, rather than content.
- `string? Name { get; }`: The text, or the name given with the content; `null` for content without one. Reading it is tracked where the text is.

**Methods**

- `Node ToNode(Action<TextNode>? text = null)`: Creates a node that shows it: a `Fuju.TextNode` for a text (following it if it is tracked), or else the content, built anew.

**Operators**

- `static implicit operator ContentSlot?(Func<Node>? content)`: Any content, without a name.
- `static implicit operator ContentSlot?(Func<string>? text)`: A text that follows a tracked function.
- `static implicit operator ContentSlot?(string? text)`: A fixed text; `null` stays `null`, for a slot left out.


## ContextKey<T>

`sealed class ContextKey<T>`

A value handed down a subtree: a node provides it with `.Provide(key, value)`, and any code below reads it with `ContextKey`, which follows the provided value as it changes.

**Constructors**

- `ContextKey(T defaultValue)`: Creates a key whose value is `defaultValue` where no ancestor provides one.

**Properties**

- `T DefaultValue { get; }`: The value read where no ancestor provides one.

**Methods**

- `T Get()`: The value provided nearest above the code that runs now: the component being built, or the component, `Show`, `For`, `Dynamic` or `List` whose binding, branch, item or continuation runs.
- `T Get(Node node)`: The value provided on `node` or nearest above it.


## ControlStrings

`sealed class ControlStrings`

Built-in strings displayed or reported to assistive technologies by Fuju's controls. Replace `ControlStrings.Current` with an instance that overrides the properties you want to localise; any omitted properties fall back to their English defaults. Reading `ControlStrings.Current` inside a reactive binding or semantic describer updates live when the table is replaced.

**Constructors**

- `ControlStrings()`: Creates a custom table. Properties not set in its initializer use their English values.

**Properties**

- `Func<int, int, string> MovedToPosition { get; init; }`: What a screen reader says after an item's name once the user moved it among its siblings, a table's column or a list's item (`"Moved to position 2 of 5"`): given the position, from 1, and how many there are.
- `static ControlStrings Current { get; set; }`: The active strings table. Setting it replaces the built-in control strings for open and future windows without rebuilding trees.
- `static ControlStrings English { get; }`: The default English strings.
- `string Accept { get; init; }`: The accessible name of a date or time picker flyout's accept button (`"Accept"`).
- `string AddNewTab { get; init; }`: The accessible name of a tab strip's add button (`"Add New Tab"`).
- `string Alpha { get; init; }`: The accessible name of a colour picker's alpha slider and input (`"Alpha"`).
- `string AlphaShort { get; init; }`: The label shown above a colour picker's alpha input (`"A"`).
- `string AnnotationError { get; init; }`: What a screen reader hears for an error on text, a compiler's or a checker's (`"Error"`).
- `string AnnotationGrammarError { get; init; }`: What a screen reader hears for a grammar error on text (`"Grammar error"`).
- `string AnnotationInformation { get; init; }`: What a screen reader hears for a remark on text (`"Information"`).
- `string AnnotationSearchMatch { get; init; }`: What a screen reader hears for a search match on text (`"Search match"`).
- `string AnnotationSpellingError { get; init; }`: What a screen reader hears for a spelling error on text (`"Spelling error"`).
- `string AnnotationSuggestion { get; init; }`: What a screen reader hears for a suggestion on text (`"Suggestion"`).
- `string AnnotationWarning { get; init; }`: What a screen reader hears for a warning on text (`"Warning"`).
- `string Back { get; init; }`: The default label of a navigation back button (`"Back"`).
- `string Blue { get; init; }`: The accessible name of a colour picker's blue input (`"Blue"`).
- `string BlueShort { get; init; }`: The label shown above a colour picker's blue input (`"B"`).
- `string Breadcrumb { get; init; }`: The accessible name of a breadcrumb bar, the navigation region it is (`"Breadcrumb"`).
- `string Brightness { get; init; }`: The accessible name of a colour picker's brightness slider (`"Brightness"`).
- `string Clear { get; init; }`: The accessible label for a clear action (`"Clear"`).
- `string Close { get; init; }`: The default close button label on info bars and short-form dialogs (`"Close"`).
- `string CloseTab { get; init; }`: The accessible name of a tab's close button (`"Close Tab"`).
- `string ColorPreview { get; init; }`: The accessible name of a colour picker's preview swatch (`"Color preview"`).
- `string ColorSpectrum { get; init; }`: The accessible name of a colour picker's saturation and value spectrum (`"Color spectrum"`).
- `string Copy { get; init; }`: The edit menu's item that copies the selected text (`"Copy"`).
- `string CurrentDate { get; init; }`: What a screen reader hears for the current date, today (`"Current date"`), where the system reads no current state.
- `string CurrentItem { get; init; }`: What a screen reader hears for the current item of a set (`"Current"`), where the system reads no current state.
- `string CurrentLocation { get; init; }`: What a screen reader hears for the current location (`"Current location"`), where the system reads no current state.
- `string CurrentPage { get; init; }`: What a screen reader hears for the current page (`"Current page"`), where the system reads no current state.
- `string CurrentStep { get; init; }`: What a screen reader hears for the current step (`"Current step"`), where the system reads no current state.
- `string CurrentTime { get; init; }`: What a screen reader hears for the current time (`"Current time"`), where the system reads no current state.
- `string Cut { get; init; }`: The edit menu's item that cuts the selected text (`"Cut"`).
- `string Decrease { get; init; }`: The accessible name of a number box's decrement button (`"Decrease"`).
- `string Delete { get; init; }`: The accessible name of a text box's clear button (`"Delete"`).
- `string First { get; init; }`: The accessible name of a pager's first-page button (`"First"`).
- `string Green { get; init; }`: The accessible name of a colour picker's green input (`"Green"`).
- `string GreenShort { get; init; }`: The label shown above a colour picker's green input (`"G"`).
- `string Hex { get; init; }`: The label and accessible name of a colour picker's hexadecimal input (`"Hex"`).
- `string Hue { get; init; }`: The accessible name of a colour picker's hue slider (`"Hue"`).
- `string Increase { get; init; }`: The accessible name of a number box's increment button (`"Increase"`).
- `string InvalidEntry { get; init; }`: What a screen reader hears for an invalid field that names no error message (`"Invalid entry"`), on the systems whose adapters read no invalid state.
- `string Last { get; init; }`: The accessible name of a pager's last-page button (`"Last"`).
- `string Maximize { get; init; }`: The accessible name of a window's maximise button (`"Maximize"`).
- `string Minimize { get; init; }`: The accessible name of a window's minimise button (`"Minimize"`).
- `string More { get; init; }`: The accessible name of a command bar overflow button (`"More"`).
- `string NavigationToggle { get; init; }`: The accessible name of a navigation view's toggle button (`"Toggle navigation"`).
- `string Next { get; init; }`: The accessible name of a pager's next button (`"Next"`).
- `string Of { get; init; }`: The word joining the page selector and total page count in `PagerControl` (`"of"`).
- `string Page { get; init; }`: The label shown before the page selector in `PagerControl` (`"Page"`).
- `string Paste { get; init; }`: The edit menu's item that pastes text (`"Paste"`).
- `string PickADate { get; init; }`: A calendar date picker's placeholder while no date is selected (`"Pick a date"`).
- `string Previous { get; init; }`: The accessible name of a pager's previous button (`"Previous"`).
- `string ProgressBusy { get; init; }`: The accessible status description of an indeterminate progress bar or ring (`"Busy"`).
- `string ProgressError { get; init; }`: The accessible status description of an errored progress bar (`"Error"`).
- `string ProgressPaused { get; init; }`: The accessible status description of a paused progress bar (`"Paused"`).
- `string Red { get; init; }`: The accessible name of a colour picker's red input (`"Red"`).
- `string RedShort { get; init; }`: The label shown above a colour picker's red input (`"R"`).
- `string Restore { get; init; }`: The accessible name of a window's restore button (`"Restore"`).
- `string Saturation { get; init; }`: The accessible name of a colour picker's saturation slider (`"Saturation"`).
- `string ScrollTabListBackward { get; init; }`: The accessible name of a tab strip's button that scrolls its tabs back (`"Scroll tab list backward"`).
- `string ScrollTabListForward { get; init; }`: The accessible name of a tab strip's button that scrolls its tabs forward (`"Scroll tab list forward"`).
- `string Search { get; init; }`: The default accessible name or placeholder of a search input (`"Search"`).
- `string SelectAll { get; init; }`: The edit menu's item that selects all the text (`"Select All"`).
- `string SemanticZoomRole { get; init; }`: The role description announced for a semantic zoom (`"semantic zoom"`).
- `string Settings { get; init; }`: The default label of a navigation settings item (`"Settings"`).
- `string ShowPassword { get; init; }`: The accessible name of a password box's reveal button (`"Show Password"`).
- `string SortedAscending { get; init; }`: The accessible description of a column sorted ascending (`"Sorted ascending"`).
- `string SortedDescending { get; init; }`: The accessible description of a column sorted descending (`"Sorted descending"`).
- `string TextAnnotations { get; init; }`: The name of the list of a text's annotations in the web page's mirror (`"Annotations"`).
- `string ToggleOff { get; init; }`: The toggle switch's default label while off (`"Off"`).
- `string ToggleOn { get; init; }`: The toggle switch's default label while on (`"On"`).
- `string ToggleSwitchRole { get; init; }`: The role description announced for a toggle switch (`"toggle switch"`).
- `string Undo { get; init; }`: The edit menu's item that undoes the last edit (`"Undo"`).
- `string ZoomIn { get; init; }`: The accessible name of a semantic zoom toggle button when zooming in (`"Zoom in"`).
- `string ZoomOut { get; init; }`: The accessible name of a semantic zoom toggle button when zooming out (`"Zoom out"`).

**Methods**

- `static ControlStrings At(Node node)`: The strings at a mounted node, for example in a synchronous context menu handler.
- `static ControlStrings For(UiLocale locale)`: The control strings for these preferences, using the application's languages and overrides.
- `static void UseLocale()`: Resumes following the language of each subtree after a custom table was set.
- `string PageCount(int count)`: The label after the page selector, including the total number of pages.


## CornerRadii

`readonly struct CornerRadii : IEquatable<CornerRadii>`

Four per-corner radii, in clockwise order starting at the top-left corner. They are physical and stay where they are in right-to-left layout; `Fuju.RelativeCornerRadii` are the start/end form, which mirrors.

**Constructors**

- `CornerRadii(float TopLeft, float TopRight, float BottomRight, float BottomLeft)`: Creates radii with a value per corner.
- `CornerRadii(float all)`: Creates radii with the same value on every corner.

**Properties**

- `float BottomLeft { get; init; }`: The radius of the bottom-left corner.
- `float BottomRight { get; init; }`: The radius of the bottom-right corner.
- `float TopLeft { get; init; }`: The radius of the top-left corner.
- `float TopRight { get; init; }`: The radius of the top-right corner.

**Methods**

- `CornerRadii Scale(float factor)`: Returns these radii with every value multiplied by a factor.
- `bool Equals(CornerRadii other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(CornerRadii left, CornerRadii right)`: Whether two sets of radii differ.
- `static bool operator ==(CornerRadii left, CornerRadii right)`: Whether two sets of radii are equal.


## CursorShape

`enum CursorShape : byte`

A pointer cursor the core asks a window for. The names follow the CSS `cursor` values where one exists. A platform without a matching system cursor shows `CursorShape.Arrow`.

**Fields**

- `Arrow = 0`: The ordinary arrow. Native push buttons use it on every desktop system.
- `ContextMenu = 10`: A context menu is available.
- `Copy = 8`: Dropping here copies.
- `Crosshair = 4`: A crosshair, for precise selection.
- `Grab = 5`: An open hand: something can be grabbed and dragged.
- `Grabbing = 6`: A closed hand: something is being dragged.
- `Help = 11`: Help is available.
- `Hidden = 23`: No cursor is shown while the pointer is over the window.
- `Link = 9`: Dropping here creates a link or alias.
- `Move = 14`: Something can be moved in any direction.
- `NotAllowed = 7`: The action is not allowed here.
- `PointingHand = 1`: A pointing hand, for links.
- `Progress = 13`: The application is busy but still accepts input.
- `ResizeColumn = 19`: A column divider can be dragged left or right.
- `ResizeLeftRight = 15`: An edge can be dragged left or right.
- `ResizeRow = 20`: A row divider can be dragged up or down.
- `ResizeTopLeftBottomRight = 17`: A corner can be dragged along the top-left to bottom-right diagonal.
- `ResizeTopRightBottomLeft = 18`: A corner can be dragged along the top-right to bottom-left diagonal.
- `ResizeUpDown = 16`: An edge can be dragged up or down.
- `Text = 2`: The text I-beam, over text that can be selected or edited.
- `VerticalText = 3`: The I-beam for vertical text.
- `Wait = 12`: The application is busy and does not accept input.
- `ZoomIn = 21`: Zooms in.
- `ZoomOut = 22`: Zooms out.


## DragDirection

`enum DragDirection : byte`

Which way along its axis a drag starts: `.Draggable(..., axis: Orientation.Vertical, direction: DragDirection.Forward)`. Physical, as a drag's positions are: x grows to the right in either layout direction.

**Fields**

- `Backward = 2`: Left along a horizontal axis, up along a vertical one.
- `Both = 0`: Either way.
- `Forward = 1`: Right along a horizontal axis, down along a vertical one: a pull to refresh from the top takes only a pull down, and leaves a push up to the scroll views around.


## DragDropModifiers

`static class DragDropModifiers`

Drag and drop: drop targets, drag sources, and the `DragOver` state style. Each modifier changes the node it is called on and returns it.

**Methods**

- `static T DragOver<T>(this T node, Action<Style> style) where T : Node`: Overrides paint properties while a compatible drag is over the node and the node is its drop target. Takes precedence over every other state but disabled.
- `static T DragOver<T>(this T node, Style style) where T : Node`: Overrides paint properties while a compatible drag is over the node, with a shared style.
- `static T DragSource<T>(this T node, Func<DragContent?> start, Action<DragResult>? ended = null) where T : Node`: Makes the node a drag source: when a primary press on it moves beyond the system's drag threshold (on iOS, when the system's drag gesture lifts it: a long press of a finger, or a press that moves with a pointer), `start` is called for what to drag (or `null` not to drag), and a system drag starts with the node drawn under the pointer.
- `static T DropTarget<T>(this T node, DragEffects effects, params DataFormat[] formats) where T : Node`: Makes the node a drop target for drags offering one of `formats` (any format when none is given), with the effects it can perform.
- `static T OnDragEnter<T>(this T node, Action<DropEventArgs> handler) where T : Node`: Calls a handler when a compatible drag reaches the node as its drop target. The handler may set `DropEventArgs.Effect` to choose another effect, or to none to refuse the drag.
- `static T OnDragLeave<T>(this T node, Action handler) where T : Node`: Calls a handler when the drag stops being over the node without a drop: it moved away, left the window or was cancelled.
- `static T OnDragOver<T>(this T node, Action<DropEventArgs> handler) where T : Node`: Calls a handler when the drag moves over the node while it is the drop target, or the modifier keys change. The handler may change `DropEventArgs.Effect`, to none where a drop is not possible.
- `static T OnDrop<T>(this T node, Action<DropEventArgs> handler) where T : Node`: Calls a handler when a drag is dropped on the node. The data can be read in it.
- `static T OnDrop<T>(this T node, Func<DropEventArgs, Task> handler) where T : Node`: Starts an asynchronous handler when a drag is dropped on the node; its awaits resume on the UI thread in the node's scope. Reads of the data must start before the handler's first `await` completes; the data is released when the handler finishes. Failures go to `App.OnUnhandledException`.


## DragEventArgs

`sealed class DragEventArgs`

One step of a drag that started on a node with `.Draggable(...)`. A node reuses one instance for every step, so the object is only valid during the handler call.

**Constructors**

None that is public or protected.

**Properties**

- `DragPhase Phase { get; }`: Which step this is.
- `Node Node { get; }`: The node being dragged.
- `Point Delta { get; }`: How far the pointer moved since the previous step.
- `Point Position { get; }`: The pointer, relative to the node's top-left corner as of its last layout.
- `Point StartPosition { get; }`: Where the press started, relative to the node's top-left corner as it was then.
- `Point Total { get; }`: How far the pointer has moved since the press, in window coordinates (unaffected by the node moving).
- `Point Velocity { get; }`: How fast the pointer has been moving, in logical pixels a second along each axis (positive to the right and down), over its last 150 milliseconds: as a scroll view measures a finger's fling, so a flick here feels like a flick there. At `DragPhase.Ended`, the speed the pointer left at; zero after it was held still.
- `Point WindowPosition { get; }`: The pointer in logical window coordinates.
- `PointerType PointerType { get; }`: The kind of pointer dragging.
- `TimeSpan Timestamp { get; }`: When the pointer's event happened, on the clock of frame timestamps (`AnimationClock.Now`), which a test's window advances: the system's own time for the event where the platform gives it (`PointerEvent.Time`), else the moment the window handled it. The time between two steps is how long the pointer took between them.


## DragPhase

`enum DragPhase : byte`

Where a drag is.

**Fields**

- `Cancelled = 3`: The drag was cancelled: the platform cancelled the press, or the node left the tree.
- `Ended = 2`: The primary button was released: the drag is over.
- `Moved = 1`: The pointer moved during the drag.
- `Started = 0`: The drag began: at the press, or once the pointer has moved past the drag's threshold from where it was pressed.


## DragPointers

`[Flags] enum DragPointers : byte`

The kinds of pointer a drag starts from: `.Draggable(..., pointers: DragPointers.Touch | DragPointers.Pen)`.

**Fields**

- `All = 7`: Any pointer.
- `HeldTouch = 8`: A finger held still for the system's long-press time first, as WinUI's list items and tabs are lifted: a finger that moves at once leaves the scroll views around to pan, and one held still half a second longer asks for the context menu instead. Without `DragPointers.Touch`.
- `Mouse = 1`: A mouse or a trackpad's click.
- `Pen = 4`: A pen or stylus.
- `Touch = 2`: A finger on a touch screen.


## DropBetweenEventArgs

`sealed class DropBetweenEventArgs`

A drop between the children of a container; see `UI.DropBetween`.

**Constructors**

None that is public or protected.

**Properties**

- `DropEventArgs Drop { get; }`: The drag: its data, whose contents can be read once it is dropped, and what the drop does.
- `int Index { get; }`: The number of visible children before the place, from 0 to all of them. One that is dragged within its own container still counts: taking it out first moves every later place down by one.


## DropBetweenNode

`sealed class DropBetweenNode : Layout`

A container that takes drops between its children; see `UI.DropBetween`.

**Constructors**

None that is public or protected.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)


## DynamicNode

`sealed class DynamicNode : Node`

Runs a block of ordinary code (`if`/`else`, `switch`) that returns a subtree, and runs it again, replacing the subtree, whenever state the block read changes. Created with `UI.Dynamic`.

**Constructors**

None that is public or protected.

**Properties**

- `Node? Content { get; }`: The node the block returned on its last successful run, or `null`.

**Methods**

- `protected override void OnUnmount()`: (Inherited documentation.)


## Edges

`readonly struct Edges : IEquatable<Edges>`

Four per-side amounts in physical terms, left and right: what direction-relative `Fuju.Insets` (padding, border widths) resolve to in a layout direction.

**Constructors**

- `Edges(float Left, float Top, float Right, float Bottom)`: Creates edges with an amount per side.
- `Edges(float all)`: Creates edges with the same amount on every side.
- `Edges(float horizontal, float vertical)`: Creates edges from a horizontal and a vertical amount.

**Properties**

- `float Bottom { get; init; }`: The amount at the bottom.
- `float Horizontal { get; }`: The sum of the left and right amounts.
- `float Left { get; init; }`: The amount on the left.
- `float Right { get; init; }`: The amount on the right.
- `float Top { get; init; }`: The amount at the top.
- `float Vertical { get; }`: The sum of the top and bottom amounts.

**Methods**

- `Edges Scale(float factor)`: Returns these edges with every amount multiplied by a factor.
- `bool Equals(Edges other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Edges left, Edges right)`: Whether two sets of edges differ.
- `static bool operator ==(Edges left, Edges right)`: Whether two sets of edges are equal.


## Effect

`sealed class Effect : Computation`

A side effect that runs again whenever state it read changes.

**Constructors**

None that is public or protected.

**Methods**

- `static Effect Start(Action body)`: Creates an effect in the current scope and runs it once immediately.


## FileItem

`abstract class FileItem : StorageItem`

A file the user gave the application; see `Fuju.StorageItem`.

**Constructors**

- `protected FileItem(string name, string? localPath)`: (Inherited documentation.)

**Properties**

- `abstract bool CanWrite { get; }`: Whether the application may write the file: false for a file the system gave for reading only (a copy on iOS, a read grant on Android, a file the web gave without a handle).

**Methods**

- `Task WriteAllBytesAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)`: Replaces the file's content with bytes.
- `Task WriteAllTextAsync(string text, CancellationToken cancellationToken = default)`: Replaces the file's content with text, as UTF-8 without a byte order mark.
- `Task<byte[]> ReadAllBytesAsync(CancellationToken cancellationToken = default)`: Reads the whole file as bytes.
- `Task<string> ReadAllTextAsync(CancellationToken cancellationToken = default)`: Reads the whole file as text, detecting a byte order mark and otherwise reading UTF-8.
- `abstract Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)`: Opens the file for reading.
- `abstract Task<Stream> OpenWriteAsync(CancellationToken cancellationToken = default)`: Opens the file for writing, replacing its content (it is created if it does not exist). Throws `System.UnauthorizedAccessException` where `FileItem.CanWrite` is false.
- `static FileItem FromPath(string path)`: A file at a path in the local file system, which need not exist yet.


## FilePicker

`static class FilePicker`

The system's file pickers: open one or several files, save a file, choose a folder.

**Properties**

- `static bool CanPickFolder { get; }`: Whether the window whose code runs can show the folder picker.
- `static bool IsSupported { get; }`: Whether the window whose code runs can show the open and save pickers. False outside every window's code, and on Linux without the desktop portal's file chooser.

**Methods**

- `static Task<FileItem?> PickFile(FilePickerOptions? options = null, CancellationToken cancellationToken = default)`: Lets the user choose one existing file.
- `static Task<FileItem?> Save(SaveFileOptions options, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken = default)`: Saves a file the user places: `write` writes its content into the stream it is given. When the chosen file exists the system asks before it is replaced. If `write` throws, the task fails with its exception, and what it wrote before stays.
- `static Task<FileItem?> Save(SaveFileOptions options, string text, CancellationToken cancellationToken = default)`: Saves text, as UTF-8, in a file the user places; see the overload with a callback.
- `static Task<FileItem[]> PickFiles(FilePickerOptions? options = null, CancellationToken cancellationToken = default)`: Lets the user choose one or several existing files.
- `static Task<FolderItem?> PickFolder(FolderPickerOptions? options = null, CancellationToken cancellationToken = default)`: Lets the user choose a folder, which the application can then list and create files in.


## FilePickerOptions

`sealed class FilePickerOptions`

What the open picker shows. Every property is optional.

**Constructors**

- `FilePickerOptions()`

**Properties**

- `AppWindow? Owner { get; init; }`: The window that owns the picker; by default, the window of the code that asks.
- `FileType[] Types { get; init; }`: The kinds of file offered, the first one selected; every file when empty. On Windows and Linux the user picks one from a list; on macOS, iOS, Android and the web the picker shows the files any of them allows.
- `StorageItem? StartIn { get; init; }`: Where the picker starts: a folder, or a file whose folder it starts in, from an earlier pick; the system's choice (usually the last place used) by default.
- `string? Title { get; init; }`: The picker's title or message; the system's own by default. The mobile systems show none.


## FileType

`sealed class FileType`

A kind of file a picker offers: a name the user sees, file extensions, and optionally media types for the systems that filter by type. The common kinds are predefined.

**Constructors**

- `FileType(string name, params string[] extensions)`: Creates a kind of file.

**Properties**

- `bool IsAnyFile { get; }`: Whether the kind allows every file: no extensions and no media types.
- `static FileType AnyFile { get; }`: Every file.
- `static FileType Audio { get; }`: Sound: MP3, AAC, M4A, WAV, FLAC, Ogg, Opus and the rest of `audio/*`.
- `static FileType Images { get; }`: Pictures: PNG, JPEG, GIF, WebP, HEIC, TIFF, BMP and the rest of `image/*`.
- `static FileType Pdf { get; }`: PDF documents.
- `static FileType Text { get; }`: Plain text.
- `static FileType Video { get; }`: Video: MP4, MOV, M4V, WebM, MKV, AVI and the rest of `video/*`.
- `string Name { get; }`: What the user sees.
- `string[] Extensions { get; }`: Extensions without the dot; empty for every file.
- `string[] MediaTypes { get; init; }`: Media types (`image/png`, `image/*`) for the systems that filter by them; none by default.

**Methods**

- `override string ToString()`: The name.


## FillRule

`enum FillRule : byte`

How the inside of a path that crosses itself, or has contours inside one another, is decided.

**Fields**

- `EvenOdd = 1`: A point is inside if a ray from it crosses the contours an odd number of times (SVG `evenodd`).
- `NonZero = 0`: A point is inside if the contours wind around it a non-zero number of times (SVG `nonzero`, the default).


## FluentIconCatalog

`static class FluentIconCatalog`

Every icon of `Fuju.FluentIcons` by name, for an application that lists icons or looks them up at run time: an icon picker, a browser of the set, icons named in data or settings. `FluentIconCatalog.Count` icons, each with its name (`FluentIconCatalog.NameAt`, sorted by ordinal comparison), found by name (`FluentIconCatalog.IndexOf`, `FluentIconCatalog.TryGet`, `FluentIconCatalog.Get`) and drawn as a path (`FluentIconCatalog.Get`).

**Fields**

- `const int Count = 21847`: The number of icons: 21,847 in Fluent UI System Icons 1.1.347.

**Methods**

- `static VectorPath Get(int index)`: The icon at an index, from 0 to `FluentIconCatalog.Count` − 1, as the path `UI.Icon` draws.
- `static VectorPath Get(string name)`: The icon with a name (a `Fuju.FluentIcons` property's name, compared ordinally).
- `static bool TryGet(string name, out VectorPath? icon)`: Finds the icon with a name; whether there is one.
- `static int IndexOf(string name)`: The index of the icon with a name (compared ordinally), or -1.
- `static string NameAt(int index)`: The name of the icon at an index, from 0 to `FluentIconCatalog.Count` − 1, in ordinal order.


## FluentIcons

`static class FluentIcons`

Microsoft's Fluent UI System Icons, every icon of the official set, as paths for `UI.Icon`: `Icon(FluentIcons.Add20Regular)` and `Icon(FluentIcons.AddCircle20Color)`.

21847 members, not listed here; see the XML documentation.

## FlyoutBehaviour

`sealed class FlyoutBehaviour : ISemanticBehaviour`

What a flyout attached with `.Flyout(...)` is, for accessibility and tests: whether it is open, and how to open and close it. It describes the target beside the target's own control behaviour (see `Node.AddSemanticBehaviour`).

**Constructors**

None that is public or protected.

**Properties**

- `Node Target { get; }`: The node the flyout is attached to.
- `PopupNode Popup { get; }`: The popup the flyout opens in.
- `bool IsOpen { get; }`: Whether the flyout is open or opening; tracked.

**Methods**

- `static FlyoutBehaviour? Of(Node node)`: The flyout attached to a node with `.Flyout(...)`, if any (also when the node's own semantics are another behaviour's).
- `void Close()`: Closes the flyout.
- `void Open()`: Opens the flyout.


## FlyoutOptions

`sealed class FlyoutOptions`

How one flyout attached with `.Flyout(...)` opens and looks, where it differs from the design's flyouts: WinUI's `Flyout.Placement` and `Flyout.FlyoutPresenterStyle`. What is not set is the design's.

**Constructors**

- `FlyoutOptions()`

**Properties**

- `FlyoutPlacement Placement { get; init; }`: Where to open; above the target by default, as in WinUI, turning to the other side when there is no room.
- `Insets? Padding { get; init; }`: The room between the surface and the content: zero for a list that reaches the edges.
- `PopupPresenter? Presenter { get; init; }`: What draws this flyout instead of the design's `Design.Popups`: its surface, material, shadow room and motion.
- `float? MaxHeight { get; init; }`: The greatest height of the surface; taller content scrolls.
- `float? MaxWidth { get; init; }`: The greatest width of the surface; wider content scrolls or wraps inside it.
- `float? MinHeight { get; init; }`: The least height of the surface.
- `float? MinWidth { get; init; }`: The least width of the surface, in logical pixels.


## FlyoutPlacement

`enum FlyoutPlacement : byte`

Which side of its target a flyout opens on; start and end follow the target's layout direction.

**Fields**

- `Bottom = 1`: Below the target, centred.
- `BottomEnd = 5`: Below the target, aligned with its end edge (`BottomEdgeAlignedRight` in left-to-right layout).
- `BottomStart = 4`: Below the target, aligned with its start edge (`BottomEdgeAlignedLeft` in left-to-right layout).
- `End = 3`: On the target's end side, centred vertically.
- `EndBottom = 11`: On the target's end side, aligned with its bottom edge (`RightEdgeAlignedBottom` in left-to-right layout).
- `EndTop = 10`: On the target's end side, aligned with its top edge (`RightEdgeAlignedTop` in left-to-right layout).
- `Start = 2`: On the target's start side, centred vertically.
- `StartBottom = 9`: On the target's start side, aligned with its bottom edge (`LeftEdgeAlignedBottom` in left-to-right layout).
- `StartTop = 8`: On the target's start side, aligned with its top edge (`LeftEdgeAlignedTop` in left-to-right layout).
- `Top = 0`: Above the target, centred (WinUI's default, `FlyoutPlacementMode.Top`).
- `TopEnd = 7`: Above the target, aligned with its end edge (`TopEdgeAlignedRight` in left-to-right layout).
- `TopStart = 6`: Above the target, aligned with its start edge (`TopEdgeAlignedLeft` in left-to-right layout).


## FlyoutPlacements

`static class FlyoutPlacements`

What a `Fuju.FlyoutPlacement` is as a popup's direction and alignment, for a control that opens a popup of its own.

**Methods**

- `static PopupAlign Alignment(this FlyoutPlacement placement)`: How the placement lines up with the target along that side.
- `static PopupDirection Direction(this FlyoutPlacement placement)`: The side of the target the placement opens on.


## FocusGroup

`sealed class FocusGroup`

Items that are one `Tab` stop, among which the arrow keys, `Home` and `End` move: a sidebar, a strip of tabs, a toolbar, a set of choices. The items join it wherever they are placed (`FocusGroup.Add`), also as a `For`, a `Show` or a lazy `List` makes and drops them.

**Constructors**

- `FocusGroup()`: Creates an empty group.

**Properties**

- `Orientation? Orientation { get; init; }`: The axis whose arrow keys move among the items; `null`, the default, for all four.
- `bool HomeAndEnd { get; init; }`: Whether `Home` and `End` move to the first and the last item; `true` by default.
- `bool IgnoresShift { get; init; }`: Whether a key pressed with `Shift` is left alone instead of moving; `false` by default.
- `bool SelectsOnMove { get; init; }`: Whether moving to an item with the keys also selects it, as in a set of radio buttons; `false` by default.
- `bool Wraps { get; init; }`: Whether the arrows go on from the last item to the first and back; `false` by default.

**Methods**

- `T Add<T>(T member, Func<bool>? isCurrent = null, Action? select = null, int section = 0) where T : Node`: Adds an item: `member`, a node that takes focus (clickable, selectable or `.Focusable()`), gets the group's `Tab` stop and keys.
- `bool FocusCurrent()`: Moves focus to the item `Tab` enters the group at.
- `bool FocusFirst()`: Moves focus to the first item.
- `bool FocusLast()`: Moves focus to the last item.
- `bool MoveFocus(bool backward = false)`: Moves focus from the focused item to the next one, as an arrow key does but without selecting; for a key the control gives that meaning.


## FolderItem

`abstract class FolderItem : StorageItem`

A folder the user gave the application; see `Fuju.StorageItem`.

**Constructors**

- `protected FolderItem(string name, string? localPath)`: (Inherited documentation.)

**Methods**

- `abstract IAsyncEnumerable<StorageItem> GetItemsAsync(CancellationToken cancellationToken = default)`: The files and folders directly in the folder, in the system's order.
- `abstract Task<FileItem> CreateFileAsync(string name, CancellationToken cancellationToken = default)`: The file of this name in the folder, created empty if it does not exist; write it with `FileItem.OpenWriteAsync`.
- `protected static void ValidateName(string name)`: Throws unless `name` is a plain file name.
- `static FolderItem FromPath(string path)`: A folder at a path in the local file system.


## FolderPickerOptions

`sealed class FolderPickerOptions`

What the folder picker shows. Every property is optional.

**Constructors**

- `FolderPickerOptions()`

**Properties**

- `AppWindow? Owner { get; init; }`: The window that owns the picker; by default, the window of the code that asks.
- `StorageItem? StartIn { get; init; }`: Where the picker starts; the system's choice by default.
- `string? Title { get; init; }`: The picker's title or message; the system's own by default. The mobile systems show none.


## ForNode

`abstract class ForNode : Node`

Maps a tracked sequence to one node per item, matched by key. Created with `UI.For`.

**Constructors**

None that is public or protected.

**Properties**

- `int Count { get; }`: The number of items as of the last update.

**Methods**

- `protected override void OnUnmount()`: (Inherited documentation.)


## ForNode<T, TKey>

`sealed class ForNode<T, TKey> : ForNode where TKey : notnull`

A `Fuju.ForNode` over items of type `T` keyed by `TKey`.

**Constructors**

None that is public or protected.


## FrameHit

`enum FrameHit : byte`

What a point of a window's content is to the system, for a custom title bar.

**Fields**

- `Caption = 1`: The drag area: pressing moves the window, double-clicking maximises or restores it (as the user's settings say), a secondary click opens the window menu.
- `Client = 0`: Ordinary content: input goes to the application.
- `CloseButton = 4`: The close button.
- `MaximizeButton = 3`: The maximise (or restore) button; on Windows 11 hovering it opens snap layouts.
- `MinimizeButton = 2`: The minimise button.


## FullScreenAreaNode

`sealed class FullScreenAreaNode : Layout`

Content that can fill the whole screen; see `UI.FullScreenArea`.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsFullScreen { get; }`: Whether the content fills the window now.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `static bool Covers(Node node)`: Whether a node is behind content that fills its window. Nothing of the node can be seen then: a component that puts a native view over its place in the window, which Fuju's painting cannot cover, hides the view while this holds.


## Glyphs

`static class Glyphs`

The icons the built-in controls draw, as paths for `UI.Icon`: `Icon(Glyphs.Checkmark)`. Each is an icon of Microsoft's Fluent UI System Icons, generated from the official release (see the remarks of each).

**Fields**

- `const float LineHalfWidth = 0.5f`: Half the width of the strokes of `Glyphs.CheckmarkLine` and `Glyphs.ChevronDownLine`, in glyph units.

**Properties**

- `static Point ChevronTurnCentre { get; }`: The point `Glyphs.ChevronDown` turns half a turn about to become `Glyphs.ChevronUp`, in glyph units.
- `static ReadOnlySpan<float> CheckmarkLine { get; }`: The centre line of `Glyphs.Checkmark` (x, y pairs, from its short end), which stroked 1 unit wide with round ends and joins is the check mark: the outline of `ic_fluent_checkmark_12_regular` is that stroke. Derived from it by tools/icons/fluent-icons.cs, for animating it (a check box's check mark being drawn).
- `static ReadOnlySpan<float> ChevronDownLine { get; }`: The centre line of `Glyphs.ChevronDown` (x, y pairs, from the left), derived from `ic_fluent_chevron_down_12_regular` as `Glyphs.CheckmarkLine` is, for animating it (an expander's chevron turning).
- `static VectorPath Add { get; }`: A plus sign, for adding.
- `static VectorPath Back { get; }`: An arrow pointing towards the start of the reading direction, for a back button.
- `static VectorPath Calendar { get; }`: A calendar page, for a calendar date picker.
- `static VectorPath CaretDown { get; }`: A solid triangle pointing down, for a scroll bar's line-down button.
- `static VectorPath CaretEnd { get; }`: A solid triangle pointing towards the end of the reading direction, for a scroll bar's line-right button and a tab strip's scroll button.
- `static VectorPath CaretStart { get; }`: A solid triangle pointing towards the start of the reading direction, for a scroll bar's line-left button and a tab strip's scroll button.
- `static VectorPath CaretUp { get; }`: A solid triangle pointing up, for a scroll bar's line-up button.
- `static VectorPath Checkmark { get; }`: A check mark, for a checked check box or a selected menu item.
- `static VectorPath ChevronDown { get; }`: A chevron pointing down, for a closed combo box or an expander that opens downwards.
- `static VectorPath ChevronEnd { get; }`: A chevron pointing towards the end of the reading direction: right, or left in a right-to-left layout.
- `static VectorPath ChevronStart { get; }`: A chevron pointing towards the start of the reading direction: left, or right in a right-to-left layout.
- `static VectorPath ChevronUp { get; }`: A chevron pointing up.
- `static VectorPath Clear { get; }`: A small diagonal cross, for a text box's clear button and a tab's close button.
- `static VectorPath Clock { get; }`: A clock face, for a time picker.
- `static VectorPath Close { get; }`: A diagonal cross, for closing or dismissing.
- `static VectorPath Dash { get; }`: A short horizontal dash, for an indeterminate check box.
- `static VectorPath Dot { get; }`: A filled circle, for a selected radio menu item.
- `static VectorPath ErrorBadge { get; }`: A filled circle with a cross cut out, for an error.
- `static VectorPath InfoBadge { get; }`: A filled circle with an "i" cut out, for an informational message.
- `static VectorPath More { get; }`: Three dots in a row, for a menu of more commands.
- `static VectorPath Navigation { get; }`: Three horizontal bars, for toggling a navigation pane.
- `static VectorPath Person { get; }`: A silhouette of a person, for a person picture without a photo or initials.
- `static VectorPath Reveal { get; }`: An eye, for a password box's reveal button.
- `static VectorPath Search { get; }`: A magnifying glass, for searching.
- `static VectorPath Settings { get; }`: A gear, for a settings navigation item.
- `static VectorPath SortAscending { get; }`: An arrow up beside lines growing longer, for a column sorted in ascending order.
- `static VectorPath SortDescending { get; }`: An arrow down beside lines growing shorter, for a column sorted in descending order.
- `static VectorPath SuccessBadge { get; }`: A filled circle with a check mark cut out, for a success message.
- `static VectorPath ToastError { get; }`: A filled diamond with a cross cut out, for an error toast.
- `static VectorPath ToastInfo { get; }`: A filled circle with an "i" cut out, for an informational toast.
- `static VectorPath ToastSuccess { get; }`: A filled circle with a check mark cut out, for a success toast.
- `static VectorPath ToastWarning { get; }`: A filled triangle with an exclamation mark cut out, for a warning toast.
- `static VectorPath ValidationError { get; }`: A filled diamond with a cross cut out, beside a text box's error message.
- `static VectorPath ValidationSuccess { get; }`: A filled circle with a check mark cut out, beside a text box's success message.
- `static VectorPath ValidationWarning { get; }`: A filled triangle with an exclamation mark cut out, beside a text box's warning message.
- `static VectorPath WarningBadge { get; }`: A filled circle with an exclamation mark cut out, for a warning.
- `static VectorPath WindowMaximize { get; }`: A square outline, for a window's maximise button.
- `static VectorPath WindowMinimize { get; }`: A horizontal line, for a window's minimise button.
- `static VectorPath WindowRestore { get; }`: Two overlapping squares, for a window's restore button.


## GradientStop

`readonly struct GradientStop : IEquatable<GradientStop>`

A colour at a position along a gradient, as an SVG `<stop>` element.

**Constructors**

- `GradientStop(float offset, Color color)`: Creates a gradient stop.

**Properties**

- `Color Color { get; }`: The stop colour.
- `float Offset { get; }`: The position along the gradient, from 0 to 1.

**Methods**

- `bool Equals(GradientStop other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(GradientStop left, GradientStop right)`: Whether two stops differ.
- `static bool operator ==(GradientStop left, GradientStop right)`: Whether two stops are equal.


## GridLayout

`sealed class GridLayout : Layout`

A container that places its children in the cells of columns and rows. Created with `UI.Grid(columns: [Auto, Star, 2 * Star, 120], ...)`.

**Constructors**

- `GridLayout(ReadOnlySpan<GridTrack> columns, ReadOnlySpan<GridTrack> rows = default)`: Creates an empty grid.

**Properties**

- `Align HorizontalItemAlignment { get; set; }`: How children are placed horizontally in their cells, unless they set their own alignment.
- `Align VerticalItemAlignment { get; set; }`: How children are placed vertically in their cells, unless they set their own alignment.
- `ReadOnlySpan<GridTrack> Columns { get; }`: The declared columns, from the start edge. An empty list means one Auto column.
- `ReadOnlySpan<GridTrack> Rows { get; }`: The declared rows, from the top.
- `ReadOnlySpan<float> ColumnSizes { get; }`: The size of each column as of the last layout, from the start edge.
- `ReadOnlySpan<float> RowSizes { get; }`: The size of each row as of the last layout, including rows added for children.
- `float ColumnSpacing { get; set; }`: The space between adjacent columns, in logical pixels.
- `float RowSpacing { get; set; }`: The space between adjacent rows, in logical pixels.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `void Add(Node child)`: Appends a child.
- `void SetColumns(ReadOnlySpan<GridTrack> columns)`: Replaces the columns.
- `void SetRows(ReadOnlySpan<GridTrack> rows)`: Replaces the declared rows.


## GridTrack

`readonly struct GridTrack : IEquatable<GridTrack>`

One column or row of a `Fuju.GridLayout`, written in the typed track syntax: `columns: [Auto, Star, 2 * Star, 120]` (with `using static Fuju.UI;`), where a number is a fixed size, `GridTrack.Auto` sizes to content, `GridTrack.Star` takes a share of the rest and `n * Star` takes `n` shares. `GridTrack.AtLeast` and `GridTrack.AtMost` limit any of them: `Star.AtLeast(100)`, `Auto.AtMost(240)`.

**Properties**

- `GridTrackKind Kind { get; }`: How the track gets its size.
- `float MaxSize { get; }`: The largest size the track takes; infinite unless set with `GridTrack.AtMost`.
- `float MinSize { get; }`: The smallest size the track takes; zero unless set with `GridTrack.AtLeast`.
- `float Value { get; }`: The size of a fixed track, or the weight of a star track; zero for an auto track.
- `static GridTrack Auto { get; }`: A track sized to its content.
- `static GridTrack Star { get; }`: A track that takes one share of the space the other tracks leave.

**Methods**

- `GridTrack AtLeast(float size)`: The same track with a minimum size.
- `GridTrack AtMost(float size)`: The same track with a maximum size.
- `bool Equals(GridTrack other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static GridTrack Fixed(float size)`: A track of a fixed size.
- `static GridTrack Stars(float weight)`: A star track with a weight.

**Operators**

- `static GridTrack operator *(GridTrack track, float factor)`: (Inherited documentation.)
- `static GridTrack operator *(float factor, GridTrack track)`: Multiplies a star track's weight (`2 * Star`) or a fixed track's size.
- `static bool operator !=(GridTrack left, GridTrack right)`: Whether two tracks differ.
- `static bool operator ==(GridTrack left, GridTrack right)`: Whether two tracks are equal.
- `static implicit operator GridTrack(double size)`: A fixed track from a double-precision size: `120.5` in a track list.
- `static implicit operator GridTrack(float size)`: A fixed track: `120` in a track list.


## GridTrackKind

`enum GridTrackKind : byte`

How a grid track (a column or a row) gets its size.

**Fields**

- `Auto = 1`: Sized to the content of the children in it.
- `Fixed = 0`: A fixed size in logical pixels.
- `Star = 2`: A share of the space left by the other tracks, in proportion to its weight.


## GridViewNode<T, TKey>

`sealed class GridViewNode<T, TKey> : Layout where TKey : notnull`

A virtualized scrolling grid of uniformly sized tiles with single or extended multi-selection, dynamic responsive columns, keyed container reuse, and full 2D keyboard navigation. Made by `UI.GridView`.

**Constructors**

None that is public or protected.

**Properties**

- `(bool HasItem, TKey Key) CurrentItem { get; }`: The item the keyboard is on and whether there is one; tracked.
- `IReadOnlySet<TKey> SelectedKeys { get; }`: The keys currently selected; reading it is tracked.
- `ItemNavigator<TKey> Navigator { get; }`: The selection and the current item, as a list of the application's own rows has them.
- `Motion? MoveMotion { get; set; }`: How the tiles in view slide to their new places when a change of the items moves them (others are inserted, removed or put in another order), while those it adds fade in and those it removes fade out; `null` has every tile in its place at once. WinUI's 400 ms by default. Nothing slides under reduced motion.
- `ScrollViewNode Scroll { get; }`: The scroll view the tiles are in: its position, and what scrolls it.
- `SelectionMode SelectionMode { get; set; }`: How selection behaves in response to pointer and keyboard actions; tracked.
- `float ItemHeight { get; set; }`: The height of each grid tile, in logical pixels; tracked.
- `float ItemWidth { get; set; }`: The width of each grid tile, in logical pixels; tracked.
- `float Spacing { get; set; }`: The gap between columns and between rows, in logical pixels; tracked.
- `int ColumnCount { get; }`: The number of columns computed for the current viewport width; reading it is tracked.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `void MoveCurrent(TKey key)`: Makes an item current, as moving to it with the keyboard does without selecting it, and scrolls it into view. The keyboard focus moves to it if it is in the grid.
- `void ScrollToItem(TKey key, ScrollAlignment alignment = ScrollAlignment.Nearest)`: Scrolls an item into view; asked for before the grid is laid out, as soon as it is.


## GridViewPresenter

`class GridViewPresenter`

How a grid view's tiles look: the tile's surface in each state and the mark on a selected one. The grid keeps what they do: layout, virtualization, selection, the keyboard and accessibility.

**Constructors**

- `GridViewPresenter()`

**Properties**

- `virtual float ContentInset { get; }`: The room between a tile's edges and its content, where a selected tile has its border.
- `virtual float SelectionMarkMargin { get; }`: The distance of `GridViewPresenter.SelectionMark` from the tile's top and end edges.

**Methods**

- `virtual Node GroupHeader(Node content)`: A group's header around the application's content, filling the header's width and height.
- `virtual Node? SelectionMark()`: The mark on a selected tile, at its top end corner, made once per tile and shown while it is selected; `null` for none. The selection is told to assistive technology by the tile, so the mark is hidden from it.
- `virtual Style Tile(bool selected)`: The style of a tile.


## GridViewStyles

`static class GridViewStyles`

The looks, colours, and dimensions of `UI.GridView`: tile surfaces, selection outline, corner checkmark badge, and typography/motion tokens.

**Fields**

- `const float CheckmarkSize = 12f`: The checkmark glyph size inside the selection badge, in logical pixels.
- `const float DefaultGroupHeaderHeight = 48f`: The default height of a group's header, in logical pixels: `GridViewHeaderItemMinHeight`, 44, and the 4 px margin under it.
- `const float DefaultItemHeight = 120f`: The default height of each grid tile, in logical pixels.
- `const float DefaultItemWidth = 160f`: The default width of each grid tile, in logical pixels.
- `const float DefaultSpacing = 8f`: The default spacing between columns and between rows, in logical pixels.
- `const float SelectionBadgeCornerRadius = 2f`: The corner radius of the selection checkmark badge, in logical pixels.
- `const float SelectionBadgeMargin = 4f`: The inset of the selection checkmark badge from the tile's top and end edges.
- `const float SelectionBadgeSize = 18f`: The side length of the top-end selection checkmark badge, in logical pixels.
- `const float SelectionBorderThickness = 2f`: The thickness of the accent selection border around a selected tile, in logical pixels.
- `static readonly ColorToken SelectionBadgeBackground`: Selection checkmark badge background: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly ColorToken SelectionBadgeDisabledBackground`: Selection checkmark badge background when disabled: `AccentFillColorDisabled`, GrayText in high contrast.
- `static readonly ColorToken SelectionBadgeDisabledForeground`: Selection checkmark glyph colour when disabled: `TextOnAccentFillColorDisabled`, GrayText in high contrast.
- `static readonly ColorToken SelectionBadgeForeground`: Selection checkmark glyph colour: `TextOnAccentFillColorPrimary`, HighlightText in high contrast.
- `static readonly StateTokens SelectionBorder`: Selected tile 2 px border brush across states: `AccentFillColorDefault` (Highlight in high contrast) and `AccentFillColorDisabled` (GrayText in high contrast) when disabled.
- `static readonly StateTokens TileBackground`: Unselected tile fill across rest, hover, pressed, and disabled states: `SubtleFillColorTransparent`, `SubtleFillColorSecondary`, `SubtleFillColorTertiary`, and Window in high contrast.
- `static readonly StateTokens TileSelectedBackground`: Selected tile fill across rest, hover, pressed, and disabled states: `SubtleFillColorSecondary` at rest, `SubtleFillColorTertiary` under pointer, `SubtleFillColorSecondary` pressed/disabled, Window in high contrast.

**Properties**

- `static Style GroupHeader { get; }`: The style of a group's header: `GridViewHeaderItem`, 20 px text in the primary colour, inset 12,8,12,0 above a 4 px margin.
- `static Style SelectionBadge { get; }`: The shared style of the top-end 18 x 18 selection checkmark badge inside a selected tile.
- `static Style Tile { get; }`: The shared style of an unselected grid tile: subtle hover/pressed fills, radius 4, and focus visual. The fills change at once, as those of WinUI's `GridViewItem`, which has no background transition, and of a list's rows do.
- `static Style TileSelected { get; }`: The shared style of a selected grid tile: 2 px accent border, subtle fill, radius 4, and focus visual.


## HierarchyEntry<T>

`readonly struct HierarchyEntry<T>`

One row of a `Fuju.HierarchyListNode`: an item at a depth, or the placeholder shown under an item whose children are loading.

**Properties**

- `T Item { get; }`: The item; for a placeholder, the item whose children are loading.
- `bool IsPlaceholder { get; }`: Whether this is the placeholder under an item whose children are loading.
- `int Depth { get; }`: How deep the row is: 0 for the roots.


## HierarchyListNode<T, TKey>

`sealed class HierarchyListNode<T, TKey> : ListNode where TKey : notnull`

A lazy list over a hierarchy flattened to its visible rows: the roots, and under each expanded item its children, recursively. Only rows in or near the viewport get nodes, as with `List`. Created with `UI.HierarchyList`; the tree control is built on it.

**Constructors**

None that is public or protected.

**Properties**

- `HierarchyEntry<T> this[int index] { get; }`: The row at an index, as of the last change.
- `int ExpansionVersion { get; }`: Changes whenever any row is expanded, collapsed or starts or stops loading. Tracked.

**Methods**

- `TKey KeyAt(int index)`: The key of a row's item.
- `bool CanExpand(T item)`: Whether an item can have children: it has some, or the `hasChildren` function says so before they are loaded.
- `bool IsExpanded(T item)`: Whether an item is expanded. Tracked through `HierarchyListNode` (or the bound getter).
- `bool IsLoading(T item)`: Whether an item's children are loading. Tracked through `HierarchyListNode`.
- `int IndexOf(TKey key)`: The index of the row of an item, or -1 if it is not visible (under a collapsed item, or unknown).
- `int ParentIndexOf(int index)`: The index of the row's parent, or -1 for a root.
- `void ExpandAll(T item)`: Expands an item and every item under it, recursively (its loaded descendants, for a loader).
- `void Reload(T item)`: Forgets an item's loaded children and loads them again if it is expanded.
- `void SetExpanded(T item, bool expanded)`: Expands or collapses an item, as the user would: through the bound setter if there is one.


## HyperlinkSpan

`sealed class HyperlinkSpan : TextSpan, IItemEntry`

A span that is a hyperlink: Fluent's hyperlink colours in every state, underlined, the pointing-hand cursor, a `Tab` stop, activated with a click, `Enter` or `Space`. Created with `UI.Hyperlink`.

**Constructors**

- `HyperlinkSpan(string text, Action onClick)`: Creates a link.

**Properties**

- `Action OnClick { get; }`: What activating the link does.
- `Action<Node>? ConfigureContainer { get; set; }`: What `.ItemContainer(...)` does to the link's node: the one that takes its focus, hover and clicks, over its text. Set it before the link goes into a text; it runs again if the link is put into another.


## IItemEntry

`interface IItemEntry`

A description of one item of a control (a menu entry, a navigation item, a tab, a column) that lets the application change the node the control makes for it, with `.ItemContainer(...)`.

**Properties**

- `Action<Node>? ConfigureContainer { get; set; }`: Changes a container made for the item, or `null`. Set with `.ItemContainer(...)`.


## IOSBackdrop

`readonly struct IOSBackdrop : IEquatable<IOSBackdrop>`

A material on iOS and iPadOS, in UIKit's vocabulary: a blur of a system material or Liquid Glass, with its options.

**Properties**

- `Color? GlassTint { get; init; }`: For `IOSBackdropKind.Glass`, the colour the glass is tinted towards, if any.
- `IOSBackdropKind Kind { get; init; }`: Which kind of material, or none.
- `IOSBlurStyle BlurStyle { get; init; }`: For `IOSBackdropKind.Blur`, the style.
- `IOSGlassStyle GlassStyle { get; init; }`: For `IOSBackdropKind.Glass`, the style.

**Methods**

- `bool Equals(IOSBackdrop other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static IOSBackdrop Blur(IOSBlurStyle style)`: A `UIBlurEffect` of `style`.
- `static IOSBackdrop Glass(IOSGlassStyle style = IOSGlassStyle.Regular, Color? tint = null)`: Liquid Glass, a `UIGlassEffect` of `style`, optionally tinted towards `tint` (`tintColor`). The glass takes the shape's corner radii.

**Operators**

- `static bool operator !=(IOSBackdrop left, IOSBackdrop right)`: Whether two backdrops differ.
- `static bool operator ==(IOSBackdrop left, IOSBackdrop right)`: Whether two backdrops are equal.


## IOSBackdropKind

`enum IOSBackdropKind : byte`

Which kind of iOS material an `Fuju.IOSBackdrop` is.

**Fields**

- `Blur = 1`: A `UIVisualEffectView` with a `UIBlurEffect` of a system material.
- `Glass = 2`: Liquid Glass: a `UIVisualEffectView` with a `UIGlassEffect`, where the system has it.
- `None = 0`: None: the solid colour.


## IOSBlurStyle

`enum IOSBlurStyle : byte`

`UIBlurEffectStyle`'s system materials, by Apple's names and values (iOS 27 SDK, `UIBlurEffect.h`): the styles that adapt to light and dark, from the thinnest to the thickest. The traditional styles and the always-light and always-dark variants are left out: the material takes the content's theme.

**Fields**

- `SystemChromeMaterial = 10`: `UIBlurEffectStyleSystemChromeMaterial`: the thickest.
- `SystemMaterial = 8`: `UIBlurEffectStyleSystemMaterial`.
- `SystemThickMaterial = 9`: `UIBlurEffectStyleSystemThickMaterial`.
- `SystemThinMaterial = 7`: `UIBlurEffectStyleSystemThinMaterial`.
- `SystemUltraThinMaterial = 6`: `UIBlurEffectStyleSystemUltraThinMaterial`: the most translucent.


## IOSGlassStyle

`enum IOSGlassStyle : byte`

`UIGlassEffectStyle`.

**Fields**

- `Clear = 1`: Clear glass (`UIGlassEffectStyleClear`): highly translucent; only over visually rich backgrounds (photos, video).
- `Regular = 0`: Standard glass (`UIGlassEffectStyleRegular`): for surfaces with text, such as menus and popovers.


## ISelectionParticipant

`interface ISelectionParticipant`

Content of a node of one's own that takes part in the selection of the `Fuju.SelectionArea` around it, as text does: an image, a formula, a chart with a caption. Attach it with `.SelectionParticipant(participant)`.

**Properties**

- `int Length { get; }`: The number of positions after the first: 1 for content selected as one unit.

**Methods**

- `(int Start, int End) ParagraphAt(int position)`: The paragraph around a position, which a triple click selects. By default the whole content.
- `(int Start, int End) WordAt(int position)`: The word around a position, which a double click selects. By default the whole content.
- `int GetRects(int start, int end, Span<Rect> rects)`: The rectangles that cover the content from `start` to `end`, from the node's top-left corner.
- `int HitTest(Point point)`: The position nearest a point, which may lie outside the node (a drag past its edge).
- `int Move(int position, SelectionMovement movement, bool forward)`: Where a keyboard movement from a position ends inside the content; the position itself when it cannot move, and the selection then goes on to the next participant. By default to the end going forward and the start going back.
- `void GetContent(int start, int end, SelectionContent content)`: Appends the content from `start` to `end` as it is copied: its plain text, and other formats if it has them.
- `void SetSelection(int start, int end)`: Which part is selected now, from `start` to `end`; equal when none is.


## IShape

`interface IShape`

A zero-allocation geometric shape description that resolves into a `Fuju.ShapeOutline` for a bounding size and layout direction.

**Methods**

- `ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path)`: Resolves the shape for a box of `size`.


## IconNode

`sealed class IconNode : Node`

A vector icon: a `Fuju.VectorPath` filled with one colour or its own embedded colours and gradients. Created with `UI.Icon`.

**Constructors**

- `IconNode()`: Creates an icon with an empty path.

**Fields**

- `const float DefaultSize = 16f`: The side of an icon that is not sized otherwise, in logical pixels: Fluent's small icon size.

**Properties**

- `Color IconColor { get; set; }`: The node's own colour, or transparent when it inherits its colour (or uses a token).
- `VectorPath IconPath { get; set; }`: The path drawn.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## IconSlot

`sealed class IconSlot`

What an application puts where a control shows an icon: a vector path, a path that follows state, an image, or any content. As WinUI's `IconElement`.

**Constructors**

None that is public or protected.

**Properties**

- `VectorPath? Path { get; }`: The vector path, tracked if it follows state; `null` for an image or content.

**Operators**

- `static implicit operator IconSlot?(ContentSlot? content)`: The content of a slot, centred in the icon's square.
- `static implicit operator IconSlot?(Func<Node>? content)`: Any content, centred in the icon's square.
- `static implicit operator IconSlot?(Func<VectorPath>? path)`: A vector icon whose path follows a tracked function.
- `static implicit operator IconSlot?(ImageSource? image)`: An image, in its own colours.
- `static implicit operator IconSlot?(VectorPath? path)`: A vector icon; `null` stays `null`, for an icon left out.


## ImageLoadState

`enum ImageLoadState : byte`

Where an image node is in loading its source.

**Fields**

- `Empty = 0`: The node has no source, or is not in a window.
- `Failed = 3`: The source could not be read or decoded; `ImageNode.LoadError` says why.
- `Loaded = 2`: The image is shown.
- `Loading = 1`: The source is being read and decoded.


## ImageNode

`sealed class ImageNode : Node`

An image: a raster or SVG `ImageNode.ImageSource`, loaded off the UI thread and drawn at the size shown. Created with `UI.Image`.

**Constructors**

- `ImageNode()`: Creates an image node without a source.

**Properties**

- `Align HorizontalImageAlignment { get; set; }`: Where the image sits horizontally in the content box when it does not fill it; start and end follow the layout direction. Centred by default.
- `Align VerticalImageAlignment { get; set; }`: Where the image sits vertically in the content box when it does not fill it. Centred by default.
- `Exception? LoadError { get; }`: Why the last load failed, or `null`. Tracked.
- `ImageLoadState LoadState { get; }`: Where the node is in loading its source. Tracked.
- `ImageSource? ImageSource { get; set; }`: The image to show, or `null` for none. Tracked.
- `Size NaturalSize { get; }`: The image's natural size in logical pixels, once its header has been read; empty before.
- `Stretch StretchMode { get; set; }`: How the image fills the content box. `Stretch.Uniform` by default, as in WinUI.
- `bool IsMonochrome { get; set; }`: Whether only the image's coverage is drawn, in the inherited foreground colour (the nearest ancestor's `Foreground`, else the theme's primary text colour): for monochrome icons that follow the theme and the interaction states. Changing the colour repaints without decoding again.
- `bool IsPlaying { get; set; }`: Whether an animated image plays; on by default. Off, it holds the frame it shows, the first if it has not played yet, and asks for no frames; on again, it goes on from there. With reduced motion the first frame is shown either way. Does nothing to a still image.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## Inbox

`static class Inbox`

Consumes asynchronous streams on the UI thread.

**Methods**

- `static Inbox<T> Consume<T>(IAsyncEnumerable<T> source, Action<T> handler)`: Enumerates an asynchronous stream on the thread pool and hands each item to a handler on the UI thread, in order, through an `Fuju.Inbox` in the current scope.


## Inbox<T>

`sealed class Inbox<T> : IDisposable`

An entry point for data produced on other threads: `Inbox` may be called from any thread, and the handler runs on the UI thread, once per item, in the order the items were sent.

**Constructors**

- `Inbox(Action<T> handler)`: Creates an inbox in the current scope. Call it on the UI thread.

**Properties**

- `bool IsClosed { get; }`: Whether the inbox has stopped accepting items, because it or its scope was disposed.

**Methods**

- `bool Send(T item)`: Queues an item for the handler. May be called from any thread.
- `void Dispose()`: Closes the inbox: waiting items are dropped and later ones are ignored.


## InlineAlignment

`enum InlineAlignment : byte`

Where an inline object (`Fuju.InlineObjectSpan`) is placed on its line, vertically.

**Fields**

- `Baseline = 0`: The node's bottom on the text's baseline, as an image in a sentence sits, or for a text node its first line's baseline on the text's. `InlineObjectSpan.BaselineOffset` raises it.
- `Bottom = 3`: The node's bottom at the line's bottom.
- `Center = 1`: The node's middle at the middle of the font box (ascent to descent) of the span's font.
- `Top = 2`: The node's top at the line's top.


## InlineDocument

`sealed class InlineDocument`

A document of text and tokens, such as mentions, files or tags. Editors share its content and undo history. Each editor supplies its own nodes for the tokens. A computation that reads the document runs again when it changes.

**Constructors**

- `InlineDocument(bool singleLine = false)`: Creates an empty document.

**Properties**

- `bool CanRedo { get; }`: Whether there is an undone edit to redo, and no composition in progress.
- `bool CanUndo { get; }`: Whether there is an edit to undo, and no composition in progress.
- `bool IsComposing { get; }`: Whether an input method is composing in a text box showing the document.
- `bool IsSingleLine { get; }`: Whether the document holds one line. A single-line document drops line breaks inserted from code.
- `int Length { get; }`: The length in UTF-16 code units, counting each token as one.
- `int Version { get; }`: A number that increases with every change, and when an input method starts or ends composing.

**Methods**

- `InlineFragment GetFragment()`: A snapshot of the whole document.
- `InlineFragment GetFragment(int start, int end)`: A snapshot from `start` up to, but excluding, `end`.
- `bool Redo()`: Redoes the last undone edit.
- `bool TryReplace(int start, int end, InlineFragment fragment)`: Replaces a range as one undo step. An empty fragment deletes the range. Selections move with the text. A document edit is independent of each editor's length limit and read-only state.
- `bool TryReset(InlineFragment? fragment = null)`: Loads a fragment or empties the document. Clears undo history and expires the local clipboard copy.
- `bool Undo()`: Undoes the last edit, made anywhere.
- `string GetText(int start, int end)`: The text of a range with U+FFFC in each token's place.
- `string ToPlainText()`: The whole text, with each object's alternative text in its place. It is built once after each change of the content.


## InlineFragment

`sealed class InlineFragment`

An immutable sequence of text and tokens. A fragment keeps the values and alternative text independently of the document and its views. Each insertion creates new occurrences.

**Constructors**

- `InlineFragment(params InlineSegment[] segments)`: Creates a fragment from its parts.

**Properties**

- `IReadOnlyList<InlineSegment> Segments { get; }`: The parts, in order.
- `int Length { get; }`: The length in UTF-16 code units, counting each token as one.
- `static InlineFragment Empty { get; }`: A fragment with nothing in it.

**Methods**

- `string ToPlainText()`: The text, with each object's alternative text in its place.


## InlineObjectSpan

`sealed class InlineObjectSpan : TextSpan`

A node placed in the middle of a text: an image in a sentence, a formula, a small control. Created with `UI.InlineObject`. In the text it is one character, U+FFFC (OBJECT REPLACEMENT CHARACTER).

**Constructors**

- `InlineObjectSpan(Node node, string alternativeText = "")`: Creates an inline object.

**Properties**

- `InlineAlignment VerticalAlignment { get; }`: Where the node is placed on its line, vertically; `InlineAlignment.Baseline` by default.
- `Node ObjectNode { get; }`: The node shown.
- `float BaselineShift { get; }`: How far above where `InlineAlignment.Baseline` puts it the node is raised, in logical pixels.
- `string AlternativeText { get; }`: What the object is copied as, and what a screen reader reads in the text's value.

**Methods**

- `InlineObjectSpan Alignment(InlineAlignment alignment)`: Sets where the node is placed on its line, vertically.
- `InlineObjectSpan BaselineOffset(float offset)`: Raises the node above where `InlineAlignment.Baseline` puts it, in logical pixels (negative lowers it): for a formula whose own baseline is not at its bottom. Other alignments ignore it.


## InlineSegment

`sealed class InlineSegment`

A run of text or one token in an `Fuju.InlineFragment`.

**Constructors**

None that is public or protected.

**Properties**

- `InlineToken? Token { get; }`: The token, or null for a run of text.
- `string Text { get; }`: The text, or the object's alternative text.

**Methods**

- `static InlineSegment FromText(string text)`: A run of text.
- `static InlineSegment FromToken(InlineToken token)`: An object.


## InlineToken

`sealed class InlineToken`

An application value with alternative text for copying and screen readers. The same token can occur any number of times in an `Fuju.InlineDocument`.

**Constructors**

- `InlineToken(object value, string alternativeText)`: Creates a token.

**Properties**

- `object Value { get; }`: The application's value.
- `string AlternativeText { get; }`: The text that stands for the object in plain text and to assistive technology.


## InlineTokenContext

`sealed class InlineTokenContext : Observable`

The token and removal action for one occurrence in one editor. The editor passes this context to the function that creates the node for that occurrence.

**Constructors**

None that is public or protected.

**Properties**

- `InlineToken Token { get; }`: The token.
- `bool CanRemove { get; }`: Whether this context is still attached and its editor allows changes outside composition. Bind a remove button with `.Enabled(() => item.CanRemove)`. A disabled editor also disables its children independently of this property.

**Methods**

- `bool TryRemove()`: Removes only this occurrence in one undo step. The selection moves with the text.


## InputModifiers

`static class InputModifiers`

Chained modifiers for focus, the keyboard, scrolling and the cursor: each changes the node it is called on and returns it.

**Methods**

- `static T Cursor<T>(this T node, CursorShape cursor) where T : Node`: Sets the cursor shown while the pointer is over the node or a descendant that sets none. Disabled nodes' cursors are ignored, so the nearest enabled ancestor's applies.
- `static T Cursor<T>(this T node, Func<CursorShape> cursor) where T : Node`: Binds the cursor shown over the node to a tracked function.
- `static T Cursor<T>(this T node, Func<bool> when, CursorShape cursor, CursorShape otherwise = CursorShape.Arrow) where T : Node`: Shows `cursor` over the node while a tracked condition holds and `otherwise` while it does not.
- `static T FocusOrder<T>(this T node, int order) where T : Node`: Places the node in `Tab` order among the other stops of its focus scope: stops are sorted by this value, and those with the same value (zero by default) keep their tree order.
- `static T FocusScope<T>(this T node, bool contain = false) where T : Node`: Makes the node a focus scope: the focusable nodes inside it are ordered among themselves, and the scope is one stop in its parent's order, so its contents are visited together.
- `static T Focusable<T>(this T node, bool focusable = true) where T : Node`: Lets the node take focus, or stops it from doing so. Clickable nodes and nodes that take text are focusable without this; `.Focusable(false)` takes them out of focus and `Tab` order.
- `static T NestedScroll<T>(this T node, NestedScrollConnection connection) where T : Node`: Lets a connection share direct pans and their flings with a `Fuju.Scroller` at or below this node. Connections on the same node nest in registration order, the first outermost. Wheel and trackpad input continues to use `InputModifiers.OnScroll`. Keys and programmatic moves do not enter this chain.
- `static T OnContextRequested<T>(this T node, Action<ContextRequestedEventArgs> handler) where T : Node`: Calls a handler when the user asks for a context menu on the node or a descendant: presses the secondary button over it (on release on Windows, on press elsewhere; `Control`-click on Apple systems), holds a touch on it still for half a second, or presses the menu key or `Shift`+`F10` while it or a descendant has focus. The request goes to the deepest node concerned and bubbles to its ancestors until a handler sets `ContextRequestedEventArgs.Handled`; disabled nodes are skipped. `.ContextMenu(...)` is built on it.
- `static T OnControlKeyDown<T>(this T node, Action<KeyEventArgs> handler, bool first = false) where T : Node`: Adds a control's own handling of key presses to the node: what a control does with a key (a list's arrows, a text box's editing). It runs after the application's `InputModifiers.OnKeyDown` handlers on the node left the press unhandled, so an application can always take a key from a control. Several run in the order they were added, each only if the ones before left the press unhandled; `first` puts this one before them, as a control built around another (a number box around a text box) takes the arrows before the inner control does.
- `static T OnDoubleClick<T>(this T node, Action action) where T : Node`: Calls an action when the node or a descendant is double-clicked with the primary button: on the second press of a series the system counts as a double click (its double-click time and distance: `NSEvent.doubleClickInterval` on macOS, `GetDoubleClickTime` and `SM_CXDOUBLECLK` on Windows; on Linux, GTK's default of 400 ms within 5 logical pixels, since neither Wayland nor X11 says). Only the nearest node on the way up that takes double clicks gets it; disabled nodes are skipped.
- `static T OnFocusChanged<T>(this T node, Action<bool> handler) where T : Node`: Calls a handler when the node gains (`true`) or loses focus.
- `static T OnHoverChanged<T>(this T node, Action<bool> handler) where T : Node`: Calls a handler when the pointer comes over the node or a descendant (`true`) and when it leaves them (`false`), also because the node goes from the window under it. Moving among the node's descendants calls nothing.
- `static T OnKeyDown<T>(this T node, Action<KeyEventArgs> handler) where T : Node`: Calls a handler for key presses (and repeats) that reach the node: those sent to it while it has focus and those bubbling up from a focused descendant. Set `KeyEventArgs.Handled` to stop the press. Handlers added to one node run in the order they were added, and before the node's own behaviour as a control: on a text area, a handler that takes `Enter` runs before the line break is inserted.
- `static T OnKeyUp<T>(this T node, Action<KeyEventArgs> handler) where T : Node`: Calls a handler for key releases that reach the node, as `InputModifiers.OnKeyDown` does for presses.
- `static T OnPinch<T>(this T node, Action<PinchEventArgs> handler) where T : Node`: Calls a handler through a pinch over the node: two fingers on a touch screen, from the moment they have moved (apart, together or round each other) enough to be a pinch until one lifts, or a trackpad's pinch where the system reports one (macOS, iPadOS, Linux on Wayland). The nearest node around both fingers that takes pinches (this modifier, a scroll view that zooms, a semantic zoom) takes the whole pinch: the first finger's press, long press and panning end without a click, and no other node sees the fingers until they lift. Disabled nodes take none.
- `static T OnPointerCanceled<T>(this T node, Action<PointerEventArgs> handler) where T : Node`: Calls a handler when the system takes a pointer away over the node or a descendant: a finger that became a system gesture (a swipe from the screen's edge, say), a press the window lost. Whatever the pointer began ends without a click or a drop, and nothing it did should stand: put back what a press or a move changed. Routed as `InputModifiers.OnPointerPressed` routes presses, from where the platform last saw the pointer. `PointerEventArgs.Event`'s `PointerId` is zero when every pointer was taken.
- `static T OnPointerMoved<T>(this T node, Action<PointerEventArgs> handler) where T : Node`: Calls a handler when the pointer moves over the node or a descendant, with or without a button held, routed as `InputModifiers.OnPointerPressed` routes presses. Moves are reported as the system reports them, at most once per event, and only where the pointer is: a move outside the node during a press that began on it is not reported here (`.Draggable(...)` follows a press).
- `static T OnPointerPressed<T>(this T node, Action<PointerEventArgs> handler) where T : Node`: Calls a handler when a pointer button (any of them) goes down over the node or a descendant. The press goes to the deepest node under the pointer and bubbles to its ancestors until a handler sets `PointerEventArgs.Handled`; disabled nodes are skipped. `PointerEventArgs.ClickCount` counts presses in quick succession by the system's rules.
- `static T OnPointerReleased<T>(this T node, Action<PointerEventArgs> handler) where T : Node`: Calls a handler when a pointer button goes up over the node or a descendant, routed as `InputModifiers.OnPointerPressed` routes presses (to the node under the pointer at the release, which need not be where the press began).
- `static T OnScroll<T>(this T node, Action<ScrollEventArgs> handler, bool first = false) where T : Node`: Calls a handler for wheel and trackpad scrolling over the node or its descendants. Scrolling goes to the deepest node under the pointer and bubbles to its ancestors until a handler sets `ScrollEventArgs.Handled`. Disabled nodes are skipped.
- `static T RemoveFocusChanged<T>(this T node, Action<bool> handler) where T : Node`: Stops calling a handler that `InputModifiers.OnFocusChanged` added.
- `static T RemoveHoverChanged<T>(this T node, Action<bool> handler) where T : Node`: Stops calling a handler that `InputModifiers.OnHoverChanged` added.
- `static T Shortcut<T>(this T node, KeyChord chord, Action action) where T : Node`: Calls an action when a key chord is pressed anywhere in the node's window while the window has keyboard focus and the node is mounted, visible and enabled. The registration lives as long as the node: it ends when the node leaves the tree.


## Insets

`readonly struct Insets : IEquatable<Insets>`

Four per-side amounts in direction-relative terms: start, top, end and bottom. Used for padding and border widths, which are resolved to physical `Fuju.Edges` from the node's `Fuju.LayoutDirection` when it is laid out and painted.

**Constructors**

- `Insets(float Start, float Top, float End, float Bottom)`: Creates insets with an amount per side.
- `Insets(float all)`: Creates insets with the same amount on every side.
- `Insets(float horizontal, float vertical)`: Creates insets from a horizontal amount (start and end) and a vertical amount (top and bottom).

**Properties**

- `float Bottom { get; init; }`: The amount at the bottom.
- `float End { get; init; }`: The amount at the end edge (right in left-to-right layout, left in right-to-left layout).
- `float Horizontal { get; }`: The sum of the start and end amounts.
- `float Start { get; init; }`: The amount at the start edge (left in left-to-right layout, right in right-to-left layout).
- `float Top { get; init; }`: The amount at the top.
- `float Vertical { get; }`: The sum of the top and bottom amounts.

**Methods**

- `Edges Resolve(LayoutDirection direction)`: The physical edges these insets stand for in a direction.
- `bool Equals(Insets other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Insets left, Insets right)`: Whether two sets of insets differ.
- `static bool operator ==(Insets left, Insets right)`: Whether two sets of insets are equal.


## ItemMove

`enum ItemMove : byte`

A move of the current item that a key asks for; see `ItemSource`.

**Fields**

- `Down = 1`: The `Down` arrow.
- `First = 6`: `Home`: the first item.
- `Last = 7`: `End`: the last item.
- `Left = 2`: The `Left` arrow, whatever the layout direction.
- `PageDown = 5`: `Page Down`: a viewport on.
- `PageUp = 4`: `Page Up`: a viewport back.
- `Right = 3`: The `Right` arrow, whatever the layout direction.
- `Up = 0`: The `Up` arrow.


## ItemNavigator<TKey>

`sealed class ItemNavigator<TKey> where TKey : notnull`

Selecting items and moving among them: a selection, a current item, and what the pointer and the keyboard do to them, for items shown any way at all. A list view and a tree are this and a look; `.ItemNavigation(navigator)` gives it to a `List`, a `HierarchyList` or a `For` whose rows are the application's own.

**Constructors**

- `ItemNavigator(ItemSelection<TKey> selection)`: Creates a navigator over a selection.
- `ItemNavigator(SelectionMode mode = SelectionMode.Single)`: Creates a navigator over a selection it keeps.
- `ItemNavigator(SelectionMode mode, Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)`: Creates a navigator whose selection is the application's state.

**Properties**

- `(bool HasItem, TKey Key) CurrentItem { get; }`: The current item's key, if there is one; tracked.
- `ItemSelection<TKey> Selection { get; }`: The selection.
- `ItemSource<TKey>? Source { get; }`: The items, once the navigator is attached to a node.

**Methods**

- `bool IsCurrent(TKey key)`: Whether an item is the current one; tracked.
- `bool IsSelected(TKey key)`: Whether an item is selected; tracked.
- `bool ShowsFocus(TKey key)`: Whether an item is the current one while the keyboard has the focus here: where a focus visual shows; tracked.
- `void Attach(Node owner, ItemSource<TKey> source)`: Has a node take the focus and the keyboard for the items of a source. A navigator is attached once; the lists do it with `.ItemNavigation(...)`, and a control of its own calls it with its source, then `ItemNavigator` for each item's node.
- `void AttachItem(Node node, TKey key)`: Makes a node an item's: a click on it is a `ItemNavigator`, it shows the focus while the item is current, and assistive technologies read it as an item with its selected state and position. The lists do it for their rows.
- `void MoveCurrent(TKey key)`: Makes an item current and scrolls it into view, without selecting it.
- `void Press(int index, KeyModifiers modifiers = KeyModifiers.None)`: What a click on an item does: makes it current and selects it as the modifiers held say, and without them invokes it.
- `void Select(int index)`: Makes an item current and selects it as a click without modifiers does, without invoking it.


## ItemSelection<TKey>

`sealed class ItemSelection<TKey> where TKey : notnull`

The selection of a list, a table or a tree, by key: a set the object keeps, or the application's own state (`() => Selected, s => Selected = s`), and the anchor that `Shift` ranges start from. An `Fuju.ItemNavigator` drives one from the pointer and the keyboard.

**Constructors**

- `ItemSelection()`: Creates a selection that keeps its keys itself.
- `ItemSelection(SelectionMode mode)`: Creates a selection in a mode, that keeps its keys itself.
- `ItemSelection(SelectionMode mode, Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)`: Creates a selection bound to the application's state.

**Properties**

- `IReadOnlySet<TKey> Keys { get; }`: The selected keys; tracked.
- `SelectionMode Mode { get; set; }`: The selection mode; tracked, so that what a control tells assistive technologies follows a change of it.
- `bool AllowsMultiple { get; }`: Whether several items can be selected; tracked.

**Methods**

- `bool Contains(TKey key)`: Whether an item is selected; tracked. In a tree whose check boxes go with those under them, also when the key that says so is that of an item above it, or those of every item under it.
- `void Bind(Func<IReadOnlySet<TKey>> get, Action<IReadOnlySet<TKey>> set)`: Binds the selection to the application's state.
- `void Clear()`: Deselects everything.
- `void SelectAll(int count, Func<int, TKey> keyAt, Func<int, bool>? canSelect = null)`: Selects every item, in the modes that allow several.
- `void SelectOnly(TKey key)`: Selects only `key` and makes it the anchor.
- `void SelectRange(int index, int count, Func<int, TKey> keyAt, Func<TKey, int> indexOf, bool add, Func<int, bool>? canSelect = null)`: Selects the items from the anchor to `index` in the order the control shows them, replacing the selection or, with `add`, adding to it. In single mode it selects the item alone.
- `void SetAnchor(TKey key)`: Has the next range start from an item.
- `void Toggle(TKey key)`: Adds or removes `key` and makes it the anchor.


## ItemSource<TKey>

`abstract class ItemSource<TKey> where TKey : notnull`

The items an `Fuju.ItemNavigator` moves over, by index: what they are, and which one lies in which direction from another. The lists have one of their own (`.ItemNavigation(...)`); an arrangement of items the core does not know, such as a board of columns, derives one.

**Constructors**

- `protected ItemSource()`

**Properties**

- `abstract int Count { get; }`: The number of items.
- `virtual int FirstVisibleIndex { get; }`: The first item in view, where the keyboard starts when no item is current.

**Methods**

- `abstract TKey KeyAt(int index)`: The key of the item at an index.
- `abstract int IndexOf(TKey key)`: The index of the item with a key, or -1 if there is none.
- `abstract int Move(int index, ItemMove move)`: The index a key moves to from an item: the same index if there is nothing further that way, or -1 if the key means nothing in this arrangement (`Left` in a column), which leaves it to the nodes around.
- `protected int MoveAlong(int index, ItemMove move, ItemMove back, ItemMove on, int page)`: A move along a sequence: a step for the arrow that goes that way, a page of `page` items, or an end, passing over items that cannot be current. The other arrows are -1.
- `protected int NextEnabled(int index, int step)`: The nearest item that can be current, from an index on in a direction (1 or -1), the index included; -1 if there is none.
- `virtual (int Position, int Size) PositionInSet(int index)`: The item's 1-based position and the number of items it is one of, as assistive technologies tell them: among the items that can be reached unless a source says otherwise; (0, 0) for an item without one.
- `virtual Node? NodeOf(int index)`: The node that shows an item, or `null` while it has none.
- `virtual bool Invoke(int index)`: Invokes an item: it was clicked, or `Enter` was pressed on it. Returns whether invoking does anything.
- `virtual bool IsEnabled(int index)`: Whether the item at an index can be the current one and be selected: not a disabled item, a group's header or a placeholder. `ItemSource` passes over the others.
- `virtual bool OnKey(int index, KeyEventArgs e)`: Handles a key the arrangement has a use of its own for, before the navigator does, as a tree expands an item.
- `virtual string? TextOf(int index)`: The text typing matches, or `null` for an item it passes over.
- `virtual void Reveal(int index)`: Scrolls an item into view.


## Justify

`enum Justify : byte`

How a container distributes the space its children leave free along its axis.

**Fields**

- `Center = 1`: Children are packed in the middle.
- `End = 2`: Children are packed at the end (horizontally the end edge).
- `SpaceBetween = 3`: The free space is divided equally between adjacent children.
- `Start = 0`: Children are packed at the start (horizontally the start edge).


## Key

`readonly struct Key : IEquatable<Key>`

A logical key: what a key press means with the current layout. Either a `Fuju.NamedKey` or one Unicode character. It is a small value and is never a string, so reporting one allocates nothing.

**Properties**

- `NamedKey Named { get; }`: What kind of key this is; `NamedKey.Character` for a key that produces a character.
- `bool IsCharacter { get; }`: Whether the key produces a character.
- `int CodePoint { get; }`: The character as a Unicode scalar value, or zero for a named key.
- `static Key ArrowDown { get; }`: The down arrow (`NamedKey.ArrowDown`).
- `static Key ArrowLeft { get; }`: The left arrow (`NamedKey.ArrowLeft`; the start side in left-to-right text).
- `static Key ArrowRight { get; }`: The right arrow (`NamedKey.ArrowRight`).
- `static Key ArrowUp { get; }`: The up arrow (`NamedKey.ArrowUp`).
- `static Key Backspace { get; }`: `Backspace`.
- `static Key Delete { get; }`: Forward delete.
- `static Key End { get; }`: `End`.
- `static Key Enter { get; }`: `Enter`.
- `static Key Escape { get; }`: `Escape`.
- `static Key Home { get; }`: `Home`.
- `static Key PageDown { get; }`: `Page Down`.
- `static Key PageUp { get; }`: `Page Up`.
- `static Key Space { get; }`: The space bar: the character U+0020.
- `static Key Tab { get; }`: `Tab`.

**Methods**

- `bool Equals(Key other)`: (Inherited documentation.)
- `bool EqualsIgnoringCase(Key other)`: Whether two keys are the same, comparing characters without regard to case (by the invariant simple case mapping), so that `z` and `Z` match. Shortcuts compare keys this way.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Key FromCodePoint(int codePoint)`: A key that produces a character.
- `static Key FromNamed(NamedKey named)`: A named key.

**Operators**

- `static bool operator !=(Key left, Key right)`: Whether two keys differ.
- `static bool operator ==(Key left, Key right)`: Whether two keys are the same.
- `static implicit operator Key(NamedKey named)`: A named key.
- `static implicit operator Key(char character)`: A key that produces a character. Surrogates are not characters and are rejected.


## KeyModifiers

`[Flags] enum KeyModifiers : ushort`

Modifier keys and lock states.

**Fields**

- `Alt = 4`: `Alt`; `Option` on Apple keyboards. `AltGr` is reported as `Control`+`Alt` where the system does so.
- `CapsLock = 256`: Caps Lock is on. A lock state, ignored when shortcuts are matched.
- `Control = 2`: `Control`.
- `Meta = 8`: The Windows key, `Command` on Apple keyboards, Super on Linux.
- `None = 0`: No modifiers.
- `NumLock = 512`: Num Lock is on. A lock state, ignored when shortcuts are matched.
- `Primary = 16`: The modifier that the platform's own shortcuts use: `KeyModifiers.Meta` (`Command`) on Apple systems and `KeyModifiers.Control` elsewhere (see `IPlatform.PrimaryModifier`). It only appears in shortcut chords, which resolve it when they are matched; events never carry it.
- `Shift = 1`: `Shift`.


## Layout

`abstract class Layout : Node`

The base class of containers. A container decides how its children are sized and placed by implementing `Layout.Arrange`.

**Constructors**

- `protected Layout()`: Creates a container.

**Methods**

- `protected abstract Size Arrange(LayoutChildren children, Constraints constraints)`: Measures and places the children. Each child must be measured at most once; a Debug build of Fuju throws if one is measured twice (the published packages are Release builds, which do not check).
- `protected sealed override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)


## LayoutChild

`readonly ref struct LayoutChild`

One child being laid out by its container.

**Properties**

- `Node Node { get; }`: The child node, for reading the properties that concern its parent's layout.
- `Size Size { get; }`: The child's size as of its last measurement.
- `TextLine FirstLine { get; }`: The child's first line of text as of its measurement, from its top edge, or `TextLine.None`: what to align it by. Read it after `LayoutChild.Measure`; the container is then laid out again whenever the line can have moved (see `Node.FirstLine`).
- `TextLine LastLine { get; }`: The child's last line of text, as `LayoutChild.FirstLine` gives its first (see `Node.LastLine`).
- `float Grow { get; }`: The child's grow factor.

**Methods**

- `Size Measure(Constraints constraints)`: Measures the child under constraints, laying out its subtree, and returns its size, which is on the device pixel grid (`LayoutChildren.Grid`); the constraints are rounded to it first.
- `Size MeasureTrial(Constraints constraints)`: Measures the child to learn the size it takes under some constraints, before `LayoutChild.Measure` lays it out under the ones the container settles on: a container that hugs its content asks for the natural width so. What scrolls inside the child (a scroll view, a list, a text box) keeps the place it is scrolled to, which the trial's other width, and so other length of content, could not hold.
- `void Place(Point position)`: (Inherited documentation.)
- `void Place(float x, float y)`: Places the child's start-top corner relative to the content's start-top corner: `x` is the distance from the start edge (see `Fuju.Layout` on direction). The position is rounded to the nearest device pixel (`LayoutChildren.Grid`).


## LayoutChildren

`readonly ref struct LayoutChildren`

The children a container lays out during one call of `Arrange`.

**Properties**

- `LayoutChild this[int index] { get; }`: The child at an index.
- `LayoutDirection Direction { get; }`: The direction the container lays out in. Placements are mirrored for `LayoutDirection.RightToLeft` after `Arrange` returns.
- `PixelGrid Grid { get; }`: The window's device pixel grid, which the children's sizes and positions lie on: `LayoutChild.Measure` and `LayoutChild.Place` round to it. Use it to divide space between children (`PixelGrid.Share`) so that the parts still add up to the whole.
- `int Count { get; }`: The number of children.

**Methods**

- `void AllowRemeasure()`: Lets the container measure its children once more in this pass, for one that sizes itself to what a child wants: it measures the child unbounded to learn its natural size, then under the size it settles on. See `LayoutPass.AllowRemeasure`.


## LayoutDirection

`enum LayoutDirection : byte`

The direction content flows in horizontally. Layout is written in terms of a start and an end edge; the direction decides which physical edge each one is.

**Fields**

- `Inherit = 0`: Use the parent's direction (for a root, the window's).
- `LeftToRight = 1`: Start is the left edge, end is the right edge.
- `RightToLeft = 2`: Start is the right edge, end is the left edge: the layout is mirrored.


## LayoutPass

`sealed class LayoutPass`

One window's layout, as a node that measures itself sees it (`Node.MeasureContent`): it passes the pass to its children's `Node.Measure` and reads the direction it lays out in and the device pixel grid its results lie on (`LayoutPass.Grid`).

**Constructors**

None that is public or protected.

**Properties**

- `ITextSystem TextSystem { get; }`: The text system the window's text is laid out with: its platform's, or in a test the one the test platform was given. A node that lays text out in `Node.MeasureContent` uses this one, never a global, so that the text of each window is measured by the system that draws it.
- `PixelGrid Grid { get; }`: The window's device pixel grid, which every size and position this pass produces lies on (see `Fuju.PixelGrid`). Inside a `Fuju.ViewboxNode` it is the same grid, in the scaled content's own coordinates.
- `bool IsRightToLeft { get; }`: Whether the node being measured lays out right to left: start is on the right.

**Methods**

- `void AllowRemeasure()`: Lets a container measure its children once more in this pass: the one sanctioned exception to measuring each child at most once, for a scrolling container whose scroll bars take space from the content (`ScrollBarMode.AlwaysBeside`) and so learns only from the content's size whether it needs the space. It measures at most three times, and only while that decision changes.


## LinearLayout

`abstract class LinearLayout : Layout`

A container that places its children one after another along an axis.

**Constructors**

None that is public or protected.

**Properties**

- `Align ItemAlignment { get; set; }`: How children are placed across the axis, unless they set their own alignment.
- `Justify Justification { get; set; }`: How free space along the axis is distributed.
- `float Spacing { get; set; }`: The space between adjacent children, in logical pixels.

**Methods**

- `protected sealed override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## LinuxBackdrop

`enum LinuxBackdrop : byte`

A material on Linux, in the compositors' vocabulary: the background effect of `ext-background-effect-v1` (Wayland) or KWin's blur behind a window (`_KDE_NET_WM_BLUR_BEHIND_REGION`, X11). Neither has a tint; Fuju paints the acrylic tint over the blur.

**Fields**

- `Blur = 1`: The compositor's blur of what is behind (`ext_background_effect_manager_v1.capability.blur`), where it offers one.
- `None = 0`: None: the solid colour.


## ListItemContext

`class ListItemContext`

A row of a list view, for the `Fuju.ListPresenter` that draws it: its item and its state. The properties that change are tracked, so a style or a binding that reads them in a function follows them.

**Constructors**

None that is public or protected.

**Properties**

- `Node Container { get; }`: The row itself, which is clicked and which the presenter's node fills. A part that shows the row's hover and pressed states follows it: `.InteractionStateFrom(item.Container)`. While the row is the current item of a list with the keyboard's focus, its `.FocusVisible(...)` state is on.
- `Orientation Orientation { get; }`: The axis the list's items flow along.
- `bool IsPartiallySelected { get; }`: Whether only some of the items under it are selected, for a tree whose check boxes go with those under them (`.CascadeSelection(...)`); `ListItemContext.IsSelected` is false then. Tracked.
- `bool IsSelected { get; }`: Whether the item is selected; tracked.
- `bool ShowsCheckBox { get; }`: Whether the row shows a check box: a click adds the item to the selection or removes it; tracked.
- `bool ShowsFocus { get; }`: Whether the item is the current one while the keyboard has the focus in the list; tracked.
- `object Item { get; }`: The item, of the type the list was made with.


## ListNode

`abstract class ListNode : Scroller`

A lazily materialising, keyed, scrolling list: like `For`, it maps a tracked sequence to one node per item matched by key, but it creates only the items in or near its viewport. Created with `UI.List(source, key, template)`.

**Constructors**

None that is public or protected.

**Properties**

- `Align ItemAlignment { get; set; }`: How items are placed across the axis, unless they set their own alignment. Stretches by default.
- `Motion? MoveMotion { get; set; }`: How items in view slide to their new places when a change of the source moves them (others are inserted, removed or put in another order), while those it adds fade in and those it removes fade out; `null`, the default of a plain list, has every item in its place at once. Nothing slides under reduced motion, or when the list scrolls at the same time.
- `Node? FooterNode { get; set; }`: A node after the last item that scrolls with the items, or `null`; as `ListNode.HeaderNode`.
- `Node? HeaderNode { get; set; }`: A node before the first item that scrolls with the items, or `null`: a title, a search box. It takes the list's cross extent and its own along the axis, and is not an item: indices, keys and positions do not count it.
- `Orientation FlowOrientation { get; }`: The axis the items follow each other along.
- `bool KeepsItemsInViewAtStart { get; set; }`: Whether a list scrolled to its very top keeps the items in view where they are when items are inserted before the first, as it does anywhere else: for a list that loads earlier items as its top is reached (a conversation's older messages), where what the user was reading must not be pushed away. False by default: the list stays at its top and what was inserted shows.
- `float ContentCrossExtent { get; set; }`: The extent of the content across the axis (its width, for a vertical list), in logical pixels, or `Single.NaN` (the default) for a list that does not scroll across. When it is set, the list scrolls across too, with a second scroll bar, wheel and trackpad deltas, `Shift` with the wheel and the arrow keys across the axis; `Scroller.ScrollOffset` then has both components.
- `float EstimatedItemExtent { get; set; }`: The extent assumed for unmeasured items until any item has been measured, in logical pixels.
- `float FixedItemExtent { get; set; }`: The extent every item takes along the axis, in logical pixels, or `Single.NaN` (the default) for items that size themselves. With a fixed extent the list measures items with exactly that extent, positions are computed rather than summed, and a jump to any offset lands exactly: the path for very long uniform lists.
- `float OverscanExtent { get; set; }`: How far beyond each end of the viewport items are created, in logical pixels.
- `float Spacing { get; set; }`: The space between adjacent items, in logical pixels.
- `int Count { get; }`: The number of items in the source as of the last update.
- `int FirstVisibleIndex { get; }`: The index of the first item visible in the viewport, as of the last layout. Tracked.
- `int LastVisibleIndex { get; }`: The index of the last item visible in the viewport, as of the last layout, or -1 when the list is empty. Tracked. With `ListNode.FirstVisibleIndex` it is the visible range: what a screen reader announces as the rows on screen, or what an application loads data for.
- `int PinnedHeaderIndex { get; }`: The source index of the section header currently pinned at the start edge of the viewport, as of the last layout, or -1 if none. Tracked.
- `protected override Point ViewportOrigin { get; }`: (Inherited documentation.)
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `protected sealed override bool KnowsExtents { get; }`: (Inherited documentation.)

**Methods**

- `Node? MaterializedNode(int index)`: The node that shows an item, while the list has it built: an item in or near the viewport, the section header pinned at its start (`ListNode.PinnedHeaderIndex`), the item that holds focus out of view. Otherwise `null`, for an index without an item too. Its bounds are those of the last layout.
- `protected override Action HoldPlace()`: (Inherited documentation.)
- `protected override Node? HitTestChildren(float lx, float ly)`: (Inherited documentation.)
- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)
- `protected sealed override bool CanScroll(bool vertical, bool forward)`: (Inherited documentation.)
- `protected sealed override void RevealCore(Node descendant, ScrollAlignment alignment)`: (Inherited documentation.)
- `protected sealed override void ScrollByCore(float dx, float dy)`: (Inherited documentation.)
- `protected sealed override void ScrollToCore(Point offset)`: (Inherited documentation.)
- `void ScrollToIndex(int index, ScrollAlignment alignment = ScrollAlignment.Start)`: Scrolls so that an item is visible, aligned as asked, at the next layout.
- `void ScrollToIndex(int index, ScrollAlignment alignment, float position)`: Scrolls so that a place inside an item is visible, aligned as asked, at the next layout: for an item longer than the viewport, or a place that lists whose items have other sizes or another order must agree on.


## ListNode<T, TKey>

`sealed class ListNode<T, TKey> : ListNode where TKey : notnull`

A `Fuju.ListNode` over items of type `T` keyed by `TKey`.

**Constructors**

None that is public or protected.

**Properties**

- `T this[int index] { get; }`: The item at an index, as of the last update.

**Methods**

- `TKey KeyAt(int index)`: The key of the item at an index.
- `int IndexOf(TKey key)`: The index of the item with a key, or -1 if there is none.
- `void ScrollToItem(TKey key, ScrollAlignment alignment = ScrollAlignment.Start)`: Scrolls so that the item with a key is visible, aligned as asked, at the next layout.
- `void ScrollToItem(TKey key, ScrollAlignment alignment, float position)`: Scrolls so that a place inside the item with a key is visible, aligned as asked, at the next layout, whether or not the item has been created (see `ListNode.ScrollToIndex`).


## ListPresenter

`class ListPresenter`

How the rows of the core's lists and trees look. The list view and the tree keep what a row does (clicks, the keyboard, selection, dragging, accessibility) and ask the presenter for a node to show it with. The design has one (`Design.Lists`); a list or a tree takes its own with `.ItemPresenter(...)`.

**Constructors**

- `ListPresenter()`

**Properties**

- `virtual bool ShowsSelectionIndicator { get; }`: Whether a selected row has the short accent bar at its start edge. A row with a check box has none.

**Methods**

- `virtual Edges ItemMargin(Orientation orientation)`: The space between a row's edges and what fills it: 4 px at the sides and 2 px between rows by default.
- `virtual Node CheckBox(ListItemContext item)`: The check box of a row, where `ListItemContext.ShowsCheckBox`: a picture of the item's selected state (a check mark, or a dash where only some of the items under it are selected), since the whole row is clicked.
- `virtual Node ExpandButton(TreeItemContext item)`: The chevron area of a tree's row, which expands and collapses the item when pressed; empty for an item without children.
- `virtual Node GroupHeader(Node content)`: A group's header in a list view (`.GroupHeaders(...)`).
- `virtual Node Item(ListItemContext item, Node content)`: A list view's row.
- `virtual Node LoadingItem(int depth, Node content)`: The row under a tree's item whose children are loading.
- `virtual Node TreeItem(TreeItemContext item, Node content)`: A tree's row.
- `virtual Style ItemStyle(ListItemContext item)`: The style of a list row's backplate; read again when what it reads of the row changes.
- `virtual Style TreeItemStyle(TreeItemContext item)`: The style of a tree row's backplate; read again when what it reads of the row changes.
- `virtual void PaintDropTarget(PaintContext context, Theme theme, in Rect item)`: Draws the outline of the tree's item a dragged one would be dropped into.
- `virtual void PaintInsertionLine(PaintContext context, Theme theme, in Rect line, Orientation orientation, bool rightToLeft)`: Draws the line where a dragged item would be inserted.


## ListViewDropPosition

`enum ListViewDropPosition : byte`

Where a dragged list item is positioned relative to the hovered target row.

**Fields**

- `After = 1`: Insert after the target item.
- `Before = 0`: Insert before the target item.


## ListViewItemSemantics

`sealed class ListViewItemSemantics : ISemanticBehaviour`

What a list view item is: an option (ARIA `option`; UI Automation's ListItem with SelectionItem) with its selected state, or a list item without one in a list that selects nothing, and its position in the whole list (`aria-posinset`, `aria-setsize`, `aria-selected`).

**Constructors**

None that is public or protected.

**Properties**

- `(int Position, int Size) PositionInSet { get; }`: The item's 1-based position and total item count; (0, 0) once it has left.
- `bool IsSelected { get; }`: Whether the item is selected (SelectionItem.IsSelected); tracked.

**Methods**

- `void Select()`: Selects the item alone, as a click does (SelectionItem.Select).


## ListViewNode

`abstract class ListViewNode : Node`

The non-generic base class of a `Fuju.ListViewNode`.

**Constructors**

None that is public or protected.

**Fields**

- `const float DefaultItemHeight = 40f`: The default height of a vertical item row, in logical pixels (WinUI's `ListViewItemMinHeight`).

**Properties**

- `ListPresenter ItemPresenter { get; set; }`: How the rows look: the design's (`Design.Lists`) unless set. Setting it builds the rows again.
- `Orientation Orientation { get; }`: The flow axis of items in the list.
- `bool ShowsCheckBoxes { get; set; }`: Whether rows show a check box while a click adds or removes one item (`SelectionMode.Toggle`), as WinUI's `IsMultiSelectCheckBoxEnabled`; they do by default.


## ListViewNode<T, TKey>

`sealed class ListViewNode<T, TKey> : ListViewNode where TKey : notnull`

A virtualized Fluent 2 list view; see `UI.ListView`.

**Constructors**

None that is public or protected.

**Fields**

- `static readonly TimeSpan TypeAheadTimeout`: How long typed characters combine for type-ahead (1 second).

**Properties**

- `(bool HasItem, TKey Key) CurrentItem { get; }`: The current focused item key, if any; tracked.
- `IReadOnlySet<TKey> SelectedKeys { get; }`: The currently selected item keys; tracked.
- `ItemNavigator<TKey> Navigator { get; }`: The selection and the current item, as a list of the application's own rows has them.
- `ListNode<T, TKey> Items { get; }`: The underlying virtualized list: its materialized rows, scroll position, and visible range.
- `SelectionMode SelectionKind { get; set; }`: How many items can be selected at once.
- `float ItemExtent { get; set; }`: The fixed extent of each item along the flow axis, or `Single.NaN` to size items to content. Group headers are as high as their content whatever it is.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `void MoveCurrent(TKey key)`: Makes an item current and scrolls it into view.


## ListViewReorderEventArgs<T>

`sealed class ListViewReorderEventArgs<T>`

Information about a proposed or completed list drag-reorder operation.

**Constructors**

None that is public or protected.

**Properties**

- `IReadOnlyList<T> Items { get; }`: Every item the drag moves, in the list's order: the selected ones when `ListViewReorderEventArgs` is one of several, else `ListViewReorderEventArgs` alone. An item that cannot be dragged is left out.
- `ListViewDropPosition Position { get; }`: Whether `ListViewReorderEventArgs` is dropped before or after `ListViewReorderEventArgs`.
- `T Item { get; }`: The item being moved.
- `T Target { get; }`: The item anchoring the drop location.
- `int ItemsTargetIndex { get; }`: The zero-based insertion index in the list after removing every one of `ListViewReorderEventArgs`.
- `int SourceIndex { get; }`: The zero-based index of `ListViewReorderEventArgs` before removing it.
- `int TargetIndex { get; }`: The zero-based insertion index in the list after removing `ListViewReorderEventArgs` from `ListViewReorderEventArgs`.


## ListViewSemantics

`sealed class ListViewSemantics : ISemanticBehaviour`

What a list view is: a list box (ARIA `listbox`; UI Automation's List control type with the Selection pattern) whose items are options, or, with `SelectionMode.None`, a plain list (ARIA `list`) of list items.

**Constructors**

None that is public or protected.

**Properties**

- `SelectionMode SelectionMode { get; }`: The selection mode (Selection.CanSelectMultiple, `aria-multiselectable`).
- `int ItemCount { get; }`: The total number of items in the list.


## MacBackdrop

`readonly struct MacBackdrop : IEquatable<MacBackdrop>`

A material on macOS, in AppKit's vocabulary: a vibrancy material or Liquid Glass, with its options.

**Properties**

- `Color? GlassTint { get; init; }`: For `MacBackdropKind.Glass`, the colour the glass is tinted towards, if any.
- `MacBackdropKind Kind { get; init; }`: Which kind of material, or none.
- `MacBlendingMode Blending { get; init; }`: For `MacBackdropKind.VisualEffect`, the blending mode.
- `MacGlassStyle GlassStyle { get; init; }`: For `MacBackdropKind.Glass`, the style.
- `MacVisualEffectMaterial Material { get; init; }`: For `MacBackdropKind.VisualEffect`, the material.
- `MacVisualEffectState State { get; init; }`: For `MacBackdropKind.VisualEffect`, the state. A popup never becomes key; it uses the active look whatever this says.

**Methods**

- `bool Equals(MacBackdrop other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static MacBackdrop Glass(MacGlassStyle style = MacGlassStyle.Regular, Color? tint = null)`: Liquid Glass, an `NSGlassEffectView` of `style`, optionally tinted towards `tint` (`tintColor`). The glass's corner radius is the shape's.
- `static MacBackdrop VisualEffect(MacVisualEffectMaterial material, MacBlendingMode blending = MacBlendingMode.BehindWindow, MacVisualEffectState state = MacVisualEffectState.FollowsWindowActiveState)`: An `NSVisualEffectView` with `material`, `blending` (behind the window by default, as sheets and popovers blend) and `state`.

**Operators**

- `static bool operator !=(MacBackdrop left, MacBackdrop right)`: Whether two backdrops differ.
- `static bool operator ==(MacBackdrop left, MacBackdrop right)`: Whether two backdrops are equal.


## MacBackdropKind

`enum MacBackdropKind : byte`

Which kind of macOS material a `Fuju.MacBackdrop` is.

**Fields**

- `Glass = 2`: Liquid Glass: an `NSGlassEffectView` (macOS 26 and later).
- `None = 0`: None: the solid colour.
- `VisualEffect = 1`: An `NSVisualEffectView` with a vibrancy material.


## MacBlendingMode

`enum MacBlendingMode : byte`

`NSVisualEffectBlendingMode`.

**Fields**

- `BehindWindow = 0`: Blend with the area behind the window (such as the Desktop or other windows); what sheets and popovers use.
- `WithinWindow = 1`: Blend with the area behind the view in the window; what toolbars use.


## MacGlassStyle

`enum MacGlassStyle : byte`

`NSGlassEffectViewStyle`.

**Fields**

- `Clear = 1`: Clear glass: highly translucent; only for components over visually rich backgrounds (photos, video).
- `Regular = 0`: Standard glass: blurs and adjusts the luminosity of what is behind; for components with text (alerts, sidebars, popovers).


## MacVisualEffectMaterial

`enum MacVisualEffectMaterial : byte`

`NSVisualEffectMaterial`: AppKit's semantic vibrancy materials, by Apple's names and values (macOS 27 SDK, `NSVisualEffectView.h`; the deprecated appearance-based ones are left out). Apple asks that a material be chosen by its intended use, not by the colour it seems to give.

**Fields**

- `ContentBackground = 18`: The material used as the opaque background of content (e.g., by `NSScrollView`, `NSTableView`).
- `FullScreenUI = 15`: The material used as the background of full-screen modal UI.
- `HUDWindow = 13`: The material used as the background of heads-up display (HUD) windows.
- `HeaderView = 10`: The material used in various in-line header or footer views (e.g., by `NSTableView`).
- `Menu = 5`: The material used by menus.
- `Popover = 6`: The material used in the background of `NSPopover` windows.
- `Selection = 4`: The material used in some table views, menus, etc., to indicate selection.
- `Sheet = 11`: The material used as the background of sheet windows.
- `Sidebar = 7`: The material used in the background of window sidebars.
- `Titlebar = 3`: The material used by window title bars.
- `ToolTip = 17`: The material used as the background of tool tips.
- `UnderPageBackground = 22`: The material used as the background behind document pages.
- `UnderWindowBackground = 21`: The material used under window backgrounds.
- `WindowBackground = 12`: The material used by opaque window backgrounds.


## MacVisualEffectState

`enum MacVisualEffectState : byte`

`NSVisualEffectState`.

**Fields**

- `Active = 1`: Use the active look always.
- `FollowsWindowActiveState = 0`: Use the active look only when the containing window is active.
- `Inactive = 2`: Use the inactive look always.


## MainAttribute

`sealed class MainAttribute : Attribute`

Marks the application class. The source generator emits the entry point of the platform the project is built for, which creates the platform and runs the application on it: a `Main` that calls `App.Run` on macOS, Windows and Linux, a `Main` that enters UIKit on iOS, the activity Android starts (`MainActivity`), and on the web a `Main` that starts the application and returns to the browser.

**Constructors**

- `MainAttribute()`


## MaterialTint

`readonly struct MaterialTint : IEquatable<MaterialTint>`

The tint of Fluent's acrylic recipe (WinUI's `AcrylicBrush`: a luminosity blend with the tint colour at `MaterialTint.LuminosityOpacity`, then a colour blend with the tint colour at `MaterialTint.TintOpacity`), which a platform that composes the material itself applies over the blurred backdrop, and which the core paints over a bare blur.

**Constructors**

- `MaterialTint(Color TintColor, float TintOpacity, float LuminosityOpacity)`: Creates a tint.

**Properties**

- `Color TintColor { get; init; }`: The tint colour; its alpha is ignored.
- `float LuminosityOpacity { get; init; }`: The opacity of the luminosity blend, from 0 to 1 (`TintLuminosityOpacity`).
- `float TintOpacity { get; init; }`: The opacity of the colour blend, from 0 to 1 (`TintOpacity`).

**Methods**

- `bool Equals(MaterialTint other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(MaterialTint left, MaterialTint right)`: Whether two tints differ.
- `static bool operator ==(MaterialTint left, MaterialTint right)`: Whether two tints are equal.


## MenuBarItem

`sealed class MenuBarItem : IItemEntry`

A top-level item of a `Fuju.MenuBarNode`: its title, the menu entries it opens, and whether it is enabled. Made by `UI.MenuBarItem` or directly.

**Constructors**

- `MenuBarItem(ContentSlot title, Func<MenuEntry[]> items, Func<bool>? isEnabled = null)`: Creates a top-level menu bar item whose menu's entries are made each time it opens.
- `MenuBarItem(ContentSlot title, MenuEntry[] items, Func<bool>? isEnabled = null)`: Creates a top-level menu bar item.

**Properties**

- `Action<Node>? ConfigureContainer { get; set; }`: (Inherited documentation.)
- `ContentSlot TitleContent { get; }`: What the item shows as its title. The system's menu bar shows its `ContentSlot.Name`.
- `Func<MenuEntry[]>? ItemsSource { get; }`: The function that makes the entries each time the menu opens, or `null` when they are fixed.
- `Func<bool>? IsEnabled { get; }`: Whether the item is enabled; tracked. `null` for always enabled.
- `MenuEntry[] Items { get; }`: The menu entries opened by this item. When the item was made with a function, each read calls it and makes new entries, so read them once each time the menu is shown.
- `string Title { get; }`: The item's title, tracked if it follows state, or the name given with other content; empty for content without one.


## MenuBarNode

`sealed class MenuBarNode : Layout`

A horizontal bar of top-level menu items: WinUI's `MenuBar`. Made by `UI.MenuBar`.

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<MenuBarItem> Items { get; }`: The top-level menu items.
- `ReadOnlySpan<StackLayout> ItemButtons { get; }`: The top-level item buttons, for tests and styling.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## MenuBehaviour

`sealed class MenuBehaviour : ISemanticBehaviour`

A menu attached with `.MenuFlyout(...)` or `.ContextMenu(...)`, for accessibility and tests: its entries, whether it is open, and how to open and close it.

**Constructors**

None that is public or protected.

**Properties**

- `MenuEntry[] Items { get; }`: The entries. A menu made with a function calls it at each read, one that takes the request with what the menu key on the target asks.
- `Node Target { get; }`: The node the menu belongs to.
- `PopupNode Popup { get; }`: The menu's popup.
- `bool IsContextMenu { get; }`: Whether the menu is a context menu (opened at a point) rather than a menu flyout (opened below its target by a click).
- `bool IsOpen { get; }`: Whether the menu is open; tracked.

**Methods**

- `static MenuBehaviour? ContextOf(Node node)`: The context menu attached to a node, if any; `MenuBehaviour.Of` may find the node's menu flyout instead.
- `static MenuBehaviour? FlyoutOf(Node node)`: The menu flyout attached to a node, which a click opens, if any; `MenuBehaviour.Of` may find the node's context menu instead.
- `static MenuBehaviour? Of(Node node)`: The menu or context menu attached to a node, if any (also when the node's own semantics are another behaviour's); of a node with both, the one attached first.
- `void Close()`: Closes the menu with its submenus.
- `void Open()`: Opens the menu below its target.
- `void OpenAt(Point point)`: Opens the menu with its top-start corner at a point of the window's content (a context menu). A function that takes the request sees one of the pointer at that point; a function that makes no entries leaves the menu closed.


## MenuEntry

`abstract class MenuEntry : ISemanticBehaviour, IItemEntry`

One entry of a menu: an item, a check or radio item, a separator, a header or a submenu. Made by `UI.MenuFlyoutItem` and its siblings.

**Constructors**

None that is public or protected.

**Properties**

- `Action<Node>? ConfigureContainer { get; set; }`: (Inherited documentation.)
- `ContentSlot TextContent { get; }`: What the entry shows as its text.
- `Func<bool>? IsEnabled { get; }`: Whether the entry is enabled; tracked. `null` for always.
- `IconSlot? IconContent { get; }`: The 16 px icon before the text, if any.
- `KeyChord? Shortcut { get; }`: The key chord that runs the entry, set with `Modifiers.WithShortcut`, if any: shown as the accelerator's text, and registered in its window by a `Fuju.MenuBarNode` that holds the entry.
- `VectorPath? Icon { get; }`: The path of the 16 px icon before the text; `null` for none and for an icon that is not a path.
- `string Text { get; }`: The text, tracked if it follows state, or the name given with other content: what a system's own menu shows and what typing finds. Empty for a separator and for content without a name.
- `string? Accelerator { get; }`: The keyboard accelerator's text shown at the end (`"Ctrl+C"`), if any. Showing a text registers no shortcut; a `MenuEntry.Shortcut` does.


## MenuFlyoutHeaderEntry

`sealed class MenuFlyoutHeaderEntry : MenuEntry`

A header inside a menu: it names the entries after it, up to the next header or separator, and does nothing itself, so it is not clickable, takes no focus and traversal skips it.

**Constructors**

None that is public or protected.


## MenuFlyoutItemEntry

`sealed class MenuFlyoutItemEntry : MenuEntry`

A menu item that runs an action.

**Constructors**

None that is public or protected.


## MenuFlyoutItemNodes

`readonly struct MenuFlyoutItemNodes`

The nodes of a menu item: see `MenuPresenter.Item`.

**Constructors**

- `MenuFlyoutItemNodes(Node Row, Node Outer)`: Creates the nodes of an item.

**Properties**

- `Node Outer { get; }`: The node placed in the menu.
- `Node Row { get; }`: The node the pointer and keyboard act on.


## MenuFlyoutOptions

`sealed class MenuFlyoutOptions`

How one menu opens and looks, where it differs from the design's menus: WinUI's `MenuFlyout.Placement` and `MenuFlyout.MenuFlyoutPresenterStyle`.

**Constructors**

- `MenuFlyoutOptions()`

**Properties**

- `FlyoutPlacement Placement { get; init; }`: Where a menu flyout opens beside its target; below its start corner by default. A context menu opens where it is asked for.
- `MenuPresenter? Presenter { get; init; }`: What draws this menu and its submenus instead of the design's `Design.Menus`. A presenter derived from the design's own, overriding only its surface or an item, keeps the rest. A menu the system shows is not drawn by it.


## MenuFlyoutSeparatorEntry

`sealed class MenuFlyoutSeparatorEntry : MenuEntry`

A line between groups of entries.

**Constructors**

None that is public or protected.


## MenuFlyoutSubItemEntry

`sealed class MenuFlyoutSubItemEntry : MenuEntry`

An entry that opens a submenu (WinUI's `MenuFlyoutSubItem`).

**Constructors**

None that is public or protected.

**Properties**

- `Func<MenuEntry[]>? ItemsSource { get; }`: The function that makes the entries each time the submenu opens, or `null` when they are fixed. A platform whose system menus can be filled as they open calls it then; one that builds them ahead reads `MenuFlyoutSubItemEntry.Items`.
- `MenuEntry[] Items { get; }`: The submenu's entries. When the entry was made with a function, each read calls it and makes new entries, so read them once each time the submenu is shown.
- `bool IsOpen { get; }`: Whether the submenu is open in a drawn menu; tracked. A `Fuju.MenuPresenter` keeps the item marked by it while the pointer is in the submenu.


## MenuPresenter

`class MenuPresenter`

How the core's drawn menus look: a menu's surface, its items, separators and headers, where a submenu opens beside its item, and a menu bar's items. The core keeps what they do: the keyboard, type-ahead, submenu timing, invoking entries in the code that attached them, the system's own menus where it has them, and what assistive technology is told.

**Constructors**

- `MenuPresenter()`

**Properties**

- `protected virtual Insets ItemMargin { get; }`: The room around an item's row, inside the menu.
- `protected virtual Insets ItemPadding { get; }`: The padding inside an item's row.
- `protected virtual Style ItemStyle { get; }`: The style of an item's row, with its fill and text in every state.
- `protected virtual Style OpenItemStyle { get; }`: The style of an item's row while its submenu is open, so that the way to the submenu stays marked once the pointer or the focus is in it. The default is `MenuPresenter.ItemStyle` with its hover look at rest, as WinUI's `SubMenuOpened` state has the pointer-over fill.
- `protected virtual Style SecondaryStyle { get; }`: The style of an item's accelerator and submenu arrow, which follow the row's state.
- `protected virtual Style SeparatorStyle { get; }`: The style of a separator's line, 1 px high.
- `protected virtual float AcceleratorSize { get; }`: The size of an item's accelerator text.
- `protected virtual float CheckGap { get; }`: The space after the check mark column.
- `protected virtual float IconGap { get; }`: The space after the icon column.
- `protected virtual float ItemMinHeight { get; }`: The least height of an item's row.
- `protected virtual float TextSize { get; }`: The size of an item's text.
- `protected virtual float TrailingGap { get; }`: The space before the accelerator and the submenu arrow.
- `virtual Insets BarPadding { get; }`: The padding of a menu bar around its items.
- `virtual Point SubMenuOffset { get; }`: How far a submenu is moved from its item's top, so that its first item is level with the item.
- `virtual float BarGap { get; }`: The space between a menu bar's items.
- `virtual float BarMinHeight { get; }`: The least height of a menu bar.
- `virtual float SubMenuGap { get; }`: How far a submenu reaches back over its item: a negative gap overlaps.

**Methods**

- `virtual MenuFlyoutItemNodes Item(MenuEntry entry, bool checkColumn, bool iconColumn)`: The nodes of an entry that is neither a separator nor a header: the row the pointer and keyboard act on, which the core makes clickable and enables or disables, and the node placed in the menu, which may be the row or contain it.
- `virtual Node BarItemContent(ContentSlot title)`: What a menu bar's item shows inside its button, which the core makes and gives `MenuPresenter.BarItem`'s style: the title, 14 px on one line. A design that marks or animates the item in another way adds its parts here; they can follow the button's state.
- `virtual Node EditBarItem(MenuEntry entry)`: A command of a text's edit bar: its text as a button, the node the core makes clickable.
- `virtual Node EditBarSeparator()`: The divider between two commands of a text's edit bar.
- `virtual Node EditBarSurface(RowLayout commands)`: The surface of a text's edit bar: the menu a finger opens on text (a text box's or a selection area's), its commands short buttons in a row, as phones show it. `commands` is the row; the default pads it and puts it in `PopupPresenter.Surface`.
- `virtual Node Group(ColumnLayout entries, int index, int count)`: A group of entries: the items and headers between two separators, or between a separator and the menu's start or end. The default returns the column as it is. A design whose groups are surfaces of their own (Material's grouped menus, whose corners round by the group's place) wraps it, and may make `MenuPresenter.Separator` a gap.
- `virtual Node Header(MenuEntry entry)`: A menu's header: the text that names the entries after it. It is not a row (the core attaches no click, focus or traversal to it, and leaves it out of the semantic tree, where it names the group of its entries), so a presenter only decides how the words look. The default is the accelerator's size in the secondary colour, starting where an item's content starts.
- `virtual Node Separator()`: A separator between groups of entries.
- `virtual Node Surface(ScrollViewNode scroll, ColumnLayout entries)`: A menu's surface around its entries. `entries` is the column of entries, inside `scroll`, which takes no focus; the default pads the column and puts the scroll view in `PopupPresenter.Surface`.
- `virtual Style BarItem(bool open)`: The style of a menu bar's item: closed, or while its menu is open.


## ModifierAttribute

`sealed class ModifierAttribute : Attribute`

Marks the fixed-value form of a modifier. The source generator adds the two other forms beside it: one that takes a tracked function (`System.Func`) and one that takes a `Fuju.Signal`.

**Constructors**

- `ModifierAttribute()`


## Modifiers

`static class Modifiers`

Accessibility modifiers: what a node is to assistive technologies (screen readers, voice control, switch access). The built-in controls need none of them: their behaviours say what they are.

596 members, not listed here; see the XML documentation.

## NamedKey

`enum NamedKey : ushort`

A key that does not produce a character, as the layout and the system interpret it. Modelled on the named `key` values of the W3C UI Events specification; each member's name is the value that specification uses. Keys that produce characters are `Fuju.Key`s holding the character.

**Fields**

- `Alt = 4`: `Alt`; `Option` on Apple keyboards.
- `AltGraph = 5`: `AltGr`.
- `ArrowDown = 15`: The down arrow.
- `ArrowLeft = 16`: The left arrow.
- `ArrowRight = 17`: The right arrow.
- `ArrowUp = 18`: The up arrow.
- `AudioVolumeDown = 64`: Volume down.
- `AudioVolumeMute = 65`: Mute.
- `AudioVolumeUp = 66`: Volume up.
- `Backspace = 23`: `Backspace`; `Delete` on Apple keyboards.
- `BrowserBack = 67`: Browser back.
- `BrowserFavorites = 68`: Browser favourites.
- `BrowserForward = 69`: Browser forward.
- `BrowserHome = 70`: Browser home.
- `BrowserRefresh = 71`: Browser refresh.
- `BrowserSearch = 72`: Browser search.
- `BrowserStop = 73`: Browser stop.
- `CapsLock = 6`: `CapsLock`.
- `Character = 1`: The key produces a character; see `Key.CodePoint`.
- `Clear = 24`: `Clear`.
- `Compose = 32`: Starts composing a character.
- `ContextMenu = 27`: The context menu key.
- `Control = 7`: `Control`.
- `Convert = 33`: `変換`.
- `Dead = 2`: A dead key: it produces nothing itself and changes the character typed next (`´` then `e` gives `é`).
- `Delete = 25`: Forward delete.
- `Eisu = 34`: `英数`: alphanumeric mode.
- `Eject = 74`: Eject.
- `End = 19`: `End`.
- `Enter = 13`: `Enter` or `Return`, including the keypad's.
- `Escape = 28`: `Escape`.
- `F1 = 40`: `F1`.
- `F10 = 49`: `F10`.
- `F11 = 50`: `F11`.
- `F12 = 51`: `F12`.
- `F13 = 52`: `F13`.
- `F14 = 53`: `F14`.
- `F15 = 54`: `F15`.
- `F16 = 55`: `F16`.
- `F17 = 56`: `F17`.
- `F18 = 57`: `F18`.
- `F19 = 58`: `F19`.
- `F2 = 41`: `F2`.
- `F20 = 59`: `F20`.
- `F21 = 60`: `F21`.
- `F22 = 61`: `F22`.
- `F23 = 62`: `F23`.
- `F24 = 63`: `F24`.
- `F3 = 42`: `F3`.
- `F4 = 43`: `F4`.
- `F5 = 44`: `F5`.
- `F6 = 45`: `F6`.
- `F7 = 46`: `F7`.
- `F8 = 47`: `F8`.
- `F9 = 48`: `F9`.
- `Fn = 8`: `Fn`.
- `HangulMode = 35`: `한/영`: switches between Hangul and Latin.
- `HanjaMode = 36`: `한자`: converts to Hanja.
- `Help = 29`: `Help`.
- `Home = 20`: `Home`.
- `Insert = 26`: `Insert`.
- `KanaMode = 37`: `かな`, `カタカナ/ひらがな`: kana mode.
- `LaunchApplication1 = 75`: Launches the first application.
- `LaunchApplication2 = 76`: Launches the second application.
- `LaunchMail = 77`: Launches mail.
- `MediaPlayPause = 78`: Play or pause.
- `MediaStop = 79`: Stop.
- `MediaTrackNext = 80`: Next track.
- `MediaTrackPrevious = 81`: Previous track.
- `Meta = 9`: The Windows, `Command` or Super key.
- `ModeChange = 38`: Cycles through input modes.
- `NonConvert = 39`: `無変換`.
- `NumLock = 10`: `NumLock`.
- `PageDown = 21`: `Page Down`.
- `PageUp = 22`: `Page Up`.
- `Pause = 30`: `Pause`.
- `Power = 82`: Power.
- `PrintScreen = 31`: `PrintScreen`.
- `Process = 3`: An input method is processing the key.
- `ScrollLock = 11`: `ScrollLock`.
- `Shift = 12`: `Shift`.
- `Standby = 83`: Sleep.
- `Tab = 14`: `Tab`.
- `Unidentified = 0`: The platform could not identify the key.
- `WakeUp = 84`: Wake up.


## Node

`abstract class Node : Observable`

An element of the interface tree. A node is created once and lives as long as it is on screen; updates change its properties and never rebuild it.

**Constructors**

- `protected Node()`: Creates a node.

**Properties**

- `Align? HorizontalSelfAlignment { get; set; }`: How the parent places the node horizontally, overriding the parent's item alignment, or `null` (the default) to follow it. Used by columns (across their axis), stacks, grids, wrapping containers and vertical lists.
- `Align? VerticalSelfAlignment { get; set; }`: How the parent places the node vertically, overriding the parent's item alignment, or `null` (the default) to follow it. Used by rows (across their axis), stacks, grids, wrapping containers and horizontal lists.
- `Color BackgroundColor { get; set; }`: The fill colour behind the node's content, as last set as a fixed value (a token reads as transparent).
- `Color BorderColor { get; set; }`: The colour of the border, as last set as a fixed value (a token reads as transparent).
- `CornerRadii CornerRadii { get; set; }`: The radii of the background's and border's corners, and of the clip if the node clips, as last set as values: physical corners. Radii set in start/end terms (`Fuju.RelativeCornerRadii`) read as they resolve in the node's direction; setting this property makes them physical.
- `ISemanticBehaviour? SemanticBehaviour { get; set; }`: The behaviour that makes the node a control for assistive technology: the one `.Checkable`, `.Selectable`, `.Adjustable` and the others attach, or a control's own. It describes the node after the node describes itself and acts for it when the node's own handling leaves a request; setting it replaces the one before. What a tooltip, a flyout or a menu adds is not kept here: see `Node.AddSemanticBehaviour`.
- `IShape? ClipShape { get; set; }`: An arbitrary geometric clip applied to this node's background, border, content and descendants (leaving outer shadows and focus rings unclipped) and to pointer hit testing. `null` draws unclipped.
- `Insets BorderWidths { get; set; }`: The border width on each side, in direction-relative terms (the start width is on the left in left-to-right layout, on the right in right-to-left layout). The border is drawn inside the node's bounds and takes no layout space.
- `Insets ContentPadding { get; set; }`: Space between the node's edges and its content, in direction-relative terms: the start inset is on the left in left-to-right layout and on the right in right-to-left layout.
- `LayoutDirection FlowDirection { get; set; }`: The direction set on this node for itself and its subtree, or `LayoutDirection.Inherit` (the default) to follow the parent.
- `LayoutDirection ResolvedDirection { get; }`: The direction the node was laid out in, as of the last layout: its own `Node.FlowDirection` if it sets one, else its parent's, else its window's.
- `Node? AttachedFragment { get; }`: The first fragment attached to the node with `Node.AttachFragment`, if any.
- `Node? Parent { get; }`: The parent, or `null` for a root or a detached node.
- `Node? RelativeAbove { get; set; }`: Places this node above the given sibling in a `Fuju.RelativePanelLayout`, separated by row spacing.
- `Node? RelativeAlignBottomWith { get; set; }`: Aligns this node's bottom edge with the given sibling's bottom edge in a `Fuju.RelativePanelLayout`.
- `Node? RelativeAlignEndWith { get; set; }`: Aligns this node's end edge with the given sibling's end edge in a `Fuju.RelativePanelLayout`.
- `Node? RelativeAlignHorizontalCenterWith { get; set; }`: Aligns this node's horizontal centre with the given sibling's horizontal centre in a `Fuju.RelativePanelLayout`.
- `Node? RelativeAlignStartWith { get; set; }`: Aligns this node's start edge with the given sibling's start edge in a `Fuju.RelativePanelLayout`.
- `Node? RelativeAlignTopWith { get; set; }`: Aligns this node's top edge with the given sibling's top edge in a `Fuju.RelativePanelLayout`.
- `Node? RelativeAlignVerticalCenterWith { get; set; }`: Aligns this node's vertical centre with the given sibling's vertical centre in a `Fuju.RelativePanelLayout`.
- `Node? RelativeBelow { get; set; }`: Places this node below the given sibling in a `Fuju.RelativePanelLayout`, separated by row spacing.
- `Node? RelativeEndOf { get; set; }`: Places this node to the end of the given sibling in a `Fuju.RelativePanelLayout` (to the right in left-to-right layout, to the left in right-to-left layout), separated by the panel's column spacing.
- `Node? RelativeStartOf { get; set; }`: Places this node to the start of the given sibling in a `Fuju.RelativePanelLayout` (to the left in left-to-right layout, to the right in right-to-left layout), separated by the panel's column spacing.
- `Node? SemanticStandIn { get; set; }`: The node inside this one whose accessibility element stands for this node, for a control that is not an element itself: a number box's field, an expander's header, a tab view's tab list. While this node has no element of its own, the stand-in's element reports this node's `Node.TestIdentifier` as its automation identifier, unless the stand-in has an identifier of its own; once this node is an element (given a name or a role, say), the identifier is its own element's. `null` if none.
- `NodeColors ResolvedColors { get; }`: The colours the node paints with now: background, border and foreground (text and icons), with every token resolved against the theme in effect at the node (a subtree's `.Theme(...)` included) and the state styles of the states it is in (hovered, pressed, focused, disabled) applied, as they are once any transition has finished. For tests and diagnostics: Fuju.Testing reads it to check a look without comparing pixels.
- `ReadOnlySpan<Node> Children { get; }`: The children, in paint order (back to front).
- `Rect Bounds { get; }`: The rectangle occupied in the parent's coordinates, as of the last layout.
- `Rect BoundsInWindow { get; }`: The smallest upright rectangle holding the node as it is drawn, in logical pixels of its window's content, as of the last layout: through its own transform and its ancestors' (`.Translate`, `.Scale`, `.Rotate`, `.Transform`), as they are shown, part of the way through a transition. Where to show something beside it. Not tracked; a node in a popup's content is measured in the popup's own content, and a node in no window has its place in the tree it is in.
- `Rect FrameArea { get; }`: The part of the node that is its frame, relative to the node, as last laid out: a text box's box without its header, description and validation message, and the whole node where it has no such bands. For placing a part beside it.
- `Rect SettledBoundsInWindow { get; }`: The node's rectangle as in `Node.BoundsInWindow`, through the transforms its and its ancestors' transitions end at: where it settles. The same as `Node.BoundsInWindow` once nothing around it moves.
- `TextLine FirstLine { get; }`: The node's first line of text as of its last layout, from its top edge; `TextLine.None` when it shows no text. A text reports its own first line; another node reports that of its first visible child that has one, where the child is placed, so a button or a stack around a text forwards the text's line. A scrolling container reports none.
- `TextLine LastLine { get; }`: The node's last line of text as of its last layout, from its top edge; `TextLine.None` when it shows no text. As `Node.FirstLine`, from the other end: a text reports its own last line, another node that of its last visible child that has one. Read by a container that aligns by `Align.LastBaseline`, with the same effect on its layout.
- `Theme EffectiveTheme { get; }`: The theme in effect at this node: the nearest `.Theme(...)` above it applied to the theme its tree inherits, which is its window's, or for an overlay shown from a node, that node's (`WindowHost.ShowOverlay`). What the node and its subtree paint with; a node outside a window has the light theme. Read it where code needs a token's value outside painting: `node.EffectiveTheme.Get(token)`.
- `WindowHost? WindowHost { get; }`: The window the node is in while it is mounted, null otherwise: its clock (`WindowHost.Clock`), theme, focus and overlays, for a node of one's own.
- `bool ClipsContent { get; set; }`: Whether descendants are confined to this node's bounds, for painting and for hit testing.
- `bool IsEffectivelyEnabled { get; }`: Whether this node and all its ancestors are enabled.
- `bool IsEffectivelyVisible { get; }`: Whether this node and all its ancestors are visible, and none is exiting: whether input can reach it.
- `bool IsEnabled { get; set; }`: Whether the node reacts to input. A disabled node and everything inside it ignore clicks, keys and scrolling, cannot take focus (a focused node that becomes disabled loses it), and show their `Disabled` state style if they have one.
- `bool IsExiting { get; }`: Whether the node is playing its exit animation: it has been removed from its `Show`, `For`, `Dynamic` or `List` and stays, painted but out of reach of input and focus, until the animation ends.
- `bool IsFocusVisible { get; }`: Whether the node has focus that arrived by keyboard, which is when it shows its `FocusVisible` style.
- `bool IsFocusable { get; }`: Whether the node can take focus now: focusable, enabled, visible and in a window.
- `bool IsFocused { get; }`: Whether the node has focus in its window: it receives key presses and typed text.
- `bool IsFragment { get; }`: Whether the node is a fragment: attached to another node without being its child (`Node.AttachFragment`).
- `bool IsHovered { get; }`: Whether the pointer is over the node or one of its descendants.
- `bool IsMounted { get; }`: Whether the node is part of a window's tree.
- `bool IsPressed { get; }`: Whether the node is pressed: by the primary pointer button, while the pointer stays over it, or by `Space` or `Enter` held while it has focus.
- `bool IsRightToLeft { get; }`: Whether the last layout ran right to left.
- `bool IsTabStop { get; }`: Whether `Tab` stops at the node now: it can take focus and is not left out of `Tab` (`.TabStop(false)`).
- `bool IsVisible { get; set; }`: Whether the node is shown. A hidden node keeps its state and subtree but takes no space in layout, is not painted and is not hit by the pointer.
- `bool RelativeAlignBottomWithPanel { get; set; }`: Aligns this node's bottom edge with the panel's content bottom edge in a `Fuju.RelativePanelLayout`.
- `bool RelativeAlignEndWithPanel { get; set; }`: Aligns this node's end edge with the panel's content end edge in a `Fuju.RelativePanelLayout`.
- `bool RelativeAlignHorizontalCenterWithPanel { get; set; }`: Centres this node horizontally inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `bool RelativeAlignStartWithPanel { get; set; }`: Aligns this node's start edge with the panel's content start edge in a `Fuju.RelativePanelLayout`.
- `bool RelativeAlignTopWithPanel { get; set; }`: Aligns this node's top edge with the panel's content top edge in a `Fuju.RelativePanelLayout`.
- `bool RelativeAlignVerticalCenterWithPanel { get; set; }`: Centres this node vertically inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `bool TakesSteps { get; }`: Whether the node has an `Modifiers.OnStep` handler to take its steps: what `Node.InvokeStep` would return, without stepping. For a control that offers a step only where it does something: at the maximum, a step up has nothing to set, but a handler takes it all the same.
- `float AbsoluteBottom { get; set; }`: Distance from the bottom edge of an `Fuju.AbsoluteLayout`, or `Single.NaN` if unset.
- `float AbsoluteEnd { get; set; }`: Distance from the end edge of an `Fuju.AbsoluteLayout` (right in LTR, left in RTL), or `Single.NaN` if unset.
- `float AbsoluteStart { get; set; }`: Distance from the start edge of an `Fuju.AbsoluteLayout` (left in LTR, right in RTL), or `Single.NaN` if unset.
- `float AbsoluteTop { get; set; }`: Distance from the top edge of an `Fuju.AbsoluteLayout`, or `Single.NaN` if unset.
- `float FixedAspectRatio { get; set; }`: The width-to-height ratio the node keeps, or `Single.NaN` (the default) for none.
- `float FixedHeight { get; set; }`: A fixed height, or `Single.NaN` to size to the content. Clamped by the parent's constraints.
- `float FixedWidth { get; set; }`: A fixed width, or `Single.NaN` to size to the content. Clamped by the parent's constraints.
- `float GroupOpacity { get; set; }`: The opacity of the node and everything inside it, as one group: the subtree is drawn into an offscreen layer and composited at this opacity, so overlapping children do not show through each other. From 0 to 1; one, the default, draws directly.
- `float GrowFactor { get; set; }`: The share of a row's or column's free space this node takes, relative to its siblings' factors. Zero, the default, takes none.
- `float MaximumHeight { get; set; }`: The largest height the node takes, within the parent's constraints. Infinite by default.
- `float MaximumWidth { get; set; }`: The largest width the node takes, within the parent's constraints. Infinite by default.
- `float MinimumHeight { get; set; }`: The smallest height the node takes, within the parent's constraints. Zero by default.
- `float MinimumWidth { get; set; }`: The smallest width the node takes, within the parent's constraints. Zero by default.
- `int AbsoluteZIndex { get; set; }`: Stacking order for painting and hit-testing within an `Fuju.AbsoluteLayout`; higher values sit in front.
- `int GridColumn { get; set; }`: The grid column the node starts in, or -1 (the default) to be placed automatically.
- `int GridColumnSpan { get; set; }`: How many grid columns the node spans; one by default.
- `int GridRow { get; set; }`: The grid row the node starts in, or -1 (the default) to be placed automatically.
- `int GridRowSpan { get; set; }`: How many grid rows the node spans; one by default.
- `protected Edges ResolvedPadding { get; }`: The padding as physical edges, in the direction of the last layout, rounded to device pixels as layout rounds it.
- `protected virtual Rect FrameBounds { get; }`: Where the node's style draws its frame (shadow, background, border, focus ring): its whole bounds, except in a control that puts something outside its frame, as a text box puts its header above it.
- `protected virtual SemanticItems? SemanticItems { get; }`: The elements this node draws itself, which are not nodes (a chart's data points, a map's markers), or `null`: by default those attached with `.SemanticItems(...)`. A node type that draws such parts overrides it; see `Accessibility.SemanticItems`.
- `protected virtual SemanticRole SemanticRoleHint { get; }`: Whether the node is exposed on its own by what it is, without modifiers: text, images with names, scroll containers, text fields.
- `protected virtual SemanticText? SemanticText { get; }`: The text this node draws whose lines are exposed to assistive technologies (a text field's, a selectable text's, an editor's), or `null`: by default the one attached with `.SemanticText(...)`. A node type that draws text a user reads and moves through line by line overrides it; see `Accessibility.SemanticText`.
- `string? TestIdentifier { get; set; }`: The identifier tests find the node by, set with the `TestId` modifier; `null` if none. Not shown to users; the accessibility tree gives it to the system as the element's automation identifier (UI Automation's `AutomationId`, `accessibilityIdentifier` on macOS, the AT-SPI accessible id on Linux). A control that is no element itself gives it to the element that stands for it (see `Node.SemanticStandIn`).

**Methods**

- `InheritedFont ResolveInheritedFont(ITextSystem textSystem)`: The font text drawn by this node inherits: what a text node here, with no font modifiers of its own, is drawn in. For a node that lays out its own text (an editor on `Typography.TextLayout`): resolve it when laying out, keep it, and resolve it again after `Node.OnInheritedTextChanged`.
- `NodeInteraction GetInteraction()`: The node's interaction state now: hover, press (by the pointer or by `Space` or `Enter` held), keyboard focus and drag-over, as its state styles see it. For a node that draws or lays out by its own or a part's state.
- `Point PointFromWindow(Point window)`: A point in logical pixels of the window's content in the node's own coordinates (from its top-left corner, before its transform), as of the last layout: through the transforms of the node and its ancestors as they are shown, as hit testing takes the pointer. Under a turn, a move of the pointer to the right may be a move up in the node.
- `Point PointToWindow(Point local)`: A point in the node's own coordinates in logical pixels of the window's content, where it is drawn: the inverse of `Node.PointFromWindow`.
- `Size Measure(LayoutPass pass, in Constraints constraints)`: Measures the node under constraints, laying out its subtree, and returns its size.
- `bool Focus()`: Gives the node focus, if it can take it: it must be mounted, focusable (see `.Focusable()`; clickable nodes are), visible and enabled. The program gives it (`FocusOrigin.Program`): it is shown as keyboard focus if the keyboard was used last, and scrolled into view.
- `bool Focus(FocusOrigin origin, bool preventScroll = false)`: Gives the node focus, if it can take it, from where the user's action came, which decides whether it is shown as keyboard focus and whether it is scrolled into view, as the core's own focus is: a node that takes focus as it is pressed gives `FocusOrigin.Pointer`, so that nothing scrolls under the pointer and no focus visual shows; a control moving focus among its parts with the arrow keys gives `FocusOrigin.Keyboard`.
- `bool InvokeClick()`: Runs what a click on the node does (`.Clickable(...)`, or a behaviour's), as a click would: in the scope its handler was attached in. Nothing happens if the node has no click.
- `bool InvokeStep(double amount)`: Hands a step to the node's `Modifiers.OnStep` handlers, in the scope they were attached in. A control that adjusts a number calls it for each step it is asked for, before it works out a value, and sets nothing if this returns `true`.
- `bool IsAncestorOrSelf(Node? node)`: Whether this node is `node` or one of its ancestors.
- `int IndexOfChild(Node child)`: The index of a child, or -1.
- `protected virtual Node? HitTestChildren(float lx, float ly)`: Finds the deepest child under a point in the node's own coordinates, in reverse paint order.
- `protected virtual Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: Measures and places the content inside the padding. The default overlays the children at the content's start-top corner, giving each the same constraints, which makes a single-child node transparent.
- `protected virtual TextLine GetFirstLine()`: Finds the node's first line of text as of its last layout, for `Node.FirstLine`. The default returns the `Node.FirstLine` of the first visible child that has one (looking through `Show` and `For`), moved by where the child is placed. A node that draws text itself, or that shows its children somewhere other than where they are placed, overrides it.
- `protected virtual TextLine GetLastLine()`: Finds the node's last line of text as of its last layout, for `Node.LastLine`. The default returns the `Node.LastLine` of the last visible child that has one, moved by where the child is placed. A node that overrides `Node.GetFirstLine` overrides it as well.
- `protected virtual bool HitsContent(float x, float y)`: Whether a point inside the node's bounds, in its own coordinates, hits the node itself: a link that wraps over two lines covers only its text, and a layer that only draws is never hit. Children are tested regardless.
- `protected virtual bool PerformSemanticAction(in SemanticActionRequest request)`: Carries out an assistive technology's request that the built-in node type handles itself; whether it did.
- `protected virtual void DescribeSemantics(SemanticsBuilder semantics)`: Describes what the built-in node type exposes; the behaviour and the application's modifiers describe after it.
- `protected virtual void OnInheritedTextChanged()`: Called on a mounted node when an inherited text property (the family, size, weight, slant, line height, letter spacing, features, axes, a text style, the language), the theme or the system's text scale changed around it. Text nodes drop what they resolved and lay out again; a node that lays out text of its own with `Node.ResolveInheritedFont` does the same.
- `protected virtual void OnMount()`: Called when the node becomes part of a window's tree, before its children are mounted.
- `protected virtual void OnStateSourceChanged()`: The node whose interaction state this node follows (`.InteractionStateFrom(...)`) changed state: hover, press or focus. Repaints by default; a part whose layout depends on the state (a toggle switch's track, which sizes its knob) also lays itself out again here, before the frame's layout.
- `protected virtual void OnUnmount()`: Called when the node leaves a window's tree, after its children have been unmounted.
- `protected virtual void PaintChildren(PaintContext context)`: Paints the node's children in back-to-front order.
- `protected virtual void PaintContent(PaintContext context)`: Paints the node's own content, between its decoration and its children. Coordinates are relative to the node's top-left corner, in logical pixels.
- `protected void AddChild(Node child)`: Appends a child.
- `protected void InsertChild(int index, Node child)`: Inserts a child at an index.
- `protected void InvalidateLayout()`: Marks the node as needing layout because what it contains or how it arranges it changed. Also repaints.
- `protected void InvalidateOwnLayout()`: Marks the node as needing layout and has the window lay it out again on its own, with its last constraints and at its position, without visiting its ancestors. Only for a change that cannot alter the node's size or its `Node.FirstLine`, such as scrolling a list whose size its constraints fix; a node that has never been laid out, or a root, is invalidated normally.
- `protected void MarkAsFragment()`: Marks the node as a fragment: transparent to layout, painting and hit testing.
- `protected void RemoveChildAt(int index)`: Removes the child at an index, unmounting it.
- `protected void SetErrorBorder(ColorToken? color)`: Shows an error by the node's border, for a control that shows a `Fuju.Validation`: the border takes the colour at rest and under the pointer, on the node's own border colour, under its focused and disabled state styles, which keep their own. `null` brings back the colour the border had before.
- `void AddInteractionFollower(Node follower)`: Has `follower` hear about this node's interaction state (hover, press, focus, drag-over): its `Node.OnStateSourceChanged` runs whenever the state changes, as for a part that follows this node with `.InteractionStateFrom(...)`, without taking the state as its own. For a control that draws something for several of its parts.
- `void AddSemanticBehaviour(ISemanticBehaviour behaviour)`: Adds a behaviour that contributes to the node's semantics beside `Node.SemanticBehaviour`, as a tooltip, a flyout, a menu and a context menu do: each describes the node after `Node.SemanticBehaviour`, in the order added, so the last to set a value wins it, and each is asked for an action after it, the first to handle one ending the search. Such a behaviour adds states, relations and actions; it does not set the role, which stays the node's or its control's.
- `void AttachFragment(Node fragment)`: Attaches a fragment to the node: it has the node as its parent and is mounted and unmounted with it, but it is not one of its children, so it is never laid out, painted or hit. How a popup, a tooltip or a context menu belongs to the node it is declared on (`.Flyout(...)`, `.ToolTip(...)`) without being part of its content.
- `void Detach(Node child)`: Unmounts a child and clears its parent without removing it from the child array. For use by `Node.ReplaceChildren` callers and `Node.RemoveChildAt`.
- `void InvalidatePaint()`: Marks the node as needing paint.
- `void InvalidateSemantics()`: Tells assistive technologies that something this node exposes changed in a way the semantic tree cannot see: a value a describer reads that is not tracked state. Tracked state, text, visibility, the enabled state, layout and focus are followed without it. Does nothing while no assistive technology is attached.
- `void ReplaceChildren(ReadOnlySpan<Node> children)`: Replaces the children with a new sequence in one step. Every node in it must be a current child or have no parent; current children left out must already have been detached with `Node.Detach`.
- `void SetPosition(Point position)`: Sets the node's position relative to its parent's top-left corner, rounded to the nearest device pixel of its window (`PixelGrid.Round`), so that what the node paints is the same wherever it is placed.


## NodeColors

`readonly struct NodeColors : IEquatable<NodeColors>`

The colours a node paints with, resolved: every theme token looked up in the theme in effect at the node, and the state styles of the states it is in applied (`Node.ResolvedColors`).

**Constructors**

- `NodeColors(Color Background, Stroke Border, Color Foreground)`: Creates resolved colours.

**Properties**

- `Color Background { get; init; }`: The background fill; transparent when the node has none.
- `Color Foreground { get; init; }`: The colour of text and icons at the node: its own (`.Color(...)`) or the nearest ancestor's, else the theme's `ThemeColors.Foreground`. For a text node it is the colour of the text that sets none in its spans.
- `Stroke Border { get; init; }`: The border's colours (its `Stroke.Main` for a one-colour border); transparent when the node has none.

**Methods**

- `bool Equals(NodeColors other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(NodeColors left, NodeColors right)`: Whether two sets of colours differ.
- `static bool operator ==(NodeColors left, NodeColors right)`: Whether two sets of colours are equal.


## NodeInteraction

`readonly struct NodeInteraction : IEquatable<NodeInteraction>`

A node's interaction state at one moment: `Node.GetInteraction`.

**Constructors**

- `NodeInteraction(bool IsHovered, bool IsPressed, bool IsKeyPressed, bool IsFocusVisible, bool IsDragOver)`: Creates a state.

**Properties**

- `bool IsDragOver { get; }`: Whether a drag the node accepts is over it.
- `bool IsFocusVisible { get; }`: Whether the node has keyboard focus that shows (focus that came from the keyboard).
- `bool IsHovered { get; }`: Whether the pointer is over the node.
- `bool IsKeyPressed { get; }`: Whether `Space` or `Enter` is held on the focused node.
- `bool IsPressed { get; }`: Whether a pointer press on the node is held.

**Methods**

- `bool Equals(NodeInteraction other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(NodeInteraction left, NodeInteraction right)`: Whether two states differ.
- `static bool operator ==(NodeInteraction left, NodeInteraction right)`: Whether two states are equal.


## NotificationButton

`sealed class NotificationButton`

A button of a `Fuju.SystemNotification`.

**Constructors**

- `NotificationButton(string text, Action? invoked = null)`: Describes a button.

**Properties**

- `Action? Invoked { get; }`: What runs when the user presses the button; `null` for nothing.
- `bool OpensApplication { get; init; }`: Whether the system brings the application to the front for the button, as it does for a click on the notification; `false` by default: the action runs where the application is, in the background if it is there.
- `string Text { get; }`: The button's text.


## NotificationContent

`sealed class NotificationContent`

What a `Fuju.SystemNotification` shows and does: a title, a text, a picture, buttons, and the actions that run when the user answers it. Described once; each system shows it in its own form.

**Constructors**

- `NotificationContent(string title)`: Describes a notification.

**Properties**

- `Action<string>? NotShown { get; init; }`: What runs when the notification is not shown, with the reason; `null` (the default) for nothing. See the remarks of `Fuju.SystemNotification` for when each system refuses.
- `Action? Activated { get; init; }`: What runs when the user activates (clicks) the notification itself, on the UI thread in the scope of the code that showed it; `null` (the default) for nothing.
- `ImageSource? Image { get; init; }`: A picture that belongs to what the notification says (a preview, a photo, a cover), beside or below its text; `null` (the default) for none. The application's own icon is there already, from the system.
- `NotificationButton[] Buttons { get; init; }`: The buttons, the most important first; none by default.
- `string Title { get; }`: The title.
- `string? Body { get; init; }`: The text below the title; `null` (the default) or empty for none.
- `string? ImageDescription { get; init; }`: What the picture shows, for assistive technologies; `null` (the default) for a picture that adds nothing to the text. Windows and Android read it.


## Observable

`abstract class Observable`

The base class of every object with tracked state. A state property is written as `public int Count { get => Get(ref field); set => Set(ref field, value); }`.

**Constructors**

- `protected Observable()`

**Methods**

- `protected T Get<T>(ref T field)`: Reads a state field. If a computation is evaluating, it is recorded as depending on the property.
- `protected bool Set<T>(ref T field, T value)`: Writes a state field. If the value changed, every computation that read the property is scheduled to run again at the next flush.
- `protected static void VerifyAccess()`: In development builds, throws if the caller is not on the UI thread; for state that is changed before it is reported, such as a collection. Removed entirely from published builds.
- `protected void Changed<T>(ref T field)`: Schedules every computation that read a property, whether or not its value changed. For state that is mutated in place.
- `protected void Track<T>(ref T field)`: Records a read of a property without returning a value. For state that is not a single field, such as a collection guarded by a version counter.


## Orientation

`enum Orientation : byte`

The axis a wrapping container or a lazy list flows along.

**Fields**

- `Horizontal = 0`: Along the horizontal axis, from the start edge.
- `Vertical = 1`: Along the vertical axis, from the top.


## OverflowEdge

`enum OverflowEdge : byte`

The end of an `Fuju.OverflowRowNode` that items leave from, and its overflow button stands at, when they do not all fit.

**Fields**

- `End = 0`: The last items leave first and the button is at the row's end, as in a toolbar.
- `Start = 1`: The first items leave first and the button is before the items that stay, as in a breadcrumb trail.


## OverflowRowNode

`abstract class OverflowRowNode : Node`

A row that shows as many of its items as fit and hides the rest behind an overflow button. Created with `UI.OverflowRow`, whose `Fuju.OverflowRowNode` says which items are hidden.

**Constructors**

None that is public or protected.

**Properties**

- `Align ItemAlignment { get; set; }`: How items are placed across the row unless they set their own alignment; `Align.Center` by default.
- `Node OverflowButton { get; }`: The button that stands for the hidden items; hidden itself while there are none.
- `Node? Leading { get; }`: The node before the items, if any, which never leaves; it is made narrower when only it and the button are left.
- `OverflowEdge Edge { get; }`: The end items leave from.
- `bool AlwaysShowsButton { get; set; }`: Whether the button is shown even when every item fits, for a menu with entries of its own.
- `bool CanOverflow { get; set; }`: Whether items leave the row when they do not fit; otherwise they run past its end. True by default.
- `bool KeepsLastItem { get; set; }`: Whether one item always stays, the one that would leave last, made narrower when it does not fit beside the button.
- `float Spacing { get; set; }`: The space between adjacent items, and between them and the button, in logical pixels.
- `int OverflowedCount { get; }`: How many items are hidden behind the button, as of the last layout; tracked. Separators and items that are not visible do not count.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)


## OverflowRowNode<T>

`sealed class OverflowRowNode<T> : OverflowRowNode`

An `Fuju.OverflowRowNode` over items of type `T`.

**Constructors**

None that is public or protected.

**Methods**

- `T[] GetOverflowedItems()`: The items hidden behind the button, in their order in the source, as of the last layout; tracked. For the menu the button opens. Separators and items that are not visible are not among them.


## PasswordMasking

`enum PasswordMasking : byte`

How a password box masks what is typed into it; see `TextEditorNode.PasswordMasking`.

**Fields**

- `All = 0`: Every character is masked at once: the default, as Windows and macOS password fields do.
- `RevealLastTyped = 1`: A character typed is shown as it is for a moment (1.5 s, Android's) or until the next edit, then masked, as on a phone. Pasted text, text typed over a selection and an input method's text are masked at once.
- `System = 2`: As the system's own password fields do (`SystemAppearance.ShowsTypedPasswordCharacters`): `PasswordMasking.RevealLastTyped` on iOS and on Android while "Show passwords" is on, `PasswordMasking.All` elsewhere.


## PathBuilder

`sealed class PathBuilder`

Builds a `Fuju.VectorPath` command by command. Coordinates are absolute, in path units, x to the right and y down.

**Constructors**

- `PathBuilder()`

**Properties**

- `FillRule FillRule { get; set; }`: The fill rule of the paths built. `FillRule.NonZero` unless set.
- `Point CurrentPoint { get; }`: The current point: where the next line or curve starts.
- `Rect ViewBox { get; set; }`: The `VectorPath.ViewBox` of the paths built; `VectorPath.DefaultViewBox` unless set.
- `bool MirroredWhenRightToLeft { get; set; }`: The `VectorPath.MirroredWhenRightToLeft` of the paths built.

**Methods**

- `PathBuilder AddArc(Point center, float radius, float startAngle, float sweepAngle)`: Adds an arc of a circle. If a contour is open, a straight line first joins the current point to the arc's start; otherwise the arc starts a new contour there.
- `PathBuilder AddCircle(Point center, float radius)`: Adds a whole circle as a closed contour of its own, drawn clockwise from its rightmost point.
- `PathBuilder ArcTo(float radiusX, float radiusY, float rotation, bool largeArc, bool sweep, float x, float y)`: Adds an elliptical arc from the current point to `x`, `y`, as SVG's `A` command: radii that are too small to reach the end are scaled up as SVG requires, a zero radius makes a straight line, and an end equal to the current point adds nothing.
- `PathBuilder Clear()`: Removes every command; the current point returns to the origin. The fill rule, view box and mirroring stay.
- `PathBuilder Close()`: Closes the current contour with a straight line back to its start, which becomes the current point.
- `PathBuilder CubicTo(float c1x, float c1y, float c2x, float c2y, float x, float y)`: Adds a cubic Bézier curve from the current point.
- `PathBuilder LineTo(float x, float y)`: Adds a straight line from the current point.
- `PathBuilder MoveTo(float x, float y)`: Starts a new contour at a point.
- `PathBuilder QuadTo(float cx, float cy, float x, float y)`: Adds a quadratic Bézier curve from the current point.
- `VectorPath ToPath()`: Creates a path from the commands so far. The builder keeps them.


## PermissionSource

`abstract class PermissionSource`

A component's own code for a permission on the system it runs on, where the system's framework has its own question and answer (AVFoundation's and CoreLocation's authorisation on Apple's systems, a desktop portal on Linux, a browser API whose use asks): `SystemPermission.Source`.

**Constructors**

- `protected PermissionSource()`

**Properties**

- `virtual Uri? SettingsUri { get; }`: The system's settings page where the user changes the permission, opened by `SystemPermission.OpenSettingsAsync` where the platform has no page of its own for it; for example `x-apple.systempreferences:com.apple.preference.security?Privacy_Camera` on macOS. The default is `null`: none.

**Methods**

- `abstract PermissionStatus Query()`: The status as the system has it now. Called on the UI thread; cheap.
- `protected void NotifyChanged()`: Tells the permissions this source answers for that the system's status has changed, or that an answer `PermissionSource.Query` was waiting for has arrived: each reads `PermissionSource.Query` again. Call on the UI thread.
- `virtual Task<PermissionStatus> RequestAsync()`: Asks the user where the system asks; completes, on any thread, with the status after the answer. The default asks nothing and answers `PermissionSource.Query`.


## PermissionStatus

`enum PermissionStatus : byte`

Where a `Fuju.SystemPermission` stands with the user and the system.

**Fields**

- `Denied = 2`: The user refused, or turned it off in the system's settings. Where the system lets an application ask again (Android, once more after a first refusal) `SystemPermission.RequestAsync` asks; elsewhere only the system's settings change it (`SystemPermission.OpenSettingsAsync`).
- `Granted = 1`: The user allowed it, or the system asks nothing for it.
- `NotDetermined = 0`: The user has not been asked: `SystemPermission.RequestAsync` asks.
- `Restricted = 3`: A policy the user cannot change refuses it: parental controls, the device's management, an administrator's setting for the whole computer.


## PixelGrid

`readonly struct PixelGrid : IEquatable<PixelGrid>`

The device pixel grid of a window in logical pixels: the multiples of `1 / ``PixelGrid.Scale`. Layout results lie on it: every node's size and its position relative to its parent are whole numbers of device pixels.

**Constructors**

- `PixelGrid(float scale)`: Creates the grid of a scale.

**Properties**

- `float Scale { get; }`: Device pixels per logical pixel.

**Methods**

- `Constraints Round(in Constraints constraints)`: Each bound rounded to the nearest grid value, which keeps tight constraints tight and unbounded ones unbounded.
- `Edges Round(in Edges edges)`: Each edge rounded to the nearest grid value.
- `Point Round(Point point)`: The nearest point on the grid, each coordinate rounded as `PixelGrid.Round` does.
- `Size RoundUp(Size size)`: The smallest size on the grid that holds `size`.
- `bool Contains(float value)`: Whether a value is on the grid, allowing for float error.
- `bool Equals(PixelGrid other)`: (Inherited documentation.)
- `float Round(float value)`: The nearest grid value; halfway goes to the larger. Infinities and `Single.NaN` are kept.
- `float RoundDown(float value)`: The largest grid value not greater than `value` (allowing for float error).
- `float RoundUp(float value)`: The smallest grid value not less than `value` (allowing for float error).
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `void Share(float space, ReadOnlySpan<float> weights, Span<float> parts)`: Divides `space` (rounded to the grid) into parts on the grid in proportion to the weights, so that the parts add up to it exactly: each part ends where the running total of the exact parts, rounded, ends.

**Operators**

- `static bool operator !=(PixelGrid left, PixelGrid right)`: Whether two grids differ.
- `static bool operator ==(PixelGrid left, PixelGrid right)`: Whether two grids are equal.


## PixelRect

`readonly struct PixelRect : IEquatable<PixelRect>`

A rectangle of whole device pixels, given by its top-left corner and its size.

**Constructors**

- `PixelRect(int X, int Y, int Width, int Height)`: Creates a rectangle of device pixels.

**Properties**

- `bool IsEmpty { get; }`: Whether the rectangle covers no pixel.
- `int Bottom { get; }`: The bottom edge (exclusive).
- `int Height { get; init; }`: The height, in device pixels.
- `int Right { get; }`: The right edge (exclusive).
- `int Width { get; init; }`: The width, in device pixels.
- `int X { get; init; }`: The left edge, in device pixels.
- `int Y { get; init; }`: The top edge, in device pixels.

**Methods**

- `PixelRect Intersect(PixelRect other)`: The pixels both rectangles cover; empty if they share none.
- `PixelRect Union(PixelRect other)`: The smallest rectangle covering both; an empty one adds nothing.
- `bool Contains(PixelRect other)`: Whether every pixel of `other` is in this rectangle; an empty one is in every rectangle.
- `bool Equals(PixelRect other)`: (Inherited documentation.)
- `bool Intersects(PixelRect other)`: Whether the rectangles share a pixel.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PixelRect left, PixelRect right)`: Whether two rectangles differ.
- `static bool operator ==(PixelRect left, PixelRect right)`: Whether two rectangles are equal.


## PixelSize

`readonly struct PixelSize : IEquatable<PixelSize>`

A size in whole device pixels.

**Constructors**

- `PixelSize(int Width, int Height)`: Creates a size in device pixels.

**Properties**

- `int Height { get; init; }`: The height, in device pixels.
- `int Width { get; init; }`: The width, in device pixels.

**Methods**

- `bool Equals(PixelSize other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PixelSize left, PixelSize right)`: Whether two sizes differ.
- `static bool operator ==(PixelSize left, PixelSize right)`: Whether two sizes are equal.


## Point

`readonly struct Point : IEquatable<Point>`

A point in two-dimensional space.

**Constructors**

- `Point(float X, float Y)`: Creates a point.

**Properties**

- `float X { get; init; }`: The horizontal coordinate.
- `float Y { get; init; }`: The vertical coordinate, increasing downwards.
- `static Point Zero { get; }`: The origin.

**Methods**

- `Point Offset(float dx, float dy)`: Returns this point moved by the given offsets.
- `bool Equals(Point other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Point left, Point right)`: Whether two points differ.
- `static bool operator ==(Point left, Point right)`: Whether two points are equal.


## PopupAlign

`enum PopupAlign : byte`

How a popup lines up with its anchor along the side it opens on.

**Fields**

- `Center = 1`: Centred on the anchor.
- `End = 2`: The popup's end edge (or bottom, beside the anchor) on the anchor's.
- `Start = 0`: The popup's start edge (or top, beside the anchor) on the anchor's.


## PopupDirection

`enum PopupDirection : byte`

The side of its anchor a popup opens on. Start and end follow the anchor's layout direction.

**Fields**

- `Above = 1`: Above the anchor: tooltips, menus of a status bar.
- `Below = 0`: Below the anchor: drop-downs, menus of a menu bar.
- `End = 3`: On the anchor's end side (right in left-to-right layout): submenus.
- `Start = 2`: On the anchor's start side (left in left-to-right layout).


## PopupNode

`sealed class PopupNode : Node`

A popup that exists while a condition holds: a surface of its own, beside an anchor, that may extend past the window. Created with `UI.ShowPopup`.

**Constructors**

None that is public or protected.

**Properties**

- `PopupDirection OpeningDirection { get; }`: The side the popup opens on now: `PopupOptions.Direction`, or the alternate one while `PopupOptions.UseAlternatePlacement` holds.
- `PopupSide Side { get; }`: The side of the anchor the popup ended up on, after any flip; tracked, for controls that animate from the anchor or draw a pointer towards it. Meaningful while the popup is open.
- `Rect Placement { get; }`: Where the content is, relative to the declaring window's content, in logical pixels; tracked. Meaningful while the popup is open.
- `WindowHost? Popup { get; }`: The popup's own window host while it is open, else `null`.
- `bool AnchorIsRightToLeft { get; }`: The direction start and end follow: the anchor's.
- `bool IsOpen { get; }`: Whether the popup is open now.
- `bool IsUnavailable { get; }`: Whether the popup could not open because the platform has none (`IPlatformWindow.CreatePopup` returned `null`); it is not tried again until its condition stops holding and holds again. Tracked.
- `object? Behaviour { get; set; }`: The control that opens this popup (a flyout, a menu), for its `Of(node)` lookup.
- `static PopupNode? Current { get; }`: The innermost popup whose content's code is running: a handler in it (a click on a button inside a flyout, say), its content's `Build`, a binding in it or an `await` continuation in its scope; `null` when the code does not run for a popup's content.

**Methods**

- `Rect AnchorBounds()`: The anchor in the declaring window's content coordinates.
- `protected override void OnInheritedTextChanged()`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `static PopupNode? Of(Node node)`: The popup whose content a node is in (the innermost one), or `null` when it is in none or not mounted.
- `void Close()`: Closes the popup as the user dismissing it would: it closes now, stays closed until its condition stops holding, and `PopupOptions.Dismissed` is called so that the application updates the condition's state (a flyout or a menu does that itself). Does nothing while it is not open.


## PopupOptions

`sealed class PopupOptions`

How a popup opened with `UI.ShowPopup` is placed and dismissed.

**Constructors**

- `PopupOptions()`

**Properties**

- `Action<WindowHost>? Opened { get; init; }`: Called when the popup has opened: its content is mounted in its own window, which is attached but has not drawn its first frame. A flyout moves focus into its content here. The argument is the popup's window.
- `Action? Dismissed { get; init; }`: Called after the popup was dismissed by the user, so that the application updates the state its condition reads: `Dismissed = () => IsOpen = false`. The popup has closed already; until the condition stops holding and holds again, it stays closed.
- `Backdrop Backdrop { get; init; }`: A system's material behind the content, stated per system in that system's vocabulary (see `Fuju.Backdrop`), as each system's own menus and flyouts have one; `Backdrop.Solid` by default. It fills the content's shape: the root node's bounds, inside its border when its background stops at the border (`BackgroundInsideBorder`), with its corner radii, and it follows the root as it slides, fades and resizes. While the material is shown the root's background is not painted, since the material takes its place.
- `Func<Node?>? AnchorNode { get; init; }`: The node to anchor to, chosen while the popup is shown; tracked, so the popup moves to another node when what it reads changes: one menu for every column header of a table, opened at the header it was asked for (`AnchorNode = () => MenuHeader`). `null` from it, or no function, uses `PopupOptions.Anchor`.
- `Func<Point>? Offset { get; init; }`: A shift of the content from where the direction, alignment and gap put it, in logical pixels, x to the right and y down whatever the layout direction, before the platform keeps it on screen (see `PopupRequest.Offset`). Tracked: the popup moves when what it reads changes; it is also read again whenever the popup is placed, after the window's layout, so it may use the anchor's size. A drop-down that opens over its anchor with the selected item on it returns that item's distance from the content's top, negated.
- `Func<Rect>? AnchorRect { get; init; }`: Where to anchor, in logical pixels relative to the window's content, instead of a node: the pointer's position for a context menu, a caret. Tracked: the popup moves when what it reads changes.
- `Func<bool>? UseAlternatePlacement { get; init; }`: A tracked condition that switches the popup to `PopupOptions.AlternateDirection` and `PopupOptions.AlternateAlign` while it holds, and back to `PopupOptions.Direction` and `PopupOptions.Align` when it stops: a popup whose side depends on application state. It is a condition rather than a function returning the direction because a delegate over an enum type costs every application that uses it tens of kilobytes (FUJU0205).
- `Node? Anchor { get; init; }`: The node to anchor to, if not the popup's parent (the nearest enclosing node that is not a fragment). A control that shows a title, a description or a validation message outside its frame is anchored to by the frame (`Node.FrameArea`).
- `PopupAdjustments Adjustments { get; init; }`: What the platform may do to keep the popup on screen. `PopupAdjustments.All` by default.
- `PopupAlign Align { get; init; }`: How to line up with the anchor. `PopupAlign.Start` by default.
- `PopupAlign AlternateAlign { get; init; }`: How the popup lines up while `PopupOptions.UseAlternatePlacement` holds.
- `PopupDirection AlternateDirection { get; init; }`: The side the popup opens on while `PopupOptions.UseAlternatePlacement` holds.
- `PopupDirection Direction { get; init; }`: The side of the anchor to open on. `PopupDirection.Below` by default.
- `Size? MaxSize { get; init; }`: The largest size the content is measured with, in logical pixels; unbounded by default.
- `bool LightDismiss { get; init; }`: Whether the popup goes away by itself (light dismissal): on a press outside it (in its owner, in another window, on the title bar), on Escape, and when its owner loses the keyboard focus. `true` by default. A popup that does not (a tooltip, a teaching tip) closes only when its condition stops holding.
- `bool MatchesAnchorWidth { get; init; }`: Whether the content is at least as wide as the anchor, as a drop-down list under its box is. `false` by default.
- `bool Opaque { get; init; }`: Whether the surface is opaque instead of transparent outside what the content draws.
- `bool TakesKeyboard { get; init; }`: Whether the window's key presses, text and compositions go to the popup while it is open: `true` (the default) for menus, drop-downs and dialogs-in-a-popup. A popup that does not take the keyboard (a tooltip, an auto-complete list that the field beneath keeps typing into) leaves them to the window; an Escape the window leaves unhandled still dismisses it if it is light-dismissed.
- `float Gap { get; init; }`: The distance from the anchor to the content, in logical pixels.
- `float Margin { get; init; }`: Room around the content for its shadow, in logical pixels: part of the popup's surface, not of its content. The content is laid out inside it, and a press there counts as outside the popup.


## PopupPresenter

`class PopupPresenter`

How the core's popups look: the surface of a flyout (`.Flyout(...)`), of a menu and of a tooltip, the room they leave for their shadow, the material behind them and how they enter and leave. The core keeps what they do: where they open and stay on screen, how they are dismissed, where focus goes, what assistive technology is told.

**Constructors**

- `PopupPresenter()`

**Properties**

- `virtual Backdrop FlyoutBackdrop { get; }`: What shows behind a flyout; `Backdrop.Solid`, the surface's own fill, by default.
- `virtual Backdrop MenuBackdrop { get; }`: What shows behind a menu.
- `virtual Backdrop ToolTipBackdrop { get; }`: What shows behind a tooltip.
- `virtual Style Surface { get; }`: The style of a popup's surface, which the default `PopupPresenter.Flyout` and `MenuPresenter.Surface` apply.
- `virtual float ShadowMargin { get; }`: The room around a flyout's or menu's surface for its shadow, inside the popup.
- `virtual float TargetGap { get; }`: The gap between a flyout or menu and the node it opens from.
- `virtual float ToolTipShadowMargin { get; }`: The room around a tooltip's surface for its shadow.

**Methods**

- `protected static Style Frozen(Style style)`: Freezes a style made once, so that it can be shared.
- `virtual Node AnimateFlyout(Node surface, PopupNode popup)`: Gives a flyout's surface its entrance and exit, as it opens in `popup`; none by default.
- `virtual Node AnimateMenu(Node surface, PopupNode popup)`: Gives a menu's or submenu's surface its entrance and exit; none by default.
- `virtual Node AnimateToolTip(Node surface)`: Gives a tooltip's surface its entrance and exit; none by default.
- `virtual Node Flyout(Node content)`: A flyout's surface around the content the application gave it. Content taller or wider than the surface allows must scroll: the default puts it in a scroll view (`UI.ScrollView`) that takes no focus.
- `virtual Node Flyout(Node content, FlyoutOptions options)`: The surface of a flyout with options of its own. The default takes the surface `PopupPresenter.Flyout` makes, sets the bounds the options give on it, and their padding on the node the content was put in. A design whose flyout is made otherwise overrides it.
- `virtual Node ToolTip(Node content)`: A tooltip's surface around its content, which is short text or a small node.


## PropertyBinding

`static class PropertyBinding`

Binds a value that can change to an object, usually a node: what the modifier forms generated from a `Fuju.ModifierAttribute` method call. Hand-written modifiers outside this assembly can use it too.

**Methods**

- `static void Start<T>(object target, Func<T> value, Action<object, T> apply)`: Applies the value of a tracked function now and whenever state it read changes.
- `static void Start<T>(object target, Signal<T> signal, Action<object, T> apply)`: Applies the value of a signal now and whenever it changes.


## RadioGroup

`sealed class RadioGroup`

Choices that behave as one group of radio buttons wherever they are placed: one `Tab` stop, the arrows moving focus and selection among them, disabled ones skipped. A design's radio buttons join one (`RadioGroup.Add`), in any container:

**Constructors**

- `RadioGroup()`: Creates an empty group.

**Methods**

- `T Add<T>(T member, Func<bool> isSelected, Action select, Func<bool>? isEnabled = null) where T : Node`: Adds a choice to the group: `member`, which shows it and selects it when clicked, gets the group's keyboard behaviour (one `Tab` stop, the arrows moving focus and selection). A design's radio button is made this way; Fluent's is `group.RadioButton(label, isSelected, select)`.
- `static RadioGroup Vertical()`: Creates a group laid out as one column, as WinUI's `RadioButtons` is: only up and down move between its choices, and left and right are left to the page.


## RadioMenuFlyoutItemEntry

`sealed class RadioMenuFlyoutItemEntry : MenuEntry`

A menu item of a group of which one is selected (WinUI's `RadioMenuFlyoutItem`), shown with a dot.

**Constructors**

None that is public or protected.

**Properties**

- `Func<bool> IsSelected { get; }`: Whether it is the selected one of its group; tracked.


## RangeBehaviour

`sealed class RangeBehaviour : ISemanticBehaviour`

A value in a range that the keyboard adjusts: what `.Adjustable(...)` attaches, and what accessibility reads. Its stepping is WinUI's `RangeBase` and `Slider`: values snap to multiples of the step counted from zero, ties rounding down, and are clamped to the range.

**Constructors**

None that is public or protected.

**Properties**

- `Orientation Orientation { get; set; }`: Which arrows move the value along the range first: the horizontal ones or the vertical ones. Tracked.
- `bool IsDirectionReversed { get; }`: Whether the value grows towards the start (horizontally) or downwards (vertically).
- `double LargeChange { get; }`: The large step accessibility reports (WinUI's slider uses it for no key); tracked.
- `double Maximum { get; }`: The largest value; tracked.
- `double Minimum { get; }`: The smallest value; tracked.
- `double SmallChange { get; }`: How far an arrow key moves the value; tracked.
- `double Value { get; }`: The value now. Reading it is tracked.

**Methods**

- `double ClosestStep(double step, double value)`: The multiple of `step` nearest to `value`, counted from zero and within the range, ties going down: WinUI's `Slider.GetClosestStep`.
- `void SetChanges(Func<double> smallChange, Func<double> largeChange)`: Takes the small and large changes from two functions, read again when what they read changes.
- `void SetLimits(Func<double> minimum, Func<double> maximum)`: Bounds the range by two functions, read again when what they read changes, as WinUI's `Minimum` and `Maximum` may be set at any time. A value the application holds outside the new bounds is left as it is; the next step lands inside them.
- `void SetValue(double value)`: Sets the value, clamped to the range and not snapped, as accessibility's `SetValue` does.
- `void Step(bool forward)`: Moves by one small step forward (towards `RangeBehaviour.Maximum`) or back, snapped to the step, as an arrow key does. On a node with `Modifiers.OnStep` the handler receives the step instead, and nothing is set.
- `void Write(double value)`: Sets the value, clamped to the range, as the keyboard and assistive technology do.


## Reactive

`static class Reactive`

Schedules and runs dirty computations.

**Properties**

- `static bool HasPendingWork { get; }`: Whether any computation is waiting to run.

**Methods**

- `static T Untracked<T>(Func<T> body)`: Evaluates a function without recording what it reads.
- `static void Flush()`: Runs every dirty computation, parents before children, until none is left.


## Rect

`readonly struct Rect : IEquatable<Rect>`

An axis-aligned rectangle given by its top-left corner and its size.

**Constructors**

- `Rect(Point origin, Size size)`: Creates a rectangle from an origin and a size.
- `Rect(float X, float Y, float Width, float Height)`: Creates a rectangle.

**Properties**

- `Point Origin { get; }`: The top-left corner.
- `Size Size { get; }`: The size.
- `bool IsEmpty { get; }`: Whether the rectangle covers no area.
- `float Bottom { get; }`: The y coordinate of the bottom edge.
- `float Height { get; init; }`: The height.
- `float Left { get; }`: The x coordinate of the left edge.
- `float Right { get; }`: The x coordinate of the right edge.
- `float Top { get; }`: The y coordinate of the top edge.
- `float Width { get; init; }`: The width.
- `float X { get; init; }`: The x coordinate of the left edge.
- `float Y { get; init; }`: The y coordinate of the top edge.

**Methods**

- `Rect Deflate(in Edges edges)`: Returns this rectangle shrunk by the given edges. The size never goes below zero.
- `Rect Intersect(in Rect other)`: The area shared with another rectangle, or an empty rectangle if there is none.
- `Rect Offset(float dx, float dy)`: Returns this rectangle moved by the given offsets.
- `Rect Scale(float factor)`: Returns this rectangle with every coordinate multiplied by a factor.
- `bool Contains(Point point)`: Whether the point lies inside the rectangle. The right and bottom edges are exclusive.
- `bool Equals(Rect other)`: (Inherited documentation.)
- `bool Intersects(in Rect other)`: Whether the two rectangles share any area.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Rect left, Rect right)`: Whether two rectangles differ.
- `static bool operator ==(Rect left, Rect right)`: Whether two rectangles are equal.


## RelativeCornerRadii

`readonly struct RelativeCornerRadii : IEquatable<RelativeCornerRadii>`

Four per-corner radii in direction-relative terms: top-start, top-end, bottom-end and bottom-start, clockwise in left-to-right layout. They are to `Fuju.CornerRadii` what `Fuju.Insets` are to `Fuju.Edges`: a node resolves them to physical corners when it paints, from its `Fuju.LayoutDirection`, so a shape rounded on its start side (the first segment of a split button, the first tab) is rounded on the right in right-to-left layout.

**Constructors**

- `RelativeCornerRadii(float TopStart, float TopEnd, float BottomEnd, float BottomStart)`: Creates radii with a value per corner.
- `RelativeCornerRadii(float all)`: Creates radii with the same value on every corner.

**Properties**

- `float BottomEnd { get; init; }`: The radius of the bottom corner on the end side (bottom-right in left-to-right layout).
- `float BottomStart { get; init; }`: The radius of the bottom corner on the start side (bottom-left in left-to-right layout).
- `float TopEnd { get; init; }`: The radius of the top corner on the end side (top-right in left-to-right layout, top-left in right-to-left layout).
- `float TopStart { get; init; }`: The radius of the top corner on the start side (top-left in left-to-right layout, top-right in right-to-left layout).

**Methods**

- `CornerRadii Resolve(LayoutDirection direction)`: The physical corners these radii stand for in a direction.
- `RelativeCornerRadii Scale(float factor)`: Returns these radii with every value multiplied by a factor.
- `bool Equals(RelativeCornerRadii other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static RelativeCornerRadii End(float radius)`: Both end corners rounded, the start corners square: the last part of a segmented shape.
- `static RelativeCornerRadii Start(float radius)`: Both start corners rounded, the end corners square: the first part of a segmented shape.

**Operators**

- `static bool operator !=(RelativeCornerRadii left, RelativeCornerRadii right)`: Whether two sets of radii differ.
- `static bool operator ==(RelativeCornerRadii left, RelativeCornerRadii right)`: Whether two sets of radii are equal.


## RelativePanelLayout

`sealed class RelativePanelLayout : Layout`

A container that positions and sizes its children using constraints relative to sibling nodes and the panel's own edges. Created with `UI.RelativePanel`.

**Constructors**

- `RelativePanelLayout()`: Creates an empty relative panel.

**Properties**

- `float ColumnSpacing { get; set; }`: The horizontal space between adjacent siblings placed by `StartOf` or `EndOf`, in logical pixels.
- `float RowSpacing { get; set; }`: The vertical space between adjacent siblings placed by `Above` or `Below`, in logical pixels.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `void Add(Node child)`: Appends a child.


## RepeatBehaviour

`sealed class RepeatBehaviour : ISemanticBehaviour, IAnimator`

The repeat behaviour (`.Repeating(...)`). Accessibility: the Invoke pattern, whose action is `RepeatBehaviour.Invoke` (one click).

**Constructors**

None that is public or protected.

**Methods**

- `void Invoke()`: Clicks once, as accessibility's Invoke does.


## Resource

`static class Resource`

Creates `Fuju.Resource` objects.

**Methods**

- `static Resource<T> Create<T>(Func<CancellationToken, Task<T>> load)`: Creates a resource from a tracked asynchronous loader. What the loader reads before its first `await` is tracked; when any of it changes, the running load is cancelled and the loader runs again.
- `static Resource<T> Create<TSource, T>(Func<TSource> source, Func<TSource, CancellationToken, Task<T>> load, TimeSpan debounce = default, TimeProvider? timeProvider = null)`: Creates a resource that loads from a tracked source value: whenever the value `source` returns changes, the running load is cancelled and `load` runs again with the new value.


## Resource<T>

`sealed class Resource<T> : Observable, IDisposable`

Asynchronous derived data: the result of a load that runs again when its tracked inputs change, with tracked `Resource`, `Resource` and `Resource`. Created with `Resource.Create` or `Resource.Create`.

**Constructors**

None that is public or protected.

**Properties**

- `Exception? Error { get; }`: How the last completed load failed, or `null`. Tracked.
- `T? Value { get; }`: The last loaded value; `default` until a load has succeeded. Tracked.
- `bool HasValue { get; }`: Whether a load has succeeded. Tracked.
- `bool IsDisposed { get; }`: Whether the resource has been disposed, directly or with its scope.
- `bool IsLoading { get; }`: Whether a load is pending. Tracked.

**Methods**

- `void Dispose()`: Stops the resource: cancels a pending load and stops following the inputs.
- `void Reload()`: Loads again with the current inputs, at once, cancelling a pending load.


## RowLayout

`sealed class RowLayout : LinearLayout`

A container that places its children from the start edge to the end edge: left to right, or right to left in mirrored layout. Created with `UI.Row`.

**Constructors**

- `RowLayout()`: Creates an empty row.

**Methods**

- `void Add(Node child)`: Appends a child.


## SaveFileOptions

`sealed class SaveFileOptions`

What the save picker shows. Every property is optional.

**Constructors**

- `SaveFileOptions()`

**Properties**

- `AppWindow? Owner { get; init; }`: The window that owns the picker; by default, the window of the code that asks.
- `FileType[] Types { get; init; }`: The kinds of file the user may save as, the first one selected; a name typed without an extension gets the selected kind's first extension on Windows and macOS.
- `StorageItem? StartIn { get; init; }`: Where the picker starts; the system's choice by default.
- `string? SuggestedName { get; init; }`: The name the picker suggests, with its extension.
- `string? Title { get; init; }`: The picker's title or message; the system's own by default. The mobile systems show none.


## Scope

`sealed class Scope : IDisposable`

An ownership scope for computations: a component, a `Show` branch and a `For` item each have one. Disposing a scope disposes every computation created in it and every scope nested in it, which removes all their subscriptions.

**Constructors**

- `Scope()`: Creates a scope nested in the current scope, if there is one.
- `Scope(Scope? parent)`: Creates a scope nested in another one.
- `Scope(Scope? parent, Node? anchor)`: Creates a scope nested in another one whose code runs at a node of the tree.

**Properties**

- `CancellationToken CancellationToken { get; }`: A token that is cancelled when the scope is disposed: when its component unmounts, its `Show` branch goes or its `For` item is removed. Read it on the UI thread.
- `bool IsDisposed { get; }`: Whether the scope has been disposed.
- `static Scope? Current { get; }`: The scope of the code running now, which new computations and child scopes are created in; null outside any. Setting it on the UI thread while a UI dispatcher is installed also installs the scope's synchronization context.
- `static Scope? CurrentScope { get; }`: The scope of the running code, or `null` outside any scope. After an `await` it can be disposed, with its token cancelled.

**Methods**

- `T Run<T>(Func<T> body)`: Runs code with this as the current scope and with no computation tracking reads, so that building a subtree inside a computation does not make the computation depend on what the build reads.
- `void Dispose()`: Disposes every computation and nested scope created in this scope.
- `void Run(Action body)`: (Inherited documentation.)


## ScrollAlignment

`enum ScrollAlignment : byte`

Where scrolling puts something it brings into view.

**Fields**

- `Center = 2`: Its centre at the viewport's centre.
- `End = 3`: Its end at the viewport's end.
- `Nearest = 0`: As little scrolling as possible: nothing if it is already fully visible, else its nearer edge at the viewport's nearer edge (its start, if it is larger than the viewport).
- `Start = 1`: Its start (top, or start edge) at the viewport's start.


## ScrollAxes

`[Flags] enum ScrollAxes : byte`

The axes a scrolling container scrolls along.

**Fields**

- `Both = 3`: Both axes.
- `Horizontal = 1`: The horizontal axis.
- `None = 0`: Neither axis.
- `Vertical = 2`: The vertical axis.


## ScrollBar

`sealed class ScrollBar : Node, IAnimator`

One scroll bar of a `Fuju.Scroller`, in the Windows 11 look: an overlay along the container's end edge (vertical) or bottom (horizontal) that shows a thin indicator while the content moves or the pointer moves over the container, fades away when they stop, and expands into a full bar, with a track and arrows, while the pointer rests on it. Where the window's setting asks for bars that never hide (`ScrollBarMode.AlwaysShown`, `ScrollBarMode.AlwaysBeside`), the bar stays expanded instead, and beside the content in the second case.

**Constructors**

None that is public or protected.

**Fields**

- `const float DefaultThickness = 12f`: The thickness of a bar, in logical pixels, unless the design has its own: WinUI's `ScrollBarSize`.
- `const float EdgeMargin = 1f`: The space between the bar and the container's edges, unless the design has its own: `ScrollViewerScrollBarMargin`.

**Properties**

- `Node Owner { get; }`: The node the bar scrolls: a `Fuju.Scroller` (a text area's is the scroller inside its frame).
- `ScrollBarThumb Thumb { get; }`: The thumb, whose length and position show the visible part of the content.
- `bool IsAlwaysShown { get; }`: Whether the bar never hides, as the system's setting asks (`Fuju.ScrollBarMode`); it is then always expanded.
- `bool IsDragging { get; }`: Whether the thumb is being dragged. Tracked.
- `bool IsExpanded { get; }`: Whether the bar is expanded (or expanding): the pointer rests on it.
- `bool IsIndicatorShown { get; }`: Whether the indicator is showing (or fading in or out).
- `bool IsVertical { get; }`: Whether the bar scrolls the vertical axis.
- `float MinimumThumbLength { get; set; }`: The shortest the thumb gets, however long the content, in logical pixels: the design's (`ScrollBarPresenter.MinimumThumbLength`) unless set.
- `float Thickness { get; set; }`: The bar's thickness across its axis, in logical pixels: the design's (`ScrollBarPresenter.Thickness`) unless set.
- `float ThumbInset { get; set; }`: Extra space between the arrows and the thumb's travel, in logical pixels; none by default.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## ScrollBarColors

`static class ScrollBarColors`

The colour tokens of the scroll bars, after WinUI's `ScrollBar_themeresources.xaml`: in light and dark the core's tokens for the Fluent tokens WinUI's keys name (the track, which WinUI fills with a brush of its own, has its own values), in high contrast the user's system colours. Set them in a theme to restyle every scroll bar.

**Fields**

- `static readonly ColorToken Arrow`: `ScrollBarButtonArrowForeground`: `ControlStrongFillColorDefault`; ButtonText in high contrast.
- `static readonly ColorToken ArrowDisabled`: `ScrollBarButtonArrowForegroundDisabled`: `ControlStrongFillColorDisabled`; GrayText in high contrast.
- `static readonly ColorToken ArrowPointerOver`: `ScrollBarButtonArrowForegroundPointerOver`: `TextFillColorPrimary`; Highlight in high contrast.
- `static readonly ColorToken ArrowPressed`: `ScrollBarButtonArrowForegroundPressed`: `ControlStrongFillColorDefault`; Highlight in high contrast.
- `static readonly ColorToken Thumb`: `ScrollBarThumbBackground` and `ScrollBarPanningThumbBackground`: `ControlStrongFillColorDefault`; ButtonText in high contrast.
- `static readonly ColorToken ThumbDisabled`: `ScrollBarThumbFillDisabled`: `ControlStrongFillColorDisabled`; GrayText in high contrast.
- `static readonly ColorToken Track`: `ScrollBarTrackFill`: WinUI's in-app acrylic, drawn as its fallback colour (`#F9F9F9` light, `#2C2C2C` dark, without blur); Window in high contrast.
- `static readonly ColorToken TrackDisabled`: `ScrollBarTrackFillDisabled`: as the track; GrayText in high contrast.
- `static readonly ColorToken TrackStroke`: `ScrollBarTrackStroke`, drawn only in high contrast, where it is ButtonText.


## ScrollBarMode

`enum ScrollBarMode : byte`

How the system shows scroll bars: the user's "always show scroll bars" setting, together with where the system puts a bar that stays: over the content or beside it (`SystemAppearance.ScrollBars`).

**Fields**

- `AlwaysBeside = 2`: Always shown as the full bar, beside the content: the viewport gives up the bar's space.
- `AlwaysShown = 1`: Over the content, always shown as the full bar with its track and arrows.
- `AutoHide = 0`: Over the content: a thin indicator while the content scrolls or the pointer moves over it, fading out after two seconds, expanding into a full bar under the pointer. The default.


## ScrollBarPaint

`readonly struct ScrollBarPaint`

What a `Fuju.ScrollBarPresenter` draws a scroll bar from. Positions are in the bar's own coordinates.

**Properties**

- `Rect Thumb { get; init; }`: The part of the bar that is dragged: as thick as the bar, as long as the visible part of the content is in proportion.
- `Size Size { get; init; }`: The bar's size.
- `bool IsDragging { get; init; }`: Whether the thumb is being dragged.
- `bool IsEnabled { get; init; }`: Whether the container is enabled.
- `bool IsHovered { get; init; }`: Whether the pointer is over the bar.
- `bool IsRightToLeft { get; init; }`: Whether the bar is laid out right to left: a vertical one is then on the container's left edge, a horizontal one starts on the right.
- `bool IsVertical { get; init; }`: Whether the bar scrolls the vertical axis.
- `float ThumbProgress { get; init; }`: How far the thumb has widened, from 0 to 1 (`ScrollBarPresenter.ExpandMotion`).
- `float TrackProgress { get; init; }`: How far the track and the arrows have appeared, from 0 to 1 (`ScrollBarPresenter.FadeMotion`).
- `float Visibility { get; init; }`: How visible the bar is, from 0 to 1, as it fades out.
- `int HoveredArrow { get; init; }`: The arrow under the pointer: -1 for the one at the start, 1 for the one at the end, 0 for none.
- `int PressedArrow { get; init; }`: The arrow being pressed: -1 for the one at the start, 1 for the one at the end, 0 for none.


## ScrollBarPresenter

`class ScrollBarPresenter`

How scroll bars look: their size, the thumb, the track, the arrows, and when and how they expand and fade. The bar keeps what it does: following the content, dragging, paging, repeating a held arrow, the system's "always show scroll bars" setting and accessibility.

**Constructors**

- `ScrollBarPresenter()`

**Properties**

- `virtual Motion ExpandMotion { get; }`: How the thumb widens and narrows. 167 ms.
- `virtual Motion FadeMotion { get; }`: How the bar fades out, and the track and the arrows in and out. 83 ms.
- `virtual TimeSpan ContractDelay { get; }`: How long after the pointer has left the bar it contracts. 500 ms.
- `virtual TimeSpan ExpandDelay { get; }`: How long the pointer rests on the bar before it expands. 400 ms.
- `virtual TimeSpan HideDelay { get; }`: How long after the last scrolling or pointer movement the bar hides. 2 s.
- `virtual float ArrowLength { get; }`: The length of each arrow along the bar, which the thumb's travel leaves free at both ends; zero for a bar without arrows. 12.
- `virtual float CollapsedThumbThickness { get; }`: The thickness the thumb is drawn with while the bar is a thin indicator. 2.
- `virtual float EdgeMargin { get; }`: The space between a bar and the container's edges. 1.
- `virtual float ExpandedThumbThickness { get; }`: The thickness the thumb is drawn with once the bar has expanded. 6.
- `virtual float MinimumThumbLength { get; }`: The shortest the thumb gets, unless the bar sets its own (`ScrollBar.MinimumThumbLength`). 30, as WinUI's.
- `virtual float Thickness { get; }`: The thickness of a bar across its axis, unless the bar sets its own (`ScrollBar.Thickness`). 12.
- `virtual float ThumbMargin { get; }`: The space between the drawn thumb and the bar's outer edge, and the ends of its part of the bar. 3.

**Methods**

- `protected Rect ThumbBounds(in ScrollBarPaint bar)`: Where the thumb is drawn: as thick as `ScrollBarPaint.ThumbProgress` says between `ScrollBarPresenter.CollapsedThumbThickness` and `ScrollBarPresenter.ExpandedThumbThickness`, `ScrollBarPresenter.ThumbMargin` in from the bar's outer edge (the container's end edge or its bottom).
- `virtual void PaintArrow(PaintContext context, Theme theme, in ScrollBarPaint bar, Rect bounds, bool atEnd)`: Draws one arrow. Called for both while `ScrollBarPaint.TrackProgress` is above zero, unless `ScrollBarPresenter.ArrowLength` is zero.
- `virtual void PaintThumb(PaintContext context, Theme theme, in ScrollBarPaint bar)`: Draws the thumb, in `ScrollBarPresenter.ThumbBounds` with round ends unless overridden.
- `virtual void PaintTrack(PaintContext context, Theme theme, in ScrollBarPaint bar)`: Draws the track, under the arrows and the thumb. Called while `ScrollBarPaint.TrackProgress` is above zero.


## ScrollBarThumb

`sealed class ScrollBarThumb : Node`

The draggable part of a `Fuju.ScrollBar`.

**Constructors**

None that is public or protected.

**Properties**

- `ScrollBar Bar { get; }`: The bar the thumb belongs to.
- `bool IsDragging { get; }`: Whether the thumb is being dragged. Tracked.


## ScrollViewNode

`sealed class ScrollViewNode : Scroller`

A scrolling container: shows its content through a viewport, clipped to its bounds, and scrolls it vertically, horizontally or both. Created with `UI.ScrollView(content)`.

**Constructors**

None that is public or protected.

**Properties**

- `Action<float>? OnZoomChanged { get; set; }`: Called when `ScrollViewNode.ZoomFactor` changes.
- `Node Content { get; }`: The content being scrolled.
- `ScrollZoomMode ZoomMode { get; set; }`: Whether interactive zooming (two fingers, the wheel, the keyboard, a trackpad's pinch) is enabled.
- `float MaxZoomFactor { get; set; }`: The largest allowed `ScrollViewNode.ZoomFactor`; at least `ScrollViewNode.MinZoomFactor`.
- `float MinZoomFactor { get; set; }`: The smallest allowed `ScrollViewNode.ZoomFactor`; must be positive.
- `float ZoomFactor { get; set; }`: The scale factor applied to `ScrollViewNode.Content`, clamped to `ScrollViewNode.MinZoomFactor`..`ScrollViewNode.MaxZoomFactor`; tracked.
- `protected override Point ViewportOrigin { get; }`: (Inherited documentation.)

**Methods**

- `protected override Action HoldPlace()`: (Inherited documentation.)
- `protected override Node? HitTestChildren(float lx, float ly)`: (Inherited documentation.)
- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)
- `protected sealed override void RevealCore(Node descendant, ScrollAlignment alignment)`: (Inherited documentation.)
- `protected sealed override void ScrollByCore(float dx, float dy)`: (Inherited documentation.)
- `protected sealed override void ScrollToCore(Point offset)`: (Inherited documentation.)
- `void ChangeZoom(float factor, Point? focalPoint = null)`: Sets `ScrollViewNode.ZoomFactor` clamped to `ScrollViewNode.MinZoomFactor`..`ScrollViewNode.MaxZoomFactor`, keeping the content under `focalPoint` (in viewport coordinates, or the viewport centre when `null`) stationary.
- `void ResetZoom()`: Resets `ScrollViewNode.ZoomFactor` to `1`.


## ScrollZoomMode

`enum ScrollZoomMode : byte`

Whether a `Fuju.ScrollViewNode` lets the user zoom its content in and out.

**Fields**

- `Disabled = 0`: Zooming is disabled; content stays at scale 1 (or the explicit `ScrollViewNode.ZoomFactor`).
- `Enabled = 1`: The user can zoom by pinching with two fingers or on a trackpad, with `Ctrl`/`Cmd` + scroll wheel and `Ctrl`/`Cmd` + `+`/`-`/`0`.


## Scroller

`abstract class Scroller : Node, IAnimator`

The base of scrolling containers: `Fuju.ScrollViewNode`, the lazy list (`Fuju.ListNode`), and a node of your own that shows content it places or draws itself, such as a text editor's lines. It owns the scroll offset and extents, reacts to the wheel, the trackpad, fingers and the keyboard, glides, and shows scroll bars. Where the system bounces or stretches content a finger pulls past an edge, the scroll view and the lazy list show it.

**Constructors**

- `protected Scroller(ScrollAxes axes)`: Creates a scroller along some axes; the subclass adds its content, then the bars (`Scroller.AddBars`).

**Fields**

- `const float LineStep = 40f`: How far an arrow key scrolls, in logical pixels.
- `const float PageFraction = 0.875f`: The share of the viewport a page key scrolls.

**Properties**

- `Point MaxScrollOffset { get; }`: The largest offset on each axis: how far the content overflows the viewport. Tracked.
- `Point Overscroll { get; }`: How far a finger has pulled the content past its edges, as it is shown, in logical pixels along each axis: negative past the start (x from the start edge, y from the top), positive past the end, zero within them. Where the platform bounces (`TouchOverscroll.Bounce`), it is how far the content has moved, after the resistance, as UIKit's content offset is; where it stretches, how far the finger has pulled, which the stretch shows much less of, as Android's pull to refresh measures. It goes back to zero as the content springs back. Tracked: a pull to refresh around a list reads it to show its indicator while the list's own finger pulls the list past its start.
- `Point ScrollOffset { get; }`: How far the content is scrolled from its start, in logical pixels: x from the start edge, y from the top. Tracked: reading it in a computation follows it.
- `ScrollAxes Axes { get; }`: The axes the container scrolls along.
- `ScrollAxes ScrollBarAxes { get; set; }`: The axes whose scroll bar is shown while the content overflows along them: both by default. A container that scrolls along an axis without showing a bar for it (a text box's lines that do not wrap) leaves that axis out.
- `ScrollBar? HorizontalBar { get; }`: The horizontal scroll bar, or `null` if the container does not scroll horizontally.
- `ScrollBar? VerticalBar { get; }`: The vertical scroll bar, or `null` if the container does not scroll vertically.
- `Size ContentSize { get; }`: The size of the content, as of the last layout. Tracked. For a lazy list it is an estimate that improves as items are measured.
- `Size ViewportSize { get; }`: The size of the area the content is seen through, as of the last layout. Tracked.
- `bool ChainsPan { get; set; }`: Whether a finger's or pen's pan that this container has taken goes on, past the container's edge, in the next one around it that scrolls along one of its axes, and a fling with it. Off by default: the container keeps the pan and its fling to their end, and at its edge bounces, stretches or stops, as the system has it. Set with `.ChainPan()`.
- `bool IsScrollAnimating { get; }`: Whether an animated scroll is in progress.
- `bool IsUserScrollEnabled { get; set; }`: Whether the user scrolls the container. On by default. Off, the container is scrolled only by the program: the wheel and the trackpad, a finger's or a pen's pan, the scrolling keys and an assistive technology's scroll actions do not move it, and its scroll bars are not shown. `Scroller.ScrollTo`, `Scroller.ScrollBy`, `Scroller.ScrollIntoView`, a lazy list's `ScrollToIndex` and focus moving onto a node inside it, with `Scroller.BringIntoView`, still scroll it. Set with `.UserScrollEnabled(false)`.
- `bool ShowsScrollBars { get; set; }`: Whether scroll bars are shown while the content overflows. On by default.
- `protected bool IsOverscrolled { get; }`: Whether a pull past an edge shows now: the content is to be painted moved or stretched (`Scroller.PushOverscroll`) and hit where that puts it (`Scroller.FromOverscroll`).
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `protected virtual Point ViewportOrigin { get; }`: Where the viewport starts in the scroller's coordinates: the edges a stretch is anchored at, with the viewport's size from `Scroller.SetMetrics`. The scroller's own corner unless overridden; a scroller with padding around its viewport gives the padded corner.
- `protected virtual bool KnowsExtents { get; }`: Whether the recorded content size is exact, so that a glide's end can be tested against the edges; false for content whose size is an estimate (a lazy list), whose glides run until `Scroller.CanScroll` stops them.
- `static Easing SmoothScrollEasing { get; }`: The curve of a programmatic animated scroll (cubic ease-out; discrete wheel notches use `IPlatform.WheelScrollProfile`).

**Methods**

- `protected PaintContext.TransformState PushOverscroll(PaintContext context)`: Shows what is painted from here on where a finger's pull past an edge puts it: moved where the platform bounces, stretched from the edge where it stretches (`Platform.TouchOverscroll`); undo with `PaintContext.PopTransform`. A scroller that paints its own content or its children itself paints what scrolls between the two, inside its clip, and its bars outside them; without a pull it changes nothing. The base repaints the scroller whenever the pull changes.
- `protected Point FromOverscroll(float x, float y)`: Where a point of the scroller's coordinates is in the content a pull moved or stretched (`Scroller.PushOverscroll`): what a scroller hit-tests its content with, so that a press lands on what is shown under it. The point itself without a pull.
- `protected abstract void RevealCore(Node descendant, ScrollAlignment alignment)`: Scrolls so that a descendant node is visible, aligned as asked (`Scroller.ScrollIntoView`, `Scroller.BringIntoView`, focus moving onto it); `Scroller.RevealOffset` computes the offset along an axis. A scroller whose content is drawn, not nodes, reveals what it draws its own way and does nothing here.
- `protected abstract void ScrollToCore(Point offset)`: Moves the content to an offset already restricted to the axes the container scrolls (a thumb dragged, `Home` and `End`, `Scroller.ScrollTo`), clamping it to the content, and records the result with `Scroller.SetMetrics`.
- `protected float BesideSpace(ScrollBar? bar)`: The space a bar beside the content takes across its axis (the bar and its margin on both sides), when the window's setting is `ScrollBarMode.AlwaysBeside` and the container shows that bar; else zero. A container gives this space to the bar, at the end edge or the bottom, while its content overflows.
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected sealed override TextLine GetFirstLine()`: None: what is in view moves as it scrolls, so a scrolling container has no line for others to align by.
- `protected sealed override TextLine GetLastLine()`: None, as for the first line.
- `protected static float RevealOffset(float start, float length, float offset, float viewport, ScrollAlignment alignment)`: The scroll position that reveals a span of content along one axis.
- `protected virtual Action HoldPlace()`: Notes the place the content is scrolled to, or is asked to scroll to at the next layout, and returns what puts it back after a trial measurement has changed it (`LayoutChild.MeasureTrial`). A scroller whose layout limits its place to the content's length overrides it, and has itself laid out again when the place is put back. The default notes nothing.
- `protected virtual bool CanScroll(bool vertical, bool forward)`: Whether the container can move along an axis in a direction: where it cannot, a wheel turn or a key goes on to the container around it. The default compares the recorded offset with the recorded extents.
- `protected virtual void ScrollByCore(float dx, float dy)`: Moves the content by an amount (the wheel, a glide's step, a finger, an arrow key): what keeps an exact position of its own adds the amount to it, so that a long document moves by the pixel wherever it is. The default moves to the recorded offset plus the amount (`Scroller.ScrollToCore`).
- `protected void AddBars()`: Appends the scroll bars; subclasses call it once, after adding their first content, so that the bars are above it.
- `protected void LayoutBars(LayoutPass pass, Size box, bool besideVertical = false, bool besideHorizontal = false)`: Measures and places the scroll bars over a box of the container's full size, and applies the window's scroll-bar setting to them. A bar whose space the container keeps (`besideVertical`, `besideHorizontal`) is shown even if the content has come to fit. Call it in every layout, after `Scroller.SetMetrics`.
- `protected void SetMetrics(Point offset, Size viewport, Size content)`: Records the metrics of a layout or a scroll, notifying what reads them (`Scroller.ScrollOffset`, `Scroller.ViewportSize`, `Scroller.ContentSize`), and moves the thumbs. Bars are laid out again when the extents change.
- `protected void StopScrollAnimation()`: Stops a glide, a wheel's glide or a fling where it is: a direct scroll, a drag or a gesture takes over, or the content was replaced.
- `static TimeSpan SmoothScrollDuration(float distance)`: How long a glide over a distance takes: WinUI's `ScrollPresenter` default for an animated scroll, 5 ms per pixel, at least 50 ms and at most one second. A retarget starts a glide again from the current position, timed by the distance left.
- `static void BringIntoView(Node node, ScrollAlignment alignment = ScrollAlignment.Nearest)`: Scrolls every scrolling container around a node, innermost first, so that the node is visible. This is what keyboard focus moving onto a node should call (see the remarks on focus in the lazy list).
- `void ScrollBy(float dx, float dy)`: Scrolls by an amount, clamped to the content: positive x towards the end edge, positive y down.
- `void ScrollBy(float dx, float dy, bool animate)`: Scrolls by an amount as `Scroller.ScrollBy` does, animated as `Scroller.ScrollTo` is when `animate` is set; amounts add up while a glide is in progress, as successive wheel notches do.
- `void ScrollIntoView(Node descendant, ScrollAlignment alignment = ScrollAlignment.Nearest)`: Scrolls so that a descendant is visible, aligned as asked. If layout is pending, it happens after the next layout.
- `void ScrollTo(Point offset)`: (Inherited documentation.)
- `void ScrollTo(float x, float y)`: Scrolls to an offset, clamped to the content: x from the start edge, y from the top. Only repaints and moves the content; it does not lay it out again. A `ScrollView` that has not been laid out yet keeps the offset for its first layout and shows its content there from the start.
- `void ScrollTo(float x, float y, bool animate)`: Scrolls to an offset as `Scroller.ScrollTo` does, animated when `animate` is set: the content glides there (see `Scroller.SmoothScrollDuration`), and a later animated scroll retargets the glide from where it is. Under reduced motion, or in a window that is not showing, it jumps.


## SelectableBehaviour

`sealed class SelectableBehaviour : ISemanticBehaviour`

What a selectable node is, for accessibility and tests: whether it is selected and how to select it. Attached by `.Selectable(...)`, kept in the node's interaction data (`Interaction.Semantics`).

**Constructors**

None that is public or protected.

**Properties**

- `bool IsSelected { get; }`: Whether the node is selected. Reading it is tracked.

**Methods**

- `void Select()`: Selects the node, as a click does; selecting a selected node does nothing.


## SelectionArea

`sealed class SelectionArea`

A part of the tree with one text selection across all the text in it (`.SelectionArea()`), or a text node that is a selection of its own (`.Selectable()`): what code and tests use to read, change and copy the selection.

**Constructors**

None that is public or protected.

**Properties**

- `Node Container { get; }`: The node the area is on.
- `SelectionRange? Selection { get; }`: The logical selection, or `null` for a caret or no selection. Reading it builds no list items.
- `bool HasSelection { get; }`: Whether something is selected (not merely a caret).

**Events**

- `event Action? SelectionChanged`: Raised after the selection changes. Read `SelectionArea.Selection` for the range now selected, if any.

**Methods**

- `ValueTask<SelectionCopyResult> CopyAsync()`: Copies the current selection and waits for the platform's answer.
- `bool Copy()`: Puts the selection on the clipboard, with the formats participants and containers supplied.
- `bool Select(Node anchor, int anchorOffset, Node focus, int focusOffset)`: Selects from a position in one participant to a position in another, or in the same one, such as a search result to show: the focus, the moving end that `Shift` with the arrows extends, is the second.
- `bool Select(Node participant, int anchor, int focus)`: Selects a range of one participant; see `SelectionArea.Select`.
- `static SelectionArea? Of(Node node)`: The selection area a node is in (the one on the node itself, if it has one), or `null`.
- `string GetText()`: The selected text as it is copied, with a line break between participants; empty when nothing is selected.
- `void Clear()`: Selects nothing.
- `void GetContent(SelectionContent content)`: Appends the selection's content: the selected part of each participant in order (a text's characters, a custom participant's `ISelectionParticipant.GetContent`), with a line break (`\n`) between two participants. A participant with nothing in it (empty text) adds neither. A container with `.SelectionContent(...)` that answers writes the content of its whole part instead.
- `void SelectAll()`: Selects everything in the area.


## SelectionAreaMode

`enum SelectionAreaMode : byte`

How a selection area (`.SelectionArea(mode)`) stands to an area around it.

**Fields**

- `Independent = 0`: An area of its own wherever it is: the selection of an area around it passes over it.
- `Joined = 1`: An area of its own where none is around it; inside another area, part of that area.


## SelectionContent

`sealed class SelectionContent`

The content of a selection as it is copied: plain text, built by appending, and other formats by MIME type (`text/html`, `text/markdown`). `SelectionArea.GetContent` fills one; a participant (`ISelectionParticipant.GetContent`) and a container that supplies its own content (`.SelectionContent(...)`) write into it. It can be cleared and filled again.

**Constructors**

- `SelectionContent()`

**Properties**

- `int Length { get; }`: The length of the plain text so far, in UTF-16 code units.

**Methods**

- `string GetText()`: The plain text so far.
- `string? Get(string mimeType)`: The data of a format other than plain text, or `null` if none was set.
- `void Append(ReadOnlySpan<char> text)`: Appends plain text.
- `void Clear()`: Empties it, plain text and formats.
- `void Set(string mimeType, string data)`: Sets a format besides the plain text, replacing what it held.


## SelectionCopyResult

`readonly struct SelectionCopyResult : IEquatable<SelectionCopyResult>`

The outcome of `SelectionArea.CopyAsync`.

**Properties**

- `static SelectionCopyResult Copied { get; }`: The platform reported a successful write.
- `static SelectionCopyResult NoClipboard { get; }`: The area has no window or the platform provides no clipboard.
- `static SelectionCopyResult NoSelection { get; }`: Nothing was selected or the selection supplied no content.
- `static SelectionCopyResult WriteFailed { get; }`: The clipboard refused the write or the write failed.

**Methods**

- `bool Equals(SelectionCopyResult other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SelectionCopyResult left, SelectionCopyResult right)`: Whether two results differ.
- `static bool operator ==(SelectionCopyResult left, SelectionCopyResult right)`: Whether two results are the same.


## SelectionIndicatorNode

`sealed class SelectionIndicatorNode : Layout`

Content with a bar on its selected item that slides to the next one selected: made by `UI.SelectionIndicator`.

**Constructors**

None that is public or protected.

**Properties**

- `Node Content { get; }`: The content the bar is drawn over.
- `Node? Item { get; }`: The item the bar is on, as of the last layout, or `null` while none shows it.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)


## SelectionIndicatorPresenter

`class SelectionIndicatorPresenter`

How a selection indicator (`UI.SelectionIndicator(...)`) looks and moves: the bar's size and colour, and the motion of its two ends. The core keeps what it does: finding the selected item, following it through layout and scrolling, the slide itself, and reduced motion.

**Constructors**

- `SelectionIndicatorPresenter()`

**Properties**

- `virtual bool Slides { get; }`: Whether the bar slides from the item selected before to the new one. With `false` it appears at the new item, growing from a quarter of its length and fading in.
- `virtual float CornerRadius { get; }`: The bar's corner radius; half its thickness by default.
- `virtual float Thickness { get; }`: The bar's extent across the axis the items follow each other along, in logical pixels.

**Methods**

- `virtual ColorToken Color(bool isEnabled)`: The bar's colour.
- `virtual Motion LeadingMotion(Theme theme)`: The motion of the end that goes ahead: the lower one while the bar moves down.
- `virtual Motion TrailingMotion(Theme theme)`: The motion of the end that follows. A slower one than `SelectionIndicatorPresenter.LeadingMotion` stretches the bar as it goes.
- `virtual float Length(float itemLength)`: The bar's length along that axis, centred on the item.


## SelectionMode

`enum SelectionMode : byte`

How many items of a list, a table or a tree can be selected, and what a click does to the selection.

**Fields**

- `Multiple = 2`: Any number, as WinUI's `ListViewSelectionMode.Extended`: a click or an arrow selects one item; `Control` (`Command` on macOS) with a click or `Space` adds or removes one, and with the arrows moves without selecting; `Shift` selects the range from the anchor (the last item selected without `Shift`), with `Control` as well adding it to the selection; `Control`+`A` selects everything.
- `None = 0`: None: clicks and keys move the current item only.
- `Single = 1`: One item at most: a click, `Space` or moving with the arrows selects the item; `Control` (`Command` on macOS) with a click or `Space` deselects it.
- `Toggle = 3`: Any number, as WinUI's `ListViewSelectionMode.Multiple`, for choosing several items without a keyboard, by touch above all: a click or `Space` adds or removes one item, the arrows move without selecting, `Shift` adds the range from the anchor, and `Control`+`A` selects everything. A list view and a tree show a check box in each row; a table and a grid show what is selected as in the other modes.


## SelectionMovement

`enum SelectionMovement : byte`

How far a keyboard movement goes inside a `Fuju.ISelectionParticipant`.

**Fields**

- `Character = 0`: One character (a grapheme cluster).
- `Paragraph = 3`: To the end of the paragraph going forward, to its start going back.
- `Word = 1`: Forward to the start of the next word, as Windows' `Control`+`Right`; back to the start of a word.
- `WordEnd = 2`: Forward to the end of a word, as macOS's `Option`+`Right`; back to the start of a word.


## SelectionPart

`readonly struct SelectionPart : IEquatable<SelectionPart>`

The part of a selection that lies inside a container that supplies its own content (`.SelectionContent(...)`): whether its whole subtree is selected, and otherwise the first and the last selected participants with their positions.

**Constructors**

- `SelectionPart(Node container, bool isWhole, Node startNode, int startOffset, Node endNode, int endOffset)`: Describes a part of a selection.

**Properties**

- `Node Container { get; }`: The container asked for its content.
- `Node EndNode { get; }`: The last participant in the container that is selected.
- `Node StartNode { get; }`: The first participant in the container that is selected: a text node, or a node with a participant attached.
- `bool IsWhole { get; }`: Whether everything in the container is selected.
- `int EndOffset { get; }`: Where the selection ends in `SelectionPart.EndNode`.
- `int StartOffset { get; }`: Where the selection starts in `SelectionPart.StartNode`: an index of a text's `TextNode.Content`, or a participant's position.

**Methods**

- `bool Equals(SelectionPart other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SelectionPart left, SelectionPart right)`: Whether two parts differ.
- `static bool operator ==(SelectionPart left, SelectionPart right)`: Whether two parts are the same.


## SelectionPosition

`readonly struct SelectionPosition : IEquatable<SelectionPosition>`

A position in selectable content, independent of the lifetime of a list item's nodes.

**Properties**

- `bool IsItemEnd { get; }`: Whether the position is the end of the innermost item (at level `SelectionPosition.Depth` - 1), after all of it, as for the last item of a select-all, rather than a place in one of its participants.
- `int Depth { get; }`: How many lists contain the position, zero outside lists.
- `int Offset { get; }`: The position in the participant: for text, a UTF-16 offset in its content.
- `int UnitIndex { get; }`: The zero-based place of the participant or outermost list among the area's participants and lists in tree order.
- `object? ItemKey { get; }`: The key of the item in the outermost list, or `null` outside a list.

**Methods**

- `bool Equals(SelectionPosition other)`: (Inherited documentation.)
- `int SlotAt(int level)`: The slot at a list level, counting from zero at the outermost list: the zero-based place, among the item's participants and nested lists in tree order, of the one the position is in.
- `object ItemKeyAt(int level)`: The item key at a list level, counting from zero at the outermost list.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SelectionPosition left, SelectionPosition right)`: Whether two positions differ.
- `static bool operator ==(SelectionPosition left, SelectionPosition right)`: Whether two positions are the same.


## SelectionRange

`readonly struct SelectionRange : IEquatable<SelectionRange>`

A snapshot of a selection in its original direction, without reading the selected text.

**Properties**

- `SelectionPosition Anchor { get; }`: Where the selection began.
- `SelectionPosition Focus { get; }`: The moving end of the selection.
- `bool IsReversed { get; }`: Whether the focus comes before the anchor in document order.

**Methods**

- `bool Equals(SelectionRange other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SelectionRange left, SelectionRange right)`: Whether two selections differ.
- `static bool operator ==(SelectionRange left, SelectionRange right)`: Whether two selections are the same.


## Setting<T>

`sealed class Setting<T> : Observable`

One of the application's settings (see `Fuju.AppSettings`): a typed value kept across runs, tracked.

**Constructors**

None that is public or protected.

**Properties**

- `T DefaultValue { get; }`: The value when nothing is stored.
- `T Value { get; set; }`: The value; tracked. Setting it stores it at once.
- `string Key { get; }`: The name the value is stored under.

**Methods**

- `void Reset()`: Forgets the stored value: the setting goes back to `Setting`.


## ShapeOutline

`readonly struct ShapeOutline : IEquatable<ShapeOutline>`

The resolved geometry produced by an `Fuju.IShape` for a layout box: either an analytic rounded rectangle, an immutable `Fuju.VectorPath`, or contours written into a caller-supplied `Fuju.PathBuilder`.

**Properties**

- `CornerRadii CornerRadii { get; }`: For `ShapeOutlineKind.RoundedRect`, the physical corner radii.
- `Point Origin { get; }`: Where the path's origin `(0, 0)` maps in local logical coordinates.
- `Rect Bounds { get; }`: For `ShapeOutlineKind.RoundedRect`, the rectangle in local logical coordinates.
- `ShapeOutlineKind Kind { get; }`: What kind of geometry describes this outline.
- `VectorPath? Path { get; }`: For `ShapeOutlineKind.VectorPath`, the path.
- `float MirrorAxis { get; }`: The vertical line in path units about which x is mirrored, or `Single.NaN` when unmirrored.
- `float Scale { get; }`: Logical pixels per path unit.
- `static ShapeOutline Empty { get; }`: An empty outline that covers no area.

**Methods**

- `bool Equals(ShapeOutline other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static ShapeOutline FromBuilder(Point origin = default, float scale = 1f)`: An outline backed by the contours written into the `Fuju.PathBuilder` passed to `IShape.Outline`.
- `static ShapeOutline FromPath(VectorPath path, Point origin = default, float scale = 1f, float mirrorAxis = float.NaN)`: An outline backed by an immutable `Fuju.VectorPath`.
- `static ShapeOutline Rectangle(Rect bounds)`: A plain rectangular outline with sharp corners.
- `static ShapeOutline RoundedRect(Rect bounds, CornerRadii cornerRadii)`: An analytic rounded-rectangle outline.

**Operators**

- `static bool operator !=(ShapeOutline left, ShapeOutline right)`: Whether two shape outlines differ.
- `static bool operator ==(ShapeOutline left, ShapeOutline right)`: Whether two shape outlines are equal.


## ShapeOutlineKind

`enum ShapeOutlineKind : byte`

The kind of geometry held by a resolved `Fuju.ShapeOutline`.

**Fields**

- `Empty = 0`: An empty shape that covers no area.
- `PathBuilder = 3`: Contours written into the caller-supplied `Fuju.PathBuilder` passed to `IShape.Outline`.
- `RoundedRect = 1`: An axis-aligned rectangle with optional rounded corners, handled on the fast analytic path.
- `VectorPath = 2`: An immutable `Fuju.VectorPath` placed in local coordinates.


## Shapes

`static class Shapes`

Built-in `Fuju.IShape` implementations for rectangles, circles, capsules and vector paths.

**Properties**

- `static IShape Capsule { get; }`: A pill / stadium shape covering the bounding rectangle with fully rounded ends.
- `static IShape Circle { get; }`: The largest circle centred within the bounding rectangle.
- `static IShape Rectangle { get; }`: The full bounding rectangle with square corners.

**Methods**

- `static IShape Custom(Action<PathBuilder, Size, bool> build)`: A shape whose contours are built into a reused `Fuju.PathBuilder` for the box size and layout direction.
- `static IShape Custom(Action<PathBuilder, Size> build)`: A shape whose contours are built into a reused `Fuju.PathBuilder` for the box size.
- `static IShape FittedPath(VectorPath path)`: A `Fuju.VectorPath` whose `VectorPath.ViewBox` scales uniformly and centres inside the node, mirroring horizontally in right-to-left layout when `VectorPath.MirroredWhenRightToLeft` is set.
- `static IShape Path(VectorPath path, Point origin = default, float scale = 1f)`: A fixed `Fuju.VectorPath` placed in logical coordinates (`1` path unit = `1` logical pixel by default).
- `static IShape RoundedRect(CornerRadii radii)`: A rectangle with physical per-corner radii.
- `static IShape RoundedRect(RelativeCornerRadii radii)`: A rectangle with direction-relative corners that mirror in right-to-left layout.
- `static IShape RoundedRect(float radius)`: A rectangle with every corner rounded by `radius`.


## ShowNode

`sealed class ShowNode : Node`

Creates a subtree while a condition holds and destroys it when the condition stops holding. Created with `UI.Show`.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsShowing { get; }`: Whether the condition held at the last evaluation.

**Methods**

- `protected override void OnUnmount()`: (Inherited documentation.)


## Signal<T>

`sealed class Signal<T> : Observable`

A single tracked value as an object of its own, for the cases where one piece of state has to be passed around. State normally lives in properties of an `Fuju.Observable`.

**Constructors**

- `Signal(T initial)`: Creates a signal holding an initial value.

**Properties**

- `T Value { get; set; }`: The value. Reading it is tracked; writing a different value schedules its readers.

**Methods**

- `T Peek()`: Reads the value without recording a dependency.


## Size

`readonly struct Size : IEquatable<Size>`

A width and a height.

**Constructors**

- `Size(float Width, float Height)`: Creates a size.

**Properties**

- `float Height { get; init; }`: The height.
- `float Width { get; init; }`: The width.
- `static Size Zero { get; }`: The empty size.

**Methods**

- `bool Equals(Size other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Size left, Size right)`: Whether two sizes differ.
- `static bool operator ==(Size left, Size right)`: Whether two sizes are equal.


## SpacerNode

`sealed class SpacerNode : Node`

An empty node that takes a share of a row's or column's free space. Created with `UI.Spacer`.

**Constructors**

- `SpacerNode()`: Creates a spacer with a grow factor of one.


## SplitGripNode

`class SplitGripNode : Node`

The grip that resizes a pane; see `UI.SplitGrip`.

**Constructors**

None that is public or protected.

**Properties**

- `bool ResizesEnd { get; set; }`: Whether the size is that of the pane after the grip, which grows as the grip moves towards the start.
- `bool ShowsLine { get; set; }`: Whether the grip draws its line (`SplitPanelStyles.Line`): `false` for a grip over an edge that has a border of its own. Tracked.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override bool PerformSemanticAction(in SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## SplitPanelNode

`sealed class SplitPanelNode : Layout`

A split panel; see `UI.SplitPanel`.

**Constructors**

None that is public or protected.

**Fields**

- `const float KeyboardStep = 8f`: How far an arrow key moves the divider.

**Properties**

- `Node Divider { get; }`: The divider, for tests and styling.
- `float StartSize { get; }`: The start pane's size now, as laid out.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## SplitPanelStyles

`static class SplitPanelStyles`

The look of a split panel's divider and of a `UI.SplitGrip`.

**Fields**

- `static readonly ColorToken Line`: The divider's line: `DividerStrokeColorDefault`; WindowText in high contrast.

**Properties**

- `static Style Divider { get; }`: The grip area: transparent, with the focus visual for keyboard focus.


## StackLayout

`sealed class StackLayout : Layout`

A container that places its children on top of each other, later ones in front. Created with `UI.Stack`.

**Constructors**

- `StackLayout()`: Creates an empty stack.

**Properties**

- `Align ItemAlignment { get; set; }`: How children are placed, on both axes, unless they set their own alignment.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `void Add(Node child)`: Appends a child.


## StateAttribute

`sealed class StateAttribute : Attribute`

Makes a partial property a state property: the source generator supplies its implementation, `{ get => Get(ref field); set => Set(ref field, value); }`, the same body as a hand-written one.

**Constructors**

- `StateAttribute()`


## StateList<T>

`sealed class StateList<T> : Observable, IReadOnlyList<T>, IEnumerable<T>, IEnumerable, IReadOnlyCollection<T>`

A list that reports changes. Every read (count, indexer, enumeration) is tracked as one dependency.

**Constructors**

- `StateList()`: Creates an empty list.
- `StateList(IEnumerable<T> items)`: Creates a list holding a copy of a sequence.

**Properties**

- `T this[int index] { get; set; }`: Gets or replaces the item at an index.
- `int Count { get; }`: The number of items.

**Methods**

- `List<T>.Enumerator GetEnumerator()`: Returns an enumerator over the items. The read is tracked once, when this is called.
- `bool Contains(T item)`: Whether the list contains an item.
- `bool Remove(T item)`: Removes the first occurrence of an item.
- `int IndexOf(T item)`: The index of the first occurrence of an item, or -1.
- `void Add(T item)`: Adds an item at the end.
- `void AddRange(IEnumerable<T> items)`: Adds a sequence of items at the end.
- `void Clear()`: Removes every item.
- `void Insert(int index, T item)`: Inserts an item at an index.
- `void InsertRange(int index, IEnumerable<T> items)`: Inserts a sequence of items at an index.
- `void Move(int from, int to)`: Moves the item at one index to another.
- `void RemoveAt(int index)`: Removes the item at an index.
- `void RemoveRange(int index, int count)`: Removes a range of items starting at an index.
- `void ReplaceAll(IEnumerable<T> items)`: Replaces every item with a new sequence.
- `void Sort()`: Sorts the items using the default comparer.
- `void Sort(Comparison<T> comparison)`: Sorts the items using a comparison delegate.
- `void Sort(IComparer<T>? comparer)`: Sorts the items using a comparer.


## StorageItem

`abstract class StorageItem`

A file or folder the user gave the application: chosen in a `Fuju.FilePicker`, dropped on it, or kept from an earlier run (`StorageItem.Remember`). The application reads and writes it through the item, not through a path.

**Constructors**

- `protected StorageItem(string name, string? localPath)`: Creates an item.

**Properties**

- `string Name { get; }`: The file or folder name, which the user sees: the last part of its path where it has one.
- `string? LocalPath { get; }`: The item's path in the local file system, which `System.IO` can open; `null` where the system gives none (Android, the web). Always set on macOS, Windows and Linux.

**Methods**

- `override string ToString()`: The path where there is one, else the name.
- `static StorageItem FromPath(string path)`: An item for a path in the local file system: a `Fuju.FolderItem` when a folder exists there, otherwise a `Fuju.FileItem`.
- `static Task<StorageItem?> RestoreAsync(string token, CancellationToken cancellationToken = default)`: The item a token from `StorageItem.Remember` names.
- `virtual string? Remember()`: A token that `StorageItem.RestoreAsync` turns back into this item in a later run, for lists of recent files and the like; `null` where access cannot be kept. Store it as the application stores any text.


## Stretch

`enum Stretch : byte`

How an image fills its node's content box. The names and meanings are WinUI's `Stretch`.

**Fields**

- `Fill = 1`: Scaled to the box in each direction on its own, so the aspect ratio may change.
- `None = 0`: At its natural size, aligned in the box; what does not fit is cut off.
- `Uniform = 2`: Scaled, keeping its aspect ratio, to the largest size that fits; aligned in the space left.
- `UniformToFill = 3`: Scaled, keeping its aspect ratio, to the smallest size that covers the box; aligned, and cut off where it overflows.


## StretchDirection

`enum StretchDirection : byte`

Which way a `Fuju.ViewboxNode` may scale its child relative to its natural size.

**Fields**

- `Both = 2`: Scales both up and down to fit the space.
- `DownOnly = 1`: Scales only down to fit smaller space; never grows above natural size.
- `UpOnly = 0`: Scales only up to fill larger space; never shrinks below natural size.


## SystemMenuBar

`static class SystemMenuBar`

The application's menus in the system's menu bar: on macOS, the menu bar at the top of the screen.

**Properties**

- `static bool IsSupported { get; }`: Whether the system of the running application has a menu bar that `SystemMenuBar.Set` fills: `true` on macOS.

**Methods**

- `static void Set(Func<IEnumerable<MenuBarItem>> items)`: Sets the application's menus in the system's menu bar from a tracked function, replacing those set before: the bar is set again whenever state the function read changes, as the drawn `UI.MenuBar` follows it.
- `static void Set(params MenuBarItem[] items)`: Sets the application's menus in the system's menu bar, replacing those set before.


## SystemNotification

`sealed class SystemNotification`

A notification shown by the system: in Notification Centre on macOS, as a toast in the notification centre on Windows, by the desktop's notification service on Linux, in the notification centre on iOS and the notification shade on Android. It has a title, a text, a picture, buttons, and an action that runs when the user activates it.

**Constructors**

None that is public or protected.

**Properties**

- `Action<string>? NotShown { get; }`: What runs when the notification is not shown, with the reason; `null` for nothing. See the remarks of `Fuju.SystemNotification` for when each system refuses.
- `Action? Activated { get; }`: What runs when the user activates the notification; `null` for nothing.
- `NotificationContent Content { get; }`: What the notification shows and does.
- `bool IsWithdrawn { get; }`: Whether `SystemNotification.Withdraw` has been called.
- `static bool IsSupported { get; }`: Whether the system can show the running application's notifications: on macOS when it runs from an application bundle, on Windows, iOS and Android always, on Linux when the session bus has a notification service.
- `static bool SupportsImages { get; }`: Whether the system shows a notification's picture (`NotificationContent.Image`): on Windows, macOS, iOS and Android always, on Linux when the notification service says so. A notification with a picture is shown without it elsewhere.
- `static int MaximumButtons { get; }`: How many of a notification's buttons (`NotificationContent.Buttons`) the system takes: five on Windows, ten on macOS and iOS, three on Android, and three on Linux where the notification service has buttons. Zero where a notification has none. The first ones are shown and the rest left out.
- `string Title { get; }`: The title.
- `string? Body { get; }`: The text below the title, or `null`.

**Methods**

- `static SystemNotification Show(NotificationContent content)`: Asks the system to show a notification, with a picture and buttons where the system has them.
- `static SystemNotification Show(string title, string? body = null, Action? activated = null, Action<string>? notShown = null)`: Asks the system to show a notification.
- `void Withdraw()`: Removes the notification from the screen and from the system's list of notifications, if it is still there. `SystemNotification.Activated` does not run afterwards.


## SystemPermission

`sealed class SystemPermission : Observable`

A permission the user gives the application to reach something of theirs through the system: a camera, a microphone, the location, a sensor. The feature that uses the thing (a component, or the application) creates one per kind, with its own `Fuju.PermissionSource` for the systems whose frameworks ask, and keeps it for the application's run; Fuju provides the model and the channels only the framework has. Code reads `SystemPermission.Status` (tracked) before it uses what the permission covers. `SystemPermission.Notifications` is Fuju's own, for its `Fuju.SystemNotification`.

**Constructors**

- `SystemPermission(string name, PermissionSource? source = null)`: Creates a permission.

**Properties**

- `IReadOnlyList<string> AndroidPermissions { get; init; }`: The Android runtime permissions it is, asked together (`android.permission.CAMERA`; for a location, `ACCESS_FINE_LOCATION` and `ACCESS_COARSE_LOCATION`). It is granted when the system grants any of them: the user may give an approximate location only. Each must also be in the application's manifest. Empty where Android has none for it.
- `PermissionSource? Source { get; }`: The component's code for the permission on the system it runs on, or `null`.
- `PermissionStatus Status { get; }`: Where the permission stands now. Tracked; read on the UI thread. The first read asks the system, and the status follows the system from then on (see the remarks of `Fuju.SystemPermission`).
- `bool CanOpenSettings { get; }`: Whether `SystemPermission.OpenSettingsAsync` can show the system's settings for the permission: on Android, iOS and Windows (for a `SystemPermission.WindowsCapability`) the platform's page, elsewhere the `PermissionSource.SettingsUri` of the source, where it has one.
- `bool IsGranted { get; }`: Whether the user has given the permission (`SystemPermission.Status` is `PermissionStatus.Granted`). Tracked.
- `static SystemPermission Notifications { get; }`: The permission to show the user notifications (`Fuju.SystemNotification`), answered by the system the application runs on: the notification centre's authorisation on macOS and iOS, the runtime permission `android.permission.POST_NOTIFICATIONS` on Android (before Android 13, whether notifications are on), and the notification setting of Windows for the application (which asks nothing). The web reads the browser's status by name. A Linux desktop asks nothing. Named `"notifications"`.
- `string Name { get; }`: The permission's name, the same on every system.
- `string? WebPermission { get; init; }`: The name the web's Permissions API knows it by (`"camera"`, `"microphone"`, `"geolocation"`), or `null`. A browser that does not know the name reports `PermissionStatus.NotDetermined`.
- `string? WindowsCapability { get; init; }`: The Windows capability whose privacy setting covers it (`"webcam"`, `"microphone"`, `"location"`), or `null`: Windows then asks nothing.

**Methods**

- `Task<PermissionStatus> RequestAsync()`: Asks the user for the permission where the system asks, and completes, on the UI thread, with the status after the answer; `SystemPermission.Status` has it by then. Where the status is not `PermissionStatus.NotDetermined` the system may answer at once without asking. A request while another is open returns the open one.
- `Task<bool> OpenSettingsAsync()`: Shows the system's settings where the user changes the permission (see `SystemPermission.CanOpenSettings`); whether the system showed them. The status is read again when the application becomes active.
- `void Refresh()`: Asks the system for the status again, and updates `SystemPermission.Status`. For a component whose source learns of a change by itself (a system notice, a failed use), and for platforms. Call on the UI thread.


## TableViewColumn<T>

`sealed class TableViewColumn<T> : IItemEntry`

A column of a table; see `UI.TableViewColumn`.

**Constructors**

None that is public or protected.

**Fields**

- `const float DefaultMinimumWidth = 20f`: The smallest width a column gets by resizing or as a share, unless its track says otherwise: WinUI's `TableViewColumn.MinWidth` default (`TableView.idl`).

**Properties**

- `Action<Node>? ConfigureContainer { get; set; }`: (Inherited documentation.)
- `Align CellAlignment { get; }`: How the cells' content is placed across the column. `Align.Start` by default.
- `ContentSlot HeaderContent { get; }`: What the header shows.
- `GridTrack Width { get; }`: The declared width.
- `bool IsResizable { get; }`: Whether the header's end edge can be dragged to resize the column. True by default.
- `bool IsSortable { get; }`: Whether a click on the header asks for a sort by this column.
- `bool IsVisible { get; }`: Whether the table shows the column; tracked. See `TableViewColumn`.
- `string Header { get; }`: The header's text, or the name given with other content; empty for content without a name. Tracked.
- `string? Id { get; }`: What identifies the column while the table's columns change, and what a sort names it by, or `null`: the column object itself then is its identity. See `TableViewColumn`.

**Methods**

- `TableViewColumn<T> AlignCells(Align alignment)`: Places the cells' content across the column: `Align.End` for numbers, say.
- `TableViewColumn<T> CellContainer(Action<T, Node> configure)`: Changes the node of each of the column's cells, with any modifier, given the row's item: `.CellContainer((o, cell) => cell.ToolTip(o.Notes))`. The node is the whole cell, the space around its content included. Called again, it adds to what was said before.
- `TableViewColumn<T> Resizable(bool resizable)`: Lets the user resize the column, or not.
- `TableViewColumn<T> SortBy(Comparison<T> comparison)`: Makes the column sortable by a comparison of two rows; see `TableViewColumn`.
- `TableViewColumn<T> SortBy<TValue>(Func<T, TValue> key, IComparer<TValue>? comparer = null)`: Makes the column sortable by a key read from each row, compared with the key type's default comparer. The table uses it when it sorts rows itself (`.SortRows()`); otherwise a click only reports the requested sort.
- `TableViewColumn<T> Sortable(bool sortable = true)`: Makes the header clickable for sorting without a key: the table reports the requested sort and the application orders the rows it supplies (from a database query, say).
- `TableViewColumn<T> Visible(Func<bool> visible)`: Shows the column while a tracked condition holds; see `TableViewColumn`.
- `TableViewColumn<T> Visible(bool visible)`: Shows or hides the column. A hidden column keeps its width and its sort (WinUI's `TableViewColumn.Visibility`).
- `TableViewColumn<T> WithId(string id)`: Gives the column an id, unique among the table's columns. The table keeps a column's width, sort and place of the current cell by it, so they survive columns that are made anew each time the function that returns them runs, and the application saves its column layout under it. Without one, the column object is its own identity.


## TableViewColumnHeaderSemantics

`sealed class TableViewColumnHeaderSemantics : ISemanticBehaviour`

What a table's header cell is: a column header (UI Automation HeaderItem, ARIA `columnheader`) with Invoke when the column sorts, and its sort state (`aria-sort`).

**Constructors**

None that is public or protected.

**Properties**

- `bool IsSortable { get; }`: Whether a click sorts by the column (Invoke is available).
- `bool? SortsDescending { get; }`: Whether the column sorts the rows and in which direction: `null` when it does not; tracked.
- `int Column { get; }`: The column's index among those shown.
- `string Name { get; }`: The header's text: the column header's name.

**Methods**

- `void Invoke()`: Sorts by the column, as a click does (Invoke).


## TableViewColumnMenuEventArgs

`sealed class TableViewColumnMenuEventArgs`

What a request for a column's menu carries; see `.OnColumnMenu(…)`.

**Constructors**

None that is public or protected.

**Properties**

- `Node Header { get; }`: The column's header cell, to anchor a menu or flyout to.
- `bool ByKeyboard { get; }`: Whether the menu key or `Shift`+`F10` asked for it; `false` for a secondary click or a long press on the header.
- `int Column { get; }`: The column's index.


## TableViewColumnReorderedEventArgs

`sealed class TableViewColumnReorderedEventArgs`

What a table reports when the user has moved a column (WinUI's `TableViewColumnReorderedEventArgs`); see `.ReorderColumns(…)`.

**Constructors**

None that is public or protected.

**Properties**

- `int NewIndex { get; }`: Its index after the move: where to insert the column once it has been removed from `TableViewColumnReorderedEventArgs.OldIndex`.
- `int OldIndex { get; }`: The column's index among all the columns, the hidden ones included, before the move.
- `string? ColumnId { get; }`: The moved column's id, if it has one.


## TableViewColumnResizedEventArgs

`sealed class TableViewColumnResizedEventArgs`

What a table reports when the user has given a column another width; see `.OnColumnResized(…)`.

**Constructors**

None that is public or protected.

**Properties**

- `float Width { get; }`: Its new width, in logical pixels.
- `int Column { get; }`: The column's index among the table's columns.
- `string? ColumnId { get; }`: The column's id, if it has one.


## TableViewDensity

`enum TableViewDensity`

How closely a table's header and rows are set (WinUI's `TableViewDensity`).

**Fields**

- `Comfortable = 2`: 40 px rows and header.
- `Compact = 1`: 24 px rows and header.
- `Standard = 0`: 32 px rows and header.


## TableViewGridLines

`enum TableViewGridLines`

Which lines a `UI.TableView` draws between its cells (WinUI's `TableViewGridLinesVisibility`).

**Fields**

- `All = 0`: Lines under the rows and between the columns.
- `Horizontal = 1`: Lines under the rows only.
- `None = 3`: No lines.
- `Vertical = 2`: Lines between the columns only.


## TableViewGroupToggledEventArgs

`sealed class TableViewGroupToggledEventArgs`

What a table reports when a group has been expanded or collapsed; see `.OnGroupToggled(…)`.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsExpanded { get; }`: Whether the group's rows show now.
- `object Group { get; }`: What the group's rows have in common: the value the `.GroupBy(…)` function returned for them.


## TableViewNode

`abstract class TableViewNode : Node`

The non-generic part of a table, for its internal parts and for accessibility.

**Constructors**

None that is public or protected.

**Fields**

- `const float CellPadding = 12f`: The padding at each side of a cell and a header cell: WinUI's `TableViewCellPaddingMedium` and `TableViewHeaderCellPaddingMedium` (12 at the sides).
- `const float DefaultRowHeight = 32f`: The rows' height unless `.RowHeight(…)` changes it: WinUI's `TableViewRowMinHeightMedium`, the standard density.
- `const float HeaderHeight = 32f`: The header row's height: WinUI's `TableViewHeaderCellPaddingMedium` (12,6,12,6) around a 20 px line of the 14 px `TableViewHeaderFontSize` (`TableView_themeresources.xaml`).
- `const float OuterBorder = 1f`: The table's outer border: WinUI's `TableView``BorderThickness` 1.
- `const float ResizeLargeStepFactor = 4f`: What `Shift` multiplies `TableViewNode.ResizeStep` by: WinUI's `ResizeGripper``c_largeIncrementMultiplier`.
- `const float ResizeStep = 8f`: How far an `Alt`+arrow resizes the current column: WinUI's `ResizeGripper``c_defaultKeyboardIncrement`.

**Properties**

- `abstract int ColumnCount { get; }`: The number of columns, the hidden ones included; tracked. A column's index is its place among them.

**Methods**

- `float ColumnWidth(int column)`: A column's current width, as laid out; 0 while it is hidden. Tracked.
- `float ColumnWidthOverride(int column)`: The width the user or `TableViewNode.SetColumnWidth` gave a column, or `Single.NaN` while it has its declared one: what an application saves to restore the layout later. Tracked.
- `void FitColumn(int column)`: Gives a column the width of the widest cell in view and its header, as double-clicking its header's edge does.
- `void ResetColumnWidths()`: Gives every column back its declared width.
- `void SetColumnWidth(int column, float width)`: Gives a column a width, as dragging its header's edge does, kept within the column's smallest and largest; `Single.NaN` gives it back its declared width. It does not call `.OnColumnResized(…)`.


## TableViewNode<T, TKey>

`sealed class TableViewNode<T, TKey> : TableViewNode where TKey : notnull`

A table; see `UI.TableView`.

**Constructors**

None that is public or protected.

**Properties**

- `(bool HasRow, TKey Key, int Column) CurrentCell { get; }`: The current row's key and whether there is one (not while the keyboard is on a group's header), and the current cell's column; tracked.
- `IReadOnlySet<TKey> SelectedKeys { get; }`: The selected rows' keys; tracked.
- `ItemNavigator<TKey> Navigator { get; }`: The selection and the current row, as a list of the application's own rows has them.
- `ListNode<T, TKey> Rows { get; }`: The list of rows inside the table: its scroll position, visible range and materialised rows.
- `ReadOnlySpan<TableViewColumn<T>> Columns { get; }`: The columns, the hidden ones included; tracked.
- `SelectionMode SelectionKind { get; set; }`: How many rows can be selected.
- `TableViewDensity Density { get; set; }`: The heights of the header and the rows; `TableViewNode`, once set, decides the rows' instead.
- `TableViewGridLines GridLineKind { get; set; }`: Which grid lines show between the cells. `TableViewGridLines.All` by default.
- `TableViewSort CurrentSort { get; }`: The sort the table shows (and applies, with `.SortRows()`); tracked.
- `bool ShowsHeader { get; set; }`: Whether the header row shows. True by default.
- `bool SortsRows { get; }`: Whether the table orders the rows itself by the columns' sort keys.
- `float RowExtent { get; set; }`: The rows' height, or `Single.NaN` for rows as high as their content (measured, a slower path).
- `int FrozenColumnCount { get; set; }`: How many leading columns, the hidden ones among them included, stay in place while the others scroll across.
- `override int ColumnCount { get; }`: (Inherited documentation.)

**Methods**

- `bool IsGroupExpanded(object group)`: Whether a group's rows show; tracked.
- `int GroupCount(object group)`: How many rows a group has, shown or not; 0 for one that is not there. Tracked.
- `int IndexOfColumn(string id)`: The index of the column with an id, or -1; tracked.
- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: The table's border (`TableViewPresenter.PaintFrame`).
- `void CollapseAllGroups()`: Hides the rows of every group, also of those yet to come.
- `void CollapseGroup(object group)`: Hides a group's rows, leaving its header. They stay selected.
- `void ExpandAllGroups()`: Shows the rows of every group, also of those yet to come.
- `void ExpandGroup(object group)`: Shows a group's rows.
- `void MoveColumn(int column, int newIndex)`: Moves a column, for a table whose columns were given directly: with a function of columns, change what it reads instead. The sort, the widths and the current cell stay with their columns.
- `void MoveCurrent(TKey key, int column = 0)`: Makes a row current, as a click does without selecting, and scrolls it into view.


## TableViewPresenter

`class TableViewPresenter`

How a table looks: its frame, rows, grid lines, current cell and header. The table keeps what they do: layout, virtualization, selection, sorting, the keyboard and accessibility.

**Constructors**

- `TableViewPresenter()`

**Properties**

- `virtual Motion SelectionMotion { get; }`: How a row's selection appears.
- `virtual Style GroupHeader { get; }`: The style of the header of a group of rows.

**Methods**

- `virtual Style Header(bool sortable)`: The style of a header cell.
- `virtual Style Row(bool selected)`: The style of a row, whose foreground its cells inherit.
- `virtual void PaintColumnLine(PaintContext context, Theme theme, Rect line)`: Paints the line between a cell and the next.
- `virtual void PaintCurrentCell(PaintContext context, Theme theme, Size size)`: Paints the mark of the cell or header the keyboard is on.
- `virtual void PaintFrame(PaintContext context, Theme theme, Size size)`: Paints the table's frame, behind its parts, which leave it 1 px at each edge.
- `virtual void PaintGroupHeader(PaintContext context, Theme theme, Size size)`: Paints what is behind a group's header, over its style's background: the line under it.
- `virtual void PaintHeader(PaintContext context, Theme theme, Size size)`: Paints what is behind the header's cells, which leave free the 1 px at the bottom that the line under the header takes.
- `virtual void PaintResizeLine(PaintContext context, Theme theme, Rect line)`: Paints the line at a column's end edge while the user resizes it.
- `virtual void PaintRow(PaintContext context, Theme theme, in TableViewRowPaint row)`: Paints what is behind a row's cells: its fill, its selection and the line under it.


## TableViewRowPaint

`readonly struct TableViewRowPaint`

What a `Fuju.TableViewPresenter` draws a row from.

**Properties**

- `ColorToken? AlternateFill { get; init; }`: What an alternate row is filled with, or `null`.
- `Size Size { get; init; }`: The row's size, the line under it included.
- `bool HasGridLine { get; init; }`: Whether the line under the row shows.
- `bool IsEnabled { get; init; }`: Whether the row is enabled.
- `bool IsHovered { get; init; }`: Whether the pointer is over the row.
- `bool IsPressed { get; init; }`: Whether the row is pressed.
- `bool IsSelected { get; init; }`: Whether the row is selected.
- `float SelectionProgress { get; init; }`: How far the selection has appeared, from 0 to 1.


## TableViewRowSemantics

`sealed class TableViewRowSemantics : ISemanticBehaviour`

What a table row is: a data item (UI Automation DataItem, ARIA `row`) at an index of the whole source (`aria-rowindex`, counted from 1 by ARIA, from 0 here, where the header row is 0), selected or not when the table selects; each of its cells carries the same selected state.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsSelected { get; }`: Whether the row is selected (SelectionItem.IsSelected, `aria-selected`).
- `int Index { get; }`: The row's index in the whole source; -1 once it has left.

**Methods**

- `void Select()`: Selects the row alone, as a click does (SelectionItem.Select).


## TableViewSemantics

`sealed class TableViewSemantics : ISemanticBehaviour`

What a table is, for accessibility and tests, kept in its interaction data (`Interaction.Semantics`): UI Automation's DataGrid control type with the Grid, Table and Selection patterns (ARIA's `grid`).

**Constructors**

None that is public or protected.

**Properties**

- `(int First, int Last) VisibleRows { get; }`: The first and last row indices on screen, for a screen reader's position and for scrolling into view.
- `SelectionMode SelectionMode { get; }`: The selection mode: whether several rows can be selected (Selection.CanSelectMultiple, `aria-multiselectable`).
- `int ColumnCount { get; }`: The number of columns shown (Grid.ColumnCount, `aria-colcount`).
- `int RowCount { get; }`: The number of rows in the whole source, not only those created (Grid.RowCount, `aria-rowcount`).

**Methods**

- `string ColumnHeader(int column)`: The header text of a column, counted among those shown, the name of its column header (Table.GetColumnHeaders).


## TableViewSort

`sealed class TableViewSort : IEquatable<TableViewSort>`

A table's sort order: the columns it sorts by, the first deciding first. Immutable: clicking a header produces a new one (`TableViewSort.Toggle`), which the table reports through its sort binding.

**Constructors**

None that is public or protected.

**Properties**

- `TableViewSortColumn this[int index] { get; }`: The sort column at a position, the first deciding first.
- `int Count { get; }`: How many columns it sorts by.
- `static TableViewSort None { get; }`: No sort: the rows in the source's order.

**Methods**

- `TableViewSort ThenBy(int column, bool descending = false)`: This sort with another column after the existing ones, deciding where they tie.
- `TableViewSort ThenBy(string columnId, bool descending = false)`: This sort with the column with an id after the existing ones, deciding where they tie.
- `TableViewSort Toggle(int column, bool add)`: What a click on a column's header makes of this sort: the column cycles ascending, descending, unsorted. Without `add` the column becomes the only one (starting ascending unless it was the only one already); with it (`Shift` held) the column is added at the end, or cycles where it is, and the others stay.
- `TableViewSort Toggle(string columnId, bool add)`: What a click on the header of the column with an id makes of this sort; see `TableViewSort.Toggle`.
- `bool Equals(TableViewSort? other)`: (Inherited documentation.)
- `int IndexOf(int column)`: Where the column with an index is in the sort, or -1 if it is not sorted by (or is named by its id).
- `int IndexOf(string columnId)`: Where the column with an id is in the sort, or -1 if it is not sorted by.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static TableViewSort By(int column, bool descending = false)`: A sort by one column.
- `static TableViewSort By(string columnId, bool descending = false)`: A sort by the column with an id.


## TableViewSortColumn

`readonly struct TableViewSortColumn : IEquatable<TableViewSortColumn>`

One column of a table's sort: which column, and in which direction. A column that has an id (`TableViewColumn`) is named by it, so the sort keeps meaning the same column when the columns change; any other is named by its index among `TableViewNode`.

**Constructors**

- `TableViewSortColumn(int column, bool descending)`: Creates a sort column named by its index.
- `TableViewSortColumn(string columnId, bool descending)`: Creates a sort column named by its id.

**Properties**

- `bool Descending { get; }`: Whether it sorts from the largest value down; ascending otherwise.
- `int Column { get; }`: The column's index among the table's columns, or -1 when the sort names it by `TableViewSortColumn.ColumnId`.
- `string? ColumnId { get; }`: The column's id, or `null` when the sort names it by `TableViewSortColumn.Column`.

**Methods**

- `bool Equals(TableViewSortColumn other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TableViewSortColumn left, TableViewSortColumn right)`: Whether two sort columns differ.
- `static bool operator ==(TableViewSortColumn left, TableViewSortColumn right)`: Whether two sort columns are equal.


## TextAlignment

`enum TextAlignment : byte`

How lines are placed across the width of their text: see `.TextAlign(...)`.

**Fields**

- `Center = 1`: Centred.
- `End = 2`: At the end edge of the node: the right in a left-to-right layout.
- `Justify = 3`: Justified: every wrapped line is stretched from the start edge to the end edge, except a paragraph's last line (the one a hard line break or the end of the text ends) and a line cut short with an ellipsis, which are placed at the start. Applies to text that wraps (`.Wrap()`); unwrapped text has only last lines.
- `Start = 0`: At the start edge of the node: the left in a left-to-right layout.


## TextChange

`readonly struct TextChange`

One change of a `Fuju.TextDocument`: the characters from `TextChange.Start`, `TextChange.RemovedLength` of them, were replaced by `TextChange.InsertedLength` new ones; in lines, the `TextChange.RemovedLines` lines from `TextChange.FirstLine` are now `TextChange.InsertedLines` lines.

**Constructors**

- `TextChange(int start, int removedLength, int insertedLength, int firstLine, int removedLines, int insertedLines)`: Creates a change report.

**Properties**

- `int FirstLine { get; }`: The first line touched.
- `int InsertedLength { get; }`: How many code units took their place.
- `int InsertedLines { get; }`: How many lines are there now in their place (at least one).
- `int RemovedLength { get; }`: How many code units were removed.
- `int RemovedLines { get; }`: How many lines, from `TextChange.FirstLine`, the change replaced (at least one).
- `int Start { get; }`: Where the change starts, in UTF-16 code units.


## TextDecorations

`[Flags] enum TextDecorations : byte`

Lines drawn with text: see `TextSpan.Underline` and `TextSpan.Strikethrough`.

**Fields**

- `None = 0`: None.
- `Strikethrough = 2`: A line through the text, at the font's strikethrough position.
- `Underline = 1`: A line under the text, at the font's underline position.


## TextDirection

`enum TextDirection : byte`

How the base direction of each paragraph of a text is chosen: see `.TextDirection(...)`.

**Fields**

- `Auto = 0`: From the paragraph's first strong character (UAX #9 rules P2 and P3); a paragraph without one takes the node's layout direction. The default.
- `Inherit = 1`: The node's layout direction, whatever the text.
- `LeftToRight = 2`: Left to right.
- `RightToLeft = 3`: Right to left.


## TextDocument

`sealed class TextDocument : Observable`

A plain-text document that text areas edit in place, for documents too large to rebuild as a string on every keystroke: `TextArea(document)`. It is tracked state, like a `Fuju.StateList`: a computation that reads it (`TextDocument.Text`, `TextDocument.Length`, `TextDocument.LineCount`, `TextDocument.GetText`...) runs again after every change; and it reports each change precisely through `TextDocument.TextChanged`, with the range and the lines replaced.

**Constructors**

- `TextDocument(string text = "")`: Creates a document holding a text.

**Properties**

- `bool CanRedo { get; }`: Whether there is an undone edit to redo.
- `bool CanUndo { get; }`: Whether there is an edit to undo.
- `int Length { get; }`: The length of the text, in UTF-16 code units.
- `int LineCount { get; }`: The number of lines: one more than the line breaks.
- `int Version { get; }`: A number that increases with every change, for a computation that only needs to know that something changed.
- `string Text { get; set; }`: The whole text, with `\n` between lines. Reading it builds the string once after each change (for a large document that is the cost the string binding pays on every keystroke; prefer `TextDocument.GetText` or `TextDocument.GetLine`). Setting it replaces the content, clears the undo history and puts each text area's caret at the end.

**Events**

- `event Action<TextChange>? TextChanged`: Reported after every change, whoever made it (the user in a text area, an undo, or code), once the document and every text area showing it are up to date. The argument says which range and which lines were replaced.

**Methods**

- `ReadOnlySpan<char> GetLineSpan(int line)`: The characters of one line, without its line break, with no string built: valid only until the next change.
- `bool Redo()`: Redoes the last undone edit.
- `bool Undo()`: Undoes the last edit, made anywhere.
- `int GetLineOf(int index)`: The line holding an offset; an offset at a line break belongs to the line it ends.
- `int GetLineStart(int line)`: Where a line starts, as an offset into the text.
- `string GetLine(int line)`: The text of one line, without its line break.
- `string GetText(int start, int end)`: The text of a range.
- `void ClearUndoHistory()`: Forgets every edit, so that none can be undone.
- `void Insert(int index, string text)`: Inserts text at an offset from code, as `TextDocument.Replace` does.
- `void Replace(int start, int end, string text)`: Replaces a range with text from code: one step of the undo history. Carets and selections in text areas showing the document move with the text. A text area's length limit and single-line rule do not apply to code.


## TextEditMenu

`sealed class TextEditMenu`

The commands a text offers, before they are shown: a text box's edit menu or edit bar, or a selection area's. What the function given to `.EditMenu(...)` receives, to add entries of its own or leave some out.

**Constructors**

None that is public or protected.

**Properties**

- `MenuEntry? Copy { get; }`: Copy.
- `MenuEntry? Cut { get; }`: Cut, or `null` where it is not offered (a selection area).
- `MenuEntry? Paste { get; }`: Paste, or `null` where it is not offered: a selection area, or a clipboard known to hold no text.
- `MenuEntry? SelectAll { get; }`: Select All.
- `MenuEntry? Undo { get; }`: Undo, or `null` where it is not offered (the edit bar, a selection area).
- `MenuEntry[] Items { get; }`: The standard entries, in order.
- `bool IsEditBar { get; }`: Whether the entries are for the edit bar, a finger's commands in a row above the selection, rather than for the menu a secondary click or the menu key opens. The bar shows the entries that are enabled, by their texts only: it has no place for a separator, a header or a submenu, and leaves them out.


## TextEditorNode

`sealed class TextEditorNode : Node, ITextInputTarget`

The editor behind `UI.TextField`, `UI.TextArea` and `UI.PasswordBox`. It takes focus, typed text and input-method compositions, draws its text, selection, composition and a blinking caret, scrolls to keep the caret in view, and handles the platform's editing keys, the pointer and the clipboard.

**Constructors**

None that is public or protected.

**Properties**

- `(int Anchor, int Caret) Selection { get; }`: The selection: where it started and where the caret is, in UTF-16 code units.
- `PasswordMasking PasswordMasking { get; set; }`: How a password box masks what is typed: every character at once (`PasswordMasking.All`, the default), the last character typed shown for a moment, or as the system does. Does nothing to another field.
- `Rect CaretBoundsInWindow { get; }`: The caret after layout, in logical pixels of the window's content. Reading it is tracked, so a popup's `PopupOptions.AnchorRect` can follow the caret as the editor or its ancestors scroll.
- `ScrollBar? VerticalBar { get; }`: The text area's vertical scroll bar; none for a single-line field.
- `TextAlignment TextAlignment { get; set; }`: How lines are placed across the field: at its start (the default), centred, or at its end, start and end being those of the field's layout direction. The caret, the selection, where a click lands, the input method's candidates and the placeholder follow the text. A line wider than the field scrolls as it does at the start. `TextAlignment.Justify` places lines as `TextAlignment.Start` does. A native text field is given the alignment and places the text itself.
- `TextInputPurpose InputPurpose { get; set; }`: The keyboard and input method hint. A single-line text field accepts text, numbers, phone numbers, email, URLs and search queries. This does not validate or filter the text. A password box and a text area keep their respective purposes.
- `TextInputTransformation? InputTransformation { get; set; }`: What filters or rewrites the user's edits before they change the text (`Fuju.TextInputTransformation`); `null`, the default, for none.
- `TextOutputTransformation? OutputTransformation { get; set; }`: What changes how a single-line field shows its text without changing it (`Fuju.TextOutputTransformation`); `null`, the default, for none.
- `Validation ValidationStatus { get; set; }`: The box's validation, shown below it; `Validation.None` for none.
- `bool CanCopy { get; }`: Whether `TextEditorNode.Copy` has something to copy: a selection, in a box that holds no password. Tracked.
- `bool CanCut { get; }`: Whether `TextEditorNode.Cut` has something to cut: a selection, in a box that is not read-only and holds no password. Tracked, as its siblings are, so a toolbar's button follows it: `.Enabled(() => box.CanCut)`.
- `bool CanPaste { get; }`: Whether `TextEditorNode.Paste` may have something to paste: the box is not read-only and the clipboard does not say that it has no text (a system that cannot tell without reading it does not say so). Reading it never reads the clipboard's content. The box's state is tracked; the clipboard's is not, so read it when a menu opens.
- `bool CanRedo { get; }`: Whether `TextEditorNode.Redo` has an edit to make again. Tracked.
- `bool CanUndo { get; }`: Whether `TextEditorNode.Undo` has an edit to take back. Tracked.
- `bool IsComposing { get; }`: Whether an input method is composing text in the field: keys then belong to the input method.
- `bool IsMultiline { get; }`: Whether the field takes several lines.
- `bool IsPassword { get; }`: Whether the field masks its text.
- `bool IsPasswordRevealed { get; set; }`: Whether a password box shows its whole text instead of masking it. The reveal button sets it while it is held; a design with a reveal toggle of its own sets and clears it. Setting it on another field does nothing.
- `bool IsReadOnly { get; set; }`: Whether the text can be selected and copied but not changed.
- `bool ShowsInnerButton { get; set; }`: Whether the field shows its built-in button: the clear button of a text field, the reveal button of a password box. On by default; a text area has none.
- `bool WrapsLines { get; set; }`: Whether lines wrap at the field's width; only a multi-line field wraps. On by default for one.
- `float PlaceholderOpacity { get; set; }`: How opaque the placeholder is, from 0 to 1 (the default): a design fades it in as a floating label makes room for it. Repaints only.
- `int EndButtonCount { get; }`: The number of buttons added at the field's end with `.EndButton(...)`.
- `int LengthLimit { get; set; }`: The most UTF-16 code units the text may hold; zero, the default, for no limit.
- `protected override Rect FrameBounds { get; }`: (Inherited documentation.)
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `protected override SemanticText? SemanticText { get; }`: (Inherited documentation.)
- `string DescriptionText { get; set; }`: The text shown below the field, which also describes it for assistive technology; empty for none. Where `.HelpText(...)` was given content that is not a text, the name given with it; setting this puts a text in its place.
- `string HeaderText { get; set; }`: The text shown above the field, which also names it for assistive technology; empty for none. Where `.Header(...)` was given content that is not a text, the name given with it; setting this puts a text in its place.
- `string PlaceholderText { get; set; }`: Text shown while the field is empty.
- `string Text { get; set; }`: The text, with `\n` between lines. Setting it from code replaces the text, clears the undo history and puts the caret at the end, without calling the binding's change handler; a single-line field drops the line breaks of text set this way. In an `Fuju.InlineDocument` each token reads as U+FFFC. Use `InlineDocument.ToPlainText` to expand the tokens.

**Methods**

- `Node EndButtonAt(int index)`: The button added at the field's end with `.EndButton(...)` at an index, from the first added.
- `bool Copy()`: Copies the selection to the clipboard.
- `bool Cut()`: Cuts the selection to the clipboard, as the user's own command does: the change handler hears of the edit and it can be undone.
- `bool Paste()`: Pastes the clipboard's text over the selection or at the caret, as the user's own command does. Where the system hands the text over later (a browser), it is inserted then.
- `bool Redo()`: Makes the last edit taken back again.
- `bool TryReplace(int start, int end, InlineFragment fragment)`: Replaces a range in an inline editor in one undo step. The caret goes just after the insertion.
- `bool TryReplaceToken(int start, int end, InlineToken token)`: Replaces a range in an inline editor with one token. For example, replace a typed mention with the person the user chose. Undo restores the typed text and the original selection.
- `bool Undo()`: Takes back the last edit, with the selection it had.
- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override TextLine GetFirstLine()`: The text's first line where it is when the text is not scrolled (below the header, centred in a single-line field), so that a label and a button beside a field align with its text, the placeholder's or the typed one's alike.
- `protected override TextLine GetLastLine()`: The text's last line; none where the text is taller than its view, since it then moves as it scrolls.
- `protected override bool PerformSemanticAction(in SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnInheritedTextChanged()`: An inherited font, size, line height, text style or theme metric changed: lay out and paint every chunk again.
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)
- `void ClearCaretColor()`: Draws the caret in the text's colour again, the default.
- `void InvalidateOutput()`: Runs the `TextEditorNode.OutputTransformation` again: for one whose result depends on state other than the text (a date pattern that follows the language), when that state changes.
- `void Select(int anchor, int caret)`: Selects a range; the caret goes to `caret`.
- `void SelectAll()`: Selects all the text.
- `void SetCaretColor(Color color)`: Draws the caret in a colour of its own, instead of the text's.
- `void SetCaretColor(ColorToken token)`: Draws the caret in a theme colour, resolved in the theme the field paints with.


## TextEffect

`abstract class TextEffect`

How each grapheme cluster of a range revealed with `TextNode.Reveal` looks, as a function of the time since the reveal: its opacity, translation, scale and colour. Built-in effects are in `Fuju.TextEffects`.

**Constructors**

- `protected TextEffect()`: Creates an effect.

**Properties**

- `virtual bool UsesLines { get; }`: Whether the effect reads the clusters' lines: `TextEffectContext.LineIndex` and `TextEffectCounts.Lines` are zero unless it does. Read once, when a range is revealed.
- `virtual bool UsesWords { get; }`: Whether the effect reads the clusters' words: `TextEffectContext.WordIndex` and `TextEffectCounts.Words` are zero unless it does. Read once, when a range is revealed.

**Methods**

- `abstract TimeSpan GetDuration(in TextEffectCounts counts)`: How long after the reveal every cluster of a range has reached its final look: opacity 1, no translation, scale 1 and its own colour. The range is dropped then. Asked again when the counts change: after an edit inside the range, and, for an effect that `TextEffect.UsesLines`, when the text is laid out again.
- `abstract void Apply(in TextEffectContext context, ref TextEffectState state)`: The look of one cluster at a moment of its range's effect.


## TextEffectContext

`readonly struct TextEffectContext : IEquatable<TextEffectContext>`

What a `Fuju.TextEffect` knows of one grapheme cluster at one moment.

**Constructors**

- `TextEffectContext(TimeSpan Elapsed, int Index, int WordIndex, int LineIndex, TextEffectCounts Counts, float FontSize, Color Color, bool IsRightToLeft)`: Creates a context.

**Properties**

- `Color Color { get; }`: The cluster's text colour, resolved: the colour its final look has.
- `TextEffectCounts Counts { get; }`: The numbers of clusters, words and lines in the range.
- `TimeSpan Elapsed { get; }`: The time since the range was revealed; zero before the reveal (during a delay).
- `bool IsRightToLeft { get; }`: Whether the cluster is in a right-to-left run.
- `float FontSize { get; }`: The cluster's font size, in logical pixels.
- `int Count { get; }`: The number of clusters in the range.
- `int Index { get; }`: The cluster's position in its range, from 0, in logical (reading) order whatever the direction.
- `int LineCount { get; }`: The number of lines in the range; zero unless the effect `TextEffect.UsesLines`.
- `int LineIndex { get; }`: The position in the range of the line the cluster is laid out on, from 0 for the line the range starts on; it follows the lines when the text wraps again. Zero unless the effect `TextEffect.UsesLines`.
- `int WordCount { get; }`: The number of words in the range; zero unless the effect `TextEffect.UsesWords`.
- `int WordIndex { get; }`: The position in the range of the cluster's word, from 0, in reading order; the range's first cluster is in word 0 wherever in a word the range starts. Zero unless the effect `TextEffect.UsesWords`.

**Methods**

- `bool Equals(TextEffectContext other)`: (Inherited documentation.)
- `int IndexOf(TextEffectUnit unit)`: The cluster's position by `unit`: `TextEffectContext.Index`, `TextEffectContext.WordIndex` or `TextEffectContext.LineIndex`.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextEffectContext left, TextEffectContext right)`: Whether two contexts differ.
- `static bool operator ==(TextEffectContext left, TextEffectContext right)`: Whether two contexts are equal.


## TextEffectCounts

`readonly struct TextEffectCounts : IEquatable<TextEffectCounts>`

The numbers of clusters, words and lines in a range revealed with a `Fuju.TextEffect`.

**Constructors**

- `TextEffectCounts(int Clusters, int Words, int Lines)`: Creates counts.

**Properties**

- `int Clusters { get; }`: The number of grapheme clusters in the range.
- `int Lines { get; }`: The number of lines the range is laid out on, from the line it starts on to the line it ends on; zero unless the effect `TextEffect.UsesLines`.
- `int Words { get; }`: The number of words in the range (see `TextEffectUnit.Word`); zero unless the effect `TextEffect.UsesWords`.

**Methods**

- `bool Equals(TextEffectCounts other)`: (Inherited documentation.)
- `int CountOf(TextEffectUnit unit)`: The count of `unit`: `TextEffectCounts.Clusters`, `TextEffectCounts.Words` or `TextEffectCounts.Lines`.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextEffectCounts left, TextEffectCounts right)`: Whether two counts differ.
- `static bool operator ==(TextEffectCounts left, TextEffectCounts right)`: Whether two counts are equal.


## TextEffectState

`struct TextEffectState : IEquatable<TextEffectState>`

How a `Fuju.TextEffect` draws one grapheme cluster: its opacity, translation, scale and colour.

**Constructors**

- `TextEffectState(Color color)`: The final look: opaque, in place, at its size, in `color`.

**Properties**

- `Color Color { get; set; }`: The colour of the cluster's glyphs; arrives as its own (`TextEffectContext.Color`).
- `Point Translation { get; set; }`: How far the cluster is moved from its place, in logical pixels, y downwards.
- `float Opacity { get; set; }`: The opacity, from 0 (not drawn) to 1; values outside are clamped.
- `float Scale { get; set; }`: The scale, about the centre of the cluster's advance on its baseline; 1 is its size.

**Methods**

- `bool Equals(TextEffectState other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextEffectState left, TextEffectState right)`: Whether two states differ.
- `static bool operator ==(TextEffectState left, TextEffectState right)`: Whether two states are equal.


## TextEffectUnit

`enum TextEffectUnit`

What a `Fuju.TextEffect` staggers by: each cluster, each word or each line of a range.

**Fields**

- `Cluster = 0`: Each grapheme cluster: a letter, an emoji, a letter with its accents.
- `Line = 2`: Each line the text is laid out on.
- `Word = 1`: Each word with the punctuation, symbols and white space after it: what white space separates, and also a run of ideographs, kana or Hangul, which are written without spaces and start a word after punctuation.


## TextEffects

`static class TextEffects`

The built-in `Fuju.TextEffect`s, made from a motion and the distances you choose.

**Methods**

- `static TextEffect Fade(Motion motion, TimeSpan stagger = default, TextEffectUnit unit = TextEffectUnit.Cluster)`: Each cluster fades in from transparent over `motion`; each `unit` (a cluster, a word or a line) starts `stagger` after the one before it in reading order.
- `static TextEffect FadeAndRise(Motion motion, float distance, TimeSpan stagger = default, TextEffectUnit unit = TextEffectUnit.Cluster)`: Each cluster fades in from transparent and rises into place from `distance` below it over `motion`; each `unit` (a cluster, a word or a line) starts `stagger` after the one before it in reading order.


## TextFieldEdit

`sealed class TextFieldEdit`

An edit the user is making to a text field, offered to its `Fuju.TextInputTransformation` before it is applied: the text before, the text the edit proposes and the selection after it. The transformation may change the proposed text and selection, or reject the edit.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsRejected { get; }`: Whether `TextFieldEdit.Reject` was called: the field keeps its text and selection.
- `int Anchor { get; }`: Where the selection after the edit starts (its fixed end).
- `int Caret { get; }`: Where the caret is after the edit.
- `string OriginalText { get; }`: The field's text before the edit.
- `string Text { get; }`: The text the edit leaves, with every change made so far.

**Methods**

- `void Delete(int start, int end)`: Removes a range of `TextFieldEdit.Text`.
- `void Insert(int index, string text)`: Inserts text at an index of `TextFieldEdit.Text`.
- `void Reject()`: Rejects the edit: the field keeps the text and selection it had.
- `void Replace(int start, int end, string text)`: Replaces a range of `TextFieldEdit.Text`, moving the selection with it.
- `void Select(int anchor, int caret)`: Sets the selection after the edit; the indices are clamped to `TextFieldEdit.Text`.


## TextFieldPresenter

`class TextFieldPresenter`

How the core's text fields look (`TextField`, `TextArea`, `PasswordBox`): the frame around the text, the header above it and the description below, a validation message, and the buttons inside the frame's end (clear, reveal, `EndButton`). The core keeps the editing: the caret and selection, input methods, the keyboard and the clipboard, undo, scrolling, what assistive technology is told.

**Constructors**

- `TextFieldPresenter()`

**Properties**

- `virtual ColorToken ErrorBorder { get; }`: The frame's border while the field shows an error, at rest and under the pointer.
- `virtual Style Description { get; }`: The description's style (`.HelpText(...)`).
- `virtual Style Field { get; }`: The frame: fill, border and corners in every state, the padding around the text and the text cursor.
- `virtual Style Header { get; }`: The header's style (`.Header(...)`).
- `virtual Style InnerButton { get; }`: A button inside the frame's end: its fill and glyph colour in every state.
- `virtual Style ValidationText { get; }`: The style of a validation message's text (`.Validation(...)`), whose colour `TextFieldPresenter.ValidationMessageColor` gives.
- `virtual float HeaderGap { get; }`: The space between the header and the frame.
- `virtual float InnerButtonGap { get; }`: The space between two buttons inside the frame.
- `virtual float InnerButtonInset { get; }`: How far the buttons inside the frame keep from its end, top and bottom.
- `virtual float InnerButtonWidth { get; }`: The width of a button inside the frame.
- `virtual float MinHeight { get; }`: The least height of a field.
- `virtual float MinWidth { get; }`: The least width of a field.
- `virtual float ValidationGap { get; }`: The space between the frame and a validation message.

**Methods**

- `protected static Style Freeze(Style style)`: Freezes a style made once, so that it can be shared.
- `virtual ColorToken ValidationIconColor(ValidationState state)`: The colour of a validation message's icon of a state.
- `virtual ColorToken ValidationMessageColor(ValidationState state)`: The colour of a validation message of a state.


## TextInputTransformation

`abstract class TextInputTransformation`

Filters or rewrites what the user types, pastes, deletes or accepts from an input method in a text field before it changes the field's value: digits only, upper case, a pattern. Set it with `TextModifiers.InputTransformation`.

**Constructors**

- `protected TextInputTransformation()`

**Methods**

- `abstract void Transform(TextFieldEdit edit)`: Changes or rejects an edit before it is applied.
- `static TextInputTransformation Create(Action<TextFieldEdit> transform)`: A transformation that runs a function.


## TextLine

`readonly struct TextLine : IEquatable<TextLine>`

Where a line of a node's text, its first or its last, is, as distances down from the node's top edge, in logical pixels: what a container aligns by (`Align.Baseline`, `Align.LastBaseline`) and what an inline object sits on. `TextLine.None` for a node without text.

**Constructors**

- `TextLine(float Baseline, float Middle)`: Creates a line.

**Properties**

- `bool IsNone { get; }`: Whether there is no line.
- `float Baseline { get; init; }`: The baseline's distance from the node's top edge; `Single.NaN` for `TextLine.None`.
- `float LetterMiddle { get; }`: The height of the line's letters' middle above its baseline.
- `float Middle { get; init; }`: The distance from the node's top edge to the middle of the line's letters: halfway between half the capital height and half the x-height above the baseline, where a line of mixed-case text looks centred and where an icon beside it is centred. `Single.NaN` for `TextLine.None`.
- `static TextLine None { get; }`: No line: the node holds no text.

**Methods**

- `TextLine Offset(float y)`: The same line seen from a box whose top is `y` above this one's; `TextLine.None` stays none.
- `bool Equals(TextLine other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextLine left, TextLine right)`: Whether two lines differ.
- `static bool operator ==(TextLine left, TextLine right)`: Whether two lines are equal.


## TextModifiers

`static class TextModifiers`

The modifiers of text nodes and text fields.

**Methods**

- `static T EditMenu<T>(this T node, Func<TextEditMenu, MenuEntry[]> items) where T : Node`: Changes the commands a text offers: the edit menu that a secondary click or the menu key opens, and the edit bar a finger gets. The function receives the standard entries each time either opens and returns those to show, in order. It works on a text box, on a `.Selectable()` text and on a `.SelectionArea()`.
- `static TextEditorNode CaretColor(this TextEditorNode node, Color color)`: Draws a field's caret in a colour of its own instead of the text's.
- `static TextEditorNode CaretColor(this TextEditorNode node, ColorToken color)`: Draws a field's caret in a theme colour (a design's primary colour), instead of the text's.
- `static TextEditorNode CaretColor(this TextEditorNode node, Func<Color> color)`: Draws a field's caret in a colour of its own instead of the text's.
- `static TextEditorNode CaretColor(this TextEditorNode node, Signal<Color> color)`: Draws a field's caret in a colour of its own instead of the text's.
- `static TextEditorNode ClearButton(this TextEditorNode node, Func<bool> shown)`: Shows or hides a text field's clear button (WinUI's `DeleteButton`), which otherwise appears while the field has focus and text. Does nothing to a password box or a text area.
- `static TextEditorNode ClearButton(this TextEditorNode node, Signal<bool> shown)`: Shows or hides a text field's clear button (WinUI's `DeleteButton`), which otherwise appears while the field has focus and text. Does nothing to a password box or a text area.
- `static TextEditorNode ClearButton(this TextEditorNode node, bool shown)`: Shows or hides a text field's clear button (WinUI's `DeleteButton`), which otherwise appears while the field has focus and text. Does nothing to a password box or a text area.
- `static TextEditorNode EndButton(this TextEditorNode node, IconSlot glyph, Func<string> accessibleName, Action onClick)`: Adds an end button whose name for assistive technologies tracks its inputs.
- `static TextEditorNode EndButton(this TextEditorNode node, IconSlot glyph, string accessibleName, Action onClick)`: Adds a button inside a single-line field's end, after its clear or reveal button, as WinUI's `AutoSuggestBox` has its query button: a search, a picker, a copy button. It is always shown, has the look of the field's own buttons (30 px wide, a 12 px glyph in `TextFillColorSecondary`, the subtle fills under the pointer and when pressed), and never takes focus, so the field keeps it; give its action a keyboard path as well (`Enter` through `OnKeyDown`, or a shortcut). Each call adds one more, outward; in right-to-left layout they are on the left.
- `static TextEditorNode EndContent(this TextEditorNode node, ContentSlot content)`: Shows content inside a single-line field after its text and before its buttons, as Fluent 2's `Input` has its `contentAfter`: a unit, a counter, a progress ring, a button with a text. Otherwise as `TextModifiers.StartContent`.
- `static TextEditorNode Header(this TextEditorNode node, ContentSlot text)`: Shows a header above the field, as WinUI's `TextBox.Header`: body text in the design's header style (`TextFieldPresenter.Header`), wrapping, 8 px above the frame. It is also the field's accessible name.
- `static TextEditorNode Header(this TextEditorNode node, Func<string> text)`: Shows a header whose text follows a tracked function; empty for none.
- `static TextEditorNode Header(this TextEditorNode node, Signal<string> text)`: Shows a header whose text follows a signal; empty for none.
- `static TextEditorNode HelpText(this TextEditorNode node, ContentSlot text)`: Shows a description below the field, as WinUI's `TextBox.Description`: body text in the design's description style (`TextFieldPresenter.Description`), wrapping. It is also the field's accessible description.
- `static TextEditorNode HelpText(this TextEditorNode node, Func<string> text)`: Shows a description whose text follows a tracked function; empty for none.
- `static TextEditorNode HelpText(this TextEditorNode node, Signal<string> text)`: Shows a description whose text follows a signal; empty for none.
- `static TextEditorNode InputPurpose(this TextEditorNode node, Func<TextInputPurpose> purpose)`: Hints which keyboard to show for a single-line text field. See `TextEditorNode.InputPurpose`.
- `static TextEditorNode InputPurpose(this TextEditorNode node, Func<bool> when, TextInputPurpose purpose, TextInputPurpose otherwise)`: Hints which keyboard to show for a single-line text field. See `TextEditorNode.InputPurpose`.
- `static TextEditorNode InputPurpose(this TextEditorNode node, Signal<TextInputPurpose> purpose)`: Hints which keyboard to show for a single-line text field. See `TextEditorNode.InputPurpose`.
- `static TextEditorNode InputPurpose(this TextEditorNode node, TextInputPurpose purpose)`: Hints which keyboard to show for a single-line text field. See `TextEditorNode.InputPurpose`.
- `static TextEditorNode InputTransformation(this TextEditorNode node, Action<TextFieldEdit> transform)`: Filters or rewrites the user's edits with a function; see `Fuju.TextInputTransformation`.
- `static TextEditorNode InputTransformation(this TextEditorNode node, TextInputTransformation? transformation)`: Filters or rewrites the user's edits before they change the field's text: what is typed, pasted, deleted or accepted from an input method. See `Fuju.TextInputTransformation`.
- `static TextEditorNode MaxLength(this TextEditorNode node, Func<int> length)`: Limits a field's text to this many UTF-16 code units; typing and pasting stop there, at whole characters.
- `static TextEditorNode MaxLength(this TextEditorNode node, Signal<int> length)`: Limits a field's text to this many UTF-16 code units; typing and pasting stop there, at whole characters.
- `static TextEditorNode MaxLength(this TextEditorNode node, int length)`: Limits a field's text to this many UTF-16 code units; typing and pasting stop there, at whole characters.
- `static TextEditorNode OnEditStateChanged(this TextEditorNode node, Action<TextEditorNode> handler)`: Calls a handler after an edit, selection change or input method composition update. The editor's selection and the document's undo history are current. Placement follows layout, separately, through `TextEditorNode.CaretBoundsInWindow`.
- `static TextEditorNode OnTextChanged(this TextEditorNode node, Action<string> handler)`: Calls `handler` with the text after each change the user makes (not a change made by setting `TextEditorNode.Text`), replacing the one `TextField(text, onChanged)` was given.
- `static TextEditorNode OutputTransformation(this TextEditorNode node, Action<TextOutputBuffer> transform)`: Changes how a single-line field shows its text with a function; see `Fuju.TextOutputTransformation`.
- `static TextEditorNode OutputTransformation(this TextEditorNode node, TextOutputTransformation? transformation)`: Changes how a single-line field shows its text without changing the text: separators, grouping, a unit. See `Fuju.TextOutputTransformation`.
- `static TextEditorNode PasswordMasking(this TextEditorNode node, PasswordMasking masking)`: Sets how a password box masks what is typed: every character at once (the default), the last character typed shown for a moment, or as the system does. See `Fuju.PasswordMasking`.
- `static TextEditorNode Placeholder(this TextEditorNode node, Func<string> text)`: Sets the text a field shows while it is empty.
- `static TextEditorNode Placeholder(this TextEditorNode node, Signal<string> text)`: Sets the text a field shows while it is empty.
- `static TextEditorNode Placeholder(this TextEditorNode node, string text)`: Sets the text a field shows while it is empty.
- `static TextEditorNode PlaceholderOpacity(this TextEditorNode node, Func<float> opacity)`: Sets how opaque a field's placeholder is, from 0 to 1 (the default); a tracked lambda fades it: `.PlaceholderOpacity(() => fade.Value)`. See `TextEditorNode.PlaceholderOpacity`.
- `static TextEditorNode PlaceholderOpacity(this TextEditorNode node, Signal<float> opacity)`: Sets how opaque a field's placeholder is, from 0 to 1 (the default); a tracked lambda fades it: `.PlaceholderOpacity(() => fade.Value)`. See `TextEditorNode.PlaceholderOpacity`.
- `static TextEditorNode PlaceholderOpacity(this TextEditorNode node, float opacity)`: Sets how opaque a field's placeholder is, from 0 to 1 (the default); a tracked lambda fades it: `.PlaceholderOpacity(() => fade.Value)`. See `TextEditorNode.PlaceholderOpacity`.
- `static TextEditorNode ReadOnly(this TextEditorNode node, Func<bool> readOnly)`: Makes a field read-only: its text can be selected and copied but not changed.
- `static TextEditorNode ReadOnly(this TextEditorNode node, Signal<bool> readOnly)`: Makes a field read-only: its text can be selected and copied but not changed.
- `static TextEditorNode ReadOnly(this TextEditorNode node, bool readOnly)`: Makes a field read-only: its text can be selected and copied but not changed.
- `static TextEditorNode RevealButton(this TextEditorNode node, Func<bool> shown)`: Shows or hides a password box's reveal button (WinUI's `RevealButton`, `PasswordRevealMode` Peek or Hidden), which otherwise appears while the box has focus and text. Does nothing to another field.
- `static TextEditorNode RevealButton(this TextEditorNode node, Signal<bool> shown)`: Shows or hides a password box's reveal button (WinUI's `RevealButton`, `PasswordRevealMode` Peek or Hidden), which otherwise appears while the box has focus and text. Does nothing to another field.
- `static TextEditorNode RevealButton(this TextEditorNode node, bool shown)`: Shows or hides a password box's reveal button (WinUI's `RevealButton`, `PasswordRevealMode` Peek or Hidden), which otherwise appears while the box has focus and text. Does nothing to another field.
- `static TextEditorNode StartContent(this TextEditorNode node, ContentSlot content)`: Shows content inside a single-line field before its text, as Fluent 2's `Input` has its `contentBefore`: a currency sign, a search icon. It is in the secondary text colour, on the text's line; a press on it that nothing in it takes is the field's. A field shorter than its content grows with it. In right-to-left layout it is on the right.
- `static TextEditorNode TextAlign(this TextEditorNode node, Func<TextAlignment> alignment)`: Places a field's lines at its start, centred or at its end, as the field's layout direction has them; the caret, clicks and the placeholder follow. See `TextEditorNode.TextAlignment`.
- `static TextEditorNode TextAlign(this TextEditorNode node, Func<bool> when, TextAlignment alignment, TextAlignment otherwise)`: Places a field's lines at its start, centred or at its end, as the field's layout direction has them; the caret, clicks and the placeholder follow. See `TextEditorNode.TextAlignment`.
- `static TextEditorNode TextAlign(this TextEditorNode node, Signal<TextAlignment> alignment)`: Places a field's lines at its start, centred or at its end, as the field's layout direction has them; the caret, clicks and the placeholder follow. See `TextEditorNode.TextAlignment`.
- `static TextEditorNode TextAlign(this TextEditorNode node, TextAlignment alignment)`: Places a field's lines at its start, centred or at its end, as the field's layout direction has them; the caret, clicks and the placeholder follow. See `TextEditorNode.TextAlignment`.
- `static TextEditorNode Validation(this TextEditorNode node, Func<Validation> validation)`: Shows a validation message below the box, after an icon of its state, and with an error turns the box's border red; `Validation.None` removes it. Usually given as a tracked function of the value: `.Validation(() => Email.Contains('@') ? Validation.None : Validation.Error("Enter an email address"))`.
- `static TextEditorNode Validation(this TextEditorNode node, Signal<Validation> validation)`: Shows a validation message below the box, after an icon of its state, and with an error turns the box's border red; `Validation.None` removes it. Usually given as a tracked function of the value: `.Validation(() => Email.Contains('@') ? Validation.None : Validation.Error("Enter an email address"))`.
- `static TextEditorNode Validation(this TextEditorNode node, Validation validation)`: Shows a validation message below the box, after an icon of its state, and with an error turns the box's border red; `Validation.None` removes it. Usually given as a tracked function of the value: `.Validation(() => Email.Contains('@') ? Validation.None : Validation.Error("Enter an email address"))`.
- `static TextEditorNode Wrap(this TextEditorNode node, Func<bool> wraps)`: Sets whether a text area's lines wrap at its width (`TextEditorNode.WrapsLines`); on by default. Unwrapped, long lines run past the edge and the area scrolls sideways. A single-line field never wraps.
- `static TextEditorNode Wrap(this TextEditorNode node, Signal<bool> wraps)`: Sets whether a text area's lines wrap at its width (`TextEditorNode.WrapsLines`); on by default. Unwrapped, long lines run past the edge and the area scrolls sideways. A single-line field never wraps.
- `static TextEditorNode Wrap(this TextEditorNode node, bool wraps)`: Sets whether a text area's lines wrap at its width (`TextEditorNode.WrapsLines`); on by default. Unwrapped, long lines run past the edge and the area scrolls sideways. A single-line field never wraps.
- `static TextNode MaxLines(this TextNode node, Func<int> lines)`: Shows at most this many lines; text beyond them is left out and the last line ends with an ellipsis. With `MaxLines(1)` and no wrapping, a line wider than the node is cut short with an ellipsis.
- `static TextNode MaxLines(this TextNode node, Signal<int> lines)`: Shows at most this many lines; text beyond them is left out and the last line ends with an ellipsis. With `MaxLines(1)` and no wrapping, a line wider than the node is cut short with an ellipsis.
- `static TextNode MaxLines(this TextNode node, int lines)`: Shows at most this many lines; text beyond them is left out and the last line ends with an ellipsis. With `MaxLines(1)` and no wrapping, a line wider than the node is cut short with an ellipsis.
- `static TextNode Selectable(this TextNode node)`: Lets the user select the text and copy it: a selection area of its own text (`.SelectionArea()`). Drag, double-click for a word, triple-click for a paragraph, shift-click and `Shift` with the arrows to extend, the platform's select-all and copy keys. The node takes focus by a press and shows the text cursor. The selection uses the theme's selected-text colours.
- `static TextNode TextAlign(this TextNode node, Func<TextAlignment> alignment)`: Sets how lines are placed across the node's width; start and end follow the node's direction.
- `static TextNode TextAlign(this TextNode node, Func<bool> when, TextAlignment alignment, TextAlignment otherwise)`: Sets how lines are placed across the node's width; start and end follow the node's direction.
- `static TextNode TextAlign(this TextNode node, Signal<TextAlignment> alignment)`: Sets how lines are placed across the node's width; start and end follow the node's direction.
- `static TextNode TextAlign(this TextNode node, TextAlignment alignment)`: Sets how lines are placed across the node's width; start and end follow the node's direction.
- `static TextNode TextDirection(this TextNode node, Func<TextDirection> direction)`: Sets how each paragraph's base direction is chosen.
- `static TextNode TextDirection(this TextNode node, Func<bool> when, TextDirection direction, TextDirection otherwise)`: Sets how each paragraph's base direction is chosen.
- `static TextNode TextDirection(this TextNode node, Signal<TextDirection> direction)`: Sets how each paragraph's base direction is chosen.
- `static TextNode TextDirection(this TextNode node, TextDirection direction)`: Sets how each paragraph's base direction is chosen.
- `static TextNode TextStroke(this TextNode node, Color color, float width, bool overFill = false)`: Strokes the outline of the text's glyphs in a colour, `width` logical pixels wide, under their fill unless `overFill`.
- `static TextNode TextStroke(this TextNode node, Func<TextStroke> stroke)`: Strokes the outline of the text's glyphs, over or under their fill: a halo that keeps a label legible over a map or a photograph (under), an outlined title (over). Paint only. See `Typography.TextStroke`; a span's own stroke (`TextSpan.Stroke`) takes its place in the span.
- `static TextNode TextStroke(this TextNode node, Signal<TextStroke> stroke)`: Strokes the outline of the text's glyphs, over or under their fill: a halo that keeps a label legible over a map or a photograph (under), an outlined title (over). Paint only. See `Typography.TextStroke`; a span's own stroke (`TextSpan.Stroke`) takes its place in the span.
- `static TextNode TextStroke(this TextNode node, TextStroke stroke)`: Strokes the outline of the text's glyphs, over or under their fill: a halo that keeps a label legible over a map or a photograph (under), an outlined title (over). Paint only. See `Typography.TextStroke`; a span's own stroke (`TextSpan.Stroke`) takes its place in the span.
- `static TextNode Wrap(this TextNode node)`: Wraps lines between words at the node's width (`TextWrapping.Wrap`).
- `static TextNode Wrap(this TextNode node, Func<TextWrapping> wrapping)`: Sets how lines wider than the node continue.
- `static TextNode Wrap(this TextNode node, Func<bool> when, TextWrapping wrapping, TextWrapping otherwise)`: Sets how lines wider than the node continue.
- `static TextNode Wrap(this TextNode node, Signal<TextWrapping> wrapping)`: Sets how lines wider than the node continue.
- `static TextNode Wrap(this TextNode node, TextWrapping wrapping)`: Sets how lines wider than the node continue.


## TextNode

`sealed class TextNode : Node`

Text: one or more paragraphs, plain or with styled spans and links. Created with `UI.Text`.

**Constructors**

- `TextNode()`: Creates an empty text node.

**Fields**

- `const float DefaultFontSize = 14f`: The size used when none is set or inherited, in logical pixels (WinUI's `ControlContentThemeFontSize`).

**Properties**

- `Color TextColor { get; set; }`: The node's own text colour, or transparent when it inherits its colour (or uses a token).
- `FontDescriptor FontDescriptor { get; set; }`: The node's own font, as a description the text system resolves; overrides the inherited family, weight and slant.
- `ReadOnlySpan<TextSpan> Spans { get; }`: The spans, for a node made of them; otherwise empty. Change them with `TextNode.SetSpans` and the methods beside it.
- `TextAlignment TextAlignment { get; set; }`: How lines are placed across the node's width. Set with `.TextAlign(...)`.
- `TextDirection ReadingDirection { get; set; }`: How each paragraph's base direction is chosen. Set with `.TextDirection(...)`.
- `TextStroke TextStroke { get; set; }`: The line drawn along the outline of the text's glyphs, over or under their fill (see `Typography.TextStroke`); a span's own (`TextSpan.Stroke`) takes its place in the span. The default draws none. Changing it only repaints.
- `TextWrapping Wrapping { get; set; }`: How lines wider than the space continue; `TextWrapping.NoWrap` by default. Set with `.Wrap(...)`.
- `bool HasActiveEffects { get; }`: Whether a range revealed with `TextNode.Reveal` is still running.
- `bool IsTrimmed { get; }`: Whether the last layout left text out (a line limit or an ellipsis).
- `float TextLineHeight { get; set; }`: The node's own line height in logical pixels, or `Single.NaN` to inherit it.
- `float TextSize { get; set; }`: The font size, in logical pixels: the node's own if set, else the size it resolved at its last layout (the inherited one), else `TextNode.DefaultFontSize`. Setting it overrides what is inherited.
- `int LineCount { get; }`: The number of lines as of the last layout.
- `int LineLimit { get; set; }`: The most lines shown, or zero for no limit. Text beyond the last line is left out and the last line ends with an ellipsis; with it, a line wider than the space is cut short with an ellipsis rather than overflowing. Set with `.MaxLines(...)`.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `protected override SemanticText? SemanticText { get; }`: (Inherited documentation.)
- `string Content { get; set; }`: The text. For a node made of spans, their texts joined.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override TextLine GetFirstLine()`: The first line as laid out (its baseline includes the half-leading of a line height the style fixes), inside the padding; the middle of its letters is the default font's at its size.
- `protected override TextLine GetLastLine()`: The last line as laid out, within a line limit, as `TextNode.GetFirstLine` gives the first.
- `protected override bool PerformSemanticAction(in SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnInheritedTextChanged()`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)
- `void AppendSpan(TextSpan span)`: Adds a span at the end. See `TextNode.ReplaceSpans`.
- `void ClearEffects()`: Drops every revealed range at once: the text shows its final look.
- `void InsertSpans(int index, params scoped ReadOnlySpan<TextSpan> spans)`: Inserts spans before the span at `index`. See `TextNode.ReplaceSpans`.
- `void RemoveSpans(int index, int count)`: Removes `count` spans from `index` on, and the nodes of their links. See `TextNode.ReplaceSpans`.
- `void ReplaceSpans(int index, int count, params scoped ReadOnlySpan<TextSpan> spans)`: Replaces `count` spans from `index` on with `spans`; the other ways of changing the spans are this one.
- `void Reveal(int start, int end, TextEffect effect, TimeSpan delay = default)`: Reveals the text from `start` to `end` (indices into `TextNode.Content`) with an effect, which starts at the first frame after the call plus `delay`.
- `void SetSpans(params scoped ReadOnlySpan<TextSpan> spans)`: Makes the node's content these spans. Spans that are already the node's (the same objects) stay, with their links' focus and hover; the others are added, and the node's spans not among them are removed. The node lays out only the text the change reaches, and a selection outside it stays. On a node made from plain text, the spans take the text's place.


## TextOutputBuffer

`sealed class TextOutputBuffer`

The text a `Fuju.TextOutputTransformation` changes for display: the field's value, and the insertions and replacements to show in its place.

**Constructors**

None that is public or protected.

**Properties**

- `string Text { get; }`: The field's value.

**Methods**

- `void Insert(int index, string text)`: Shows text at an index of the value, inserted before the character there.
- `void Replace(int start, int end, string text)`: Shows other text in place of a range of the value.


## TextOutputTransformation

`abstract class TextOutputTransformation`

Changes how a single-line text field shows its value without changing the value: separators in a date or a phone number, grouping in a card number, a unit after an amount. Set it with `TextModifiers.OutputTransformation`.

**Constructors**

- `protected TextOutputTransformation()`

**Methods**

- `abstract void Transform(TextOutputBuffer buffer)`: Says what to show in place of the value.
- `static TextOutputTransformation Create(Action<TextOutputBuffer> transform)`: A transformation that runs a function.


## TextSpan

`class TextSpan`

A stretch of a rich text paragraph with its own weight, slant, size, colour or decorations. Created with `UI.Span` and passed to `UI.Text(params TextSpan[])`; what it does not set it takes from the text node.

**Constructors**

- `TextSpan(string text)`: Creates a span.

**Properties**

- `FontFeatures? Features { get; }`: The span's own feature settings, joined to its text's, or `null`.
- `FontVariations? Variations { get; }`: The span's own axis settings, joined to its text's, or `null`.
- `TextDecorations Decorations { get; }`: The decorations drawn with the span.
- `TextStroke? TextStroke { get; }`: The span's own stroke (see `TextSpan.Stroke`), or `null` to take the node's.
- `bool? IsItalic { get; }`: The span's own slant, or `null` to take the node's.
- `float BackgroundCornerRadius { get; }`: The radius of the background's corners, in logical pixels.
- `float HorizontalPadding { get; }`: The padding at each end of the span, in logical pixels.
- `float SpanLetterSpacing { get; }`: The span's own letter spacing in ems, or `Single.NaN` to take the node's.
- `float TextSize { get; }`: The span's own size in logical pixels, or `Single.NaN` to take the node's.
- `int Weight { get; }`: The span's own weight, or zero to take the node's.
- `string Text { get; set; }`: The text.

**Methods**

- `TextSpan Append(ReadOnlySpan<char> text)`: Appends to the text without building it whole: the characters are copied to the span's buffer, and the node lays out only what the new text can change. Returns the span.
- `TextSpan Background(Color color)`: Fills the box of the span's text with a colour, under its glyphs: inline code, a highlighted word.
- `TextSpan Background(ColorToken color)`: Fills the box of the span's text with a theme token, resolved when painting, so that it follows the theme. See `TextSpan.Background`.
- `TextSpan Background(Func<Color> color)`: Fills the box of the span's text with a colour from a tracked function: the text repaints when its value changes. See `TextSpan.Background`.
- `TextSpan Bold()`: Bold, 700.
- `TextSpan Color(Color color)`: Sets the colour.
- `TextSpan Color(ColorToken color)`: Sets the colour to a theme token, resolved when painting.
- `TextSpan Color(Func<Color> color)`: Sets the colour from a tracked function: the node repaints when the function's value changes.
- `TextSpan CornerRadius(float radius)`: Sets the radius of the corners of the background's boxes, in logical pixels. Only repaints.
- `TextSpan Font(FontFamily family)`: Sets the font family.
- `TextSpan FontFeatures(FontFeatures features)`: Sets OpenType feature settings, joined per feature to those of the text: the span's setting of a feature wins (see `.FontFeatures(...)` on a node).
- `TextSpan FontSize(float size)`: Sets the size, in logical pixels.
- `TextSpan FontVariations(FontVariations variations)`: Sets variable font axis settings, joined per axis to those of the text: the span's setting of an axis wins.
- `TextSpan FontWeight(int weight)`: Sets the weight on the usual 100 to 900 scale.
- `TextSpan Italic(bool italic = true)`: Sets the slant.
- `TextSpan LetterSpacing(float em)`: Sets the space added after each character, in ems (see `.LetterSpacing(...)` on a node).
- `TextSpan Padding(float horizontal)`: Sets the space before the span's first character and after its last, inside its background, in logical pixels. It takes part in layout as part of those characters' advances: line widths, wrapping, hit testing, the caret, selection and links' rectangles all count it. Changing it lays the text out again.
- `TextSpan SemiBold()`: Semibold, 600, the weight of Fluent's strong text styles.
- `TextSpan Strikethrough(bool strikethrough = true)`: Strikes the span through.
- `TextSpan Stroke(TextStroke stroke)`: Strokes the outline of the span's glyphs, over or under their fill, in place of the node's stroke: an outlined word, a halo. `default` draws no stroke in the span although the node has one. Changing it only repaints.
- `TextSpan Underline(bool underline = true)`: Underlines the span.


## TextWrapping

`enum TextWrapping : byte`

How text that is wider than its space continues: see `.Wrap(...)`.

**Fields**

- `NoWrap = 0`: Lines break only at hard line breaks, and a line wider than the space overflows it (or is cut short with an ellipsis under `.MaxLines(...)`). The default, as for a WinUI `TextBlock`.
- `Wrap = 1`: Lines break between words, where the Unicode line breaking rules (UAX #14) allow; a word wider than the space is broken between grapheme clusters.
- `WrapAnywhere = 2`: Lines break between any two grapheme clusters, as needed to fill each line.


## TitleBarStyle

`enum TitleBarStyle : byte`

Who draws a window's title bar.

**Fields**

- `Custom = 1`: The application draws it: its content reaches the top of the window, and regions of it are marked as the drag area or as window buttons (`IWindowEvents.HitTestFrame`). The system keeps moving, resizing, snapping, its window menu and double-click behaviour. On macOS the system's own window buttons (the traffic lights) stay and the content must keep clear of `IPlatformWindow.SystemTitleBarControls`.
- `System = 0`: The system draws it.


## ToggleMenuFlyoutItemEntry

`sealed class ToggleMenuFlyoutItemEntry : MenuEntry`

A menu item with a check mark that a click turns on and off (WinUI's `ToggleMenuFlyoutItem`).

**Constructors**

None that is public or protected.

**Properties**

- `Func<bool> IsChecked { get; }`: Whether it is checked; tracked.


## ToolTipBehaviour

`sealed class ToolTipBehaviour : ISemanticBehaviour, IAnimator`

A tooltip attached with `.ToolTip(...)`, for accessibility and tests. Accessibility: while it shows, the owner's description is the tooltip's text, unless that text is the owner's name; the popup is a tooltip (role tooltip, not focusable). It describes the owner beside the owner's own control behaviour (see `Node.AddSemanticBehaviour`).

**Constructors**

None that is public or protected.

**Fields**

- `const int HoverTimeMilliseconds = 400`: The hover time when the system reports none. Source: WinUI's `DEFAULT_SPI_GETMOUSEHOVERTIME`. Where the system has the setting (Windows' `SPI_GETMOUSEHOVERTIME`, which WinUI's `ToolTipService::GetInitialShowDelay` reads), `SystemAppearance.HoverTimeMilliseconds` is used instead.
- `const int ReshowWindowMilliseconds = 200`: The window after a tooltip closes within which the next opens sooner. Source: `BETWEEN_SHOW_DELAY_MS` (`ToolTipService_Partial.h`).

**Properties**

- `PopupNode Popup { get; }`: The popup the tooltip opens in.
- `bool IsOpen { get; }`: Whether the tooltip is open or opening; tracked.

**Methods**

- `static ToolTipBehaviour? Of(Node node)`: The tooltip attached to a node with `.ToolTip(...)`, if any.
- `void Close()`: Closes the tooltip, if it is open or waiting to open.


## TrayIcon

`sealed class TrayIcon : IDisposable`

An icon of the application in the system's tray: the status area of the menu bar on macOS, the notification area of the taskbar on Windows, the panel's tray of the desktops that host StatusNotifierItems on Linux. It has an image, a title, a tooltip, a menu and an action, each of which can change while it is shown.

**Constructors**

- `TrayIcon()`: Creates an icon with no image; the system shows it once `TrayIcon.Icon` has loaded.

**Properties**

- `Action? Activated { get; set; }`: What runs when the user activates the icon, by the system's convention (see the remarks of `Fuju.TrayIcon`).
- `ImageSource? Icon { get; set; }`: The image, or `null` (the default) for none, which leaves the icon out of the tray (on macOS, unless it has a `TrayIcon.Title`). A square image fills the tray's slot; another is fitted into it. Changing it reads and decodes the new image, and the old one shows until the new one is ready.
- `MenuEntry[]? Menu { get; set; }`: The menu the icon opens, described with the same entries as a drawn menu; `null` (the default) for none. The array is read when it is set: set a new one to change the entries' texts or structure.
- `bool IsTemplate { get; set; }`: On macOS, whether the image is a template image: only its opacity is used, and the system draws it in the menu bar's colour, light or dark, as it draws its own status items. Elsewhere it does nothing. `false` by default.
- `bool KeepsApplicationRunning { get; set; }`: Whether the application keeps running after its last window has closed while the system shows this icon; `false` by default. It then runs until `App.Quit` is called, or until no icon shown with this setting is left: disposing the icon, setting this to `false` or `TrayIcon.Icon` to `null` (on macOS, with no `TrayIcon.Title` either) then ends it. Where the system has no tray (`TrayIcon.IsSupported` is `false`) nothing is shown, and the application ends with its last window. A hidden window (`AppWindow.Hide`) is not a closed one: it keeps the application running whatever this says.
- `static bool IsSupported { get; }`: Whether the system of the running application has a tray that shows the icon now: `true` on macOS and Windows; on Linux while the desktop has a panel that hosts tray icons, which can change while the application runs.
- `string? Title { get; set; }`: The text the system shows beside the image in the tray; `null` (the default) or empty for none.
- `string? ToolTip { get; set; }`: The text the system shows when the pointer rests on the icon; `null` (the default) for none.

**Methods**

- `void Dispose()`: Removes the icon from the tray. Later changes to the properties are kept but show nothing.


## TreeItemContext

`sealed class TreeItemContext : ListItemContext`

A row of a tree, for the `Fuju.ListPresenter` that draws it.

**Constructors**

None that is public or protected.

**Properties**

- `bool CanExpand { get; }`: Whether the item can be expanded; tracked.
- `bool IsExpanded { get; }`: Whether the item is expanded; tracked.
- `bool IsLoading { get; }`: Whether the item's children are loading; tracked.
- `int Depth { get; }`: How deep the item is: 0 for the roots.

**Methods**

- `void ToggleExpanded()`: Expands the item, or collapses it.


## TreeViewDropPosition

`enum TreeViewDropPosition : byte`

Where a dragged tree item is positioned relative to the hovered target row.

**Fields**

- `After = 1`: Insert after the target item as its sibling.
- `Before = 0`: Insert before the target item as its sibling.
- `Into = 2`: Move into the target item as its child.


## TreeViewItemSemantics

`sealed class TreeViewItemSemantics : ISemanticBehaviour`

What a tree item is: UI Automation's TreeItem with ExpandCollapse and SelectionItem, and its place in the hierarchy (Level, PositionInSet, SizeOfSet; ARIA's `aria-level`, `aria-posinset`, `aria-setsize`, `aria-expanded`).

**Constructors**

None that is public or protected.

**Properties**

- `(int Position, int Size) PositionInSet { get; }`: The item's position among its siblings, from 1, and their number (PositionInSet, SizeOfSet); (0, 0) once it has left.
- `bool CanExpand { get; }`: Whether the item can be expanded: false for a leaf (ExpandCollapseState.LeafNode); tracked.
- `bool IsCheckable { get; }`: Whether the item has a check box that goes with those under it; tracked.
- `bool IsExpanded { get; }`: Whether the item is expanded (ExpandCollapse.ExpandCollapseState, `aria-expanded`); tracked.
- `bool IsLoading { get; }`: Whether its children are loading (busy, `aria-busy`); tracked.
- `bool IsSelected { get; }`: Whether the item is selected (SelectionItem.IsSelected); tracked.
- `bool? IsChecked { get; }`: Whether the item is checked: `null` while only some of the items under it are (ToggleState.Indeterminate, `aria-checked="mixed"`); tracked. Only while `TreeViewItemSemantics.IsCheckable`.
- `int Level { get; }`: The item's level, 1 for a root (UIA Level, `aria-level`).

**Methods**

- `void Select()`: Selects the item alone, as a click does (SelectionItem.Select).
- `void SetExpanded(bool expanded)`: Expands or collapses the item (ExpandCollapse.Expand and Collapse).


## TreeViewNode

`abstract class TreeViewNode : Node`

The non-generic part of a tree, for its rows.

**Constructors**

None that is public or protected.

**Fields**

- `const float ChevronWidth = 40f`: The chevron area's width: a 12 px box with 14 px of padding on each side.
- `const float GlyphSize = 8f`: The chevron's size (`GlyphSize`).
- `const float Indentation = 16f`: The indentation per level (`TreeViewItem::UpdateIndentation`).
- `const float RowHeight = 32f`: A row's height: `TreeViewItemMinHeight` (28) and the backplate's 2 px margins.

**Properties**

- `ListPresenter ItemPresenter { get; set; }`: How the rows look: the design's (`Design.Lists`) unless set. Setting it builds the rows again.
- `bool CascadesSelection { get; set; }`: Whether an item goes with those under it while a click adds or removes one (`SelectionMode.Toggle`): selecting it selects them, it is selected once they all are, and it is partly selected while only some are. WinUI's tree does so in its `Multiple` mode, and this one does by default.
- `bool ShowsCheckBoxes { get; set; }`: Whether rows show a check box while a click adds or removes one item (`SelectionMode.Toggle`), as WinUI's tree does in its `Multiple` mode; they do by default.


## TreeViewNode<T, TKey>

`sealed class TreeViewNode<T, TKey> : TreeViewNode where TKey : notnull`

A tree; see `UI.TreeView`.

**Constructors**

None that is public or protected.

**Fields**

- `static readonly TimeSpan TypeAheadTimeout`: How long typed characters add up for type-ahead (1 second).

**Properties**

- `(bool HasItem, TKey Key) CurrentItem { get; }`: The current item's key, if there is one; tracked.
- `HierarchyListNode<T, TKey> Rows { get; }`: The list of visible rows inside the tree: its rows, scroll position and visible range.
- `IReadOnlySet<TKey> SelectedKeys { get; }`: The selected items' keys; tracked. While `TreeViewNode.CascadesSelection` is in effect, a key stands for everything under its item: what the user selects adds the keys of the items under it that the tree has read, and children read later are selected without a key of their own.
- `ItemNavigator<TKey> Navigator { get; }`: The selection and the current item, as a hierarchy list of the application's own rows has them.
- `SelectionMode SelectionKind { get; set; }`: How many items can be selected.
- `float ItemExtent { get; set; }`: The height of every row, `TreeViewNode.RowHeight` by default, or `Single.NaN` for rows as high as their content, and at least that.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `void MoveCurrent(TKey key)`: Makes an item current and scrolls it into view; it must be visible (its ancestors expanded).


## TreeViewReorderEventArgs<T>

`sealed class TreeViewReorderEventArgs<T>`

Information about a proposed or completed tree drag-reorder operation.

**Constructors**

None that is public or protected.

**Properties**

- `IReadOnlyList<T> Items { get; }`: Every item the drag moves, in the tree's order: the selected ones when `TreeViewReorderEventArgs` is one of several, else `TreeViewReorderEventArgs` alone. Items under another of them, which move with it, are left out, as are those that cannot be dragged and those the destination is in.
- `T Item { get; }`: The item being moved.
- `T Target { get; }`: The item anchoring the drop location.
- `T? SourceParent { get; }`: The current parent of `TreeViewReorderEventArgs`, or `default` when it is a root.
- `T? TargetParent { get; }`: The destination parent item, or `default` when dropping at the root level.
- `TreeViewDropPosition Position { get; }`: Where `TreeViewReorderEventArgs` is dropped relative to `TreeViewReorderEventArgs`.
- `bool HasSourceParent { get; }`: Whether `TreeViewReorderEventArgs` currently has a parent item rather than being a root.
- `bool HasTargetParent { get; }`: Whether the destination is inside a parent item rather than at the root level.
- `int ItemsTargetIndex { get; }`: The zero-based insertion index among `TreeViewReorderEventArgs`'s children (or roots) after removing every one of `TreeViewReorderEventArgs` from where it is.
- `int SourceIndex { get; }`: The zero-based index of `TreeViewReorderEventArgs` among its current parent's children (or roots).
- `int TargetIndex { get; }`: The zero-based insertion index among `TreeViewReorderEventArgs`'s children (or roots) after removing `TreeViewReorderEventArgs` from its source position. When `TreeViewReorderEventArgs` is `TreeViewDropPosition.Into`, this is the number of currently expanded direct children of `TreeViewReorderEventArgs` (or `0` if collapsed or empty).


## TreeViewSemantics

`sealed class TreeViewSemantics : ISemanticBehaviour`

What a tree is: UI Automation's Tree control type with the Selection pattern (ARIA `tree`).

**Constructors**

None that is public or protected.

**Properties**

- `SelectionMode SelectionMode { get; }`: The selection mode (Selection.CanSelectMultiple, `aria-multiselectable`).
- `int VisibleCount { get; }`: The number of visible rows (the flattened tree).


## TypeAhead

`sealed class TypeAhead`

Moving to an item by typing the start of its text: the characters typed so far and the search for the item they lead to. A control that shows items keeps one and passes it each character typed.

**Constructors**

- `TypeAhead()`

**Fields**

- `static readonly TimeSpan Timeout`: How long typed characters add up to one text: 1 second.

**Properties**

- `StringComparison Comparison { get; init; }`: How an item's text is compared with what was typed; without regard to case by character code by default.
- `string Text { get; }`: What has been typed so far.

**Methods**

- `bool IsSearching(TimeSpan now)`: Whether a search goes on, so that a character now adds to it. A control for which `Space` does something else passes it here while this is `true`, for texts with spaces in them.
- `int Find(int codePoint, TimeSpan now, int count, int current, Func<int, string?> textAt, Func<int, bool>? canChoose = null)`: Adds a typed character and finds the item it leads to.
- `void Reset()`: Forgets what was typed: the next character starts a new search.


## UI

`static class UI`

Factory functions for asynchronous work: `Await`.

**Properties**

- `static GridTrack Auto { get; }`: A grid track sized to its content; see `Fuju.GridTrack`.
- `static GridTrack Star { get; }`: A grid track that takes one share of the remaining space; `2 * Star` takes two. See `Fuju.GridTrack`.

**Methods**

- `static AbsoluteLayout Absolute(params scoped ReadOnlySpan<Node> children)`: A container that places each child at explicit coordinates or edge offsets, as WinUI's `Canvas` panel does.
- `static AwaitNode<T> Await<T>(Func<CancellationToken, Task<T>> loader, Func<Node>? loading, Func<Exception, Node>? error, Func<T, Node> content)`: Shows a tracked asynchronous loader's progress as structure: `loading` while it runs, `error` if it failed, `content` with its result.
- `static AwaitNode<T> Await<T>(Resource<T> resource, Func<Node>? loading, Func<Exception, Node>? error, Func<T, Node> content)`: Shows an existing resource's state as structure: `loading` while it loads, `error` if it failed, `content` with its value.
- `static AwaitNode<T> Await<TSource, T>(Func<TSource> source, Func<TSource, CancellationToken, Task<T>> load, Func<Node>? loading, Func<Exception, Node>? error, Func<T, Node> content)`: Shows the loading of data for a tracked source value as structure: `loading` while it runs, `error` if it failed, `content` with its result.
- `static CanvasNode Canvas(Action<CanvasContext> paint)`: A node the application paints itself: the callback draws through a `Graphics.CanvasContext` in the node's content box and runs again when state it read changes, so a chart that reads its data from state follows it. Size it with `.Width`, `.Height` or `.Grow`; see `Fuju.CanvasNode` for when it paints.
- `static CollapsibleNode Collapsible(Func<bool> isExpanded, Func<Node> content, MotionToken expandMotion = default, MotionToken collapseMotion = default)`: Content that slides out from behind what is above it when it expands and back when it collapses, moving what is below it along: the part an expander, a sidebar group or a form's advanced options shows and hides under a header of its own.
- `static ColumnLayout Column(params scoped ReadOnlySpan<Node> children)`: A container that places its children from top to bottom.
- `static ContentSlot Slot(Func<Node> content)`: Any content, for a control's label, header or icon: `Slot(() => Row(Icon(Glyphs.Search), Text("Find")))`.
- `static ContentSlot Slot(Func<Node> content, Func<string> name)`: Any content with a name that follows a tracked function.
- `static ContentSlot Slot(Func<Node> content, string name)`: Any content with a name, for content whose own text does not say what it is.
- `static ContentSlot Slot(Func<string> text)`: A text that follows a tracked function, for a control's label or header: `Slot(() => Words.Title)`.
- `static DropBetweenNode DropBetween(Node content, DataFormat format, Action<DropBetweenEventArgs> drop, Func<DropBetweenEventArgs, bool>? canDrop = null, DragEffects effects = DragEffects.Move)`: Lets what is dragged over a container be dropped between its children: a board's column of cards, a wall of photos, or a list that takes items from another one. A line marks the place, as in a list view that reorders, and what scrolls around it (or the list itself) does so while the drag is held near an end.
- `static DynamicNode Dynamic(Func<Node?> content)`: A block of ordinary code (`if`/`else`, `switch`) that returns the subtree to show, run again whenever state it read changes. Each run destroys the previous subtree and creates the new one, even when the block takes the same branch, so focus, scroll position, input and animations inside it are lost; use it for coarse state such as the current page and `UI.Show` for fine-grained conditions. Returning the same instance as the previous run keeps it; see `Fuju.DynamicNode`.
- `static ForNode<T, TKey> For<T, TKey>(Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template) where TKey : notnull`: One node per item of a tracked sequence, matched by key across changes.
- `static FullScreenAreaNode FullScreenArea(Func<bool> isFullScreen, Action<bool> setFullScreen, Node content)`: Content that can fill the whole screen and come back to its place: an image viewer, a canvas, a chart, a presentation. While `isFullScreen` holds, the content is laid out over the whole window, above the rest of the page, and the window is full screen; when it no longer does, the content is back where it was and the window is as it was before.
- `static GridLayout Grid(ReadOnlySpan<GridTrack> columns, ReadOnlySpan<GridTrack> rows, params scoped ReadOnlySpan<Node> children)`: A grid with declared columns and rows: `Grid(columns: [Auto, Star], rows: [Auto, Star], ...)`.
- `static GridLayout Grid(ReadOnlySpan<GridTrack> columns, params scoped ReadOnlySpan<Node> children)`: A grid with declared columns and as many Auto rows as its children need: `Grid(columns: [Auto, Star, 2 * Star, 120], ...)`.
- `static GridViewNode<T, TKey> GridView<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, Node> template, float itemWidth = 160f, float itemHeight = 120f, float spacing = 8f, SelectionMode selectionMode = SelectionMode.Single, Func<IReadOnlySet<TKey>>? selectedKeys = null, Action<IReadOnlySet<TKey>>? setSelectedKeys = null, Action<T>? onItemInvoked = null) where TKey : notnull`: A Fluent 2 / WinUI `GridView`: a vertically scrolling, virtualized grid of uniform tiles supporting keyed reuse across source updates, single or extended multi-selection, responsive column wrapping, and 2D keyboard navigation.
- `static HierarchyListNode<T, TKey> HierarchyList<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, CancellationToken, Task<IEnumerable<T>>> loadChildren, Func<HierarchyEntry<T>, Node> template, Func<T, bool>? hasChildren = null) where TKey : notnull`: A lazy list over a hierarchy whose children are loaded asynchronously, the first time an item is expanded; a placeholder row (`HierarchyEntry`) stands under it meanwhile.
- `static HierarchyListNode<T, TKey> HierarchyList<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>?> children, Func<HierarchyEntry<T>, Node> template, Func<T, bool>? hasChildren = null) where TKey : notnull`: A lazy list over a hierarchy flattened to its visible rows: the roots and, under each expanded item, its children, creating nodes only for the rows in or near view. See `Fuju.HierarchyListNode`; the tree control is built on it.
- `static HyperlinkSpan Hyperlink(Func<string> text, Action onClick)`: A hyperlink span whose text follows a tracked function.
- `static HyperlinkSpan Hyperlink(string text, Action onClick)`: A hyperlink span: Fluent's hyperlink colours and states, a `Tab` stop, activated by a click, `Enter` or `Space`.
- `static IconNode Icon(Func<VectorPath> path)`: A vector icon whose path follows a tracked function, such as a chevron that turns with an expander.
- `static IconNode Icon(VectorPath path)`: A vector icon, 16 by 16 logical pixels unless sized otherwise, in the inherited foreground colour unless `.Color(...)` sets one: `Icon(Glyphs.Checkmark)`. See `Fuju.IconNode`.
- `static IconSlot Slot(Func<VectorPath> path)`: A vector icon whose path follows a tracked function, for a control's icon.
- `static ImageNode Image(Func<ImageSource?> source)`: An image whose source follows a tracked function; a new source cancels the running load.
- `static ImageNode Image(ImageSource? source)`: An image: a raster file (`ImageSource.File`), bytes, a stream, an embedded resource or an address, or an SVG document (`Imaging.SvgSource`), loaded off the UI thread and drawn at the size it is shown.
- `static ImageNode Image(string path)`: An image from a raster file: `Image(ImageSource.File(path))`.
- `static InlineObjectSpan InlineObject(Node node, string alternativeText = "")`: A node placed in the middle of a text, as one character: an image in a sentence, a formula. See `Fuju.InlineObjectSpan`.
- `static ListNode<T, TKey> List<T, TKey>(Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template, Orientation orientation = Orientation.Vertical) where TKey : notnull`: A scrolling list that creates nodes only for the items in or near its viewport, matched by key across changes. It takes the same parameters as `For`, which always creates every item. Items that scroll out of range are destroyed with their state, except the one that holds the keyboard focus.
- `static ListViewNode<T, TKey> ListView<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, Node> content, Orientation orientation = Orientation.Vertical) where TKey : notnull`: A list view in Fluent's item look: WinUI's `ListView` built on the virtualized `Fuju.ListNode`, supporting single or extended multi-selection, keyboard navigation, type-ahead, and optional drag-and-drop reordering.
- `static MenuBarItem MenuBarItem(ContentSlot title, Func<MenuEntry[]> items, Func<bool>? isEnabled = null)`: A top-level item of `UI.MenuBar` whose menu's entries are made each time it opens: a Window menu that lists the open windows, a File menu with the recent files.
- `static MenuBarItem MenuBarItem(ContentSlot title, Func<bool>? isEnabled, params MenuEntry[] items)`: A top-level item of `UI.MenuBar` whose availability is tracked.
- `static MenuBarItem MenuBarItem(ContentSlot title, params MenuEntry[] items)`: A top-level item of `UI.MenuBar`.
- `static MenuBarNode MenuBar(Func<IEnumerable<MenuBarItem>> items, Func<MenuBarItem, object>? key = null)`: A menu bar whose top-level items follow a tracked function, as WinUI's `MenuBar.Items` can change: a menu for the kind of document that is open. Otherwise as `UI.MenuBar`.
- `static MenuBarNode MenuBar(params MenuBarItem[] items)`: A horizontal bar of top-level menu items: WinUI's `MenuBar`.
- `static MenuFlyoutHeaderEntry MenuFlyoutHeader(ContentSlot text)`: A header that names the entries after it, up to the next header or separator. It is not clickable, takes no focus and traversal skips it.
- `static MenuFlyoutItemEntry MenuFlyoutItem(ContentSlot text, Action onClick, IconSlot? icon = null, string? accelerator = null, Func<bool>? isEnabled = null)`: A menu item that runs an action when it is clicked or invoked from the keyboard; the menu then closes.
- `static MenuFlyoutItemEntry MenuFlyoutItem(Func<string> text, Action onClick, IconSlot? icon = null, string? accelerator = null, Func<bool>? isEnabled = null)`: A menu item whose label follows the state it reads, including language changes while open.
- `static MenuFlyoutSeparatorEntry MenuFlyoutSeparator()`: A line between groups of menu entries.
- `static MenuFlyoutSubItemEntry MenuFlyoutSubItem(ContentSlot text, Func<MenuEntry[]> items, IconSlot? icon = null, Func<bool>? isEnabled = null)`: An entry that opens a submenu whose entries are made each time it opens: recent files, the open windows, where to move something.
- `static MenuFlyoutSubItemEntry MenuFlyoutSubItem(ContentSlot text, IconSlot? icon, Func<bool>? isEnabled, params MenuEntry[] items)`: An entry with an icon that opens a submenu, enabled while `isEnabled` says so.
- `static MenuFlyoutSubItemEntry MenuFlyoutSubItem(ContentSlot text, IconSlot? icon, params MenuEntry[] items)`: An entry with an icon that opens a submenu.
- `static MenuFlyoutSubItemEntry MenuFlyoutSubItem(ContentSlot text, params MenuEntry[] items)`: An entry that opens a submenu: under the pointer after a short rest, or with `Enter`, `Space` or the arrow pointing to the end.
- `static Node Icon(IconSlot icon)`: The icon an application gave a control: a path as `UI.Icon` draws it, an image, or content centred in the icon's square. 16 by 16 logical pixels unless sized, in the inherited foreground colour; an image keeps its own.
- `static Node MenuContent(MenuEntry[] items, Action close, Scope? scope = null, Func<int, bool>? leave = null, MenuPresenter? presenter = null)`: The entries of a menu as a node, for a popup that shows a menu beside something else: the commands below a flyout's row of buttons, the actions under a preview. It has what a menu has inside its surface: the items as the design draws them, the arrows, `Home`, `End` and type-ahead, submenus, and the menu's semantics.
- `static Node TreeChevron(Func<bool> isExpanded, Func<bool>? canExpand = null, Action? toggle = null)`: The tree's expand chevron on its own, for rows of your own (`HierarchyList` with `.ItemNavigation(...)`): pointing to the end edge (left in a right-to-left layout) while `isExpanded` is false, and down while true.
- `static OverflowRowNode<T> OverflowRow<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, Node> template, Func<OverflowRowNode<T>, Node> overflowButton, OverflowEdge edge = OverflowEdge.End, Node? leading = null, Func<T, int>? overflowOrder = null, Func<T, bool>? isSeparator = null) where TKey : notnull`: A row that shows as many items as fit and hides the rest behind a button, whose menu the caller fills from `OverflowRowNode`: a toolbar, a trail, a line of filters.
- `static PopupNode ShowPopup(Func<bool> when, Func<Node> content, PopupOptions? options = null)`: Shows a popup while a condition holds: content of its own beside an anchor (the enclosing node, by default), on a surface that may extend past the window. It opens when the condition becomes true and is torn down, with its state, when it becomes false; see `Fuju.PopupNode` for focus, keyboard and dismissal.
- `static RadioMenuFlyoutItemEntry RadioMenuFlyoutItem(ContentSlot text, Func<bool> isSelected, Action select, IconSlot? icon = null, string? accelerator = null, Func<bool>? isEnabled = null)`: A menu item of a group of which one is selected, bound as `RadioButton` is.
- `static RelativePanelLayout RelativePanel(params scoped ReadOnlySpan<Node> children)`: A container that places and sizes its children relative to its own edges and to sibling nodes.
- `static RowLayout Row(params scoped ReadOnlySpan<Node> children)`: A container that places its children from the start edge to the end edge: left to right, or right to left in mirrored layout.
- `static RowLayout ValidationMessage(Func<Validation> validation)`: A validation message by itself, for a control other than a text box: the row a box shows below it with `.Validation(...)`, an icon of the state and the message. It takes no room for `Validation.None`.
- `static ScrollViewNode ScrollView(Node content, ScrollAxes axes = ScrollAxes.Vertical)`: A scrolling container that shows its content through a clipped viewport. It scrolls where its own size is limited, so give it `.Grow()` in a column or a fixed size.
- `static SelectionIndicatorNode SelectionIndicator(Node content, Func<Node?> item, Orientation orientation = Orientation.Vertical, SelectionIndicatorPresenter? presenter = null)`: As `UI.SelectionIndicator`, on the item `item` returns: for items that are not `.Selectable(...)`, or when the bar shows another node than the selected one (its closed parent, say).
- `static SelectionIndicatorNode SelectionIndicator(Node content, Orientation orientation = Orientation.Vertical, SelectionIndicatorPresenter? presenter = null)`: Shows a bar on the selected item of `content` that slides to the next one selected: what marks the current page in a sidebar or the current tab in a strip. The items are those made `.Selectable(...)`, in any container: a `Column`, `For`, a `ScrollView`, a lazy `List`, or several of them.
- `static ShowNode Show(Func<bool> when, Func<Node> then, Func<Node>? otherwise = null)`: Shows a subtree while a condition holds. It is created when the condition becomes true and destroyed, with its state, when it becomes false.
- `static SpacerNode Spacer()`: An empty node that takes a row's or column's free space (a grow factor of one).
- `static SplitGripNode SplitGrip(Func<float> size, Action<float> resize, Orientation orientation = Orientation.Horizontal, Func<float>? minimum = null, Func<float>? maximum = null, bool resizesEnd = false)`: The grip of a `UI.SplitPanel` on its own, for a layout of another shape: three panes, a panel at the edge of a grid. It changes one size, which the application keeps, as the pointer drags it or the keyboard moves it.
- `static SplitPanelNode SplitPanel(Node start, Node end, Func<float> startMinimum, Func<float> endMinimum, Orientation orientation = Orientation.Horizontal, Func<float>? position = null, Action<float>? setPosition = null)`: A split panel whose least pane sizes follow the state they read, for a pane that shows pages of different widths; otherwise as `UI.SplitPanel`. When a minimum grows past the pane's size the pane grows with it, and takes its own size again when the minimum shrinks.
- `static SplitPanelNode SplitPanel(Node start, Node end, Orientation orientation = Orientation.Horizontal, float startMinimum = 0f, float endMinimum = 0f, Func<float>? position = null, Action<float>? setPosition = null)`: Two panes side by side (or one above the other) with a divider between them that the pointer drags and the keyboard moves; the start pane keeps its own size and the end pane takes the rest.
- `static StackLayout Stack(params scoped ReadOnlySpan<Node> children)`: A container that places its children on top of each other, later ones in front.
- `static TableViewColumn<T> TableViewColumn<T>(ContentSlot header, Func<T, Node> cell, GridTrack? width = null)`: A column of `UI.TableView`: its header, the node each row shows in it, and its width. Name the row's type in the cell's lambda, which is how the column learns it: `TableViewColumn("Name", (Order o) => Text(o.Name), Star)`.
- `static TableViewNode<T, TKey> TableView<T, TKey>(Func<IEnumerable<T>> rows, Func<T, TKey> key, Func<IEnumerable<TableViewColumn<T>>> columns) where TKey : notnull`: A table whose columns come from a tracked function, so that they can be added, removed, shown, hidden and put in another order while the table is open; otherwise as `UI.TableView`.
- `static TableViewNode<T, TKey> TableView<T, TKey>(Func<IEnumerable<T>> rows, Func<T, TKey> key, params TableViewColumn<T>[] columns) where TKey : notnull`: A table: rows from a keyed source under a header of columns, creating only the rows and cells in or near view, so that it stays fast over hundreds of thousands of rows and dozens of columns.
- `static TextEditorNode PasswordBox(Func<string> password, Action<string> onChanged)`: A password box: the text is shown as bullets (U+25CF), cannot be copied or cut, is moved through as one word, and input methods are told it is a password.
- `static TextEditorNode PasswordBox(string password = "")`: A password box holding its own text.
- `static TextEditorNode TextArea(Func<string> text, Action<string> onChanged)`: A multi-line text box that wraps its lines, bound two ways to a value. `Enter` inserts a line break.
- `static TextEditorNode TextArea(InlineDocument document, Func<InlineTokenContext, Node> render)`: A multi-line editor with interactive inline objects, such as mentions in a message.
- `static TextEditorNode TextArea(TextDocument document)`: A multi-line text box that edits a `Fuju.TextDocument` in place, for large documents: a keystroke changes one line of the document and nothing is rebuilt as a string. The document reports each change (`TextDocument.TextChanged`) and is tracked state; its undo history is shared by every text area showing it. `TextArea(() => Notes, v => Notes = v)` remains the simple form for text of ordinary size.
- `static TextEditorNode TextArea(string text = "")`: A multi-line text box holding its own text.
- `static TextEditorNode TextField(Func<string> text, Action<string> onChanged)`: A single-line text box in Fluent's look, bound two ways to a value.
- `static TextEditorNode TextField(InlineDocument document, Func<InlineTokenContext, Node> render)`: A single-line editor with interactive inline objects, such as the recipients of a message.
- `static TextEditorNode TextField(string text = "")`: A single-line text box holding its own text, starting with `text`.
- `static TextNode Text(Func<string> content)`: Text that follows a tracked function: it is set again whenever state the function read changes.
- `static TextNode Text(InlineFragment fragment, Func<InlineToken, Node> render)`: Shows a snapshot of text and tokens. Each token is an inline object with its own node.
- `static TextNode Text(params TextSpan[] spans)`: One paragraph (or several, at line breaks) of rich text: spans with their own weight, slant, size, colour and decorations, and links.
- `static TextNode Text(string content)`: Text that does not change: one or more paragraphs, laid out as `Fuju.TextNode` describes.
- `static TextSpan Span(Func<string> text)`: A span whose text follows a tracked function; the node lays out again when it changes.
- `static TextSpan Span(string text)`: A span of fixed text, for `UI.Text`.
- `static ToggleMenuFlyoutItemEntry ToggleMenuFlyoutItem(ContentSlot text, Func<bool> isChecked, Action<bool> setChecked, IconSlot? icon = null, string? accelerator = null, Func<bool>? isEnabled = null)`: A menu item with a check mark, bound as `CheckBox` is.
- `static TreeViewNode<T, TKey> TreeView<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, CancellationToken, Task<IEnumerable<T>>> loadChildren, Func<T, Node> content, Func<T, bool>? hasChildren = null) where TKey : notnull`: A tree whose children are loaded asynchronously, the first time an item is expanded, with a progress ring under it meanwhile; see `UI.TreeView`.
- `static TreeViewNode<T, TKey> TreeView<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>?> children, Func<T, Node> content, Func<T, bool>? hasChildren = null) where TKey : notnull`: A tree: WinUI's `TreeView` over a keyed hierarchy, creating only the rows in or near view (a lazy list of the visible rows, `Fuju.HierarchyListNode`), so that it stays fast over millions of items.
- `static ViewboxNode Viewbox(Node child)`: A container that scales its single child uniformly to fit the space it is given, keeping its aspect ratio.
- `static WindowNode ShowWindow(Func<bool> when, Window window, Action? closed = null)`: Shows a desktop window while a condition holds: it opens when the condition becomes true and closes, with its tree, when it becomes false, when this node leaves the tree, or when the window that declares it closes. See `Fuju.WindowNode`.
- `static WrapLayout Wrap(params scoped ReadOnlySpan<Node> children)`: A container that places its children from the start edge and wraps them onto new lines when they no longer fit; `.Orientation(Orientation.Vertical)` flows top to bottom instead.


## UiDateFormats

`sealed class UiDateFormats`

Gregorian dates and times for a locale, independent of the process culture. Month and weekday names, long dates and day periods use the interface language. Numeric dates and week starts use the region.

**Constructors**

None that is public or protected.

**Properties**

- `DateTimeFormatInfo Format { get; }`: Read-only Gregorian format data for use with DateOnly, TimeOnly and DateTime. Every standard format that depends on a culture is the locale's: dates (`d`, `D`), a month and day (`M`), a year and month (`Y`), times without and with seconds (`t`, `T`), on the 12 or 24-hour clock in use, and both together (`f`, `F`, `g`, `G`). Digits are written as ASCII (`UiDateFormats.LocalizeDigits`).
- `string AbbreviatedDatePattern { get; }`: A short, written date with the year, abbreviated month and day.
- `string AbbreviatedMonthDayPattern { get; }`: A day of a year that is known from around it: the abbreviated month and the day, as on a chart's axis.
- `string AbbreviatedYearMonthPattern { get; }`: A month with its year, the month abbreviated.
- `string DayName { get; }`: The word for a day.
- `string DayPeriodName { get; }`: The words for the part of the day a 12-hour clock says, AM or PM.
- `string HourName { get; }`: The word for an hour.
- `string MinuteName { get; }`: The word for a minute.
- `string MonthName { get; }`: The word for a month.
- `string YearName { get; }`: The word for a year, as a field that has none yet is labelled.

**Methods**

- `string LocalizeDigits(string text)`: Replaces ASCII digits in a formatted date, time or calendar label with the region's digits. The .NET formatters write ASCII digits even with a custom `Globalization.DateTimeFormatInfo`.
- `string LongDate(DateOnly date, bool weekday = false)`: Writes a date with its month name, optionally including the weekday.
- `string NarrowDayName(DayOfWeek day)`: The narrow calendar heading for a weekday.
- `string ShortDate(DateOnly date)`: Writes a numeric Gregorian date in the region's order and digits.
- `string TimePattern(bool use24HourClock)`: The hours and minutes pattern for a choice of clock, including the position of the day period.


## UiLocale

`sealed class UiLocale`

Language and formatting preferences for a window or a subtree. Provide a choice with `node.Provide(UiLocale.Key, choice)`. A signal lets the user change it while the window is open.

**Constructors**

- `UiLocale(string language, string? region = null, bool? use24HourClock = null)`: Chooses an interface language, optionally also the locale for numeric dates and the hour cycle.

**Properties**

- `NumberFormatInfo Numbers { get; }`: How the region writes numbers, read only, for use with `Double.ToString` and `Double.TryParse`: the separators, the size of each group of digits (12,34,567 in India), the minus sign, and the place and spacing of the percent sign (`P`). These work in invariant-globalization builds too. Digits are written as ASCII: `UiLocale.FormatNumber` writes a number to show.
- `UiDateFormats Dates { get; }`: The Gregorian date and time formats. These work in invariant-globalization builds too.
- `bool IsRightToLeft { get; }`: Whether the language's script runs from right to left.
- `bool Use24HourClock { get; }`: Whether to show a 24-hour clock.
- `static ContextKey<UiLocale> Key { get; }`: The key to provide for a subtree. Read `UiLocale.Current` for the resolved choice.
- `static UiLocale Current { get; }`: The resolved choice where this code runs, tracked in a binding or semantic description. Capture it on the UI thread to format a message later. In a synchronous event use `UiLocale.At` with its node.
- `static UiLocale System { get; }`: Follows the user's language preferences, region and choice of clock.
- `string Language { get; }`: The effective interface language tag.
- `string Region { get; }`: The locale whose numeric formats are used.

**Methods**

- `UiLocale With24HourClock(bool? use24HourClock)`: Changes only the clock. Null restores the user's choice.
- `UiLocale WithLanguage(string? language)`: Changes only the requested language. Null restores the platform's language list.
- `UiLocale WithRegion(string? region)`: Changes the formatting locale. Null restores the platform's region and numeric date pattern.
- `static UiLocale At(Node node)`: The resolved choice at a mounted node, including a popup's declaring subtree.
- `static UiLocale FromPreferences(string[] languages, string? region = null, bool? use24HourClock = null, string? shortDatePattern = null)`: Captures the preferences reported by a platform, in order. The first language supplies the region when the platform cannot report one separately. The optional short date is a Gregorian numeric pattern in .NET custom date format notation.
- `static string PluralCategory(string language, int count)`: The CLDR cardinal plural category of an integer in a translation's language.
- `string FormatCompact(double value, int decimals = 1)`: Writes a large number briefly, with the unit the interface language abbreviates it by: 12.9K in English, 1.3万 in Chinese, 12,9 Mio. in German, for a chart's axis or a count beside an icon. A number below the first unit, and one the language has no unit for (12.900 in German), is written whole. The unit's word is the language's; separators and digits are the region's.
- `string FormatNumber<T>(T value, string? format = null) where T : IFormattable`: Writes a number as the region does, in its digits: `UiLocale.Numbers` applied to a .NET format string (`N0` for 1,234, `P0` for 46%, `0.##`), without a separator where the region writes a short number without one (2500 but 10.000 in Spain), and a percent sign that stays on the number's line.
- `string MatchLanguage(string[] supported, string fallback)`: Selects the first supported translation in the user's order of preference, trying the more specific tags first for each preference. Returns `fallback` if none matches.


## UriLauncher

`static class UriLauncher`

Opens a URI in the program the system has for it: a web address in the user's default browser, a `mailto:` address in the mail program.

**Properties**

- `static bool IsSupported { get; }`: Whether the system can open URIs for the running application: always on macOS, Windows and the web; on Linux with a desktop portal on the session bus or `xdg-open` installed.

**Methods**

- `static Task<bool> Open(Uri uri)`: Opens an `http`, `https` or `mailto` URI in the system's program for it.
- `static Task<bool> Open(Uri uri, params scoped ReadOnlySpan<string> schemes)`: Opens a URI of one of the schemes the caller allows in the system's program for it.
- `static Task<bool> Open(string uri)`: Opens an `http`, `https` or `mailto` URI, given as text, in the system's program for it.
- `static Task<bool> Open(string uri, params scoped ReadOnlySpan<string> schemes)`: Opens a URI, given as text, of one of the schemes the caller allows in the system's program for it.


## Validation

`readonly struct Validation : IEquatable<Validation>`

A text box's validation: a state and the message shown below the box, as Fluent 2's `Field` shows its `validationMessage`. WinUI has no validation of its own; this is the Fluent 2 design.

**Properties**

- `ContentSlot? MessageContent { get; }`: What is shown as the message: a text or other content; `null` for `Validation.None`.
- `IconSlot? Icon { get; }`: The icon before the message, or `null` for the state's own.
- `ValidationState State { get; }`: The state.
- `static Validation None { get; }`: No validation message: the box looks as it does without one.
- `string Message { get; }`: The message; empty for `Validation.None` and for content without a name.

**Methods**

- `bool Equals(Validation other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Validation Error(ContentSlot message, IconSlot? icon = null)`: An error: the value is not acceptable, for the reason the message gives.
- `static Validation Success(ContentSlot message, IconSlot? icon = null)`: A confirmation that the value is good.
- `static Validation Warning(ContentSlot message, IconSlot? icon = null)`: A warning about an acceptable value.

**Operators**

- `static bool operator !=(Validation left, Validation right)`: Whether two validations differ.
- `static bool operator ==(Validation left, Validation right)`: Whether two validations are equal.


## ValidationState

`enum ValidationState : byte`

What a text box's validation message says about its value; see `Fuju.Validation`.

**Fields**

- `Error = 1`: The value is not acceptable: the frame's border turns red and the message is red.
- `None = 0`: No message.
- `Success = 3`: The value was checked and is good.
- `Warning = 2`: The value is acceptable but deserves a look.


## VectorPaint

`sealed class VectorPaint : IEquatable<VectorPaint>`

How a shape in a colour vector path is filled: a solid colour, a linear gradient, or a radial gradient, each with an optional opacity multiplier.

**Constructors**

None that is public or protected.

**Methods**

- `VectorPaint WithOpacity(float opacity)`: Returns this paint with its alpha multiplied by `opacity` (clamped to [0, 1]).
- `bool Equals(VectorPaint? other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static VectorPaint LinearGradient(Point start, Point end, params GradientStop[] stops)`: A linear gradient in path units (`gradientUnits="userSpaceOnUse"`, pad spread).
- `static VectorPaint RadialGradient(Point center, float radius, params GradientStop[] stops)`: A circular radial gradient in path units (`gradientUnits="userSpaceOnUse"`, pad spread).
- `static VectorPaint RadialGradient(float a, float b, float c, float d, float e, float f, params GradientStop[] stops)`: A radial gradient mapped from the unit circle (`cx=0, cy=0, r=1`) to path units by the affine transform `x = a*u + c*v + e`, `y = b*u + d*v + f` (SVG `gradientTransform`).
- `static VectorPaint Solid(Color color)`: A solid colour fill.


## VectorPath

`sealed class VectorPath : IEquatable<VectorPath>`

An immutable vector shape: contours of straight lines and quadratic and cubic Bézier curves, filled with `PaintContext.FillPath` or stroked with `PaintContext.StrokePath` and drawn by `UI.Icon`. Built with a `Fuju.PathBuilder` or parsed from SVG path data with `VectorPath.Parse`.

**Constructors**

None that is public or protected.

**Fields**

- `static readonly Rect DefaultViewBox`: The box a path is designed in unless it says otherwise: 16 by 16 units at the origin, the size of Fluent's small icons.

**Properties**

- `FillRule FillRule { get; }`: The fill rule `PaintContext.FillPath` uses. Strokes are always filled with `FillRule.NonZero`.
- `ReadOnlySpan<byte> Commands { get; }`: The commands, one `Rasterization.OutlineVerb` value per byte (bytes rather than the enumeration, as `OutlineRasterizer.Append` takes them): moves, lines, quadratic and cubic curves and closes.
- `ReadOnlySpan<float> Coordinates { get; }`: The commands' coordinates in order, x before y: two for a move or line, four for a quadratic curve, six for a cubic one.
- `Rect Bounds { get; }`: The smallest rectangle that holds every line and curve of the path, in path units (curves by their extent, not their control points). Empty for a path that draws nothing. A stroke reaches half its width beyond it.
- `Rect ViewBox { get; }`: The box the path was designed in, in path units, which an icon scales to fit its node: `VectorPath.DefaultViewBox` (16 by 16) unless set with `VectorPath.WithViewBox`. As SVG's `viewBox`.
- `bool IsColor { get; }`: Whether this path holds embedded multi-colour fills or gradients rather than a single tintable shape.
- `bool IsEmpty { get; }`: Whether the path has no lines or curves.
- `bool MirroredWhenRightToLeft { get; }`: Whether an icon showing the path mirrors it horizontally, about the middle of its `VectorPath.ViewBox`, in a right-to-left layout: true for shapes that point along the reading direction, such as `Glyphs.ChevronEnd`. As WinUI's `MirroredWhenRightToLeft`.
- `int CommandCount { get; }`: The number of commands, counting each move, line, curve and close.

**Methods**

- `VectorPath WithFillRule(FillRule fillRule)`: The same geometry with another fill rule.
- `VectorPath WithMirroredWhenRightToLeft(bool mirrored = true)`: The same geometry with `VectorPath.MirroredWhenRightToLeft` set as given. Shares the geometry and its cached rasterisations.
- `VectorPath WithViewBox(Rect viewBox)`: The same geometry with a different `VectorPath.ViewBox`. Shares the geometry and its cached rasterisations.
- `bool Contains(Point point)`: Whether a point in path units lies inside the path's fill.
- `bool Equals(VectorPath? other)`: Whether two paths have the same geometry, view box and mirroring.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static VectorPath FromEncoded(ReadOnlySpan<byte> data, Rect viewBox, bool mirroredWhenRightToLeft = false)`: Decodes a path from the compact form that `tools/icons/fluent-icons.cs` writes, on the given view box.
- `static VectorPath FromEncoded(ReadOnlySpan<byte> data, float viewBoxSize, bool mirroredWhenRightToLeft = false)`: Decodes a path from the compact form that `tools/icons/fluent-icons.cs` writes, the form `Fuju.Glyphs` and the Fuju.Icons.Fluent package store their icons in, on a square view box of the given size at the origin.
- `static VectorPath FromEncodedColor(ReadOnlySpan<byte> data, Rect viewBox, bool mirroredWhenRightToLeft = false)`: Decodes a multi-colour or gradient vector path from the compact encoding written by `tools/icons/fluent-icons.cs`, on `viewBox`.
- `static VectorPath FromEncodedColor(ReadOnlySpan<byte> data, float viewBoxSize, bool mirroredWhenRightToLeft = false)`: Decodes a multi-colour or gradient vector path from the compact encoding written by `tools/icons/fluent-icons.cs`, on a square view box of `viewBoxSize`.
- `static VectorPath Parse(string data, FillRule fillRule = FillRule.NonZero)`: Parses SVG path data, such as `"M4 8l3 3 5-6"`.


## ViewboxNode

`sealed class ViewboxNode : Node`

A container that scales its single child uniformly to the space it is given. Created with `UI.Viewbox`.

**Constructors**

None that is public or protected.

**Properties**

- `Align HorizontalContentAlignment { get; set; }`: How the scaled child is placed horizontally in the content box: start, centre or end, following the layout direction. `Align.Center` by default; `Align.Stretch` centres and `Align.Baseline` is the start.
- `Align VerticalContentAlignment { get; set; }`: How the scaled child is placed vertically in the content box. `Align.Center` by default; `Align.Stretch` centres and `Align.Baseline` is the start.
- `Node? Child { get; set; }`: The single child scaled by this viewbox, or `null` for none.
- `Stretch StretchMode { get; set; }`: How the child is scaled to the available space. `Stretch.Uniform` by default; `Stretch.Fill` is not supported because a viewbox scales uniformly.
- `StretchDirection StretchDirectionMode { get; set; }`: Whether the child may scale up, down, or both. `StretchDirection.Both` by default.
- `float AppliedScale { get; }`: The uniform scale factor computed by the last layout pass.

**Methods**

- `protected override Node? HitTestChildren(float lx, float ly)`: (Inherited documentation.)
- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)


## Window

`sealed class Window`

Describes a window an application wants: its title, initial size and content.

**Constructors**

- `Window(string title, Func<Node> content)`: Describes a window of the default size.
- `Window(string title, Size size, Func<Node> content)`: Describes a window.

**Fields**

- `static readonly Size DefaultSize`: The initial content size used when none is given, in logical pixels.

**Properties**

- `AppWindow? Control { get; init; }`: The window's size, position and state as application state; one is created for it if none is given.
- `Backdrop Backdrop { get; init; }`: What shows behind the content, per system (see `Fuju.Backdrop`). With no `Window.Background`, the window is cleared to transparent when the backdrop is `Backdrop.Transparent` or the platform shows the material stated for its system, so that the material (or the desktop) shows where the content does not paint; otherwise to the background colour, as for a solid backdrop.
- `Color? Background { get; init; }`: The colour the window is cleared to behind its content, or `null` (the default) for the theme's `ThemeColors.WindowBackground`, which follows light and dark.
- `Func<Node> Content { get; }`: Creates the root node.
- `Func<Task<bool>>? CanCloseAsync { get; init; }`: `Window.CanClose` as a conversation: asked in the window's scope, so it can show a dialog and await the answer (`CanCloseAsync = async () => await Dialog.Show(...) != ContentDialogResult.None`); the window closes if the task's result is `true`. A request that arrives while the question is being asked waits for the same answer instead of asking again. A failure goes to `App.OnUnhandledException` and keeps the window open.
- `Func<bool>? CanClose { get; init; }`: Asked before the window closes at anyone's request but the application's own tree: the user's (its close button, Alt+F4, Cmd+W), the application's (`AppWindow.Close`, `App.Quit`) and the system's (Cmd+Q or the Dock's Quit on macOS, a log-off on Windows). Returning `false` keeps it open. `null` (the default) lets it close. For a question that waits for the user, such as a dialog asking to save, use `Window.CanCloseAsync` instead; a window has one or the other.
- `LayoutDirection Direction { get; init; }`: The initial layout direction. When omitted it follows the interface language.
- `Point WindowButtonsOffset { get; init; }`: With a custom title bar (`Window.TitleBar`), how far the system's own window buttons move from where the system puts them, in logical pixels: `Point.X` inward from the edge they sit at, `Point.Y` downward; see `WindowOptions.WindowButtonsOffset`. Zero (the default) leaves them where they are. On macOS it moves the traffic lights, and `AppWindow.TitleBarInsets` follows them; elsewhere it does nothing.
- `Point? Position { get; init; }`: Where the content opens; see `WindowOptions.Position`. Centred by default.
- `Size MaxSize { get; init; }`: The largest content size the user may resize to, in logical pixels; zero in a direction for no limit.
- `Size MinSize { get; init; }`: The smallest content size the user may resize to, in logical pixels; zero in a direction for no limit.
- `Size Size { get; }`: The initial content size, in logical pixels.
- `TitleBarStyle TitleBar { get; init; }`: Who draws the title bar; see `TitleBarStyle.Custom` and `.WindowDrag()`.
- `WindowState State { get; init; }`: How the window opens: normally, maximised, minimised or full screen.
- `bool AlwaysOnTop { get; init; }`: Whether the window stays above windows that are not.
- `bool EdgeToEdge { get; init; }`: Whether the content fills the whole window, under the system bars, a display cutout and an on-screen keyboard, instead of the part clear of them. `false` (the default) lays the content out inside the safe area and above the keyboard, with the background behind the rest; `true` leaves keeping clear of them to the content, through `AppWindow.SafeAreaInsets` and `AppWindow.KeyboardInsets`. Only systems with such bars (Android, iOS) have a safe area; elsewhere the content always fills the window.
- `bool Hidden { get; init; }`: Opens the window hidden: it is open, its content is built and its code runs, but it is not on the screen until `AppWindow.Show` or `AppWindow.Activate`; `AppWindow.IsVisible` is `false` until then. The `Window.State` and remembered placement apply when it is first shown. `false` by default.
- `bool HidesOnClose { get; init; }`: Whether the user's request to close the window (its close button, Alt+F4, Cmd+W, the taskbar's or the window manager's Close) hides it instead (`AppWindow.Hide`): the window stays open, with its content and state, until the application shows it again or closes it. `Window.CanClose` and `Window.CanCloseAsync` are not asked then, because nothing closes. `AppWindow.Close`, `App.Quit` and the system's requests to quit the application (Cmd+Q on macOS, a log-off on Windows) still close it, asking them first. `false` by default.
- `bool ShowInactive { get; init; }`: Opens the window without taking the keyboard focus; see `WindowOptions.ShowInactive`.
- `string Title { get; }`: The window title.
- `string? Language { get; init; }`: The language of the window's text, as a BCP 47 tag such as `"ja"`, `"zh-Hans"` or `"en-GB"`; `null` (the default) for the user's own language as the system reports it.
- `string? PlacementKey { get; init; }`: A name under which the window's position, size and state are remembered across runs; see `WindowOptions.PlacementKey`. `null` remembers nothing.


## WindowExtension

`abstract class WindowExtension`

What a feature keeps per window, attached through a `Fuju.WindowExtensionSlot`, when it needs to hear about the window's frames and life: it overrides only the calls it uses.

**Constructors**

- `protected WindowExtension()`: Creates an extension.

**Methods**

- `virtual void OnAfterLayout()`: Called after layout and before painting.
- `virtual void OnAfterPaint()`: Called after painting the scene and before presenting.
- `virtual void OnBeforePaint()`: Called before painting the window's node tree.
- `virtual void OnClosed()`: Called when the window has closed and its tree has been torn down.
- `virtual void OnClosing()`: Called when the window begins closing, before `WindowHost.IsClosed` becomes true.
- `virtual void OnDirectionChanged()`: Called when the window's layout direction changes.
- `virtual void OnFocusChanged(bool focused)`: Called when the window's keyboard focus changes.
- `virtual void OnFrameStart(TimeSpan timestamp)`: Called at the start of a frame before the animation clock advances.
- `virtual void OnKeyDown(in KeyEvent keyEvent)`: Called for every key pressed (and repeated) in the window, before any node hears of it, whether or not one handles it later. Keys a popup of the window holds the keyboard for go to the popup's window.
- `virtual void OnMoved()`: Called when the window moves.
- `virtual void OnPointerPressed(in PointerEvent pointerEvent)`: Called for every press of a pointer in the window (any button of a mouse or a pen, a finger landing), before any node hears of it: a handler that handles it later, or a popup that a press outside closes, does not hide it. What a control that closes itself on a press outside it, as WinUI's swipe control does, listens to; the press's node is `WindowHost.HitTest` at its position. A press inside one of the window's popups goes to the popup's window.
- `virtual void OnResized(Size size)`: Called when the window's size changes.
- `virtual void OnSafeAreaChanged()`: Called when the window's safe-area or on-screen keyboard insets change.
- `virtual void OnStateChanged(WindowState state)`: Called when the window state changes.
- `virtual void OnThemeChanged()`: Called when the window's theme changes.


## WindowExtensionSlot<T>

`sealed class WindowExtensionSlot<T> where T : class`

The key of something a feature keeps per window, such as the stack of a window's toasts: one static instance per feature (`static readonly WindowExtensionSlot<MyState> s_slot = new();`), read with `WindowHost.GetOrCreateExtension`. There is no global registry: a feature an application never uses leaves no slot and no type behind in a Native AOT binary.

**Constructors**

- `WindowExtensionSlot()`


## WindowHost

`sealed class WindowHost : IWindowEvents`

The window's semantic tree: connecting it to the platform, flushing it after frames, popups' share in it.

**Constructors**

None that is public or protected.

**Properties**

- `AnimationClock Clock { get; }`: The clock that advances this window's animations and transitions.
- `AppWindow AppWindow { get; }`: The window as application code sees it (see `Fuju.AppWindow`), created the first time it is read; it is `Window.Control` when the description has one. A popup's is the one of the window that opened it.
- `IClipboard? Clipboard { get; }`: The system clipboard, or `null` where the platform has none.
- `IPlatformWindow Window { get; }`: The platform window.
- `IReadOnlyList<WindowHost> OpenPopupHosts { get; }`: The popups this window has open now, in the order they opened.
- `ITextSystem TextSystem { get; }`: The text system of the window's platform: what a node lays its text out with (a layout pass gives the same one, `LayoutPass.TextSystem`), here for one that lays text out outside a pass, as an editor given a key before its first frame does. Windows of one platform share it.
- `LayoutDirection Direction { get; set; }`: The layout direction of the whole window: what the root inherits, and with it every node that does not set its own. Starts as `Window.Direction`; changing it lays the tree out again. `LayoutDirection.Inherit` counts as left to right.
- `Node? FocusedNode { get; }`: The node that has focus in this window, if any.
- `Node? LastFocused { get; }`: The node that last had focus and is still in the window: where focus goes back to when an overlay closes.
- `Node? Root { get; }`: The root of the tree, or `null` once the window is closed.
- `PixelSize PixelSize { get; }`: The size of the window's surface in device pixels, as the platform reports it.
- `ReadOnlySpan<Node> OverlayRoots { get; }`: The roots of the window's overlays (a dialog with its smoke, the toasts), bottom first, for tools that look at everything the window shows (`UITest`, accessibility).
- `Scope RootScope { get; }`: The scope of the window's tree: what is started in it lives as long as the window.
- `Size Size { get; }`: The content size in logical pixels.
- `SystemAppearance SystemAppearance { get; }`: The system's appearance and settings as the platform last reported them: the caret's blink period, the hover and long-press times, the text scale, among others (default before the window opens or after it closes). A node that draws its own caret or times its own gestures reads it when it uses a value, since the user may change it while the application runs. Not tracked.
- `TextEditingConvention EditingConvention { get; }`: The text editing conventions the window follows: `TextEditingConvention.Mac` where the platform's shortcuts use `Command` (macOS, iOS, the web on Apple's systems), else `TextEditingConvention.Windows`.
- `Theme Theme { get; }`: The theme of the window: `Theming.AppTheme`'s choice for the system's appearance. Subtrees can use another with the `.Theme(...)` modifier.
- `WindowHost TopLevel { get; }`: The top-level window this one belongs to: itself, or for a popup the window its chain of owners starts at.
- `WindowHost? Owner { get; }`: For a popup, the window that opened it (a window or another popup); otherwise `null`.
- `bool CanOpenWindows { get; }`: Whether the application can open another window now (`IPlatform.SupportsMultipleWindows`): `false` on an iPhone and on an Android phone showing one application, where the window fills the screen. There a window declared with `UI.ShowWindow` does not open and `WindowHost.OpenWindow` throws, so an application offers another way to what such a window shows.
- `bool IsClosed { get; }`: Whether the window has closed.
- `bool IsFocused { get; }`: Whether the window has keyboard focus: it is the window that receives key presses.
- `bool IsPopup { get; }`: Whether this window is a popup.
- `bool IsShowing { get; }`: Whether the window's tree has been built and mounted: nodes mounted from now on enter.
- `bool ReducesTransparency { get; }`: Whether translucent surfaces in this window fall back to solid fills: the system's reduced-transparency setting, or `AppTheme.ReducesTransparency` when set.
- `float Scale { get; }`: Device pixels per logical pixel.
- `static WindowHost? Current { get; }`: The current scope's window or the window whose event is being handled. Code in a popup sees the popup itself. After its scope ends, a continuation sees the original `WindowHost.TopLevel` window if still open. Returns `null` outside any window.

**Events**

- `event Action<WindowHost>? Closed`: Raised once the window is gone and the tree has been torn down.

**Methods**

- `AccessibleElement? ReadAccessibility()`: Reads the window's semantic tree as assistive technologies see it, activating it if no assistive technology has yet: for testing an application's accessibility without one (Fuju.Testing's `UITest.Accessibility`). Returns `null` when the application does not keep accessibility or the platform has none. Once activated, the tree is kept current as if an assistive technology were attached.
- `FrameHit HitTestFrame(Point position)`: (Inherited documentation.)
- `Node? HitTest(Point point)`: The deepest visible node under a point in logical window coordinates, if any.
- `Rect ReadTextBounds(int start, int length)`: (Inherited documentation.)
- `T GetOrCreateExtension<T>(WindowExtensionSlot<T> slot, Func<T> factory) where T : class`: Returns what is kept in `slot` for this window, making it with `factory` on first use.
- `T GetOrCreateExtension<T>(WindowExtensionSlot<T> slot, Func<WindowHost, T> factory) where T : class`: Returns what is kept in `slot` for this window, making it with `factory` on first use.
- `T? GetExtension<T>(WindowExtensionSlot<T> slot) where T : class`: Returns what is kept in `slot` for this window, or `null` if nothing is yet.
- `WindowHost OpenWindow(Window description)`: Opens a new top-level window on the same platform as this window. Unlike a window declared with `UI.ShowWindow`, it is independent of this window's lifetime and stays open if this window closes; when an `Fuju.App` session is running, it is tracked alongside the application's other windows. Opened from a window on another platform than the application's (`App.OpenMainWindow`), it is closed when the application ends but, like that window, is outside the application's lifetime.
- `bool MoveFocus(bool backward = false)`: Moves focus to the next (or previous) focusable node in traversal order, as `Tab` does.
- `bool OnKey(in KeyEvent keyEvent)`: (Inherited documentation.)
- `bool OnTextCommand(TextCommand command, bool extendSelection)`: (Inherited documentation.)
- `bool PerformAccessibilityAction(AccessibleElement element, in SemanticActionRequest request)`: Asks an element to perform an action as an assistive technology would (through the same paths as the pointer and the keyboard); whether the element still exists and handled it.
- `int HitTestText(Point point)`: (Inherited documentation.)
- `static WindowHost Open(IPlatform platform, Window description)`: Opens a window and builds its content.
- `string ReadText(int start, int length)`: (Inherited documentation.)
- `void Announce(string message, LiveRegion urgency = LiveRegion.Polite)`: Announces a message to assistive technologies (a screen reader reads it) without moving focus: "Saved", "3 results". Does nothing while no assistive technology is attached.
- `void CancelPress()`: Ends the current press as if the platform had cancelled it: nothing is clicked when it is released.
- `void CancelWake(IAnimator animator)`: Forgets a wait that `WindowHost.WakeAt` started.
- `void Close()`: Closes the window. The tree is torn down when the platform reports it closed.
- `void OnCloseRequested()`: (Inherited documentation.)
- `void OnClosed()`: (Inherited documentation.)
- `void OnCompositionEnd()`: (Inherited documentation.)
- `void OnCompositionStart()`: (Inherited documentation.)
- `void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)`: (Inherited documentation.)
- `void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)`: (Inherited documentation.)
- `void OnEffectSupportChanged()`: (Inherited documentation.)
- `void OnFocusChanged(bool focused)`: (Inherited documentation.)
- `void OnFrame(TimeSpan timestamp)`: (Inherited documentation.)
- `void OnLocaleChanged()`: (Inherited documentation.)
- `void OnMaterialSupportChanged()`: (Inherited documentation.)
- `void OnMoved()`: (Inherited documentation.)
- `void OnOcclusionChanged(bool occluded)`: (Inherited documentation.)
- `void OnPinch(in PinchEvent pinchEvent)`: (Inherited documentation.)
- `void OnPlacementChanged()`: (Inherited documentation.)
- `void OnPointer(in PointerEvent pointerEvent)`: (Inherited documentation.)
- `void OnRendererReset()`: (Inherited documentation.)
- `void OnResize(Size size, float scale)`: (Inherited documentation.)
- `void OnSafeAreaChanged()`: (Inherited documentation.)
- `void OnScroll(in ScrollEvent scrollEvent)`: (Inherited documentation.)
- `void OnStateChanged(WindowState state)`: (Inherited documentation.)
- `void OnTextInput(ReadOnlySpan<char> text)`: (Inherited documentation.)
- `void OnTextReplace(int start, int length, ReadOnlySpan<char> text)`: (Inherited documentation.)
- `void OnTextSelect(int anchor, int caret)`: (Inherited documentation.)
- `void ReleaseSubtree(Node subtree, Node? parent)`: Tells the window that a mounted subtree is about to be removed, so that nothing keeps pointing into it: focus leaves it (for `parent`, or where it was before), and so do a press and the pointer. Removing a child does this itself; a control that takes nodes out in its own way calls it first.
- `void RemoveOverlay(Node root)`: Removes an overlay: unmounts its tree; focus inside it goes back to where it was before. A root with an exit (`.Exit(...)`) stays painted, passive as `WindowHost.SetOverlayPassive` makes it, until the exit ends.
- `void SetExtension<T>(WindowExtensionSlot<T> slot, T? value) where T : class`: Keeps `value` in `slot` for this window, or clears the slot for `null`.
- `void SetOverlayPassive(Node root)`: Makes an overlay that is going away (playing its exit) passive: still painted, but no longer hit, modal or holding focus, which goes back to where it was before it was shown.
- `void ShowOverlay(Node root, bool modal)`: Shows a tree over the window's content that inherits from the window; see `WindowHost.ShowOverlay`.
- `void ShowOverlay(Node root, bool modal, Node? origin)`: Shows a tree over the window's content, as a dialog or a toast is: mounts it in the window, lays it out over the whole content in the next frame and paints it above everything shown before.
- `void WakeAt(IAnimator animator, TimeSpan moment)`: Wakes `animator` at a moment of the window's clock: it goes back on the clock in the first frame at or after it.


## WindowInputObserver

`abstract class WindowInputObserver : WindowExtension`

A `Fuju.WindowExtension` that also hears of everything the user does in the window: the pointer, scrolling, a pinch, the keyboard, text and an input method, a drop, and an assistive technology's actions. It only listens: it cannot handle or stop an input, and what the application does by itself (scrolling, moving focus, setting a value) is not reported. It overrides only the calls it uses, and is attached as any extension is (`WindowHost.GetOrCreateExtension`).

**Constructors**

- `protected WindowInputObserver()`: Creates an observer.

**Methods**

- `virtual void OnAccessibilityAction(Node target, SemanticAction action)`: Called when an assistive technology asks an element to do something (a screen reader's click, a new value, a scroll), before the element does it.
- `virtual void OnCompositionEnded()`: Called once the composition is over, however it ended: accepted, given up, or ended because the field or the window lost focus. Every `WindowInputObserver.OnCompositionStarted` is followed by one while the window is open.
- `virtual void OnCompositionStarted()`: Called when an input method has started to compose text in the focused text field.
- `virtual void OnDrop(Node target, Point position)`: Called when the user drops something on a node that takes it, before the node's drop handler runs. A drop nothing takes is not reported, nor is a drag on its way.
- `virtual void OnKey(in KeyEvent keyEvent)`: Called for every key pressed, repeated or released, a modifier key alone included. A key that types gives its text as well (`WindowInputObserver.OnTextInput`).
- `virtual void OnPinch(in PinchEvent pinchEvent)`: Called for every step of a trackpad's pinch or rotation, whether or not anything under the pointer takes it.
- `virtual void OnPointer(in PointerEvent pointerEvent)`: Called for every event of a mouse, a pen or a finger: a press, a release, a move, leaving the window, and a press the system or a drag took over (`PointerEventKind.Cancel`). Fingers that pan or pinch are reported as the pointers they are; the glide after a pan is not an input.
- `virtual void OnScroll(in ScrollEvent scrollEvent)`: Called for every scroll of a wheel or a trackpad, with the momentum the system adds once the fingers have left (`ScrollEvent.IsMomentum`), whether or not anything under the pointer scrolls.
- `virtual void OnTextInput()`: Called when the system's text input edits the focused text field: text typed, accepted by an input method or put in place of other text by it (an autocorrection, a suggestion), or an editing command (an on-screen keyboard's delete key, `Paste` in the system's menu bar or edit menu). The text itself is not given.


## WindowNode

`sealed class WindowNode : Node`

A desktop window that exists while a condition holds. Created with `UI.ShowWindow`.

**Constructors**

None that is public or protected.

**Properties**

- `Window Description { get; }`: What the window is.
- `WindowHost? Window { get; }`: The window's host while it is open, else `null`.
- `bool IsOpen { get; }`: Whether the window is open now.

**Methods**

- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)


## WindowState

`enum WindowState : byte`

How a window is shown: normally, maximised, minimised or full screen.

**Fields**

- `FullScreen = 3`: Covering its whole screen without a frame (on macOS, in a full-screen space of its own).
- `Maximized = 1`: Filling the work area of its screen (on macOS, "zoomed").
- `Minimized = 2`: Minimised to the task bar or the Dock.
- `Normal = 0`: At its own size and position ("restored").


## WindowsBackdrop

`readonly struct WindowsBackdrop : IEquatable<WindowsBackdrop>`

A material on Windows, in Microsoft's vocabulary: which material and, for acrylic, its tint.

**Properties**

- `MaterialTint? AcrylicTint { get; init; }`: For acrylic behind a popup, the tint (`AcrylicBrush.TintColor`, `TintOpacity`, `TintLuminosityOpacity`); `null`, the default, for Fluent's `AcrylicInAppFillColorDefaultBrush` in the theme in effect. A window's acrylic is the system's (`DWMSBT_TRANSIENTWINDOW` takes no tint).
- `WindowsMaterial Material { get; init; }`: The material.
- `static WindowsBackdrop Acrylic { get; }`: Acrylic with the tint of the theme in effect (see `WindowsMaterial.Acrylic`).
- `static WindowsBackdrop Mica { get; }`: Mica (see `WindowsMaterial.Mica`).
- `static WindowsBackdrop MicaAlt { get; }`: Mica Alt (see `WindowsMaterial.MicaAlt`).

**Methods**

- `bool Equals(WindowsBackdrop other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(WindowsBackdrop left, WindowsBackdrop right)`: Whether two backdrops differ.
- `static bool operator ==(WindowsBackdrop left, WindowsBackdrop right)`: Whether two backdrops are equal.


## WindowsMaterial

`enum WindowsMaterial : byte`

Windows' system backdrop materials (Windows 11), by Microsoft's names.

**Fields**

- `Acrylic = 3`: Acrylic: the translucent, blurred material of transient, light-dismiss surfaces (flyouts, menus) and of windows that are not the main one (`DWMSBT_TRANSIENTWINDOW` for a window; behind a popup, WinUI's acrylic recipe with `WindowsBackdrop.AcrylicTint`).
- `Mica = 1`: Mica: an opaque material tinted by the desktop wallpaper, for the base layer of long-lived windows (`DWMSBT_MAINWINDOW`; `MicaBackdrop` in WinUI). Behind a popup it is not offered: the popup gets the solid colour.
- `MicaAlt = 2`: Mica Alt: the more strongly tinted variant, for windows with tabs in the title bar (`DWMSBT_TABBEDWINDOW`; `MicaKind.BaseAlt`). Not offered behind a popup.
- `None = 0`: None: the solid colour.


## WrapLayout

`sealed class WrapLayout : Layout`

A container that places its children one after another along an axis and starts a new line when the next child would not fit. Created with `UI.Wrap`.

**Constructors**

- `WrapLayout()`: Creates an empty wrapping container that flows horizontally.

**Properties**

- `Align ItemAlignment { get; set; }`: How children are placed across their line, unless they set their own alignment.
- `Justify Justification { get; set; }`: How each line's free space along the axis is distributed.
- `Orientation FlowOrientation { get; set; }`: The axis children flow along. Lines follow each other across it.
- `float LineSpacing { get; set; }`: The space between adjacent lines, in logical pixels.
- `float Spacing { get; set; }`: The space between adjacent children in a line, in logical pixels.
- `int LineCount { get; }`: The number of lines as of the last layout.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `void Add(Node child)`: Appends a child.
