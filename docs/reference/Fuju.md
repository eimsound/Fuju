# `Fuju`

Generated from Fuju, Fuju.Icons.Fluent by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`Align`](#align) | How children are placed across a container's axis, on both axes of a `Fuju.StackLayout` or within a grid cell. Horizontally, start and end follow the layout direction. |
| [`App`](#app) | An application. Derive from it, describe the main window in `App.MainWindow`, and start it with `App.Run`. |
| [`AppSession`](#appsession) | A running application session started by `App.Start`, for platforms whose event loop is owned by the host rather than entered through `App.Run`. Disposing it tears down any open windows and restores process-wide state. |
| [`AppSettings`](#appsettings) | The application's settings: small typed values kept across runs in the place each system keeps them (see `Platform.IPlatformSettingsStore`), read and written as tracked state. |
| [`AppWindow`](#appwindow) | An open window as application code sees it: its title, size, position and state as tracked state, and what the window offers the code inside it (closing it, the clipboard, announcements, its backdrop, its title bar, its layout direction and theme, focus). Reach it with `AppWindow.Current` from any code the framework runs for a window (a `Build`, a binding, any event handler, an `await` continuation), or with `AppWindow.Of`. |
| [`AsyncModifiers`](#asyncmodifiers) | Behaviours that start asynchronous work: `.Clickable(async () => ...)` and `.Clickable(command)`. |
| [`AwaitNode<T>`](#awaitnodet) | Shows the state of a `Fuju.Resource` as UI structure: one subtree while it loads, one when it failed, one for its value. Created with `UI.Await`. |
| [`Backdrop`](#backdrop) | What shows behind a window's content, or behind a popup's content shape: the solid colour, nothing (transparent), or a material of a particular system, stated for each system in that system's own vocabulary. |
| [`Background`](#background) | Runs work on the thread pool: `var result = await Background.Run(() => Compute(input));`. The code after the `await` is back on the UI thread. |
| [`Binding<T>`](#bindingt) | Writes the value of a tracked function into a node, again whenever what it reads changes: what every `Func` form of a modifier is made of, for a node of one's own. The value and the write are given separately so that the write can be a static lambda and nothing is captured. |
| [`CanvasNode`](#canvasnode) | A node the application paints itself, with a callback that draws through a `Graphics.CanvasContext`: a chart, a gauge, a custom shape. Created with `UI.Canvas`. |
| [`CheckableBehaviour`](#checkablebehaviour) | What a checkable node is, for accessibility and tests: its current state and how it changes. Attached by `.Checkable(...)`, which keeps it in the node's interaction data (`Interaction.Semantics`). |
| [`Color`](#color) | A colour with straight (non-premultiplied) alpha. Components are in the sRGB transfer curve and range from 0 to 1. |
| [`ColorPathBuilder`](#colorpathbuilder) | Builds a multi-colour or gradient `Fuju.VectorPath` from layered shapes and `Fuju.VectorPaint` fills. |
| [`ColumnLayout`](#columnlayout) | A container that places its children from top to bottom. Created with `UI.Column`. |
| [`Command`](#command) | An asynchronous action with tracked state: whether it is running, whether it can run, and how its last execution failed. Bound to a button (`Button("Save", Save)`), it enables and disables the button by itself. |
| [`CommandReentrancy`](#commandreentrancy) | What a `Fuju.Command` does when it is executed while it is already running. |
| [`Component`](#component) | A stateful piece of interface: state in properties, the subtree in `Component.Build`, inputs as constructor parameters. |
| [`Computation`](#computation) | A piece of code whose reads of state are tracked: a property binding, the condition of a `Show`, the source of a `For`, a `Dynamic` block, or an `Fuju.Effect`. |
| [`Constraints`](#constraints) | The sizes a parent allows a child to take: a minimum and a maximum on each axis, in logical pixels. A maximum may be `Single.PositiveInfinity`, meaning the axis is unbounded. |
| [`ContextKey<T>`](#contextkeyt) | A value handed down a subtree: a node provides it with `.Provide(key, value)`, and any code below reads it with `ContextKey`, which follows the provided value as it changes. |
| [`ControlStrings`](#controlstrings) | Built-in strings displayed or reported to assistive technologies by Fuju's controls. Replace `ControlStrings.Current` with an instance that overrides the properties you want to localise; any omitted properties fall back to their English defaults. Reading `ControlStrings.Current` inside a reactive binding or semantic describer updates live when the table is replaced. |
| [`CornerRadii`](#cornerradii) | Four per-corner radii, in clockwise order starting at the top-left corner. They are physical and stay where they are in right-to-left layout; `Fuju.RelativeCornerRadii` are the start/end form, which mirrors. |
| [`CursorShape`](#cursorshape) | A pointer cursor the core asks a window for. The names follow the CSS `cursor` values where one exists. A platform without a matching system cursor shows `CursorShape.Arrow`. |
| [`DragDropModifiers`](#dragdropmodifiers) | Drag and drop: drop targets, drag sources, and the `DragOver` state style. Each modifier changes the node it is called on and returns it. |
| [`DragEventArgs`](#drageventargs) | One step of a drag that started on a node with `.Draggable(...)`. A node reuses one instance for every step, so the object is only valid during the handler call. |
| [`DragPhase`](#dragphase) | Where a drag is. |
| [`DynamicNode`](#dynamicnode) | Runs a block of ordinary code (`if`/`else`, `switch`) that returns a subtree, and runs it again, replacing the subtree, whenever state the block read changes. Created with `UI.Dynamic`. |
| [`Edges`](#edges) | Four per-side amounts in physical terms, left and right: what direction-relative `Fuju.Insets` (padding, border widths) resolve to in a layout direction. |
| [`Effect`](#effect) | A side effect that runs again whenever state it read changes. |
| [`FileDialog`](#filedialog) | The system's file dialogs: open one or several files, save a file, choose a folder. |
| [`FileDialogOptions`](#filedialogoptions) | What a file dialog shows. Every property is optional. |
| [`FileFilter`](#filefilter) | A kind of file a file dialog offers, by name and extensions. |
| [`FileItem`](#fileitem) | A file or folder that the user chose in a file dialog or dropped on the application. |
| [`FillRule`](#fillrule) | How the inside of a path that crosses itself, or has contours inside one another, is decided. |
| [`FluentIconCatalog`](#fluenticoncatalog) | Every icon of `Fuju.FluentIcons` by name, for an application that lists icons or looks them up at run time: an icon picker, a browser of the set, icons named in data or settings. `FluentIconCatalog.Count` icons, each with its name (`FluentIconCatalog.NameAt`, sorted by ordinal comparison), found by name (`FluentIconCatalog.IndexOf`, `FluentIconCatalog.TryGet`, `FluentIconCatalog.Get`) and drawn as a path (`FluentIconCatalog.Get`). |
| [`FluentIcons`](#fluenticons) | Microsoft's Fluent UI System Icons, every icon of the official set, as paths for `UI.Icon`: `Icon(FluentIcons.Add20Regular)` and `Icon(FluentIcons.AddCircle20Color)`. |
| [`FlyoutBehaviour`](#flyoutbehaviour) | What a flyout attached with `.Flyout(...)` is, for accessibility and tests: whether it is open, and how to open and close it. Kept in the target's interaction data (`Interaction.Semantics`) unless the target already has one. |
| [`FlyoutPlacement`](#flyoutplacement) | Which side of its target a flyout opens on; start and end follow the target's layout direction. |
| [`ForNode`](#fornode) | Maps a tracked sequence to one node per item, matched by key. Created with `UI.For`. |
| [`ForNode<T, TKey>`](#fornodet-tkey) | A `Fuju.ForNode` over items of type `T` keyed by `TKey`. |
| [`FrameHit`](#framehit) | What a point of a window's content is to the system, for a custom title bar. |
| [`Glyphs`](#glyphs) | The icons the built-in controls draw, as paths for `UI.Icon`: `Icon(Glyphs.Checkmark)`. Each is an icon of Microsoft's Fluent UI System Icons, generated from the official release (see the remarks of each). |
| [`GradientStop`](#gradientstop) | A colour at a position along a gradient, as an SVG `<stop>` element. |
| [`GridLayout`](#gridlayout) | A container that places its children in the cells of columns and rows. Created with `UI.Grid(columns: [Auto, Star, 2 * Star, 120], ...)`. |
| [`GridTrack`](#gridtrack) | One column or row of a `Fuju.GridLayout`, written in the typed track syntax: `columns: [Auto, Star, 2 * Star, 120]` (with `using static Fuju.UI;`), where a number is a fixed size, `GridTrack.Auto` sizes to content, `GridTrack.Star` takes a share of the rest and `n * Star` takes `n` shares. `GridTrack.AtLeast` and `GridTrack.AtMost` limit any of them: `Star.AtLeast(100)`, `Auto.AtMost(240)`. |
| [`GridTrackKind`](#gridtrackkind) | How a grid track (a column or a row) gets its size. |
| [`GridViewNode<T, TKey>`](#gridviewnodet-tkey) | A virtualized scrolling grid of uniformly sized tiles with single or extended multi-selection, dynamic responsive columns, keyed container reuse, and full 2D keyboard navigation. Made by `UI.GridView`. |
| [`GridViewStyles`](#gridviewstyles) | The looks, colours, and dimensions of `UI.GridView`: tile surfaces, selection outline, corner checkmark badge, and typography/motion tokens. |
| [`HierarchyEntry<T>`](#hierarchyentryt) | One row of a `Fuju.HierarchyListNode`: an item at a depth, or the placeholder shown under an item whose children are loading. |
| [`HierarchyListNode<T, TKey>`](#hierarchylistnodet-tkey) | A lazy list over a hierarchy flattened to its visible rows: the roots, and under each expanded item its children, recursively. Only rows in or near the viewport get nodes, as with `List`. Created with `UI.HierarchyList`; the tree control is built on it. |
| [`HyperlinkSpan`](#hyperlinkspan) | A span that is a hyperlink: Fluent's hyperlink colours in every state, underlined, the pointing-hand cursor, a `Tab` stop, activated with a click, `Enter` or `Space`. Created with `UI.Hyperlink`. |
| [`ISelectionParticipant`](#iselectionparticipant) | Content of a node of one's own that takes part in the selection of the `Fuju.SelectionArea` around it, as text does: an image, a formula, a chart with a caption. Attach it with `.SelectionParticipant(participant)`. |
| [`IconNode`](#iconnode) | A vector icon: a `Fuju.VectorPath` filled with one colour or its own embedded colours and gradients. Created with `UI.Icon`. |
| [`ImageLoadState`](#imageloadstate) | Where an image node is in loading its source. |
| [`ImageNode`](#imagenode) | An image: a raster or SVG `ImageNode.ImageSource`, loaded off the UI thread and drawn at the size shown. Created with `UI.Image`. |
| [`Inbox`](#inbox) | Consumes asynchronous streams on the UI thread. |
| [`Inbox<T>`](#inboxt) | An entry point for data produced on other threads: `Inbox` may be called from any thread, and the handler runs on the UI thread, once per item, in the order the items were sent. |
| [`InlineAlignment`](#inlinealignment) | Where an inline object (`Fuju.InlineObjectSpan`) is placed on its line, vertically. |
| [`InlineObjectSpan`](#inlineobjectspan) | A node placed in the middle of a text: an image in a sentence, a formula, a small control. Created with `UI.InlineObject`. In the text it is one character, U+FFFC (OBJECT REPLACEMENT CHARACTER). |
| [`InputModifiers`](#inputmodifiers) | Chained modifiers for focus, the keyboard, scrolling and the cursor: each changes the node it is called on and returns it. |
| [`Insets`](#insets) | Four per-side amounts in direction-relative terms: start, top, end and bottom. Used for padding and border widths, which are resolved to physical `Fuju.Edges` from the node's `Fuju.LayoutDirection` when it is laid out and painted. |
| [`Justify`](#justify) | How a container distributes the space its children leave free along its axis. |
| [`Key`](#key) | A logical key: what a key press means with the current layout. Either a `Fuju.NamedKey` or one Unicode character. It is a small value and is never a string, so reporting one allocates nothing. |
| [`KeyModifiers`](#keymodifiers) | Modifier keys and lock states. |
| [`Layout`](#layout) | The base class of containers. A container decides how its children are sized and placed by implementing `Layout.Arrange`. |
| [`LayoutChild`](#layoutchild) | One child being laid out by its container. |
| [`LayoutChildren`](#layoutchildren) | The children a container lays out during one call of `Arrange`. |
| [`LayoutDirection`](#layoutdirection) | The direction content flows in horizontally. Layout is written in terms of a start and an end edge; the direction decides which physical edge each one is. |
| [`LayoutPass`](#layoutpass) | One window's layout, as a node that measures itself sees it (`Node.MeasureContent`): it passes the pass to its children's `Node.Measure` and reads the direction it lays out in. |
| [`LinearLayout`](#linearlayout) | A container that places its children one after another along an axis. |
| [`LinuxBackdrop`](#linuxbackdrop) | A material on Linux, in the compositors' vocabulary: the background effect of `ext-background-effect-v1` (Wayland) or KWin's blur behind a window (`_KDE_NET_WM_BLUR_BEHIND_REGION`, X11). Neither has a tint; Fuju paints the acrylic tint over the blur. |
| [`ListNode`](#listnode) | A lazily materialising, keyed, scrolling list: like `For`, it maps a tracked sequence to one node per item matched by key, but it creates only the items in or near its viewport. Created with `UI.List(source, key, template)`. |
| [`ListNode<T, TKey>`](#listnodet-tkey) | A `Fuju.ListNode` over items of type `T` keyed by `TKey`. |
| [`MacBackdrop`](#macbackdrop) | A material on macOS, in AppKit's vocabulary: a vibrancy material or Liquid Glass, with its options. |
| [`MacBackdropKind`](#macbackdropkind) | Which kind of macOS material a `Fuju.MacBackdrop` is. |
| [`MacBlendingMode`](#macblendingmode) | `NSVisualEffectBlendingMode`. |
| [`MacGlassStyle`](#macglassstyle) | `NSGlassEffectViewStyle`. |
| [`MacVisualEffectMaterial`](#macvisualeffectmaterial) | `NSVisualEffectMaterial`: AppKit's semantic vibrancy materials, by Apple's names and values (macOS 27 SDK, `NSVisualEffectView.h`; the deprecated appearance-based ones are left out). Apple asks that a material be chosen by its intended use, not by the colour it seems to give. |
| [`MacVisualEffectState`](#macvisualeffectstate) | `NSVisualEffectState`. |
| [`MainAttribute`](#mainattribute) | Marks the application class. The source generator emits the entry point of the platform the project is built for (the desktop `Main` on macOS, Windows and Linux), which creates the platform and runs the application on it. Mobile and web systems are deferred: the generator knows the entry point their hosts would call, but no platform for them exists. |
| [`MaterialTint`](#materialtint) | The tint of Fluent's acrylic recipe (WinUI's `AcrylicBrush`: a luminosity blend with the tint colour at `MaterialTint.LuminosityOpacity`, then a colour blend with the tint colour at `MaterialTint.TintOpacity`), which a platform that composes the material itself applies over the blurred backdrop, and which the core paints over a bare blur. |
| [`MenuBarItem`](#menubaritem) | A top-level item of a `Fuju.MenuBarNode`: its title, the menu entries it opens, and whether it is enabled. Made by `UI.MenuBarItem` or directly. |
| [`MenuBarNode`](#menubarnode) | A horizontal bar of top-level menu items: WinUI's `MenuBar`. Made by `UI.MenuBar`. |
| [`MenuBehaviour`](#menubehaviour) | A menu attached with `.MenuFlyout(...)` or `.ContextMenu(...)`, for accessibility and tests: its entries, whether it is open, and how to open and close it. |
| [`MenuEntry`](#menuentry) | One entry of a menu: an item, a check or radio item, a separator or a submenu. Made by `UI.MenuFlyoutItem` and its siblings. |
| [`MenuFlyoutItemEntry`](#menuflyoutitementry) | A menu item that runs an action. |
| [`MenuFlyoutItemNodes`](#menuflyoutitemnodes) | The nodes of a menu item: see `MenuPresenter.Item`. |
| [`MenuFlyoutSeparatorEntry`](#menuflyoutseparatorentry) | A line between groups of entries. |
| [`MenuFlyoutSubItemEntry`](#menuflyoutsubitementry) | An entry that opens a submenu (WinUI's `MenuFlyoutSubItem`). |
| [`MenuPresenter`](#menupresenter) | How the core's drawn menus look: a menu's surface, its items and separators, where a submenu opens beside its item, and a menu bar's items. The core keeps what they do: the keyboard, type-ahead, submenu timing, invoking entries in the code that attached them, the system's own menus where it has them, and what assistive technology is told. |
| [`ModifierAttribute`](#modifierattribute) | Marks the fixed-value form of a modifier. The source generator adds the two other forms beside it: one that takes a tracked function (`System.Func`) and one that takes a `Fuju.Signal`. |
| [`Modifiers`](#modifiers) | Accessibility modifiers: what a node is to assistive technologies (screen readers, voice control, switch access). The built-in controls need none of them: their behaviours say what they are. |
| [`NamedKey`](#namedkey) | A key that does not produce a character, as the layout and the system interpret it. Modelled on the named `key` values of the W3C UI Events specification; each member's name is the value that specification uses. Keys that produce characters are `Fuju.Key`s holding the character. |
| [`Node`](#node) | An element of the interface tree. A node is created once and lives as long as it is on screen; updates change its properties and never rebuild it. |
| [`NodeColors`](#nodecolors) | The colours a node paints with, resolved: every theme token looked up in the theme in effect at the node, and the state styles of the states it is in applied (`Node.ResolvedColors`). |
| [`NodeInteraction`](#nodeinteraction) | A node's interaction state at one moment: `Node.GetInteraction`. |
| [`Observable`](#observable) | The base class of every object with tracked state. A state property is written as `public int Count { get => Get(ref field); set => Set(ref field, value); }`. |
| [`Orientation`](#orientation) | The axis a wrapping container or a lazy list flows along. |
| [`PathBuilder`](#pathbuilder) | Builds a `Fuju.VectorPath` command by command. Coordinates are absolute, in path units, x to the right and y down. |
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
| [`Scope`](#scope) | An ownership scope for computations: a component, a `Show` branch and a `For` item each have one. Disposing a scope disposes every computation created in it and every scope nested in it, which removes all their subscriptions. |
| [`ScrollAlignment`](#scrollalignment) | Where scrolling puts something it brings into view. |
| [`ScrollAxes`](#scrollaxes) | The axes a scrolling container scrolls along. |
| [`ScrollBar`](#scrollbar) | One scroll bar of a `Fuju.Scroller`, in the Windows 11 look: an overlay along the container's end edge (vertical) or bottom (horizontal) that shows a thin indicator while the content moves or the pointer moves over the container, fades away when they stop, and expands into a full bar, with a track and arrows, while the pointer rests on it. Where the window's setting asks for bars that never hide (`ScrollBarMode.AlwaysShown`, `ScrollBarMode.AlwaysBeside`), the bar stays expanded instead, and beside the content in the second case. |
| [`ScrollBarColors`](#scrollbarcolors) | The colour tokens of the scroll bars, after WinUI's `ScrollBar_themeresources.xaml`: in light and dark the values of the Fluent tokens WinUI's keys name, in high contrast the user's system colours. Set them in a theme to restyle every scroll bar. |
| [`ScrollBarMode`](#scrollbarmode) | How the system shows scroll bars: the user's "always show scroll bars" setting, together with where the system puts a bar that stays: over the content or beside it (`SystemAppearance.ScrollBars`). |
| [`ScrollBarThumb`](#scrollbarthumb) | The draggable part of a `Fuju.ScrollBar`. |
| [`ScrollViewNode`](#scrollviewnode) | A scrolling container: shows its content through a viewport, clipped to its bounds, and scrolls it vertically, horizontally or both. Created with `UI.ScrollView(content)`. |
| [`ScrollZoomMode`](#scrollzoommode) | Whether a `Fuju.ScrollViewNode` lets the user zoom its content in and out. |
| [`Scroller`](#scroller) | The base of scrolling containers: `Fuju.ScrollViewNode` and the lazy list (`Fuju.ListNode`). It owns the scroll offset and extents, reacts to the wheel, the trackpad and the keyboard, and shows scroll bars. |
| [`SelectableBehaviour`](#selectablebehaviour) | What a selectable node is, for accessibility and tests: whether it is selected and how to select it. Attached by `.Selectable(...)`, kept in the node's interaction data (`Interaction.Semantics`). |
| [`SelectionArea`](#selectionarea) | A part of the tree with one text selection across all the text in it (`.SelectionArea()`), or a text node that is a selection of its own (`.Selectable()`): what code and tests use to read, change and copy the selection. |
| [`SelectionAreaMode`](#selectionareamode) | How a selection area (`.SelectionArea(mode)`) stands to an area around it. |
| [`SelectionContent`](#selectioncontent) | The content of a selection as it is copied: plain text, built by appending, and other formats by MIME type (`text/html`, `text/markdown`). `SelectionArea.GetContent` fills one; a participant (`ISelectionParticipant.GetContent`) and a container that supplies its own content (`.SelectionContent(...)`) write into it. It can be cleared and filled again. |
| [`SelectionMode`](#selectionmode) | How many items of a table or a tree can be selected. |
| [`SelectionMovement`](#selectionmovement) | How far a keyboard movement goes inside a `Fuju.ISelectionParticipant`. |
| [`SelectionPart`](#selectionpart) | The part of a selection that lies inside a container that supplies its own content (`.SelectionContent(...)`): whether its whole subtree is selected, and otherwise the first and the last selected participants with their positions. |
| [`Setting<T>`](#settingt) | One of the application's settings (see `Fuju.AppSettings`): a typed value kept across runs, tracked. |
| [`ShowNode`](#shownode) | Creates a subtree while a condition holds and destroys it when the condition stops holding. Created with `UI.Show`. |
| [`Signal<T>`](#signalt) | A single tracked value as an object of its own, for the cases where one piece of state has to be passed around. State normally lives in properties of an `Fuju.Observable`. |
| [`Size`](#size) | A width and a height. |
| [`SpacerNode`](#spacernode) | An empty node that takes a share of a row's or column's free space. Created with `UI.Spacer`. |
| [`SplitPanelNode`](#splitpanelnode) | A split panel; see `UI.SplitPanel`. |
| [`SplitPanelStyles`](#splitpanelstyles) | The look of `UI.SplitPanel`'s divider. |
| [`StackLayout`](#stacklayout) | A container that places its children on top of each other, later ones in front. Created with `UI.Stack`. |
| [`StateAttribute`](#stateattribute) | Makes a partial property a state property: the source generator supplies its implementation, `{ get => Get(ref field); set => Set(ref field, value); }`, the same body as a hand-written one. |
| [`StateList<T>`](#statelistt) | A list that reports changes. Every read (count, indexer, enumeration) is tracked as one dependency. |
| [`Stretch`](#stretch) | How an image fills its node's content box. The names and meanings are WinUI's `Stretch`. |
| [`StretchDirection`](#stretchdirection) | Which way a `Fuju.ViewboxNode` may scale its child relative to its natural size. |
| [`SystemMenuBar`](#systemmenubar) | The application's menus in the system's menu bar: on macOS, the menu bar at the top of the screen. |
| [`SystemNotification`](#systemnotification) | A notification shown by the system: in Notification Centre on macOS, as a toast in the notification centre on Windows, by the desktop's notification service on Linux. It has a title, a text, and an action that runs when the user activates it. |
| [`TableViewColumn<T>`](#tableviewcolumnt) | A column of a table; see `UI.TableViewColumn`. |
| [`TableViewColumnHeaderSemantics`](#tableviewcolumnheadersemantics) | What a table's header cell is: a column header (UI Automation HeaderItem, ARIA `columnheader`) with Invoke when the column sorts, and its sort state (`aria-sort`). |
| [`TableViewColumnMenuEventArgs`](#tableviewcolumnmenueventargs) | What a request for a column's menu carries; see `.OnColumnMenu(…)`. |
| [`TableViewNode`](#tableviewnode) | The non-generic part of a table, for its internal parts and for accessibility. |
| [`TableViewNode<T, TKey>`](#tableviewnodet-tkey) | A table; see `UI.TableView`. |
| [`TableViewRowSemantics`](#tableviewrowsemantics) | What a table row is: a data item (UI Automation DataItem, ARIA `row`) with SelectionItem, at an index of the whole source (`aria-rowindex`, counted from 1 by ARIA, from 0 here). |
| [`TableViewSemantics`](#tableviewsemantics) | What a table is, for accessibility and tests, kept in its interaction data (`Interaction.Semantics`): UI Automation's DataGrid control type with the Grid, Table and Selection patterns (ARIA's `grid`). |
| [`TableViewSort`](#tableviewsort) | A table's sort order: the columns it sorts by, the first deciding first. Immutable: clicking a header produces a new one (`TableViewSort.Toggle`), which the table reports through its sort binding. |
| [`TableViewSortColumn`](#tableviewsortcolumn) | One column of a table's sort: which column, and in which direction. |
| [`TextAlignment`](#textalignment) | How lines are placed across the width of their text: see `.TextAlign(...)`. |
| [`TextChange`](#textchange) | One change of a `Fuju.TextDocument`: the characters from `TextChange.Start`, `TextChange.RemovedLength` of them, were replaced by `TextChange.InsertedLength` new ones; in lines, the `TextChange.RemovedLines` lines from `TextChange.FirstLine` are now `TextChange.InsertedLines` lines. |
| [`TextDecorations`](#textdecorations) | Lines drawn with text: see `TextSpan.Underline` and `TextSpan.Strikethrough`. |
| [`TextDirection`](#textdirection) | How the base direction of each paragraph of a text is chosen: see `.TextDirection(...)`. |
| [`TextDocument`](#textdocument) | A plain-text document that text areas edit in place, for documents too large to rebuild as a string on every keystroke: `TextArea(document)`. It is tracked state, like a `Fuju.StateList`: a computation that reads it (`TextDocument.Text`, `TextDocument.Length`, `TextDocument.LineCount`, `TextDocument.GetText`...) runs again after every change; and it reports each change precisely through `TextDocument.TextChanged`, with the range and the lines replaced. |
| [`TextEditorNode`](#texteditornode) | An editable plain-text area: the node behind `UI.TextField`, `UI.TextArea` and `UI.PasswordBox`. It takes focus, typed text and input-method compositions, draws its text, selection, composition and a blinking caret, scrolls to keep the caret in view, and handles the platform's editing keys, the pointer and the clipboard. |
| [`TextEffect`](#texteffect) | How each grapheme cluster of a range revealed with `TextNode.Reveal` looks, as a function of the time since the reveal: its opacity, translation, scale and colour. Built-in effects are in `Fuju.TextEffects`. |
| [`TextEffectContext`](#texteffectcontext) | What a `Fuju.TextEffect` knows of one grapheme cluster at one moment. |
| [`TextEffectCounts`](#texteffectcounts) | The numbers of clusters, words and lines in a range revealed with a `Fuju.TextEffect`. |
| [`TextEffectState`](#texteffectstate) | How a `Fuju.TextEffect` draws one grapheme cluster: its opacity, translation, scale and colour. |
| [`TextEffectUnit`](#texteffectunit) | What a `Fuju.TextEffect` staggers by: each cluster, each word or each line of a range. |
| [`TextEffects`](#texteffects) | The built-in `Fuju.TextEffect`s, made from a motion and the distances you choose. |
| [`TextFieldPresenter`](#textfieldpresenter) | How the core's text fields look (`TextField`, `TextArea`, `PasswordBox`): the frame around the text, the header above it and the description below, a validation message, and the buttons inside the frame's end (clear, reveal, `EndButton`). The core keeps the editing: the caret and selection, input methods, the keyboard and the clipboard, undo, scrolling, what assistive technology is told. |
| [`TextModifiers`](#textmodifiers) | The modifiers of text nodes and text fields. |
| [`TextNode`](#textnode) | Text: one or more paragraphs, plain or with styled spans and links. Created with `UI.Text`. |
| [`TextSpan`](#textspan) | A stretch of a rich text paragraph with its own weight, slant, size, colour or decorations. Created with `UI.Span` and passed to `UI.Text(params TextSpan[])`; what it does not set it takes from the text node. |
| [`TextWrapping`](#textwrapping) | How text that is wider than its space continues: see `.Wrap(...)`. |
| [`TitleBarStyle`](#titlebarstyle) | Who draws a window's title bar. |
| [`ToggleMenuFlyoutItemEntry`](#togglemenuflyoutitementry) | A menu item with a check mark that a click turns on and off (WinUI's `ToggleMenuFlyoutItem`). |
| [`ToolTipBehaviour`](#tooltipbehaviour) | A tooltip attached with `.ToolTip(...)`, for accessibility and tests. Accessibility: the owner's help text (and "described by" relation) is the tooltip's text; the popup is a tooltip (role tooltip, not focusable). |
| [`TrayIcon`](#trayicon) | An icon of the application in the system's tray: the status area of the menu bar on macOS, the notification area of the taskbar on Windows, the panel's tray of the desktops that host StatusNotifierItems on Linux. It has an image, a tooltip, a menu and an action, each of which can change while it is shown. |
| [`TreeViewDropPosition`](#treeviewdropposition) | Where a dragged tree item is positioned relative to the hovered target row. |
| [`TreeViewItemSemantics`](#treeviewitemsemantics) | What a tree item is: UI Automation's TreeItem with ExpandCollapse and SelectionItem, and its place in the hierarchy (Level, PositionInSet, SizeOfSet; ARIA's `aria-level`, `aria-posinset`, `aria-setsize`, `aria-expanded`). |
| [`TreeViewNode`](#treeviewnode) | The non-generic part of a tree, for its rows. |
| [`TreeViewNode<T, TKey>`](#treeviewnodet-tkey) | A tree; see `UI.TreeView`. |
| [`TreeViewReorderEventArgs<T>`](#treeviewreordereventargst) | Information about a proposed or completed tree drag-reorder operation. |
| [`TreeViewSemantics`](#treeviewsemantics) | What a tree is: UI Automation's Tree control type with the Selection pattern (ARIA `tree`). |
| [`UI`](#ui) | Factory functions for asynchronous work: `Await`. |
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
| [`WindowNode`](#windownode) | A desktop window that exists while a condition holds. Created with `UI.ShowWindow`. |
| [`WindowState`](#windowstate) | How a window is shown: normally, maximised, minimised or full screen. |
| [`WindowsBackdrop`](#windowsbackdrop) | A material on Windows, in Microsoft's vocabulary: which material and, for acrylic, its tint. |
| [`WindowsMaterial`](#windowsmaterial) | Windows' system backdrop materials (Windows 11), by Microsoft's names. |
| [`WrapLayout`](#wraplayout) | A container that places its children one after another along an axis and starts a new line when the next child would not fit. Created with `UI.Wrap`. |

## Align

`enum Align`

How children are placed across a container's axis, on both axes of a `Fuju.StackLayout` or within a grid cell. Horizontally, start and end follow the layout direction.

**Fields**

- `Center`: Centred.
- `End`: At the end: the bottom, or horizontally the end edge (right, or left in mirrored layout).
- `Start`: At the start: the top, or horizontally the start edge (left, or right in mirrored layout).
- `Stretch`: Stretched to fill the available space, where it is bounded and known before the child is measured (each container says when that is).


## App

`abstract class App`

An application. Derive from it, describe the main window in `App.MainWindow`, and start it with `App.Run`.

**Properties**

- `bool HasOpenWindows { get; }`: Whether the application has a window open (shown or hidden): `false` while it runs without one, on macOS after its last window closed or kept alive by a tray icon elsewhere, and while no application runs. `App.OnLastWindowClosed` and `App.OnWindowReopened` are called when it changes. Not tracked.
- `bool QuitsWithLastWindow { get; }`: Whether the application ends when its last window closes on a system whose convention is to keep it running (macOS, where it otherwise stays in the Dock until the user quits it). Override it to return `true` for a utility that has nothing to do without its window. On Windows, Linux and the web the application ends with its last window either way, unless a shown `Fuju.TrayIcon` has `TrayIcon.KeepsApplicationRunning`. `false` by default.
- `bool ShowsInDock { get; set; }`: On macOS, whether the application is shown in the Dock, the application switcher (Cmd+Tab) and, while it is in front, the menu bar; `true` by default. Set it before the application runs (in the constructor) to start out of the Dock, or while it runs to change it. Out of the Dock (AppKit's accessory activation policy) the application has no Dock icon and no menu bar of its own, and the Dock's reopen request cannot come; its windows still show, and `AppWindow.Activate` still brings one to the front when the user asks through a tray icon or a notification. On Windows, Linux and the web, where an application is shown by its windows, setting it does nothing and it reads `true` while the application runs.
- `static App Current { get; }`: The application that is running (inside `App.Run`).

**Methods**

- `Task<bool> Quit(int exitCode)`: Asks every window to close as its close button would (each window's `Window.CanClose` or `Window.CanCloseAsync`, the most recently opened first, one at a time) and, if all agree, ends the application: the windows close and `App.Run` returns. If one refuses, nothing closes and the task's result is `false`. Quitting while a quit is being asked returns the same task. Cmd+Q and the Dock's Quit on macOS, and a log-off on Windows, come here when any window has a question to ask.
- `protected abstract Window MainWindow()`: Describes the window the application opens at start.
- `protected static Window Window(string title, Func<Node> content)`: Describes a window of the default size.
- `protected static Window Window(string title, Size size, Func<Node> content)`: Describes a window.
- `protected virtual void OnLastWindowClosed()`: Called on the UI thread when the application's last window has closed and the application runs on without one (on macOS by default, elsewhere while a tray icon keeps it running); outside every window's code. The default does nothing. An application that lives in the menu bar sets `App.ShowsInDock` to `false` here.
- `protected virtual void OnStarted()`: Called once, on the UI thread, when the application has started: the platform is ready and the main window is open (its content built, its first frame not yet shown). Code here runs in the main window's scope, as its `Build` does: `AppWindow.Current` is the main window, and an `await` resumes on the UI thread for as long as the main window is open. The default does nothing.
- `protected virtual void OnUnhandledException(Exception exception)`: Called on the UI thread with an exception that escaped asynchronous work: an asynchronous event handler, an asynchronous stream consumed through `Inbox.Consume`, a callback registered on a scope's cancellation token. Cancellation of the work's own scope is not reported.
- `protected virtual void OnWindowReopened()`: Called on the UI thread when a window opens while the application had none: the main window opened again by `App.ShowMainWindow` or by a click on the Dock icon on macOS. It runs in the new main window's scope, before the window is brought to the front. The default does nothing.
- `static AppSession Start(App app, IPlatform platform)`: Starts an application session on a platform without entering a blocking event loop, for hosts whose lifecycle is driven by the operating system (Android `Activity`, iOS `UIScene`, the browser). Call `AppSession.OpenMainWindow` once the platform is ready to create surfaces, and dispose the returned session when the host ends.
- `static int Run(App app, IPlatform platform)`: Runs an application on a platform: opens its main window once the platform is ready and returns when the event loop ends, which happens when the last window closes (unless a shown `Fuju.TrayIcon` has `TrayIcon.KeepsApplicationRunning`) or when the platform is told to quit (`IPlatform.Quit`, or Cmd+Q on macOS). Windows still open at that point are closed and their trees torn down, and tray icons removed, before this method returns.
- `void ShowMainWindow()`: Brings the main window to the user: activates it (`AppWindow.Activate`) if it is open, shown or hidden, and otherwise opens it again from `App.MainWindow`, with the state the application keeps (its `Window.Control` and its components' own state are whatever the description gives), and brings it to the front. What a tray icon's "Show" and a click on the Dock icon do.


## AppSession

`sealed class AppSession : IDisposable`

A running application session started by `App.Start`, for platforms whose event loop is owned by the host rather than entered through `App.Run`. Disposing it tears down any open windows and restores process-wide state.

**Properties**

- `int ExitCode { get; }`: The exit code passed to `App.Quit`, or zero.

**Methods**

- `void Dispose()`: Ends the session, tears down any open windows and restores process-wide state.
- `void OpenMainWindow()`: Opens the application's main window from `App.MainWindow` and calls `App.OnStarted` once the platform is ready. Calling it again after the main window has opened does nothing.


## AppSettings

`static class AppSettings`

The application's settings: small typed values kept across runs in the place each system keeps them (see `Platform.IPlatformSettingsStore`), read and written as tracked state.

**Methods**

- `static Setting<bool> Bool(string key, bool defaultValue)`: A setting holding a Boolean.
- `static Setting<double> Double(string key, double defaultValue)`: A setting holding a number.
- `static Setting<int> Int(string key, int defaultValue)`: A setting holding an integer.
- `static Setting<string> String(string key, string defaultValue)`: A setting holding a string.


## AppWindow

`sealed class AppWindow : Observable`

An open window as application code sees it: its title, size, position and state as tracked state, and what the window offers the code inside it (closing it, the clipboard, announcements, its backdrop, its title bar, its layout direction and theme, focus). Reach it with `AppWindow.Current` from any code the framework runs for a window (a `Build`, a binding, any event handler, an `await` continuation), or with `AppWindow.Of`.

**Properties**

- `Backdrop Backdrop { get; set; }`: What shows behind the content (see `Fuju.Backdrop`); tracked. Starts as `Window.Backdrop`; setting it changes the material while the window is open.
- `IClipboard Clipboard { get; }`: The system clipboard, or `null` where the platform has none or the window is not open.
- `Insets KeyboardInsets { get; }`: The area along each edge of the window currently covered by an on-screen keyboard, in logical pixels, resolved for the window's `AppWindow.Direction`; tracked.
- `Insets SafeAreaInsets { get; }`: The area along each edge of the window obscured by system bars, display cutouts or rounded corners, in logical pixels, resolved for the window's `AppWindow.Direction`; tracked.
- `Insets TitleBarInsets { get; }`: With a custom title bar, how much of the title bar's start and end the system's own window buttons cover, which the application's title bar keeps clear of (macOS's traffic lights: start in left-to-right layout, end when mirrored); tracked, as it changes with full screen and the direction. Only `Insets.Start` and `Insets.End` are used. Zero where the application draws every button or the system draws the title bar.
- `LayoutDirection Direction { get; set; }`: The layout direction of the whole window: what its root inherits; tracked. Starts as `Window.Direction`; setting it lays the window out again, mirrored.
- `NativeGraphicsDevice GraphicsDevice { get; }`: The native graphics device backing this window while it is open, or `default` when unavailable.
- `Node FocusedNode { get; }`: The node that has focus in the window, if any. Not tracked.
- `Point Position { get; set; }`: The content's top-left corner, in logical pixels from the top-left of the primary screen's work area.
- `Point WindowButtonsOffset { get; set; }`: With a custom title bar, how far the system's own window buttons are moved from where the system puts them, in logical pixels: `Point.X` inward from the edge they sit at, `Point.Y` downward; tracked. Starts as `Window.WindowButtonsOffset`; setting it moves them while the window is open, and `AppWindow.TitleBarInsets` follows. On macOS it moves the traffic lights; elsewhere it does nothing.
- `Size MaxSize { get; set; }`: The largest content size the user may resize to; zero in a direction for no limit.
- `Size MinSize { get; set; }`: The smallest content size the user may resize to; zero in a direction for no limit.
- `Size Size { get; set; }`: The content size, in logical pixels.
- `Theme Theme { get; }`: The window's theme now: the application's theme (`Theming.AppTheme`) for the system's appearance; tracked, so a binding that reads it follows light, dark and high contrast. A subtree under `.Theme(...)` uses another.
- `TitleBarStyle TitleBar { get; }`: Who draws the title bar: `Window.TitleBar`, fixed when the window opens.
- `WindowState State { get; set; }`: Normal, maximised, minimised or full screen.
- `bool IsAlwaysOnTop { get; set; }`: Whether the window stays above windows that are not.
- `bool IsFocused { get; }`: Whether the window has keyboard focus: it is the window that receives key presses. Not tracked.
- `bool IsOpen { get; }`: Whether the window is open: the control is attached to a window that has not closed.
- `bool IsVisible { get; set; }`: Whether the window is on the screen; tracked. `false` while it is hidden with `AppWindow.Hide` (or opened hidden, `Window.Hidden`); setting it hides or shows the window, as `AppWindow.Hide` and `AppWindow.Show` do. Written before the window opens, it is what the window opens with.
- `bool SupportsVideoTexture { get; }`: Whether this window's renderer draws `Graphics.VideoTexture`s (on Linux, wgpu's).
- `bool SystemDrawsWindowButtons { get; }`: Whether the system draws the window's buttons (close, minimise, maximise): always with the system's title bar, and with a custom one where the system keeps its own (macOS). Where it is `false`, a custom title bar draws them itself with `.WindowButton(...)`. `true` also where windows have no such buttons (Android, iOS), so that a custom title bar draws none there. Tracked.
- `nint NativeHandle { get; }`: The operating system's native handle for this window (`HWND` on Windows, `NSWindow` on macOS, the `wl_surface` under Wayland and the window's XID under X11), or `0` when unavailable or closed.
- `static AppWindow Current { get; }`: The window whose code is running now: the window of the current component's scope (its `Build`, its bindings and effects, an `await` continuation in it), else the window whose event is being handled. Every handler the framework invokes (a click, a key, a shortcut, a menu item, an accessibility action, a context request, a scroll) runs with one. In a popup's content it is the window that opened the popup.
- `string Title { get; set; }`: The title.

**Methods**

- `AccessibleElement ReadAccessibility()`: The window's semantic tree as assistive technologies see it; see `WindowHost.ReadAccessibility`.
- `ExternalTexture CreateExternalTexture(ref ExternalTextureDescriptor descriptor)`: Imports a native GPU surface into this window's renderer for zero-copy drawing.
- `IDisposable OnFrameTick(Func<long, bool> callback)`: Registers a frame-tick callback driven by the window's VSync animation loop.
- `Task<bool> Close()`: Closes the window as its close button would: asks `Window.CanClose` or `Window.CanCloseAsync` first, and closes it if the answer is yes. The window's tree is torn down once the platform reports it closed.
- `VideoTexture CreateVideoTexture(int width, int height)`: Creates a texture for video frames written as NV12 planes and turned into RGB on the GPU.
- `bool MoveFocus(bool backward)`: Moves focus to the next (or previous) focusable node in traversal order, as `Tab` does.
- `bool SupportsExternalTexture(ExternalTextureKind kind)`: Reports whether this window's renderer can import external GPU surfaces of the given kind.
- `static AppWindow Of(Node node)`: The window a node is in (for a node in a popup, the window that opened the popup).
- `static AppWindow Of(Scope scope)`: The window a scope belongs to: the window of the component, `Show` branch or `For` item that owns it.
- `void Activate()`: Brings the window to the front and gives it the keyboard focus: shows it first if it is hidden, and restores it if it is minimised. What the user is doing decides, by each system's rules for taking the focus: in response to the user's click on the application's tray icon, its notification, its Dock icon or its own content the window comes to the front; otherwise the system may only show it and draw the user's attention to it (Windows flashes its taskbar button, a Wayland compositor may mark it as wanting attention). Does nothing while the window is not open, except that a window that has not opened yet opens shown.
- `void Announce(string message, LiveRegion urgency)`: Announces a message to assistive technologies (a screen reader reads it) without moving focus: "Saved", "3 results". Does nothing while no assistive technology is attached or the window is not open.
- `void Hide()`: Hides the window. It stays open: its content, state, size and position are kept, its code keeps running, and the application does not end because of it. It leaves the screen and the system's lists of windows (the taskbar, the window switcher, the Dock's window list), and its popups close. `AppWindow.Show` or `AppWindow.Activate` brings it back. Where the system cannot hide a window, it stays on the screen; see the guide's per-system table.
- `void Maximize()`: Maximises the window.
- `void Minimize()`: Minimises the window.
- `void Post(Action action)`: Queues an action to run on the UI thread. May be called from any thread. For native code that reports on threads of its own (an engine's event loop, a decoder): unlike an `await` or an `Fuju.Inbox`, the action belongs to no component's scope, so it still runs after the component that posted it is gone, for as long as the application runs, including after this window has closed.
- `void Restore()`: Restores the window to its normal state.
- `void Show()`: Shows a hidden window again where it was, with its size and state, without taking the keyboard focus from the window that has it. To bring it to the front and type into it, use `AppWindow.Activate`.
- `void ToggleFullScreen()`: Makes the window full screen, or restores it.


## AsyncModifiers

`static class AsyncModifiers`

Behaviours that start asynchronous work: `.Clickable(async () => ...)` and `.Clickable(command)`.

**Methods**

- `static T Clickable<T>(this T node, Command command)`: Executes a command when the node is clicked, in the node's scope, and binds whether the node is enabled to `Command.CanExecute`.
- `static T Clickable<T>(this T node, Func<CancellationToken, Task> onClick)`: Starts an asynchronous handler when the node is clicked, passing it a token that is cancelled when the node's scope is disposed. While it runs the node is disabled, so it cannot be re-entered; failures go to `App.OnUnhandledException`.
- `static T Clickable<T>(this T node, Func<Task> onClick)`: Starts an asynchronous handler when the node is clicked. While it runs the node is disabled, so it cannot be re-entered; failures go to `App.OnUnhandledException`.


## AwaitNode<T>

`sealed class AwaitNode<T> : Node`

Shows the state of a `Fuju.Resource` as UI structure: one subtree while it loads, one when it failed, one for its value. Created with `UI.Await`.

**Properties**

- `Resource<T> Resource { get; }`: The resource whose state the node shows.


## Backdrop

`readonly struct Backdrop : IEquatable<Backdrop>`

What shows behind a window's content, or behind a popup's content shape: the solid colour, nothing (transparent), or a material of a particular system, stated for each system in that system's own vocabulary.

**Properties**

- `LinuxBackdrop Linux { get; init; }`: The material on Linux; none (the solid colour) by default.
- `MacBackdrop MacOS { get; init; }`: The material on macOS; none (the solid colour) by default.
- `WindowsBackdrop Windows { get; init; }`: The material on Windows; none (the solid colour) by default.
- `bool IsSolid { get; }`: Whether no system has a material stated and it is not transparent: the solid colour everywhere.
- `bool IsTransparent { get; }`: Whether this is `Backdrop.Transparent`.
- `static Backdrop Solid { get; }`: The solid colour on every system: the window's background, or for a popup its content's own background.
- `static Backdrop Transparent { get; }`: Nothing, on every system: the surface is transparent and what is behind the window shows through where the content does not paint. Meaningful for windows; a popup's content paints its own background.

**Methods**

- `bool Equals(Backdrop other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Backdrop left, Backdrop right)`: Whether two backdrops differ.
- `static bool operator ==(Backdrop left, Backdrop right)`: Whether two backdrops are equal.


## Background

`static class Background`

Runs work on the thread pool: `var result = await Background.Run(() => Compute(input));`. The code after the `await` is back on the UI thread.

**Fields**

- `const string TrackingSwitch`: The runtime switch that turns on `Background.PendingCount`.

**Properties**

- `static int PendingCount { get; }`: The number of operations started with `Run` on the UI thread whose results have not been handed back to the UI thread yet and whose scope is still alive: work an `await` on the UI thread is still waiting for. Read it on the UI thread.

**Methods**

- `static Task Run(Action work)`: Runs an action on the thread pool.
- `static Task Run(Action<CancellationToken> work)`: Runs an action on the thread pool, passing it the current scope's cancellation token.
- `static Task Run(Func<CancellationToken, Task> work)`: Runs asynchronous work on the thread pool, passing it the current scope's cancellation token.
- `static Task Run(Func<Task> work)`: Runs asynchronous work on the thread pool; its awaits stay on the thread pool.
- `static Task<T> Run<T>(Func<CancellationToken, T> work)`: Runs a function on the thread pool, passing it the current scope's cancellation token.
- `static Task<T> Run<T>(Func<CancellationToken, Task<T>> work)`: Runs asynchronous work on the thread pool, passing it the current scope's cancellation token.
- `static Task<T> Run<T>(Func<T> work)`: Runs a function on the thread pool and returns its result.
- `static Task<T> Run<T>(Func<Task<T>> work)`: Runs asynchronous work on the thread pool and returns its result.


## Binding<T>

`sealed class Binding<T> : Computation`

Writes the value of a tracked function into a node, again whenever what it reads changes: what every `Func` form of a modifier is made of, for a node of one's own. The value and the write are given separately so that the write can be a static lambda and nothing is captured.

**Methods**

- `static void Start(object target, Func<T> value, Action<object, T> apply)`: Creates a binding in the current scope and applies it once immediately.


## CanvasNode

`sealed class CanvasNode : Node`

A node the application paints itself, with a callback that draws through a `Graphics.CanvasContext`: a chart, a gauge, a custom shape. Created with `UI.Canvas`.

**Methods**

- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)
- `void Invalidate()`: Has the callback run again in the next frame, for a drawing that depends on data that is not tracked.


## CheckableBehaviour

`sealed class CheckableBehaviour : ISemanticBehaviour`

What a checkable node is, for accessibility and tests: its current state and how it changes. Attached by `.Checkable(...)`, which keeps it in the node's interaction data (`Interaction.Semantics`).

**Properties**

- `bool IsThreeState { get; }`: Whether the node cycles through the indeterminate state.
- `bool? State { get; }`: The state: checked, unchecked, or `null` for indeterminate. Reading it is tracked.

**Methods**

- `void SetState(bool? state)`: Sets a state directly, as the keypad's `+` and `-` do on a two-state checkbox.
- `void Toggle()`: Moves to the next state, as a click does: unchecked to checked; checked to indeterminate if the node has three states, else to unchecked; indeterminate to unchecked (WinUI's `ToggleButton.OnToggle`).


## Color

`readonly struct Color : IEquatable<Color>`

A colour with straight (non-premultiplied) alpha. Components are in the sRGB transfer curve and range from 0 to 1.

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
- `override bool Equals(object obj)`: (Inherited documentation.)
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

**Methods**

- `void Add(Node child)`: Appends a child.


## Command

`sealed class Command : Observable`

An asynchronous action with tracked state: whether it is running, whether it can run, and how its last execution failed. Bound to a button (`Button("Save", Save)`), it enables and disables the button by itself.

**Properties**

- `CommandReentrancy Reentrancy { get; }`: What executing the command while it runs does.
- `Exception Error { get; }`: How the last execution failed, or `null`. Tracked.
- `bool CanExecute { get; }`: Whether executing now would start an execution: the `canExecute` condition holds and, under `CommandReentrancy.Disallow`, the command is not running. Tracked.
- `bool IsRunning { get; }`: Whether an execution is running. Tracked.

**Methods**

- `Task ExecuteAsync()`: Starts an execution in the current scope if `Command.CanExecute` holds, and returns a task that completes when it ends. The task does not fail: a failure is in `Command.Error`.
- `void Cancel()`: Cancels every running execution through its token. Each ends when its action observes that.
- `void ClearError()`: Clears `Command.Error`.
- `void Execute()`: Starts an execution in the current scope if `Command.CanExecute` holds; otherwise does nothing.


## CommandReentrancy

`enum CommandReentrancy`

What a `Fuju.Command` does when it is executed while it is already running.

**Fields**

- `Allow`: Executions run side by side. `Command.IsRunning` is true while any of them runs.
- `CancelPrevious`: The running execution is cancelled and abandoned (its outcome is ignored) and the new one starts. For searches and refreshes, where only the latest request matters.
- `Disallow`: The new execution is ignored, and `Command.CanExecute` is false while the command runs, so a button bound to it is disabled. The default.


## Component

`abstract class Component : Node`

A stateful piece of interface: state in properties, the subtree in `Component.Build`, inputs as constructor parameters.

**Properties**

- `CancellationToken Unmounted { get; }`: A token cancelled when the current mount ends: when the component leaves the window's tree or is rebuilt. Pass it to work the component starts (`await Task.Delay(500, Unmounted)`), or register cleanup on it.

**Methods**

- `protected abstract Node Build()`: Creates the component's subtree. Reads here are not tracked.
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `void Rebuild()`: Discards the subtree and builds it again, keeping this instance and its state.


## Computation

`abstract class Computation : IDisposable`

A piece of code whose reads of state are tracked: a property binding, the condition of a `Show`, the source of a `For`, a `Dynamic` block, or an `Fuju.Effect`.

**Properties**

- `bool IsDisposed { get; }`: Whether the computation has been disposed and will never run again.

**Methods**

- `void Dispose()`: Stops the computation and removes all its subscriptions.


## Constraints

`readonly struct Constraints : IEquatable<Constraints>`

The sizes a parent allows a child to take: a minimum and a maximum on each axis, in logical pixels. A maximum may be `Single.PositiveInfinity`, meaning the axis is unbounded.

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

- `Constraints Deflate(ref Edges edges)`: The constraints left for content inside the given edges. Neither minimum nor maximum goes below zero.
- `Constraints Loosen()`: The same constraints with zero minimums.
- `Constraints WithHeight(float height)`: Fixes the height to a value, clamped into the current range.
- `Constraints WithWidth(float width)`: Fixes the width to a value, clamped into the current range.
- `Size Constrain(Size size)`: The size nearest to a wanted size that satisfies the constraints.
- `bool Equals(Constraints other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Constraints Loose(Size max)`: Any size from zero up to a maximum.
- `static Constraints Tight(Size size)`: Exactly one size.

**Operators**

- `static bool operator !=(Constraints left, Constraints right)`: Whether two constraints differ.
- `static bool operator ==(Constraints left, Constraints right)`: Whether two constraints are equal.


## ContextKey<T>

`sealed class ContextKey<T>`

A value handed down a subtree: a node provides it with `.Provide(key, value)`, and any code below reads it with `ContextKey`, which follows the provided value as it changes.

**Properties**

- `T DefaultValue { get; }`: The value read where no ancestor provides one.

**Methods**

- `T Get()`: The value provided nearest above the code that runs now: the component being built, or the component, `Show`, `For`, `Dynamic` or `List` whose binding, branch, item or continuation runs.
- `T Get(Node node)`: The value provided on `node` or nearest above it.


## ControlStrings

`sealed class ControlStrings`

Built-in strings displayed or reported to assistive technologies by Fuju's controls. Replace `ControlStrings.Current` with an instance that overrides the properties you want to localise; any omitted properties fall back to their English defaults. Reading `ControlStrings.Current` inside a reactive binding or semantic describer updates live when the table is replaced.

**Properties**

- `static ControlStrings Current { get; set; }`: The active strings table. Setting it replaces the built-in control strings for open and future windows without rebuilding trees.
- `static ControlStrings English { get; }`: The default English strings.
- `string AddNewTab { get; init; }`: The accessible name of a tab strip's add button (`"Add New Tab"`).
- `string Back { get; init; }`: The default label of a navigation back button (`"Back"`).
- `string Clear { get; init; }`: The accessible label for a clear action (`"Clear"`).
- `string Close { get; init; }`: The default close button label on info bars and short-form dialogs (`"Close"`).
- `string CloseTab { get; init; }`: The accessible name of a tab's close button (`"Close Tab"`).
- `string Copy { get; init; }`: The edit menu's item that copies the selected text (`"Copy"`).
- `string Cut { get; init; }`: The edit menu's item that cuts the selected text (`"Cut"`).
- `string Decrease { get; init; }`: The accessible name of a number box's decrement button (`"Decrease"`).
- `string Delete { get; init; }`: The accessible name of a text box's clear button (`"Delete"`).
- `string First { get; init; }`: The accessible name of a pager's first-page button (`"First"`).
- `string Increase { get; init; }`: The accessible name of a number box's increment button (`"Increase"`).
- `string Last { get; init; }`: The accessible name of a pager's last-page button (`"Last"`).
- `string Maximize { get; init; }`: The accessible name of a window's maximise button (`"Maximize"`).
- `string Minimize { get; init; }`: The accessible name of a window's minimise button (`"Minimize"`).
- `string More { get; init; }`: The accessible name of a command bar overflow button (`"More"`).
- `string NavigationToggle { get; init; }`: The accessible name of a navigation view's toggle button (`"Toggle navigation"`).
- `string Next { get; init; }`: The accessible name of a pager's next button (`"Next"`).
- `string Of { get; init; }`: The word joining the page selector and total page count in `PagerControl` (`"of"`).
- `string Page { get; init; }`: The label shown before the page selector in `PagerControl` (`"Page"`).
- `string Paste { get; init; }`: The edit menu's item that pastes text (`"Paste"`).
- `string Previous { get; init; }`: The accessible name of a pager's previous button (`"Previous"`).
- `string ProgressBusy { get; init; }`: The accessible status description of an indeterminate progress bar or ring (`"Busy"`).
- `string ProgressError { get; init; }`: The accessible status description of an errored progress bar (`"Error"`).
- `string ProgressPaused { get; init; }`: The accessible status description of a paused progress bar (`"Paused"`).
- `string Restore { get; init; }`: The accessible name of a window's restore button (`"Restore"`).
- `string Search { get; init; }`: The default accessible name or placeholder of a search input (`"Search"`).
- `string SelectAll { get; init; }`: The edit menu's item that selects all the text (`"Select All"`).
- `string Settings { get; init; }`: The default label of a navigation settings item (`"Settings"`).
- `string ShowPassword { get; init; }`: The accessible name of a password box's reveal button (`"Show Password"`).
- `string SortedAscending { get; init; }`: The accessible description of a column sorted ascending (`"Sorted ascending"`).
- `string SortedDescending { get; init; }`: The accessible description of a column sorted descending (`"Sorted descending"`).
- `string ToggleOff { get; init; }`: The toggle switch's default label while off (`"Off"`).
- `string ToggleOn { get; init; }`: The toggle switch's default label while on (`"On"`).
- `string ToggleSwitchRole { get; init; }`: The role description announced for a toggle switch (`"toggle switch"`).
- `string Undo { get; init; }`: The edit menu's item that undoes the last edit (`"Undo"`).


## CornerRadii

`readonly struct CornerRadii : IEquatable<CornerRadii>`

Four per-corner radii, in clockwise order starting at the top-left corner. They are physical and stay where they are in right-to-left layout; `Fuju.RelativeCornerRadii` are the start/end form, which mirrors.

**Properties**

- `float BottomLeft { get; init; }`: The radius of the bottom-left corner.
- `float BottomRight { get; init; }`: The radius of the bottom-right corner.
- `float TopLeft { get; init; }`: The radius of the top-left corner.
- `float TopRight { get; init; }`: The radius of the top-right corner.

**Methods**

- `CornerRadii Scale(float factor)`: Returns these radii with every value multiplied by a factor.
- `bool Equals(CornerRadii other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(CornerRadii left, CornerRadii right)`: Whether two sets of radii differ.
- `static bool operator ==(CornerRadii left, CornerRadii right)`: Whether two sets of radii are equal.


## CursorShape

`enum CursorShape`

A pointer cursor the core asks a window for. The names follow the CSS `cursor` values where one exists. A platform without a matching system cursor shows `CursorShape.Arrow`.

**Fields**

- `Arrow`: The ordinary arrow. Native push buttons use it on every desktop system.
- `ContextMenu`: A context menu is available.
- `Copy`: Dropping here copies.
- `Crosshair`: A crosshair, for precise selection.
- `Grab`: An open hand: something can be grabbed and dragged.
- `Grabbing`: A closed hand: something is being dragged.
- `Help`: Help is available.
- `Hidden`: No cursor is shown while the pointer is over the window.
- `Link`: Dropping here creates a link or alias.
- `Move`: Something can be moved in any direction.
- `NotAllowed`: The action is not allowed here.
- `PointingHand`: A pointing hand, for links.
- `Progress`: The application is busy but still accepts input.
- `ResizeColumn`: A column divider can be dragged left or right.
- `ResizeLeftRight`: An edge can be dragged left or right.
- `ResizeRow`: A row divider can be dragged up or down.
- `ResizeTopLeftBottomRight`: A corner can be dragged along the top-left to bottom-right diagonal.
- `ResizeTopRightBottomLeft`: A corner can be dragged along the top-right to bottom-left diagonal.
- `ResizeUpDown`: An edge can be dragged up or down.
- `Text`: The text I-beam, over text that can be selected or edited.
- `VerticalText`: The I-beam for vertical text.
- `Wait`: The application is busy and does not accept input.
- `ZoomIn`: Zooms in.
- `ZoomOut`: Zooms out.


## DragDropModifiers

`static class DragDropModifiers`

Drag and drop: drop targets, drag sources, and the `DragOver` state style. Each modifier changes the node it is called on and returns it.

**Methods**

- `static T DragOver<T>(this T node, Action<Style> style)`: Overrides paint properties while a compatible drag is over the node and the node is its drop target. Takes precedence over every other state but disabled.
- `static T DragOver<T>(this T node, Style style)`: Overrides paint properties while a compatible drag is over the node, with a shared style.
- `static T DragSource<T>(this T node, Func<DragContent> start, Action<DragResult> ended)`: Makes the node a drag source: when a primary press on it moves beyond the system's drag threshold, `start` is called for what to drag (or `null` not to drag), and a system drag starts with the node drawn under the pointer.
- `static T DropTarget<T>(this T node, DragEffects effects, params DataFormat[] formats)`: Makes the node a drop target for drags offering one of `formats` (any format when none is given), with the effects it can perform.
- `static T OnDragEnter<T>(this T node, Action<DropEventArgs> handler)`: Calls a handler when a compatible drag reaches the node as its drop target. The handler may set `DropEventArgs.Effect` to choose another effect, or to none to refuse the drag.
- `static T OnDragLeave<T>(this T node, Action handler)`: Calls a handler when the drag stops being over the node without a drop: it moved away, left the window or was cancelled.
- `static T OnDragOver<T>(this T node, Action<DropEventArgs> handler)`: Calls a handler when the drag moves over the node while it is the drop target, or the modifier keys change. The handler may change `DropEventArgs.Effect`, to none where a drop is not possible.
- `static T OnDrop<T>(this T node, Action<DropEventArgs> handler)`: Calls a handler when a drag is dropped on the node. The data can be read in it.
- `static T OnDrop<T>(this T node, Func<DropEventArgs, Task> handler)`: Starts an asynchronous handler when a drag is dropped on the node; its awaits resume on the UI thread in the node's scope. Reads of the data must start before the handler's first `await` completes; the data is released when the handler finishes. Failures go to `App.OnUnhandledException`.


## DragEventArgs

`sealed class DragEventArgs`

One step of a drag that started on a node with `.Draggable(...)`. A node reuses one instance for every step, so the object is only valid during the handler call.

**Properties**

- `DragPhase Phase { get; }`: Which step this is.
- `Node Node { get; }`: The node being dragged.
- `Point Delta { get; }`: How far the pointer moved since the previous step.
- `Point Position { get; }`: The pointer, relative to the node's top-left corner as of its last layout.
- `Point StartPosition { get; }`: Where the press started, relative to the node's top-left corner as it was then.
- `Point Total { get; }`: How far the pointer has moved since the press, in window coordinates (unaffected by the node moving).
- `Point WindowPosition { get; }`: The pointer in logical window coordinates.


## DragPhase

`enum DragPhase`

Where a drag is.

**Fields**

- `Cancelled`: The drag was cancelled: the platform cancelled the press, or the node left the tree.
- `Ended`: The primary button was released: the drag is over.
- `Moved`: The pointer moved during the drag.
- `Started`: The drag began: at the press, or once the pointer has moved past the drag's threshold from where it was pressed.


## DynamicNode

`sealed class DynamicNode : Node`

Runs a block of ordinary code (`if`/`else`, `switch`) that returns a subtree, and runs it again, replacing the subtree, whenever state the block read changes. Created with `UI.Dynamic`.

**Properties**

- `Node Content { get; }`: The node the block returned on its last successful run, or `null`.

**Methods**

- `protected override void OnUnmount()`: (Inherited documentation.)


## Edges

`readonly struct Edges : IEquatable<Edges>`

Four per-side amounts in physical terms, left and right: what direction-relative `Fuju.Insets` (padding, border widths) resolve to in a layout direction.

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
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Edges left, Edges right)`: Whether two sets of edges differ.
- `static bool operator ==(Edges left, Edges right)`: Whether two sets of edges are equal.


## Effect

`sealed class Effect : Computation`

A side effect that runs again whenever state it read changes.

**Methods**

- `static Effect Start(Action body)`: Creates an effect in the current scope and runs it once immediately.


## FileDialog

`static class FileDialog`

The system's file dialogs: open one or several files, save a file, choose a folder.

**Methods**

- `static Task<FileItem> ChooseFolder(FileDialogOptions options, CancellationToken cancellationToken)`: Lets the user choose a folder.
- `static Task<FileItem> Open(FileDialogOptions options, CancellationToken cancellationToken)`: Lets the user choose one existing file.
- `static Task<FileItem> Save(FileDialogOptions options, CancellationToken cancellationToken)`: Lets the user choose where to save a file. When the chosen file exists, the dialog asks before replacing it (see `FileDialogOptions.ConfirmOverwrite`). Nothing is written: the application writes the file.
- `static Task<FileItem[]> ChooseFolders(FileDialogOptions options, CancellationToken cancellationToken)`: Lets the user choose one or several folders.
- `static Task<FileItem[]> OpenMany(FileDialogOptions options, CancellationToken cancellationToken)`: Lets the user choose one or several existing files.


## FileDialogOptions

`sealed class FileDialogOptions`

What a file dialog shows. Every property is optional.

**Properties**

- `AppWindow Owner { get; init; }`: The window that owns the dialog; by default, the window of the code that asks.
- `FileFilter[] Filters { get; init; }`: The kinds of file offered, the first one selected. Open and save dialogs only. On Windows the user picks one from a list; on macOS the open panel shows the files any filter allows, and the save panel uses the first filter's first extension. With no filters every file is shown.
- `bool ConfirmOverwrite { get; init; }`: Whether a save dialog asks before replacing an existing file. The default is `true`. macOS always asks: its save panel has no setting for it.
- `string DefaultName { get; init; }`: The name a save dialog suggests; for open dialogs, the name it preselects where the system supports that.
- `string Folder { get; init; }`: The folder the dialog starts in; the system's choice (usually the last folder used) by default.
- `string Title { get; init; }`: The dialog's title or message; the system's own by default.


## FileFilter

`readonly struct FileFilter : IEquatable<FileFilter>`

A kind of file a file dialog offers, by name and extensions.

**Properties**

- `string Name { get; }`: What the user sees.
- `string[] Extensions { get; }`: Extensions without the dot; `*` for every file.

**Methods**

- `bool Equals(FileFilter other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(FileFilter left, FileFilter right)`: Whether two filters differ.
- `static bool operator ==(FileFilter left, FileFilter right)`: Whether two filters are the same.


## FileItem

`sealed class FileItem`

A file or folder that the user chose in a file dialog or dropped on the application.

**Properties**

- `object PlatformHandle { get; init; }`: What the platform needs to reach the file or keep access to it beyond the path, where it needs anything: on a sandboxed macOS application a security-scoped bookmark, in a browser the file handle. `null` on every platform implemented so far.
- `string Name { get; }`: The file or folder name: the last part of the path.
- `string Path { get; }`: The full path; `null` where the system gives none (see the remarks).


## FillRule

`enum FillRule`

How the inside of a path that crosses itself, or has contours inside one another, is decided.

**Fields**

- `EvenOdd`: A point is inside if a ray from it crosses the contours an odd number of times (SVG `evenodd`).
- `NonZero`: A point is inside if the contours wind around it a non-zero number of times (SVG `nonzero`, the default).


## FluentIconCatalog

`static class FluentIconCatalog`

Every icon of `Fuju.FluentIcons` by name, for an application that lists icons or looks them up at run time: an icon picker, a browser of the set, icons named in data or settings. `FluentIconCatalog.Count` icons, each with its name (`FluentIconCatalog.NameAt`, sorted by ordinal comparison), found by name (`FluentIconCatalog.IndexOf`, `FluentIconCatalog.TryGet`, `FluentIconCatalog.Get`) and drawn as a path (`FluentIconCatalog.Get`).

**Fields**

- `const int Count`: The number of icons: 21,847 in Fluent UI System Icons 1.1.347.

**Methods**

- `static VectorPath Get(int index)`: The icon at an index, from 0 to `FluentIconCatalog.Count` − 1, as the path `UI.Icon` draws.
- `static VectorPath Get(string name)`: The icon with a name (a `Fuju.FluentIcons` property's name, compared ordinally).
- `static bool TryGet(string name, out VectorPath icon)`: Finds the icon with a name; whether there is one.
- `static int IndexOf(string name)`: The index of the icon with a name (compared ordinally), or -1.
- `static string NameAt(int index)`: The name of the icon at an index, from 0 to `FluentIconCatalog.Count` − 1, in ordinal order.


## FluentIcons

`static class FluentIcons`

Microsoft's Fluent UI System Icons, every icon of the official set, as paths for `UI.Icon`: `Icon(FluentIcons.Add20Regular)` and `Icon(FluentIcons.AddCircle20Color)`.

21847 members, not listed here; see the XML documentation.

## FlyoutBehaviour

`sealed class FlyoutBehaviour : ISemanticBehaviour`

What a flyout attached with `.Flyout(...)` is, for accessibility and tests: whether it is open, and how to open and close it. Kept in the target's interaction data (`Interaction.Semantics`) unless the target already has one.

**Properties**

- `Node Target { get; }`: The node the flyout is attached to.
- `PopupNode Popup { get; }`: The popup the flyout opens in.
- `bool IsOpen { get; }`: Whether the flyout is open or opening; tracked.

**Methods**

- `static FlyoutBehaviour Of(Node node)`: The flyout attached to a node with `.Flyout(...)`, if any (also when the node's own semantics are another behaviour's).
- `void Close()`: Closes the flyout.
- `void Open()`: Opens the flyout.


## FlyoutPlacement

`enum FlyoutPlacement`

Which side of its target a flyout opens on; start and end follow the target's layout direction.

**Fields**

- `Bottom`: Below the target, centred.
- `BottomStart`: Below the target, aligned with its start edge (`BottomEdgeAlignedLeft` in left-to-right layout).
- `End`: On the target's end side, centred vertically.
- `Start`: On the target's start side, centred vertically.
- `Top`: Above the target, centred (WinUI's default, `FlyoutPlacementMode.Top`).


## ForNode

`abstract class ForNode : Node`

Maps a tracked sequence to one node per item, matched by key. Created with `UI.For`.

**Properties**

- `int Count { get; }`: The number of items as of the last update.

**Methods**

- `protected override void OnUnmount()`: (Inherited documentation.)


## ForNode<T, TKey>

`sealed class ForNode<T, TKey> : ForNode`

A `Fuju.ForNode` over items of type `T` keyed by `TKey`.


## FrameHit

`enum FrameHit`

What a point of a window's content is to the system, for a custom title bar.

**Fields**

- `Caption`: The drag area: pressing moves the window, double-clicking maximises or restores it (as the user's settings say), a secondary click opens the window menu.
- `Client`: Ordinary content: input goes to the application.
- `CloseButton`: The close button.
- `MaximizeButton`: The maximise (or restore) button; on Windows 11 hovering it opens snap layouts.
- `MinimizeButton`: The minimise button.


## Glyphs

`static class Glyphs`

The icons the built-in controls draw, as paths for `UI.Icon`: `Icon(Glyphs.Checkmark)`. Each is an icon of Microsoft's Fluent UI System Icons, generated from the official release (see the remarks of each).

**Fields**

- `const float LineHalfWidth`: Half the width of the strokes of `Glyphs.CheckmarkLine` and `Glyphs.ChevronDownLine`, in glyph units.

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

**Properties**

- `Color Color { get; }`: The stop colour.
- `float Offset { get; }`: The position along the gradient, from 0 to 1.

**Methods**

- `bool Equals(GradientStop other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(GradientStop left, GradientStop right)`: Whether two stops differ.
- `static bool operator ==(GradientStop left, GradientStop right)`: Whether two stops are equal.


## GridLayout

`sealed class GridLayout : Layout`

A container that places its children in the cells of columns and rows. Created with `UI.Grid(columns: [Auto, Star, 2 * Star, 120], ...)`.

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
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static GridTrack Fixed(float size)`: A track of a fixed size.
- `static GridTrack Stars(float weight)`: A star track with a weight.

**Operators**

- `static GridTrack implicit operator GridTrack(double size)`: A fixed track from a double-precision size: `120.5` in a track list.
- `static GridTrack implicit operator GridTrack(float size)`: A fixed track: `120` in a track list.
- `static GridTrack operator *(GridTrack track, float factor)`: (Inherited documentation.)
- `static GridTrack operator *(float factor, GridTrack track)`: Multiplies a star track's weight (`2 * Star`) or a fixed track's size.
- `static bool operator !=(GridTrack left, GridTrack right)`: Whether two tracks differ.
- `static bool operator ==(GridTrack left, GridTrack right)`: Whether two tracks are equal.


## GridTrackKind

`enum GridTrackKind`

How a grid track (a column or a row) gets its size.

**Fields**

- `Auto`: Sized to the content of the children in it.
- `Fixed`: A fixed size in logical pixels.
- `Star`: A share of the space left by the other tracks, in proportion to its weight.


## GridViewNode<T, TKey>

`sealed class GridViewNode<T, TKey> : Layout`

A virtualized scrolling grid of uniformly sized tiles with single or extended multi-selection, dynamic responsive columns, keyed container reuse, and full 2D keyboard navigation. Made by `UI.GridView`.

**Properties**

- `IReadOnlySet<TKey> SelectedKeys { get; }`: The keys currently selected; reading it is tracked.
- `SelectionMode SelectionMode { get; }`: How selection behaves in response to pointer and keyboard actions.
- `SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `float ItemHeight { get; }`: The fixed height of each grid tile, in logical pixels.
- `float ItemWidth { get; }`: The fixed width of each grid tile, in logical pixels.
- `float Spacing { get; }`: The gap between columns and between rows, in logical pixels.
- `int ColumnCount { get; }`: The number of columns computed for the current viewport width; reading it is tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)


## GridViewStyles

`static class GridViewStyles`

The looks, colours, and dimensions of `UI.GridView`: tile surfaces, selection outline, corner checkmark badge, and typography/motion tokens.

**Fields**

- `const float CheckmarkSize`: The checkmark glyph size inside the selection badge, in logical pixels.
- `const float DefaultItemHeight`: The default height of each grid tile, in logical pixels.
- `const float DefaultItemWidth`: The default width of each grid tile, in logical pixels.
- `const float DefaultSpacing`: The default spacing between columns and between rows, in logical pixels.
- `const float SelectionBadgeCornerRadius`: The corner radius of the selection checkmark badge, in logical pixels.
- `const float SelectionBadgeMargin`: The inset of the selection checkmark badge from the tile's top and end edges.
- `const float SelectionBadgeSize`: The side length of the top-end selection checkmark badge, in logical pixels.
- `const float SelectionBorderThickness`: The thickness of the accent selection border around a selected tile, in logical pixels.
- `static readonly ColorToken SelectionBadgeBackground`: Selection checkmark badge background: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly ColorToken SelectionBadgeDisabledBackground`: Selection checkmark badge background when disabled: `AccentFillColorDisabled`, GrayText in high contrast.
- `static readonly ColorToken SelectionBadgeDisabledForeground`: Selection checkmark glyph colour when disabled: `TextOnAccentFillColorDisabled`, GrayText in high contrast.
- `static readonly ColorToken SelectionBadgeForeground`: Selection checkmark glyph colour: `TextOnAccentFillColorPrimary`, HighlightText in high contrast.
- `static readonly StateTokens SelectionBorder`: Selected tile 2 px border brush across states: `AccentFillColorDefault` (Highlight in high contrast) and `AccentFillColorDisabled` (GrayText in high contrast) when disabled.
- `static readonly StateTokens TileBackground`: Unselected tile fill across rest, hover, pressed, and disabled states: `SubtleFillColorTransparent`, `SubtleFillColorSecondary`, `SubtleFillColorTertiary`, and Window in high contrast.
- `static readonly StateTokens TileSelectedBackground`: Selected tile fill across rest, hover, pressed, and disabled states: `SubtleFillColorSecondary` at rest, `SubtleFillColorTertiary` under pointer, `SubtleFillColorSecondary` pressed/disabled, Window in high contrast.

**Properties**

- `static Style SelectionBadge { get; }`: The shared style of the top-end 18 x 18 selection checkmark badge inside a selected tile.
- `static Style Tile { get; }`: The shared style of an unselected grid tile: subtle hover/pressed fills, radius 4, and focus visual.
- `static Style TileSelected { get; }`: The shared style of a selected grid tile: 2 px accent border, subtle fill, radius 4, and focus visual.


## HierarchyEntry<T>

`readonly struct HierarchyEntry<T>`

One row of a `Fuju.HierarchyListNode`: an item at a depth, or the placeholder shown under an item whose children are loading.

**Properties**

- `T Item { get; }`: The item; for a placeholder, the item whose children are loading.
- `bool IsPlaceholder { get; }`: Whether this is the placeholder under an item whose children are loading.
- `int Depth { get; }`: How deep the row is: 0 for the roots.


## HierarchyListNode<T, TKey>

`sealed class HierarchyListNode<T, TKey> : ListNode`

A lazy list over a hierarchy flattened to its visible rows: the roots, and under each expanded item its children, recursively. Only rows in or near the viewport get nodes, as with `List`. Created with `UI.HierarchyList`; the tree control is built on it.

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

`sealed class HyperlinkSpan : TextSpan`

A span that is a hyperlink: Fluent's hyperlink colours in every state, underlined, the pointing-hand cursor, a `Tab` stop, activated with a click, `Enter` or `Space`. Created with `UI.Hyperlink`.

**Properties**

- `Action OnClick { get; }`: What activating the link does.


## ISelectionParticipant

`interface ISelectionParticipant`

Content of a node of one's own that takes part in the selection of the `Fuju.SelectionArea` around it, as text does: an image, a formula, a chart with a caption. Attach it with `.SelectionParticipant(participant)`.

**Properties**

- `int Length { get; }`: The number of positions after the first: 1 for content selected as one unit.

**Methods**

- `(int, int) ParagraphAt(int position)`: The paragraph around a position, which a triple click selects. By default the whole content.
- `(int, int) WordAt(int position)`: The word around a position, which a double click selects. By default the whole content.
- `int GetRects(int start, int end, Span<Rect> rects)`: The rectangles that cover the content from `start` to `end`, from the node's top-left corner.
- `int HitTest(Point point)`: The position nearest a point, which may lie outside the node (a drag past its edge).
- `int Move(int position, SelectionMovement movement, bool forward)`: Where a keyboard movement from a position ends inside the content; the position itself when it cannot move, and the selection then goes on to the next participant. By default to the end going forward and the start going back.
- `void GetContent(int start, int end, SelectionContent content)`: Appends the content from `start` to `end` as it is copied: its plain text, and other formats if it has them.
- `void SetSelection(int start, int end)`: Which part is selected now, from `start` to `end`; equal when none is.


## IconNode

`sealed class IconNode : Node`

A vector icon: a `Fuju.VectorPath` filled with one colour or its own embedded colours and gradients. Created with `UI.Icon`.

**Fields**

- `const float DefaultSize`: The side of an icon that is not sized otherwise, in logical pixels: Fluent's small icon size.

**Properties**

- `Color IconColor { get; set; }`: The node's own colour, or transparent when it inherits its colour (or uses a token).
- `SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `VectorPath IconPath { get; set; }`: The path drawn.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## ImageLoadState

`enum ImageLoadState`

Where an image node is in loading its source.

**Fields**

- `Empty`: The node has no source, or is not in a window.
- `Failed`: The source could not be read or decoded; `ImageNode.LoadError` says why.
- `Loaded`: The image is shown.
- `Loading`: The source is being read and decoded.


## ImageNode

`sealed class ImageNode : Node`

An image: a raster or SVG `ImageNode.ImageSource`, loaded off the UI thread and drawn at the size shown. Created with `UI.Image`.

**Properties**

- `Align HorizontalImageAlignment { get; set; }`: Where the image sits horizontally in the content box when it does not fill it; start and end follow the layout direction. Centred by default.
- `Align VerticalImageAlignment { get; set; }`: Where the image sits vertically in the content box when it does not fill it. Centred by default.
- `Exception LoadError { get; }`: Why the last load failed, or `null`. Tracked.
- `ImageLoadState LoadState { get; }`: Where the node is in loading its source. Tracked.
- `ImageSource ImageSource { get; set; }`: The image to show, or `null` for none. Tracked.
- `SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `Size NaturalSize { get; }`: The image's natural size in logical pixels, once its header has been read; empty before.
- `Stretch StretchMode { get; set; }`: How the image fills the content box. `Stretch.Uniform` by default, as in WinUI.
- `bool IsMonochrome { get; set; }`: Whether only the image's coverage is drawn, in the inherited foreground colour (the nearest ancestor's `Foreground`, else the theme's primary text colour): for monochrome icons that follow the theme and the interaction states. Changing the colour repaints without decoding again.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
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

**Properties**

- `bool IsClosed { get; }`: Whether the inbox has stopped accepting items, because it or its scope was disposed.

**Methods**

- `bool Send(T item)`: Queues an item for the handler. May be called from any thread.
- `void Dispose()`: Closes the inbox: waiting items are dropped and later ones are ignored.


## InlineAlignment

`enum InlineAlignment`

Where an inline object (`Fuju.InlineObjectSpan`) is placed on its line, vertically.

**Fields**

- `Baseline`: The node's bottom on the text's baseline, as an image in a sentence sits, or for a text node its first line's baseline on the text's. `InlineObjectSpan.BaselineOffset` raises it.
- `Bottom`: The node's bottom at the line's bottom.
- `Center`: The node's middle at the middle of the font box (ascent to descent) of the span's font.
- `Top`: The node's top at the line's top.


## InlineObjectSpan

`sealed class InlineObjectSpan : TextSpan`

A node placed in the middle of a text: an image in a sentence, a formula, a small control. Created with `UI.InlineObject`. In the text it is one character, U+FFFC (OBJECT REPLACEMENT CHARACTER).

**Properties**

- `InlineAlignment VerticalAlignment { get; }`: Where the node is placed on its line, vertically; `InlineAlignment.Baseline` by default.
- `Node ObjectNode { get; }`: The node shown.
- `float BaselineShift { get; }`: How far above where `InlineAlignment.Baseline` puts it the node is raised, in logical pixels.
- `string AlternativeText { get; }`: What the object is copied as, and what a screen reader reads in the text's value.

**Methods**

- `InlineObjectSpan Alignment(InlineAlignment alignment)`: Sets where the node is placed on its line, vertically.
- `InlineObjectSpan BaselineOffset(float offset)`: Raises the node above where `InlineAlignment.Baseline` puts it, in logical pixels (negative lowers it): for a formula whose own baseline is not at its bottom. Other alignments ignore it.


## InputModifiers

`static class InputModifiers`

Chained modifiers for focus, the keyboard, scrolling and the cursor: each changes the node it is called on and returns it.

**Methods**

- `static T Cursor<T>(this T node, CursorShape cursor)`: Sets the cursor shown while the pointer is over the node or a descendant that sets none. Disabled nodes' cursors are ignored, so the nearest enabled ancestor's applies.
- `static T Cursor<T>(this T node, Func<CursorShape> cursor)`: Binds the cursor shown over the node to a tracked function.
- `static T Cursor<T>(this T node, Func<bool> when, CursorShape cursor, CursorShape otherwise)`: Shows `cursor` over the node while a tracked condition holds and `otherwise` while it does not.
- `static T FocusOrder<T>(this T node, int order)`: Places the node in `Tab` order among the other stops of its focus scope: stops are sorted by this value, and those with the same value (zero by default) keep their tree order.
- `static T FocusScope<T>(this T node, bool contain)`: Makes the node a focus scope: the focusable nodes inside it are ordered among themselves, and the scope is one stop in its parent's order, so its contents are visited together.
- `static T Focusable<T>(this T node, bool focusable)`: Lets the node take focus, or stops it from doing so. Clickable nodes and nodes that take text are focusable without this; `.Focusable(false)` takes them out of focus and `Tab` order.
- `static T OnContextRequested<T>(this T node, Action<ContextRequestedEventArgs> handler)`: Calls a handler when the user asks for a context menu on the node or a descendant: presses the secondary button over it (on release on Windows, on press elsewhere; `Control`-click on Apple systems), holds a touch on it still for half a second, or presses the menu key or `Shift`+`F10` while it or a descendant has focus. The request goes to the deepest node concerned and bubbles to its ancestors until a handler sets `ContextRequestedEventArgs.Handled`; disabled nodes are skipped. `.ContextMenu(...)` is built on it.
- `static T OnControlKeyDown<T>(this T node, Action<KeyEventArgs> handler, bool first)`: Adds a control's own handling of key presses to the node: what a control does with a key (a list's arrows, a text box's editing). It runs after the application's `InputModifiers.OnKeyDown` handlers on the node left the press unhandled, so an application can always take a key from a control. Several run in the order they were added, each only if the ones before left the press unhandled; `first` puts this one before them, as a control built around another (a number box around a text box) takes the arrows before the inner control does.
- `static T OnDoubleClick<T>(this T node, Action action)`: Calls an action when the node or a descendant is double-clicked with the primary button: on the second press of a series the system counts as a double click (its double-click time and distance: `NSEvent.doubleClickInterval` on macOS, `GetDoubleClickTime` and `SM_CXDOUBLECLK` on Windows; on Linux, GTK's default of 400 ms within 5 logical pixels, since neither Wayland nor X11 says). Only the nearest node on the way up that takes double clicks gets it; disabled nodes are skipped.
- `static T OnFocusChanged<T>(this T node, Action<bool> handler)`: Calls a handler when the node gains (`true`) or loses focus.
- `static T OnKeyDown<T>(this T node, Action<KeyEventArgs> handler)`: Calls a handler for key presses (and repeats) that reach the node: those sent to it while it has focus and those bubbling up from a focused descendant. Set `KeyEventArgs.Handled` to stop the press. Handlers added to one node run in the order they were added, and before the node's own behaviour as a control: on a text area, a handler that takes `Enter` runs before the line break is inserted.
- `static T OnKeyUp<T>(this T node, Action<KeyEventArgs> handler)`: Calls a handler for key releases that reach the node, as `InputModifiers.OnKeyDown` does for presses.
- `static T OnPointerMoved<T>(this T node, Action<PointerEventArgs> handler)`: Calls a handler when the pointer moves over the node or a descendant, with or without a button held, routed as `InputModifiers.OnPointerPressed` routes presses. Moves are reported as the system reports them, at most once per event, and only where the pointer is: a move outside the node during a press that began on it is not reported here (`.Draggable(...)` follows a press).
- `static T OnPointerPressed<T>(this T node, Action<PointerEventArgs> handler)`: Calls a handler when a pointer button (any of them) goes down over the node or a descendant. The press goes to the deepest node under the pointer and bubbles to its ancestors until a handler sets `PointerEventArgs.Handled`; disabled nodes are skipped. `PointerEventArgs.ClickCount` counts presses in quick succession by the system's rules.
- `static T OnPointerReleased<T>(this T node, Action<PointerEventArgs> handler)`: Calls a handler when a pointer button goes up over the node or a descendant, routed as `InputModifiers.OnPointerPressed` routes presses (to the node under the pointer at the release, which need not be where the press began).
- `static T OnScroll<T>(this T node, Action<ScrollEventArgs> handler, bool first)`: Calls a handler for wheel and trackpad scrolling over the node or its descendants. Scrolling goes to the deepest node under the pointer and bubbles to its ancestors until a handler sets `ScrollEventArgs.Handled`. Disabled nodes are skipped.
- `static T RemoveFocusChanged<T>(this T node, Action<bool> handler)`: Stops calling a handler that `InputModifiers.OnFocusChanged` added.
- `static T Shortcut<T>(this T node, KeyChord chord, Action action)`: Calls an action when a key chord is pressed anywhere in the node's window while the window has keyboard focus and the node is mounted, visible and enabled. The registration lives as long as the node: it ends when the node leaves the tree.


## Insets

`readonly struct Insets : IEquatable<Insets>`

Four per-side amounts in direction-relative terms: start, top, end and bottom. Used for padding and border widths, which are resolved to physical `Fuju.Edges` from the node's `Fuju.LayoutDirection` when it is laid out and painted.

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
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Insets left, Insets right)`: Whether two sets of insets differ.
- `static bool operator ==(Insets left, Insets right)`: Whether two sets of insets are equal.


## Justify

`enum Justify`

How a container distributes the space its children leave free along its axis.

**Fields**

- `Center`: Children are packed in the middle.
- `End`: Children are packed at the end (horizontally the end edge).
- `SpaceBetween`: The free space is divided equally between adjacent children.
- `Start`: Children are packed at the start (horizontally the start edge).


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
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Key FromCodePoint(int codePoint)`: A key that produces a character.
- `static Key FromNamed(NamedKey named)`: A named key.

**Operators**

- `static Key implicit operator Key(NamedKey named)`: A named key.
- `static Key implicit operator Key(char character)`: A key that produces a character. Surrogates are not characters and are rejected.
- `static bool operator !=(Key left, Key right)`: Whether two keys differ.
- `static bool operator ==(Key left, Key right)`: Whether two keys are the same.


## KeyModifiers

`enum KeyModifiers`

Modifier keys and lock states.

**Fields**

- `Alt`: `Alt`; `Option` on Apple keyboards. `AltGr` is reported as `Control`+`Alt` where the system does so.
- `CapsLock`: Caps Lock is on. A lock state, ignored when shortcuts are matched.
- `Control`: `Control`.
- `Meta`: The Windows key, `Command` on Apple keyboards, Super on Linux.
- `None`: No modifiers.
- `NumLock`: Num Lock is on. A lock state, ignored when shortcuts are matched.
- `Primary`: The modifier that the platform's own shortcuts use: `KeyModifiers.Meta` (`Command`) on Apple systems and `KeyModifiers.Control` elsewhere (see `IPlatform.PrimaryModifier`). It only appears in shortcut chords, which resolve it when they are matched; events never carry it.
- `Shift`: `Shift`.


## Layout

`abstract class Layout : Node`

The base class of containers. A container decides how its children are sized and placed by implementing `Layout.Arrange`.

**Methods**

- `protected Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected abstract Size Arrange(LayoutChildren children, Constraints constraints)`: Measures and places the children. Each child must be measured at most once; a Debug build of Fuju throws if one is measured twice (the published packages are Release builds, which do not check).


## LayoutChild

`readonly struct LayoutChild`

One child being laid out by its container.

**Properties**

- `Node Node { get; }`: The child node, for reading the properties that concern its parent's layout.
- `Size Size { get; }`: The child's size as of its last measurement.
- `float Grow { get; }`: The child's grow factor.

**Methods**

- `Size Measure(Constraints constraints)`: Measures the child under constraints, laying out its subtree, and returns its size.
- `void Place(Point position)`: (Inherited documentation.)
- `void Place(float x, float y)`: Places the child's start-top corner relative to the content's start-top corner: `x` is the distance from the start edge (see `Fuju.Layout` on direction).


## LayoutChildren

`readonly struct LayoutChildren`

The children a container lays out during one call of `Arrange`.

**Properties**

- `LayoutChild this[int index] { get; }`: The child at an index.
- `LayoutDirection Direction { get; }`: The direction the container lays out in. Placements are mirrored for `LayoutDirection.RightToLeft` after `Arrange` returns.
- `int Count { get; }`: The number of children.


## LayoutDirection

`enum LayoutDirection`

The direction content flows in horizontally. Layout is written in terms of a start and an end edge; the direction decides which physical edge each one is.

**Fields**

- `Inherit`: Use the parent's direction (for a root, the window's).
- `LeftToRight`: Start is the left edge, end is the right edge.
- `RightToLeft`: Start is the right edge, end is the left edge: the layout is mirrored.


## LayoutPass

`sealed class LayoutPass`

One window's layout, as a node that measures itself sees it (`Node.MeasureContent`): it passes the pass to its children's `Node.Measure` and reads the direction it lays out in.

**Properties**

- `bool IsRightToLeft { get; }`: Whether the node being measured lays out right to left: start is on the right.

**Methods**

- `void AllowRemeasure()`: Lets a container measure its children once more in this pass: the one sanctioned exception to measuring each child at most once, for a scrolling container whose scroll bars take space from the content (`ScrollBarMode.AlwaysBeside`) and so learns only from the content's size whether it needs the space. It measures at most three times, and only while that decision changes.


## LinearLayout

`abstract class LinearLayout : Layout`

A container that places its children one after another along an axis.

**Properties**

- `Align ItemAlignment { get; set; }`: How children are placed across the axis, unless they set their own alignment.
- `Justify Justification { get; set; }`: How free space along the axis is distributed.
- `float Spacing { get; set; }`: The space between adjacent children, in logical pixels.

**Methods**

- `protected Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## LinuxBackdrop

`enum LinuxBackdrop`

A material on Linux, in the compositors' vocabulary: the background effect of `ext-background-effect-v1` (Wayland) or KWin's blur behind a window (`_KDE_NET_WM_BLUR_BEHIND_REGION`, X11). Neither has a tint; Fuju paints the acrylic tint over the blur.

**Fields**

- `Blur`: The compositor's blur of what is behind (`ext_background_effect_manager_v1.capability.blur`), where it offers one.
- `None`: None: the solid colour.


## ListNode

`abstract class ListNode : Scroller`

A lazily materialising, keyed, scrolling list: like `For`, it maps a tracked sequence to one node per item matched by key, but it creates only the items in or near its viewport. Created with `UI.List(source, key, template)`.

**Properties**

- `Align ItemAlignment { get; set; }`: How items are placed across the axis, unless they set their own alignment. Stretches by default.
- `Orientation FlowOrientation { get; }`: The axis the items follow each other along.
- `SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `float ContentCrossExtent { get; set; }`: The extent of the content across the axis (its width, for a vertical list), in logical pixels, or `Single.NaN` (the default) for a list that does not scroll across. When it is set, the list scrolls across too, with a second scroll bar, wheel and trackpad deltas, `Shift` with the wheel and the arrow keys across the axis; `Scroller.ScrollOffset` then has both components.
- `float EstimatedItemExtent { get; set; }`: The extent assumed for unmeasured items until any item has been measured, in logical pixels.
- `float FixedItemExtent { get; set; }`: The extent every item takes along the axis, in logical pixels, or `Single.NaN` (the default) for items that size themselves. With a fixed extent the list measures items with exactly that extent, positions are computed rather than summed, and a jump to any offset lands exactly: the path for very long uniform lists.
- `float OverscanExtent { get; set; }`: How far beyond each end of the viewport items are created, in logical pixels.
- `float Spacing { get; set; }`: The space between adjacent items, in logical pixels.
- `int Count { get; }`: The number of items in the source as of the last update.
- `int FirstVisibleIndex { get; }`: The index of the first item visible in the viewport, as of the last layout. Tracked.
- `int LastVisibleIndex { get; }`: The index of the last item visible in the viewport, as of the last layout, or -1 when the list is empty. Tracked. With `ListNode.FirstVisibleIndex` it is the visible range: what a screen reader announces as the rows on screen, or what an application loads data for.
- `int PinnedHeaderIndex { get; }`: The source index of the section header currently pinned at the start edge of the viewport, as of the last layout, or -1 if none. Tracked.

**Methods**

- `protected override Node HitTestChildren(float lx, float ly)`: (Inherited documentation.)
- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)
- `void ScrollToIndex(int index, ScrollAlignment alignment)`: Scrolls so that an item is visible, aligned as asked, at the next layout.


## ListNode<T, TKey>

`sealed class ListNode<T, TKey> : ListNode`

A `Fuju.ListNode` over items of type `T` keyed by `TKey`.

**Properties**

- `T this[int index] { get; }`: The item at an index, as of the last update.

**Methods**

- `int IndexOf(TKey key)`: The index of the item with a key, or -1 if there is none.
- `void ScrollToItem(TKey key, ScrollAlignment alignment)`: Scrolls so that the item with a key is visible, aligned as asked, at the next layout.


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
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static MacBackdrop Glass(MacGlassStyle style, Color? tint)`: Liquid Glass, an `NSGlassEffectView` of `style`, optionally tinted towards `tint` (`tintColor`). The glass's corner radius is the shape's.
- `static MacBackdrop VisualEffect(MacVisualEffectMaterial material, MacBlendingMode blending, MacVisualEffectState state)`: An `NSVisualEffectView` with `material`, `blending` (behind the window by default, as sheets and popovers blend) and `state`.

**Operators**

- `static bool operator !=(MacBackdrop left, MacBackdrop right)`: Whether two backdrops differ.
- `static bool operator ==(MacBackdrop left, MacBackdrop right)`: Whether two backdrops are equal.


## MacBackdropKind

`enum MacBackdropKind`

Which kind of macOS material a `Fuju.MacBackdrop` is.

**Fields**

- `Glass`: Liquid Glass: an `NSGlassEffectView` (macOS 26 and later).
- `None`: None: the solid colour.
- `VisualEffect`: An `NSVisualEffectView` with a vibrancy material.


## MacBlendingMode

`enum MacBlendingMode`

`NSVisualEffectBlendingMode`.

**Fields**

- `BehindWindow`: Blend with the area behind the window (such as the Desktop or other windows); what sheets and popovers use.
- `WithinWindow`: Blend with the area behind the view in the window; what toolbars use.


## MacGlassStyle

`enum MacGlassStyle`

`NSGlassEffectViewStyle`.

**Fields**

- `Clear`: Clear glass: highly translucent; only for components over visually rich backgrounds (photos, video).
- `Regular`: Standard glass: blurs and adjusts the luminosity of what is behind; for components with text (alerts, sidebars, popovers).


## MacVisualEffectMaterial

`enum MacVisualEffectMaterial`

`NSVisualEffectMaterial`: AppKit's semantic vibrancy materials, by Apple's names and values (macOS 27 SDK, `NSVisualEffectView.h`; the deprecated appearance-based ones are left out). Apple asks that a material be chosen by its intended use, not by the colour it seems to give.

**Fields**

- `ContentBackground`: The material used as the opaque background of content (e.g., by `NSScrollView`, `NSTableView`).
- `FullScreenUI`: The material used as the background of full-screen modal UI.
- `HUDWindow`: The material used as the background of heads-up display (HUD) windows.
- `HeaderView`: The material used in various in-line header or footer views (e.g., by `NSTableView`).
- `Menu`: The material used by menus.
- `Popover`: The material used in the background of `NSPopover` windows.
- `Selection`: The material used in some table views, menus, etc., to indicate selection.
- `Sheet`: The material used as the background of sheet windows.
- `Sidebar`: The material used in the background of window sidebars.
- `Titlebar`: The material used by window title bars.
- `ToolTip`: The material used as the background of tool tips.
- `UnderPageBackground`: The material used as the background behind document pages.
- `UnderWindowBackground`: The material used under window backgrounds.
- `WindowBackground`: The material used by opaque window backgrounds.


## MacVisualEffectState

`enum MacVisualEffectState`

`NSVisualEffectState`.

**Fields**

- `Active`: Use the active look always.
- `FollowsWindowActiveState`: Use the active look only when the containing window is active.
- `Inactive`: Use the inactive look always.


## MainAttribute

`sealed class MainAttribute : Attribute`

Marks the application class. The source generator emits the entry point of the platform the project is built for (the desktop `Main` on macOS, Windows and Linux), which creates the platform and runs the application on it. Mobile and web systems are deferred: the generator knows the entry point their hosts would call, but no platform for them exists.


## MaterialTint

`readonly struct MaterialTint : IEquatable<MaterialTint>`

The tint of Fluent's acrylic recipe (WinUI's `AcrylicBrush`: a luminosity blend with the tint colour at `MaterialTint.LuminosityOpacity`, then a colour blend with the tint colour at `MaterialTint.TintOpacity`), which a platform that composes the material itself applies over the blurred backdrop, and which the core paints over a bare blur.

**Properties**

- `Color TintColor { get; init; }`: The tint colour; its alpha is ignored.
- `float LuminosityOpacity { get; init; }`: The opacity of the luminosity blend, from 0 to 1 (`TintLuminosityOpacity`).
- `float TintOpacity { get; init; }`: The opacity of the colour blend, from 0 to 1 (`TintOpacity`).

**Methods**

- `bool Equals(MaterialTint other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(MaterialTint left, MaterialTint right)`: Whether two tints differ.
- `static bool operator ==(MaterialTint left, MaterialTint right)`: Whether two tints are equal.


## MenuBarItem

`sealed class MenuBarItem`

A top-level item of a `Fuju.MenuBarNode`: its title, the menu entries it opens, and whether it is enabled. Made by `UI.MenuBarItem` or directly.

**Properties**

- `Func<bool> IsEnabled { get; }`: Whether the item is enabled; tracked. `null` for always enabled.
- `MenuEntry[] Items { get; }`: The menu entries opened by this item.
- `string Title { get; }`: The item's title.


## MenuBarNode

`sealed class MenuBarNode : Layout`

A horizontal bar of top-level menu items: WinUI's `MenuBar`. Made by `UI.MenuBar`.

**Properties**

- `ReadOnlySpan<MenuBarItem> Items { get; }`: The top-level menu items.
- `ReadOnlySpan<StackLayout> ItemButtons { get; }`: The top-level item buttons, for tests and styling.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## MenuBehaviour

`sealed class MenuBehaviour : ISemanticBehaviour`

A menu attached with `.MenuFlyout(...)` or `.ContextMenu(...)`, for accessibility and tests: its entries, whether it is open, and how to open and close it.

**Properties**

- `MenuEntry[] Items { get; }`: The entries.
- `Node Target { get; }`: The node the menu belongs to.
- `PopupNode Popup { get; }`: The menu's popup.
- `bool IsOpen { get; }`: Whether the menu is open; tracked.

**Methods**

- `static MenuBehaviour Of(Node node)`: The menu or context menu attached to a node, if any (also when the node's own semantics are another behaviour's).
- `void Close()`: Closes the menu with its submenus.
- `void Open()`: Opens the menu below its target.
- `void OpenAt(Point point)`: Opens the menu with its top-start corner at a point of the window's content (a context menu).


## MenuEntry

`abstract class MenuEntry : ISemanticBehaviour`

One entry of a menu: an item, a check or radio item, a separator or a submenu. Made by `UI.MenuFlyoutItem` and its siblings.

**Properties**

- `Func<bool> IsEnabled { get; }`: Whether the entry is enabled; tracked. `null` for always.
- `VectorPath Icon { get; }`: The 16 px icon before the text, if any.
- `string Accelerator { get; }`: The keyboard accelerator's text shown at the end (`"Ctrl+C"`), if any. Showing it registers no shortcut.
- `string Text { get; }`: The text; empty for a separator.


## MenuFlyoutItemEntry

`sealed class MenuFlyoutItemEntry : MenuEntry`

A menu item that runs an action.


## MenuFlyoutItemNodes

`readonly struct MenuFlyoutItemNodes`

The nodes of a menu item: see `MenuPresenter.Item`.

**Properties**

- `Node Outer { get; }`: The node placed in the menu.
- `Node Row { get; }`: The node the pointer and keyboard act on.


## MenuFlyoutSeparatorEntry

`sealed class MenuFlyoutSeparatorEntry : MenuEntry`

A line between groups of entries.


## MenuFlyoutSubItemEntry

`sealed class MenuFlyoutSubItemEntry : MenuEntry`

An entry that opens a submenu (WinUI's `MenuFlyoutSubItem`).

**Properties**

- `MenuEntry[] Items { get; }`: The submenu's entries.


## MenuPresenter

`class MenuPresenter`

How the core's drawn menus look: a menu's surface, its items and separators, where a submenu opens beside its item, and a menu bar's items. The core keeps what they do: the keyboard, type-ahead, submenu timing, invoking entries in the code that attached them, the system's own menus where it has them, and what assistive technology is told.

**Properties**

- `Insets BarPadding { get; }`: The padding of a menu bar around its items.
- `Insets ItemMargin { get; }`: The room around an item's row, inside the menu.
- `Insets ItemPadding { get; }`: The padding inside an item's row.
- `Point SubMenuOffset { get; }`: How far a submenu is moved from its item's top, so that its first item is level with the item.
- `Style ItemStyle { get; }`: The style of an item's row, with its fill and text in every state.
- `Style SecondaryStyle { get; }`: The style of an item's accelerator and submenu arrow, which follow the row's state.
- `Style SeparatorStyle { get; }`: The style of a separator's line, 1 px high.
- `float AcceleratorSize { get; }`: The size of an item's accelerator text.
- `float BarGap { get; }`: The space between a menu bar's items.
- `float BarMinHeight { get; }`: The least height of a menu bar.
- `float CheckGap { get; }`: The space after the check mark column.
- `float IconGap { get; }`: The space after the icon column.
- `float ItemMinHeight { get; }`: The least height of an item's row.
- `float SubMenuGap { get; }`: How far a submenu reaches back over its item: a negative gap overlaps.
- `float TextSize { get; }`: The size of an item's text.
- `float TrailingGap { get; }`: The space before the accelerator and the submenu arrow.

**Methods**

- `virtual MenuFlyoutItemNodes Item(MenuEntry entry, bool checkColumn, bool iconColumn)`: The nodes of an entry that is not a separator: the row the pointer and keyboard act on, which the core makes clickable and enables or disables, and the node placed in the menu, which may be the row or contain it.
- `virtual Node Separator()`: A separator between groups of entries.
- `virtual Node Surface(ScrollViewNode scroll, ColumnLayout entries)`: A menu's surface around its entries. `entries` is the column of entries, inside `scroll`, which takes no focus; the default pads the column and puts the scroll view in `PopupPresenter.Surface`.
- `virtual Style BarItem(bool open)`: The style of a menu bar's item: closed, or while its menu is open.


## ModifierAttribute

`sealed class ModifierAttribute : Attribute`

Marks the fixed-value form of a modifier. The source generator adds the two other forms beside it: one that takes a tracked function (`System.Func`) and one that takes a `Fuju.Signal`.


## Modifiers

`static class Modifiers`

Accessibility modifiers: what a node is to assistive technologies (screen readers, voice control, switch access). The built-in controls need none of them: their behaviours say what they are.

**Methods**

- `static GridLayout AlignItems(this GridLayout node, Align alignment)`: Sets how a grid's children are placed in their cells, on both axes. The default stretches.
- `static GridLayout AlignItems(this GridLayout node, Align horizontal, Align vertical)`: Sets how a grid's children are placed in their cells, per axis.
- `static GridLayout AlignItems(this GridLayout node, Func<Align> alignment)`: Sets how a grid's children are placed in their cells, on both axes. The default stretches.
- `static GridLayout AlignItems(this GridLayout node, Func<bool> when, Align alignment, Align otherwise)`: Sets how a grid's children are placed in their cells, on both axes. The default stretches.
- `static GridLayout AlignItems(this GridLayout node, Signal<Align> alignment)`: Sets how a grid's children are placed in their cells, on both axes. The default stretches.
- `static GridLayout ColumnGap(this GridLayout node, Func<float> gap)`: Sets the space between a grid's columns.
- `static GridLayout ColumnGap(this GridLayout node, Signal<float> gap)`: Sets the space between a grid's columns.
- `static GridLayout ColumnGap(this GridLayout node, float gap)`: Sets the space between a grid's columns.
- `static GridLayout Gap(this GridLayout node, Func<float> gap)`: Sets the same space between a grid's columns and between its rows.
- `static GridLayout Gap(this GridLayout node, Signal<float> gap)`: Sets the same space between a grid's columns and between its rows.
- `static GridLayout Gap(this GridLayout node, float columns, float rows)`: Sets the space between a grid's columns and between its rows.
- `static GridLayout Gap(this GridLayout node, float gap)`: Sets the same space between a grid's columns and between its rows.
- `static GridLayout RowGap(this GridLayout node, Func<float> gap)`: Sets the space between a grid's rows.
- `static GridLayout RowGap(this GridLayout node, Signal<float> gap)`: Sets the space between a grid's rows.
- `static GridLayout RowGap(this GridLayout node, float gap)`: Sets the space between a grid's rows.
- `static HierarchyListNode<T, TKey> Expanded<T, TKey>(this HierarchyListNode<T, TKey> list, Func<T, bool> isExpanded, Action<T, bool> setExpanded)`: Binds which items of a hierarchy list are expanded to the application's state, as `Modifiers.Expanded` does for a tree: `isExpanded` is read (tracked) for every visible item that can have children, and the list calls `setExpanded` when the user expands or collapses one (`HierarchyListNode`); the rows follow when the state the getter read changes. Without it the list keeps the expansion itself, every item collapsed at first.
- `static IconNode Color(this IconNode node, Color color)`: Sets an icon's colour, overriding the inherited foreground.
- `static IconNode Color(this IconNode node, ColorToken color)`: Sets an icon's colour to a theme token, overriding the inherited foreground.
- `static IconNode Color(this IconNode node, Func<Color> color)`: Sets an icon's colour, overriding the inherited foreground.
- `static IconNode Color(this IconNode node, Func<ColorToken> color)`: Sets an icon's colour to a theme token, overriding the inherited foreground.
- `static IconNode Color(this IconNode node, Signal<Color> color)`: Sets an icon's colour, overriding the inherited foreground.
- `static IconNode Color(this IconNode node, Signal<ColorToken> color)`: Sets an icon's colour to a theme token, overriding the inherited foreground.
- `static ImageNode ErrorContent(this ImageNode node, Func<Exception, Node> error)`: Shows a subtree when the image cannot be loaded, filling the content box, built from the failure; destroyed when another load starts.
- `static ImageNode ImageAlignment(this ImageNode node, Align horizontal, Align vertical)`: Sets where an image sits in its content box when it does not fill it (and which part shows when it overflows): horizontally start, centre or end, following the layout direction, and vertically top, centre or bottom. `Align.Stretch` centres. Centred on both axes by default.
- `static ImageNode Monochrome(this ImageNode node)`: Draws only the image's coverage, in the inherited foreground colour, so that a monochrome icon follows the theme and the states of the control around it.
- `static ImageNode Monochrome(this ImageNode node, Func<bool> monochrome)`: Draws only the image's coverage, in the inherited foreground colour, so that a monochrome icon follows the theme and the states of the control around it.
- `static ImageNode Monochrome(this ImageNode node, Signal<bool> monochrome)`: Draws only the image's coverage, in the inherited foreground colour, so that a monochrome icon follows the theme and the states of the control around it.
- `static ImageNode Monochrome(this ImageNode node, bool monochrome)`: Draws only the image's coverage, in the inherited foreground colour, so that a monochrome icon follows the theme and the states of the control around it.
- `static ImageNode Placeholder(this ImageNode node, Func<Node> placeholder)`: Shows a subtree while the image loads, filling the content box: built in a scope of its own when loading starts and destroyed when the image shows or fails.
- `static ImageNode Source(this ImageNode node, Func<ImageSource> source)`: Sets the image an image node shows; `null` for none.
- `static ImageNode Source(this ImageNode node, ImageSource source)`: Sets the image an image node shows; `null` for none.
- `static ImageNode Source(this ImageNode node, Signal<ImageSource> source)`: Sets the image an image node shows; `null` for none.
- `static ImageNode Stretch(this ImageNode node, Func<Stretch> stretch)`: Sets how an image fills its node's content box (WinUI's `Stretch`); `Stretch.Uniform` by default.
- `static ImageNode Stretch(this ImageNode node, Func<bool> when, Stretch stretch, Stretch otherwise)`: Sets how an image fills its node's content box (WinUI's `Stretch`); `Stretch.Uniform` by default.
- `static ImageNode Stretch(this ImageNode node, Signal<Stretch> stretch)`: Sets how an image fills its node's content box (WinUI's `Stretch`); `Stretch.Uniform` by default.
- `static ImageNode Stretch(this ImageNode node, Stretch stretch)`: Sets how an image fills its node's content box (WinUI's `Stretch`); `Stretch.Uniform` by default.
- `static ListNode<T, TKey> AlignItems<T, TKey>(this ListNode<T, TKey> node, Align alignment)`: Sets how a list's items are placed across its axis. The default stretches them.
- `static ListNode<T, TKey> AlignItems<T, TKey>(this ListNode<T, TKey> node, Func<Align> alignment)`: Sets how a list's items are placed across its axis. The default stretches them.
- `static ListNode<T, TKey> AlignItems<T, TKey>(this ListNode<T, TKey> node, Func<bool> when, Align alignment, Align otherwise)`: Sets how a list's items are placed across its axis. The default stretches them.
- `static ListNode<T, TKey> AlignItems<T, TKey>(this ListNode<T, TKey> node, Signal<Align> alignment)`: Sets how a list's items are placed across its axis. The default stretches them.
- `static ListNode<T, TKey> EstimatedItemSize<T, TKey>(this ListNode<T, TKey> node, Func<float> extent)`: Sets the extent a list assumes for items it has not measured until it has measured any; after that it uses their average.
- `static ListNode<T, TKey> EstimatedItemSize<T, TKey>(this ListNode<T, TKey> node, Signal<float> extent)`: Sets the extent a list assumes for items it has not measured until it has measured any; after that it uses their average.
- `static ListNode<T, TKey> EstimatedItemSize<T, TKey>(this ListNode<T, TKey> node, float extent)`: Sets the extent a list assumes for items it has not measured until it has measured any; after that it uses their average.
- `static ListNode<T, TKey> Gap<T, TKey>(this ListNode<T, TKey> node, Func<float> gap)`: Sets the space between a list's items.
- `static ListNode<T, TKey> Gap<T, TKey>(this ListNode<T, TKey> node, Signal<float> gap)`: Sets the space between a list's items.
- `static ListNode<T, TKey> Gap<T, TKey>(this ListNode<T, TKey> node, float gap)`: Sets the space between a list's items.
- `static ListNode<T, TKey> Overscan<T, TKey>(this ListNode<T, TKey> node, Func<float> extent)`: Sets how far beyond each end of a list's viewport items are created, in logical pixels.
- `static ListNode<T, TKey> Overscan<T, TKey>(this ListNode<T, TKey> node, Signal<float> extent)`: Sets how far beyond each end of a list's viewport items are created, in logical pixels.
- `static ListNode<T, TKey> Overscan<T, TKey>(this ListNode<T, TKey> node, float extent)`: Sets how far beyond each end of a list's viewport items are created, in logical pixels.
- `static ListNode<T, TKey> SelectionItemContent<T, TKey>(this ListNode<T, TKey> list, Action<T, SelectionContent> content)`: Gives what an item of the list copies as when all of it is selected, its text and other formats, straight from the item's data: `.SelectionText(...)` for an item whose built form supplies formats besides plain text (a `.SelectionContent(...)` provider in its template), so that the copy has them for items out of view too.
- `static ListNode<T, TKey> SelectionText<T, TKey>(this ListNode<T, TKey> list, Func<T, string> text)`: Gives the text an item of the list copies as when all of it is selected, straight from the item's data, so that copying a selection through items that are not on screen does not build them.
- `static ListNode<T, TKey> StickyHeaders<T, TKey>(this ListNode<T, TKey> node, Func<T, bool> isHeader)`: Pins the active section header (an item for which `isHeader` returns `true`) at the start edge of the list's viewport while scrolling through its section, clipping scrolled items below it and pushing it out smoothly as the next header arrives. Pass `null` to turn sticky headers off.
- `static RelativePanelLayout ColumnGap(this RelativePanelLayout node, Func<float> gap)`: Sets the horizontal space between siblings placed by `StartOf` or `EndOf`.
- `static RelativePanelLayout ColumnGap(this RelativePanelLayout node, Signal<float> gap)`: Sets the horizontal space between siblings placed by `StartOf` or `EndOf`.
- `static RelativePanelLayout ColumnGap(this RelativePanelLayout node, float gap)`: Sets the horizontal space between siblings placed by `StartOf` or `EndOf`.
- `static RelativePanelLayout Gap(this RelativePanelLayout node, Func<float> gap)`: Sets the same space between siblings placed by relative adjacency horizontally and vertically.
- `static RelativePanelLayout Gap(this RelativePanelLayout node, Signal<float> gap)`: Sets the same space between siblings placed by relative adjacency horizontally and vertically.
- `static RelativePanelLayout Gap(this RelativePanelLayout node, float columns, float rows)`: Sets the horizontal and vertical space between siblings placed by relative adjacency.
- `static RelativePanelLayout Gap(this RelativePanelLayout node, float gap)`: Sets the same space between siblings placed by relative adjacency horizontally and vertically.
- `static RelativePanelLayout RowGap(this RelativePanelLayout node, Func<float> gap)`: Sets the vertical space between siblings placed by `Above` or `Below`.
- `static RelativePanelLayout RowGap(this RelativePanelLayout node, Signal<float> gap)`: Sets the vertical space between siblings placed by `Above` or `Below`.
- `static RelativePanelLayout RowGap(this RelativePanelLayout node, float gap)`: Sets the vertical space between siblings placed by `Above` or `Below`.
- `static ScrollViewNode ZoomFactor(this ScrollViewNode node, Func<float> factor, Action<float> onChanged)`: Binds the scroll node's zoom factor two ways to reactive state.
- `static ScrollViewNode ZoomFactor(this ScrollViewNode node, float factor)`: Sets a fixed zoom factor on the scroll node, clamped to its allowed zoom range.
- `static ScrollViewNode ZoomMode(this ScrollViewNode node, ScrollZoomMode mode)`: Sets whether the scroll node allows user zooming with the primary modifier and wheel or `+`/`-`/`0`.
- `static ScrollViewNode ZoomRange(this ScrollViewNode node, float min, float max)`: Sets the minimum and maximum allowed zoom factors on the scroll node.
- `static StackLayout AlignItems(this StackLayout node, Align alignment)`: Sets how a stack's children are placed, on both axes.
- `static StackLayout AlignItems(this StackLayout node, Func<Align> alignment)`: Sets how a stack's children are placed, on both axes.
- `static StackLayout AlignItems(this StackLayout node, Func<bool> when, Align alignment, Align otherwise)`: Sets how a stack's children are placed, on both axes.
- `static StackLayout AlignItems(this StackLayout node, Signal<Align> alignment)`: Sets how a stack's children are placed, on both axes.
- `static T Above<T>(this T node, Node sibling)`: Places this node above `sibling` in a `Fuju.RelativePanelLayout`.
- `static T AccessibilityHidden<T>(this T node)`: Hides the node and everything inside it from assistive technologies; see `Modifiers.AccessibilityHidden`.
- `static T AccessibilityHidden<T>(this T node, Func<bool> hidden)`: Hides the node and everything inside it from assistive technologies (`true`), or shows it again: for decoration, or for content that is exposed another way. The node is still drawn and still reacts.
- `static T AccessibilityHidden<T>(this T node, Signal<bool> hidden)`: Hides the node and everything inside it from assistive technologies (`true`), or shows it again: for decoration, or for content that is exposed another way. The node is still drawn and still reacts.
- `static T AccessibilityHidden<T>(this T node, bool hidden)`: Hides the node and everything inside it from assistive technologies (`true`), or shows it again: for decoration, or for content that is exposed another way. The node is still drawn and still reacts.
- `static T AccessibleAction<T>(this T node, string name, Action action)`: Adds an action assistive technologies offer for the node under a name, besides its click ("Delete", "Reply"): what a context menu or a swipe would do for a pointer user.
- `static T AccessibleDescription<T>(this T node, Func<string> description)`: Sets a description: more about the node, read after its name and role.
- `static T AccessibleDescription<T>(this T node, Signal<string> description)`: Sets a description: more about the node, read after its name and role.
- `static T AccessibleDescription<T>(this T node, string description)`: Sets a description: more about the node, read after its name and role.
- `static T AccessibleName<T>(this T node, Func<string> name)`: Sets the name a screen reader says for the node ("Save", "Volume"), overriding the text content a button or check box would take its name from. `null` goes back to the content. A node with a name and no other role is exposed as a group.
- `static T AccessibleName<T>(this T node, Signal<string> name)`: Sets the name a screen reader says for the node ("Save", "Volume"), overriding the text content a button or check box would take its name from. `null` goes back to the content. A node with a name and no other role is exposed as a group.
- `static T AccessibleName<T>(this T node, string name)`: Sets the name a screen reader says for the node ("Save", "Volume"), overriding the text content a button or check box would take its name from. `null` goes back to the content. A node with a name and no other role is exposed as a group.
- `static T Adjustable<T>(this T node, Func<double> value, Action<double> setValue, double minimum, double maximum, double smallChange, double largeChange, Orientation orientation, bool reversed)`: Makes the node adjust a value in a range with the keyboard, as WinUI's `Slider` does: the left and right arrows step by `smallChange` (left decreases, mirrored in right-to-left layout and by `reversed`), up increases and down decreases (only `reversed` flips them), and `Home` and `End` go to the ends. Steps land on multiples of `smallChange`. The node becomes focusable. Keys with `Control`, `Alt` or `Meta` are left alone, and so are `Page Up` and `Page Down`, which WinUI's slider ignores.
- `static T AlignBottomWith<T>(this T node, Node sibling)`: Aligns this node's bottom edge with `sibling`'s bottom edge in a `Fuju.RelativePanelLayout`.
- `static T AlignBottomWithPanel<T>(this T node)`: Aligns this node's bottom edge with the panel's content bottom edge in a `Fuju.RelativePanelLayout`.
- `static T AlignBottomWithPanel<T>(this T node, Func<bool> align)`: Aligns this node's bottom edge with the panel's content bottom edge in a `Fuju.RelativePanelLayout`.
- `static T AlignBottomWithPanel<T>(this T node, Signal<bool> align)`: Aligns this node's bottom edge with the panel's content bottom edge in a `Fuju.RelativePanelLayout`.
- `static T AlignBottomWithPanel<T>(this T node, bool align)`: Aligns this node's bottom edge with the panel's content bottom edge in a `Fuju.RelativePanelLayout`.
- `static T AlignEndWith<T>(this T node, Node sibling)`: Aligns this node's end edge with `sibling`'s end edge in a `Fuju.RelativePanelLayout`.
- `static T AlignEndWithPanel<T>(this T node)`: Aligns this node's end edge with the panel's content end edge in a `Fuju.RelativePanelLayout`.
- `static T AlignEndWithPanel<T>(this T node, Func<bool> align)`: Aligns this node's end edge with the panel's content end edge in a `Fuju.RelativePanelLayout`.
- `static T AlignEndWithPanel<T>(this T node, Signal<bool> align)`: Aligns this node's end edge with the panel's content end edge in a `Fuju.RelativePanelLayout`.
- `static T AlignEndWithPanel<T>(this T node, bool align)`: Aligns this node's end edge with the panel's content end edge in a `Fuju.RelativePanelLayout`.
- `static T AlignHorizontalCenterWith<T>(this T node, Node sibling)`: Aligns this node's horizontal centre with `sibling`'s horizontal centre in a `Fuju.RelativePanelLayout`.
- `static T AlignHorizontalCenterWithPanel<T>(this T node)`: Centres this node horizontally inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `static T AlignHorizontalCenterWithPanel<T>(this T node, Func<bool> align)`: Centres this node horizontally inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `static T AlignHorizontalCenterWithPanel<T>(this T node, Signal<bool> align)`: Centres this node horizontally inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `static T AlignHorizontalCenterWithPanel<T>(this T node, bool align)`: Centres this node horizontally inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `static T AlignItems<T>(this T node, Align alignment)`: Sets how a row's or column's children are placed across its axis.
- `static T AlignItems<T>(this T node, Func<Align> alignment)`: Sets how a row's or column's children are placed across its axis.
- `static T AlignItems<T>(this T node, Func<bool> when, Align alignment, Align otherwise)`: Sets how a row's or column's children are placed across its axis.
- `static T AlignItems<T>(this T node, Signal<Align> alignment)`: Sets how a row's or column's children are placed across its axis.
- `static T AlignSelf<T>(this T node, Align alignment)`: Overrides how the parent places this node: across the axis of a row, column or list, on both axes in a stack or grid cell, and across the line in a wrapping container.
- `static T AlignSelf<T>(this T node, Align horizontal, Align vertical)`: Overrides how the parent places this node, per axis. A row reads only the vertical alignment and a column only the horizontal one; stacks and grid cells read both.
- `static T AlignSelf<T>(this T node, Func<Align> alignment)`: Overrides how the parent places this node: across the axis of a row, column or list, on both axes in a stack or grid cell, and across the line in a wrapping container.
- `static T AlignSelf<T>(this T node, Func<bool> when, Align alignment, Align otherwise)`: Overrides how the parent places this node: across the axis of a row, column or list, on both axes in a stack or grid cell, and across the line in a wrapping container.
- `static T AlignSelf<T>(this T node, Signal<Align> alignment)`: Overrides how the parent places this node: across the axis of a row, column or list, on both axes in a stack or grid cell, and across the line in a wrapping container.
- `static T AlignStartWith<T>(this T node, Node sibling)`: Aligns this node's start edge with `sibling`'s start edge in a `Fuju.RelativePanelLayout`.
- `static T AlignStartWithPanel<T>(this T node)`: Aligns this node's start edge with the panel's content start edge in a `Fuju.RelativePanelLayout`.
- `static T AlignStartWithPanel<T>(this T node, Func<bool> align)`: Aligns this node's start edge with the panel's content start edge in a `Fuju.RelativePanelLayout`.
- `static T AlignStartWithPanel<T>(this T node, Signal<bool> align)`: Aligns this node's start edge with the panel's content start edge in a `Fuju.RelativePanelLayout`.
- `static T AlignStartWithPanel<T>(this T node, bool align)`: Aligns this node's start edge with the panel's content start edge in a `Fuju.RelativePanelLayout`.
- `static T AlignTopWith<T>(this T node, Node sibling)`: Aligns this node's top edge with `sibling`'s top edge in a `Fuju.RelativePanelLayout`.
- `static T AlignTopWithPanel<T>(this T node)`: Aligns this node's top edge with the panel's content top edge in a `Fuju.RelativePanelLayout`.
- `static T AlignTopWithPanel<T>(this T node, Func<bool> align)`: Aligns this node's top edge with the panel's content top edge in a `Fuju.RelativePanelLayout`.
- `static T AlignTopWithPanel<T>(this T node, Signal<bool> align)`: Aligns this node's top edge with the panel's content top edge in a `Fuju.RelativePanelLayout`.
- `static T AlignTopWithPanel<T>(this T node, bool align)`: Aligns this node's top edge with the panel's content top edge in a `Fuju.RelativePanelLayout`.
- `static T AlignVerticalCenterWith<T>(this T node, Node sibling)`: Aligns this node's vertical centre with `sibling`'s vertical centre in a `Fuju.RelativePanelLayout`.
- `static T AlignVerticalCenterWithPanel<T>(this T node)`: Centres this node vertically inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `static T AlignVerticalCenterWithPanel<T>(this T node, Func<bool> align)`: Centres this node vertically inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `static T AlignVerticalCenterWithPanel<T>(this T node, Signal<bool> align)`: Centres this node vertically inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `static T AlignVerticalCenterWithPanel<T>(this T node, bool align)`: Centres this node vertically inside the panel's content box in a `Fuju.RelativePanelLayout`.
- `static T AspectRatio<T>(this T node, Func<float> ratio)`: Keeps the node's width-to-height ratio: it takes the largest width it may and the height the ratio gives, corrected to fit its limits. Ignored where neither axis is bounded. `Single.NaN` removes the ratio.
- `static T AspectRatio<T>(this T node, Signal<float> ratio)`: Keeps the node's width-to-height ratio: it takes the largest width it may and the height the ratio gives, corrected to fit its limits. Ignored where neither axis is bounded. `Single.NaN` removes the ratio.
- `static T AspectRatio<T>(this T node, float ratio)`: Keeps the node's width-to-height ratio: it takes the largest width it may and the height the ratio gives, corrected to fit its limits. Ignored where neither axis is bounded. `Single.NaN` removes the ratio.
- `static T BackdropBlur<T>(this T node, Func<float> radius)`: Blurs what is drawn behind the node, inside its bounds and corner radii, under its own background and content: a frosted (acrylic) surface, as CSS `backdrop-filter: blur()`. The radius is the blur's standard deviation in logical pixels; zero turns it off. Give the node a translucent background to tint the blur.
- `static T BackdropBlur<T>(this T node, Signal<float> radius)`: Blurs what is drawn behind the node, inside its bounds and corner radii, under its own background and content: a frosted (acrylic) surface, as CSS `backdrop-filter: blur()`. The radius is the blur's standard deviation in logical pixels; zero turns it off. Give the node a translucent background to tint the blur.
- `static T BackdropBlur<T>(this T node, float radius)`: Blurs what is drawn behind the node, inside its bounds and corner radii, under its own background and content: a frosted (acrylic) surface, as CSS `backdrop-filter: blur()`. The radius is the blur's standard deviation in logical pixels; zero turns it off. Give the node a translucent background to tint the blur.
- `static T Background<T>(this T node, Color color)`: Sets the background colour.
- `static T Background<T>(this T node, ColorToken color)`: Sets the background colour to a theme token, resolved when the node paints.
- `static T Background<T>(this T node, Func<Color> color)`: Sets the background colour.
- `static T Background<T>(this T node, Func<ColorToken> color)`: Sets the background colour to a theme token, resolved when the node paints.
- `static T Background<T>(this T node, Signal<Color> color)`: Sets the background colour.
- `static T Background<T>(this T node, Signal<ColorToken> color)`: Sets the background colour to a theme token, resolved when the node paints.
- `static T BackgroundInsideBorder<T>(this T node, bool inside)`: Stops the node's background at the inside of its border, so that the border shows what is behind the node, as WinUI's `BackgroundSizing = InnerBorderEdge` does; `false` fills under the border again.
- `static T Below<T>(this T node, Node sibling)`: Places this node below `sibling` in a `Fuju.RelativePanelLayout`.
- `static T Border<T>(this T node, Insets widths, Color color)`: Sets a border with a width per side, in direction-relative terms: the start width is on the left in left-to-right layout and on the right in right-to-left layout.
- `static T Border<T>(this T node, Insets widths, ColorToken color)`: Sets a border with a width per side in a theme colour.
- `static T Border<T>(this T node, Insets widths, Func<Color> color)`: Sets a border with a width per side, in direction-relative terms: the start width is on the left in left-to-right layout and on the right in right-to-left layout.
- `static T Border<T>(this T node, Insets widths, Func<ColorToken> color)`: Sets a border with a width per side in a theme colour.
- `static T Border<T>(this T node, Insets widths, Func<StrokeToken> stroke)`: Sets a border with a width per side in a theme stroke.
- `static T Border<T>(this T node, Insets widths, Signal<Color> color)`: Sets a border with a width per side, in direction-relative terms: the start width is on the left in left-to-right layout and on the right in right-to-left layout.
- `static T Border<T>(this T node, Insets widths, Signal<ColorToken> color)`: Sets a border with a width per side in a theme colour.
- `static T Border<T>(this T node, Insets widths, Signal<StrokeToken> stroke)`: Sets a border with a width per side in a theme stroke.
- `static T Border<T>(this T node, Insets widths, StrokeToken stroke)`: Sets a border with a width per side in a theme stroke.
- `static T Border<T>(this T node, float width, Color color)`: Sets a border of the same width on every side. It is drawn inside the node and takes no layout space.
- `static T Border<T>(this T node, float width, ColorToken color)`: Sets a border of one width in a theme colour.
- `static T Border<T>(this T node, float width, Func<Color> color)`: Sets a border of the same width on every side. It is drawn inside the node and takes no layout space.
- `static T Border<T>(this T node, float width, Func<ColorToken> color)`: Sets a border of one width in a theme colour.
- `static T Border<T>(this T node, float width, Func<StrokeToken> stroke)`: Sets a border of one width in a theme stroke, such as `FluentStrokes.ControlElevationBorder`.
- `static T Border<T>(this T node, float width, Signal<Color> color)`: Sets a border of the same width on every side. It is drawn inside the node and takes no layout space.
- `static T Border<T>(this T node, float width, Signal<ColorToken> color)`: Sets a border of one width in a theme colour.
- `static T Border<T>(this T node, float width, Signal<StrokeToken> stroke)`: Sets a border of one width in a theme stroke, such as `FluentStrokes.ControlElevationBorder`.
- `static T Border<T>(this T node, float width, StrokeToken stroke)`: Sets a border of one width in a theme stroke, such as `FluentStrokes.ControlElevationBorder`.
- `static T Cell<T>(this T node, int column, int row)`: Places the node in a grid cell. Columns and rows count from zero; columns count from the start edge. A node without a cell is placed in the next free cell, row by row.
- `static T Checkable<T>(this T node, Func<bool> isChecked, Action<bool> setChecked, bool keypad)`: Makes the node a two-state toggle bound to a value: a click (a primary press released over it, or `Space` released while it has focus) sets the opposite value. `Enter` does not toggle it, and the keypad's `+` and `-` check and uncheck it, as with WinUI's `CheckBox`. The node becomes focusable and shows its pressed style while `Space` is held. Ignored while the node or an ancestor is disabled.
- `static T Checkable<T>(this T node, Func<bool?> state, Action<bool?> setState)`: Makes the node a three-state toggle: unchecked, checked and indeterminate (`null`), which a click cycles through in that order, as WinUI's `IsThreeState` checkbox does. Otherwise as the two-state form, without the keypad keys.
- `static T Clickable<T>(this T node, Action onClick)`: Calls an action when the node is clicked: pressed with the primary button and released over it, or, while it has focus, `Enter` pressed or `Space` pressed and released. The node becomes focusable and shows its `Pressed` style while such a key is held. Ignored while the node or an ancestor is disabled.
- `static T ClicksOnEnter<T>(this T node, bool clicks)`: Whether `Enter` clicks the node while it has focus; `Space` always does. A clickable node takes both; a checkbox, radio button or toggle switch made with `.Checkable` or `.Selectable` takes only `Space`, as WinUI's do, unless this turns `Enter` back on (a toggle button).
- `static T Clip<T>(this T node)`: Confines the node's descendants to its bounds, for painting and hit testing.
- `static T ContextMenu<T>(this T node, params MenuEntry[] items)`: Gives the node a context menu (WinUI's `ContextFlyout`): it opens at the pointer on a secondary click (on release on Windows), a `Control`-click on Apple systems or a long press, and below the node's start corner on the menu key or `Shift`+`F10` while the node or something in it has focus. It is the same menu as `Modifiers.MenuFlyout`.
- `static T Controls<T>(this T node, Node controlled)`: Says that the node controls another: a tab its panel, a button the region it shows.
- `static T CornerRadius<T>(this T node, CornerRadii radii)`: Rounds each physical corner by its own radius; the corners stay where they are in right-to-left layout.
- `static T CornerRadius<T>(this T node, Func<CornerRadii> radii)`: Rounds each physical corner by its own radius; the corners stay where they are in right-to-left layout.
- `static T CornerRadius<T>(this T node, Func<MetricToken> radius)`: Rounds every corner by a theme metric, such as `ThemeMetrics.CornerRadius`.
- `static T CornerRadius<T>(this T node, Func<RelativeCornerRadii> radii)`: Rounds each corner by its own radius in start/end terms, which mirror in right-to-left layout: `.CornerRadius(RelativeCornerRadii.Start(4))` rounds the left corners in left-to-right layout and the right ones in right-to-left layout. The clip, shadow and focus visual follow.
- `static T CornerRadius<T>(this T node, Func<float> radius)`: Rounds every corner by the same radius.
- `static T CornerRadius<T>(this T node, MetricToken radius)`: Rounds every corner by a theme metric, such as `ThemeMetrics.CornerRadius`.
- `static T CornerRadius<T>(this T node, RelativeCornerRadii radii)`: Rounds each corner by its own radius in start/end terms, which mirror in right-to-left layout: `.CornerRadius(RelativeCornerRadii.Start(4))` rounds the left corners in left-to-right layout and the right ones in right-to-left layout. The clip, shadow and focus visual follow.
- `static T CornerRadius<T>(this T node, Signal<CornerRadii> radii)`: Rounds each physical corner by its own radius; the corners stay where they are in right-to-left layout.
- `static T CornerRadius<T>(this T node, Signal<MetricToken> radius)`: Rounds every corner by a theme metric, such as `ThemeMetrics.CornerRadius`.
- `static T CornerRadius<T>(this T node, Signal<RelativeCornerRadii> radii)`: Rounds each corner by its own radius in start/end terms, which mirror in right-to-left layout: `.CornerRadius(RelativeCornerRadii.Start(4))` rounds the left corners in left-to-right layout and the right ones in right-to-left layout. The clip, shadow and focus visual follow.
- `static T CornerRadius<T>(this T node, Signal<float> radius)`: Rounds every corner by the same radius.
- `static T CornerRadius<T>(this T node, float radius)`: Rounds every corner by the same radius.
- `static T DescribedBy<T>(this T node, Node description)`: Describes the node by another node's text (a hint below a field).
- `static T Direction<T>(this T node, Func<LayoutDirection> direction)`: Sets the layout direction of the node and its subtree. `LayoutDirection.RightToLeft` mirrors the layout: rows flow from the right, start padding is on the right, start alignment is the right edge. `LayoutDirection.Inherit` follows the parent again.
- `static T Direction<T>(this T node, Func<bool> when, LayoutDirection direction, LayoutDirection otherwise)`: Sets the layout direction of the node and its subtree. `LayoutDirection.RightToLeft` mirrors the layout: rows flow from the right, start padding is on the right, start alignment is the right edge. `LayoutDirection.Inherit` follows the parent again.
- `static T Direction<T>(this T node, LayoutDirection direction)`: Sets the layout direction of the node and its subtree. `LayoutDirection.RightToLeft` mirrors the layout: rows flow from the right, start padding is on the right, start alignment is the right edge. `LayoutDirection.Inherit` follows the parent again.
- `static T Direction<T>(this T node, Signal<LayoutDirection> direction)`: Sets the layout direction of the node and its subtree. `LayoutDirection.RightToLeft` mirrors the layout: rows flow from the right, start padding is on the right, start alignment is the right edge. `LayoutDirection.Inherit` follows the parent again.
- `static T Disabled<T>(this T node, Action<Style> style)`: Overrides paint properties while the node or an ancestor is disabled. While it applies, no other state style does.
- `static T Disabled<T>(this T node, Style style)`: Overrides paint properties while the node or an ancestor is disabled, with a shared style.
- `static T Draggable<T>(this T node, Action<DragEventArgs> onDrag, float threshold, float systemMultiple)`: Calls a handler while the node is dragged: pressed with the primary button and moved while held. The node receives every move until the release, wherever the pointer goes, then `DragPhase.Ended`, or `DragPhase.Cancelled` if the press is cancelled or the node leaves the tree. Ignored while the node or an ancestor is disabled.
- `static T Elevation<T>(this T node, ElevationToken elevation)`: Casts the shadow of a theme depth, such as `ThemeElevation.Popup`.
- `static T Elevation<T>(this T node, Func<ElevationToken> elevation)`: Casts the shadow of a theme depth, such as `ThemeElevation.Popup`.
- `static T Elevation<T>(this T node, Signal<ElevationToken> elevation)`: Casts the shadow of a theme depth, such as `ThemeElevation.Popup`.
- `static T Enabled<T>(this T node, Func<bool> enabled)`: Enables or disables input for the node and everything inside it.
- `static T Enabled<T>(this T node, Signal<bool> enabled)`: Enables or disables input for the node and everything inside it.
- `static T Enabled<T>(this T node, bool enabled)`: Enables or disables input for the node and everything inside it.
- `static T EndOf<T>(this T node, Node sibling)`: Places this node to the end of `sibling` in a `Fuju.RelativePanelLayout`.
- `static T Enter<T>(this T node, Action<Style> from, MotionToken motion)`: Makes the node enter: when it is added to a window that is already showing (a `Show` branch, a `Dynamic` block's new subtree, a `For` or `List` item added to the source, or any insertion), it starts from the listed paint properties and animates to its own. A `List` item that is created because it scrolled into view does not enter.
- `static T EnterTiming<T>(this T node, StyleProperties properties, Motion motion, TimeSpan delay)`: Times some properties of the entrance (`Modifiers.Enter`) differently from the rest, as a storyboard times each of its animations: a popup slides over 367 ms while it fades in over 83 ms after 83 ms (`delay`, a storyboard key frame's begin time). Later calls win for the properties they name.
- `static T Exit<T>(this T node, Action<Style> to, MotionToken motion)`: Makes the node exit: when its `Show` branch, `Dynamic` subtree, or `For` or `List` item is removed, it stays, painted but out of reach of input and focus, while it animates to the listed paint properties, and is removed after. A `List` item that scrolls out of view goes at once.
- `static T ExitTiming<T>(this T node, StyleProperties properties, Motion motion, TimeSpan delay)`: Times some properties of the exit (`Modifiers.Exit`) differently from the rest.
- `static T Flyout<T>(this T node, Func<Node> content, FlyoutPlacement placement)`: Attaches a flyout to the node: WinUI's `Button.Flyout`. A click on the node (or `Enter` or `Space` while it has focus) opens `content` in a light-dismissed popup beside it, in Fluent's look; the node becomes clickable if it was not, and keeps any click it had.
- `static T FocusVisible<T>(this T node, Action<Style> style)`: Overrides paint properties while the node has focus that arrived by keyboard (`Tab`), the usual condition for a focus visual: `s => s.FocusVisual()`. Takes precedence over every other state but disabled.
- `static T FocusVisible<T>(this T node, Style style)`: Overrides paint properties while the node has keyboard focus, with a shared style.
- `static T Focused<T>(this T node, Action<Style> style)`: Overrides paint properties while the node has focus and its window has keyboard focus. Takes precedence over hover and pressed styles.
- `static T Focused<T>(this T node, Style style)`: Overrides paint properties while the node has focus, with a shared style.
- `static T Font<T>(this T node, FontFamily family)`: Sets the font family list: a text node's own, or that inherited by the text in a subtree. The first family the system has, or the application loaded (`FontFamily.FromResource`), is used.
- `static T Font<T>(this T node, Func<FontFamily> family)`: Sets the font family list: a text node's own, or that inherited by the text in a subtree. The first family the system has, or the application loaded (`FontFamily.FromResource`), is used.
- `static T Font<T>(this T node, Signal<FontFamily> family)`: Sets the font family list: a text node's own, or that inherited by the text in a subtree. The first family the system has, or the application loaded (`FontFamily.FromResource`), is used.
- `static T FontSize<T>(this T node, Func<float> size)`: Sets the font size, in logical pixels: a text node's own, or that inherited by the text in a subtree.
- `static T FontSize<T>(this T node, Signal<float> size)`: Sets the font size, in logical pixels: a text node's own, or that inherited by the text in a subtree.
- `static T FontSize<T>(this T node, float size)`: Sets the font size, in logical pixels: a text node's own, or that inherited by the text in a subtree.
- `static T FontWeight<T>(this T node, Func<int> weight)`: Sets the font weight (100 to 900) inherited by the text in a subtree.
- `static T FontWeight<T>(this T node, Signal<int> weight)`: Sets the font weight (100 to 900) inherited by the text in a subtree.
- `static T FontWeight<T>(this T node, int weight)`: Sets the font weight (100 to 900) inherited by the text in a subtree.
- `static T Foreground<T>(this T node, Color color)`: Sets the foreground colour: the colour of the text in the node's subtree that sets none of its own. On a text node, its own colour.
- `static T Foreground<T>(this T node, ColorToken color)`: Sets the foreground colour to a theme token.
- `static T Foreground<T>(this T node, Func<Color> color)`: Sets the foreground colour: the colour of the text in the node's subtree that sets none of its own. On a text node, its own colour.
- `static T Foreground<T>(this T node, Func<ColorToken> color)`: Sets the foreground colour to a theme token.
- `static T Foreground<T>(this T node, Signal<Color> color)`: Sets the foreground colour: the colour of the text in the node's subtree that sets none of its own. On a text node, its own colour.
- `static T Foreground<T>(this T node, Signal<ColorToken> color)`: Sets the foreground colour to a theme token.
- `static T Gap<T>(this T node, Func<float> gap)`: Sets the space between a row's or column's children.
- `static T Gap<T>(this T node, Signal<float> gap)`: Sets the space between a row's or column's children.
- `static T Gap<T>(this T node, float gap)`: Sets the space between a row's or column's children.
- `static T Grow<T>(this T node, Func<float> factor)`: Makes the node take a share of its row's or column's free space, within its own minimum and maximum along that axis.
- `static T Grow<T>(this T node, Signal<float> factor)`: Makes the node take a share of its row's or column's free space, within its own minimum and maximum along that axis.
- `static T Grow<T>(this T node, float factor)`: Makes the node take a share of its row's or column's free space, within its own minimum and maximum along that axis.
- `static T Heading<T>(this T node, int level)`: Makes the node a heading of a level from 1 (the most important) to 6: screen readers list and jump between headings.
- `static T Height<T>(this T node, Func<float> height)`: Fixes the height, within the parent's constraints. `Single.NaN` sizes to the content.
- `static T Height<T>(this T node, Signal<float> height)`: Fixes the height, within the parent's constraints. `Single.NaN` sizes to the content.
- `static T Height<T>(this T node, float height)`: Fixes the height, within the parent's constraints. `Single.NaN` sizes to the content.
- `static T Hover<T>(this T node, Action<Style> style)`: Overrides paint properties while the pointer is over the node.
- `static T Hover<T>(this T node, Style style)`: Overrides paint properties while the pointer is over the node, with a shared style.
- `static T InteractionStateFrom<T>(this T node, Node source)`: Makes the node's state styles (hover, pressed, focused, focus-visible) follow the interaction state of another node instead of its own: a part of a control, such as a checkbox's box, shows the control's hover while the pointer is over the control's label. Disabled still comes from the node and its ancestors.
- `static T Italic<T>(this T node)`: Makes text italic: a text node's own slant, or that inherited by the text in a subtree.
- `static T Italic<T>(this T node, Func<bool> italic)`: Makes text italic, or upright with `false`: a text node's own slant, or that inherited by the text in a subtree. Within the family the text system picks the italic face; where a family has none, DirectWrite and the Linux text system slant the upright one and Core Text uses the family's nearest face.
- `static T Italic<T>(this T node, Signal<bool> italic)`: Makes text italic, or upright with `false`: a text node's own slant, or that inherited by the text in a subtree. Within the family the text system picks the italic face; where a family has none, DirectWrite and the Linux text system slant the upright one and Core Text uses the family's nearest face.
- `static T Italic<T>(this T node, bool italic)`: Makes text italic, or upright with `false`: a text node's own slant, or that inherited by the text in a subtree. Within the family the text system picks the italic face; where a family has none, DirectWrite and the Linux text system slant the upright one and Core Text uses the family's nearest face.
- `static T ItemExtent<T>(this T node, Func<float> extent)`: Gives every item of a list the same extent along its axis (their height, in a vertical list): the list then measures each item at exactly that extent and computes positions instead of summing measured ones, so very long lists scroll and jump exactly. `Single.NaN` lets items size themselves again.
- `static T ItemExtent<T>(this T node, Signal<float> extent)`: Gives every item of a list the same extent along its axis (their height, in a vertical list): the list then measures each item at exactly that extent and computes positions instead of summing measured ones, so very long lists scroll and jump exactly. `Single.NaN` lets items size themselves again.
- `static T ItemExtent<T>(this T node, float extent)`: Gives every item of a list the same extent along its axis (their height, in a vertical list): the list then measures each item at exactly that extent and computes positions instead of summing measured ones, so very long lists scroll and jump exactly. `Single.NaN` lets items size themselves again.
- `static T Justify<T>(this T node, Func<Justify> justification)`: Sets how a row or column distributes free space along its axis.
- `static T Justify<T>(this T node, Func<bool> when, Justify justification, Justify otherwise)`: Sets how a row or column distributes free space along its axis.
- `static T Justify<T>(this T node, Justify justification)`: Sets how a row or column distributes free space along its axis.
- `static T Justify<T>(this T node, Signal<Justify> justification)`: Sets how a row or column distributes free space along its axis.
- `static T LabelledBy<T>(this T node, Node label)`: Names the node by another node's text: a text field by the label next to it. A name set with `.AccessibleName` wins.
- `static T Language<T>(this T node, Func<string> language)`: Sets the language of the text in a subtree, or of a text node, as a BCP 47 tag such as `"ja"`, `"zh-Hans"`, `"zh-Hant"`, `"ko"` or `"en-GB"`; `null` inherits it from the parent, and at the root from `Window.Language`.
- `static T Language<T>(this T node, Signal<string> language)`: Sets the language of the text in a subtree, or of a text node, as a BCP 47 tag such as `"ja"`, `"zh-Hans"`, `"zh-Hant"`, `"ko"` or `"en-GB"`; `null` inherits it from the parent, and at the root from `Window.Language`.
- `static T Language<T>(this T node, string language)`: Sets the language of the text in a subtree, or of a text node, as a BCP 47 tag such as `"ja"`, `"zh-Hans"`, `"zh-Hant"`, `"ko"` or `"en-GB"`; `null` inherits it from the parent, and at the root from `Window.Language`.
- `static T LineHeight<T>(this T node, Func<float> height)`: Sets the line height in logical pixels: a text node's own, or that inherited by the text in a subtree.
- `static T LineHeight<T>(this T node, Signal<float> height)`: Sets the line height in logical pixels: a text node's own, or that inherited by the text in a subtree.
- `static T LineHeight<T>(this T node, float height)`: Sets the line height in logical pixels: a text node's own, or that inherited by the text in a subtree.
- `static T LiveRegion<T>(this T node, LiveRegion live)`: Makes changes of the node's text announced while the user is somewhere else (a status line, a count of results). `LiveRegion.Assertive` interrupts; use it for what is urgent.
- `static T MaxHeight<T>(this T node, Func<float> height)`: Sets the largest height the node takes. The parent's constraints win over it; it wins over a fixed height. `Single.PositiveInfinity` removes the limit.
- `static T MaxHeight<T>(this T node, Signal<float> height)`: Sets the largest height the node takes. The parent's constraints win over it; it wins over a fixed height. `Single.PositiveInfinity` removes the limit.
- `static T MaxHeight<T>(this T node, float height)`: Sets the largest height the node takes. The parent's constraints win over it; it wins over a fixed height. `Single.PositiveInfinity` removes the limit.
- `static T MaxWidth<T>(this T node, Func<float> width)`: Sets the largest width the node takes. The parent's constraints win over it; it wins over a fixed width. `Single.PositiveInfinity` removes the limit.
- `static T MaxWidth<T>(this T node, Signal<float> width)`: Sets the largest width the node takes. The parent's constraints win over it; it wins over a fixed width. `Single.PositiveInfinity` removes the limit.
- `static T MaxWidth<T>(this T node, float width)`: Sets the largest width the node takes. The parent's constraints win over it; it wins over a fixed width. `Single.PositiveInfinity` removes the limit.
- `static T MenuFlyout<T>(this T node, Func<MenuEntry[]> items)`: Attaches a menu whose entries are made each time it opens, as an overflow menu's are: a click on the node (or `Enter` or `Space` while it has focus) opens `items`' entries below it, otherwise as `Modifiers.MenuFlyout`.
- `static T MenuFlyout<T>(this T node, params MenuEntry[] items)`: Attaches a menu to the node, opened by a click (or `Enter` or `Space`) below its start corner: WinUI's `MenuFlyout` as a button's flyout. The node becomes clickable if it was not and keeps any click it had.
- `static T MinHeight<T>(this T node, Func<float> height)`: Sets the smallest height the node takes. The parent's constraints win over it; it wins over a fixed height.
- `static T MinHeight<T>(this T node, Signal<float> height)`: Sets the smallest height the node takes. The parent's constraints win over it; it wins over a fixed height.
- `static T MinHeight<T>(this T node, float height)`: Sets the smallest height the node takes. The parent's constraints win over it; it wins over a fixed height.
- `static T MinWidth<T>(this T node, Func<float> width)`: Sets the smallest width the node takes. The parent's constraints win over it; it wins over a fixed width.
- `static T MinWidth<T>(this T node, Signal<float> width)`: Sets the smallest width the node takes. The parent's constraints win over it; it wins over a fixed width.
- `static T MinWidth<T>(this T node, float width)`: Sets the smallest width the node takes. The parent's constraints win over it; it wins over a fixed width.
- `static T NativeContextMenu<T>(this T node, params MenuEntry[] items)`: Gives the node a context menu that the system shows where it has one, and that is otherwise the drawn menu of `Modifiers.ContextMenu`. It opens on the same requests: a secondary click, a `Control`-click on Apple systems, a long press, and the menu key or `Shift`+`F10` while the node or something in it has focus.
- `static T Opacity<T>(this T node, Func<float> opacity)`: Sets the opacity of the node and everything inside it as one group, from 0 to 1. Paint only. Below one, the subtree is drawn into an offscreen layer and composited at this opacity, so overlapping children do not show through each other; one draws directly, without a layer. Can be animated and set by state styles, like every style property; the same value as `Node.GroupOpacity`.
- `static T Opacity<T>(this T node, Signal<float> opacity)`: Sets the opacity of the node and everything inside it as one group, from 0 to 1. Paint only. Below one, the subtree is drawn into an offscreen layer and composited at this opacity, so overlapping children do not show through each other; one draws directly, without a layer. Can be animated and set by state styles, like every style property; the same value as `Node.GroupOpacity`.
- `static T Opacity<T>(this T node, float opacity)`: Sets the opacity of the node and everything inside it as one group, from 0 to 1. Paint only. Below one, the subtree is drawn into an offscreen layer and composited at this opacity, so overlapping children do not show through each other; one draws directly, without a layer. Can be animated and set by state styles, like every style property; the same value as `Node.GroupOpacity`.
- `static T Owns<T>(this T node, Node owned)`: Says that the node owns another that sits elsewhere in the tree (a menu button the menu in its popup).
- `static T Padding<T>(this T node, Func<Insets> padding)`: Sets the padding on each side from direction-relative insets.
- `static T Padding<T>(this T node, Func<float> all)`: Sets the same padding on every side.
- `static T Padding<T>(this T node, Insets padding)`: Sets the padding on each side from direction-relative insets.
- `static T Padding<T>(this T node, Signal<Insets> padding)`: Sets the padding on each side from direction-relative insets.
- `static T Padding<T>(this T node, Signal<float> all)`: Sets the same padding on every side.
- `static T Padding<T>(this T node, float all)`: Sets the same padding on every side.
- `static T Padding<T>(this T node, float horizontal, float vertical)`: Sets horizontal (start and end) and vertical (top and bottom) padding.
- `static T Padding<T>(this T node, float start, float top, float end, float bottom)`: Sets the padding on each side, in direction-relative terms: `start` is on the left in left-to-right layout and on the right in right-to-left layout. Write it with named arguments: `.Padding(start: 12, end: 4)`.
- `static T PopupFor<T>(this T node, Node owner)`: Says that the node is the popup of another: a menu of the button that opened it.
- `static T Pressed<T>(this T node, Action<Style> style)`: Overrides paint properties while the node is pressed. Takes precedence over `Modifiers.Hover`.
- `static T Pressed<T>(this T node, Style style)`: Overrides paint properties while the node is pressed, with a shared style.
- `static T Repeating<T>(this T node, Action onClick, int delayMilliseconds, int intervalMilliseconds)`: Makes the node click repeatedly while held, as WinUI's `RepeatButton`: `onClick` runs at a primary press, again after `delayMilliseconds` and then every `intervalMilliseconds` while the press lasts and the pointer is over the node (leaving pauses the repeats; coming back restarts them after the delay). While the node has focus, `Space` does the same while held, and `Enter` clicks once. The node becomes focusable and shows its pressed style while held. Ignored while the node or an ancestor is disabled.
- `static T Role<T>(this T node, SemanticRole role)`: Sets what the node is to assistive technologies, overriding the role its behaviour or type gives it.
- `static T Scale<T>(this T node, Func<float> scale)`: Scales the node and its subtree about its centre when painting. Takes no part in layout; hit testing ignores it.
- `static T Scale<T>(this T node, Signal<float> scale)`: Scales the node and its subtree about its centre when painting. Takes no part in layout; hit testing ignores it.
- `static T Scale<T>(this T node, float scale)`: Scales the node and its subtree about its centre when painting. Takes no part in layout; hit testing ignores it.
- `static T ScrollBars<T>(this T node, Func<bool> visible)`: Shows or hides a scrolling container's scroll bars. They are shown by default while the content overflows.
- `static T ScrollBars<T>(this T node, Signal<bool> visible)`: Shows or hides a scrolling container's scroll bars. They are shown by default while the content overflows.
- `static T ScrollBars<T>(this T node, bool visible)`: Shows or hides a scrolling container's scroll bars. They are shown by default while the content overflows.
- `static T ScrollsAcross<T>(this T node, Func<float> extent)`: Makes a list scroll across its axis too, over content `extent` logical pixels wide (high, for a horizontal list); `Single.NaN` stops it. See `ListNode.ContentCrossExtent`.
- `static T ScrollsAcross<T>(this T node, Signal<float> extent)`: Makes a list scroll across its axis too, over content `extent` logical pixels wide (high, for a horizontal list); `Single.NaN` stops it. See `ListNode.ContentCrossExtent`.
- `static T ScrollsAcross<T>(this T node, float extent)`: Makes a list scroll across its axis too, over content `extent` logical pixels wide (high, for a horizontal list); `Single.NaN` stops it. See `ListNode.ContentCrossExtent`.
- `static T Selectable<T>(this T node, Func<bool> isSelected, Action select, bool enterSelects)`: Makes the node an item that a click selects and never deselects, as a radio button or a tab: a primary press released over it, or `Space` released while it has focus, calls `select` unless the node is selected already. The node becomes focusable. Ignored while the node or an ancestor is disabled.
- `static T SelectionArea<T>(this T node, SelectionAreaMode mode)`: Makes the node's subtree a selection area in a given mode: `SelectionAreaMode.Independent` as `.SelectionArea()` does, or `SelectionAreaMode.Joined` for content that is selectable wherever it is put, as a component's is: an area of its own where no area is around it, and part of the area around it where there is one.
- `static T SelectionArea<T>(this T node, bool enabled)`: Makes the node's subtree a selection area: one selection across all the text in it. The user drags across texts, double-clicks a word, triple-clicks a paragraph (dragging on by words or paragraphs), extends with `Shift` and a click or the movement keys, selects all and copies with the system's keys. With `false`, the subtree is left out of every area around it instead.
- `static T SelectionContent<T>(this T node, Func<SelectionPart, SelectionContent, bool> provider)`: Supplies the copied content of the part of a selection that lies inside the node, in place of its participants' text joined by line breaks: a Markdown block gives its source, a table its rows as tab-separated lines.
- `static T SelectionParticipant<T>(this T node, ISelectionParticipant participant)`: Makes the node take part in the selection of the area around it with content of its own: an image, a formula, a chart. The participant answers where a point falls, where a range is, what a range copies as, and draws its own highlight when told its part.
- `static T Semantics<T>(this T node, Action<SemanticsBuilder> describe)`: Describes the node with a function, for what the other modifiers do not cover: a state, a value, a position in a set. It runs while an assistive technology is attached, after the node's behaviour has described it, and again whenever state it read changes; see `Accessibility.SemanticsBuilder`.
- `static T Semantics<T>(this T node, ISemanticBehaviour behaviour)`: Attaches a behaviour object that describes the node to assistive technologies and carries out their requests (`SemanticAction.Increment` on a custom gauge, `SemanticAction.Expand` on a custom disclosure): for a control the application builds itself, which the other modifiers cannot fully describe.
- `static T Span<T>(this T node, int columns, int rows)`: Makes the node span several grid columns or rows from its cell.
- `static T StartOf<T>(this T node, Node sibling)`: Places this node to the start of `sibling` in a `Fuju.RelativePanelLayout`.
- `static T Style<T>(this T node, Func<Style> style)`: Applies the shared style a tracked function picks, replacing the one it picked before as a whole (its properties, state layers and transitions): how a control's look follows its value, such as `.Style(() => IsChecked ? CheckedStyle : UncheckedStyle)`.
- `static T Style<T>(this T node, Style style)`: Applies a shared style: its properties as if set by their modifiers here (later modifiers win), its state layers and transitions, its padding and cursor. The style is frozen and its layers are shared, not copied.
- `static T TabStop<T>(this T node, Func<bool> isTabStop)`: Keeps a focusable node out of `Tab` order (`false`), or puts it back: it still takes focus from a press, from `Node.Focus` or from its control's arrow keys, and once it has focus, `Tab` moves on from it as from any stop. A radio group makes only its selected button a stop this way.
- `static T TabStop<T>(this T node, Signal<bool> isTabStop)`: Keeps a focusable node out of `Tab` order (`false`), or puts it back: it still takes focus from a press, from `Node.Focus` or from its control's arrow keys, and once it has focus, `Tab` moves on from it as from any stop. A radio group makes only its selected button a stop this way.
- `static T TabStop<T>(this T node, bool isTabStop)`: Keeps a focusable node out of `Tab` order (`false`), or puts it back: it still takes focus from a press, from `Node.Focus` or from its control's arrow keys, and once it has focus, `Tab` moves on from it as from any stop. A radio group makes only its selected button a stop this way.
- `static T TestId<T>(this T node, string id)`: Gives the node an identifier that tests find it by (Fuju.Testing: `ui.FindByTestId("save")`). It is not shown and changes neither layout nor paint. The accessibility tree gives it to the system as the element's automation identifier (UI Automation's `AutomationId`, `accessibilityIdentifier` on macOS, the AT-SPI accessible id on Linux), which the systems' UI automation tools find elements by; screen readers do not read it.
- `static T TextStyle<T>(this T node, Func<TextStyleToken> style)`: Sets an entry of the theme's type ramp, such as `FluentTextStyles.Subtitle`: a text node's own, or that inherited by the text in a subtree. Properties set directly still win over it.
- `static T TextStyle<T>(this T node, Signal<TextStyleToken> style)`: Sets an entry of the theme's type ramp, such as `FluentTextStyles.Subtitle`: a text node's own, or that inherited by the text in a subtree. Properties set directly still win over it.
- `static T TextStyle<T>(this T node, TextStyleToken style)`: Sets an entry of the theme's type ramp, such as `FluentTextStyles.Subtitle`: a text node's own, or that inherited by the text in a subtree. Properties set directly still win over it.
- `static T Theme<T>(this T node, Func<Theme, Theme> derive)`: Makes the node and its subtree use a theme derived from the one they inherit, to override tokens for a subtree: `.Theme(t => t.With(b => b.Set(FluentColors.AccentFillColorDefault, brand)))`. The derivation runs again only when the inherited theme changes.
- `static T Theme<T>(this T node, Func<Theme> theme)`: Makes the node and its subtree use a theme.
- `static T Theme<T>(this T node, Func<ThemeVariant> variant)`: Makes the node and its subtree use another variant of the theme they inherit: a dark panel in a light window.
- `static T Theme<T>(this T node, Func<bool> when, ThemeVariant variant, ThemeVariant otherwise)`: Makes the node and its subtree use another variant of the theme they inherit: a dark panel in a light window.
- `static T Theme<T>(this T node, Signal<Theme> theme)`: Makes the node and its subtree use a theme.
- `static T Theme<T>(this T node, Signal<ThemeVariant> variant)`: Makes the node and its subtree use another variant of the theme they inherit: a dark panel in a light window.
- `static T Theme<T>(this T node, Theme theme)`: Makes the node and its subtree use a theme.
- `static T Theme<T>(this T node, ThemeVariant variant)`: Makes the node and its subtree use another variant of the theme they inherit: a dark panel in a light window.
- `static T ToolTip<T>(this T node, Func<Node> content)`: Gives the node a tooltip with content of its own, built each time it opens.
- `static T ToolTip<T>(this T node, string text)`: Gives the node a tooltip: WinUI's `ToolTipService.ToolTip` with a text. See `Modifiers.ToolTip`.
- `static T Transition<T>(this T node, StyleProperties properties, Motion motion)`: Animates changes of paint properties over a duration and curve, including changes made by state styles. A later transition for the same property replaces an earlier one.
- `static T Transition<T>(this T node, StyleProperties properties, MotionToken motion)`: Animates changes of paint properties with a theme motion, such as `ThemeMotion.StateChange`.
- `static T Transition<T>(this T node, StyleProperties properties, Spring spring)`: Animates changes of paint properties on a spring, which keeps its velocity when a change interrupts it.
- `static T Transition<T>(this T node, StyleProperties properties, TimeSpan duration)`: Animates changes of paint properties over a duration, linearly.
- `static T Translate<T>(this T node, Func<Point> offset)`: Moves the node and its subtree when painting. Takes no part in layout; hit testing ignores it. The offset is physical: a positive x moves right in right-to-left layout too.
- `static T Translate<T>(this T node, Point offset)`: Moves the node and its subtree when painting. Takes no part in layout; hit testing ignores it. The offset is physical: a positive x moves right in right-to-left layout too.
- `static T Translate<T>(this T node, Signal<Point> offset)`: Moves the node and its subtree when painting. Takes no part in layout; hit testing ignores it. The offset is physical: a positive x moves right in right-to-left layout too.
- `static T Translate<T>(this T node, float x, float y)`: Moves the node and its subtree when painting, by a physical offset (see `Modifiers.Translate`).
- `static T Visible<T>(this T node, Func<bool> visible)`: Shows or hides the node. A hidden node keeps its state but takes no space and is neither painted nor hit. To create and destroy a subtree instead, use `UI.Show`.
- `static T Visible<T>(this T node, Signal<bool> visible)`: Shows or hides the node. A hidden node keeps its state but takes no space and is neither painted nor hit. To create and destroy a subtree instead, use `UI.Show`.
- `static T Visible<T>(this T node, bool visible)`: Shows or hides the node. A hidden node keeps its state but takes no space and is neither painted nor hit. To create and destroy a subtree instead, use `UI.Show`.
- `static T Width<T>(this T node, Func<float> width)`: Fixes the width, within the parent's constraints. `Single.NaN` sizes to the content.
- `static T Width<T>(this T node, Signal<float> width)`: Fixes the width, within the parent's constraints. `Single.NaN` sizes to the content.
- `static T Width<T>(this T node, float width)`: Fixes the width, within the parent's constraints. `Single.NaN` sizes to the content.
- `static T WindowButton<T>(this T node, FrameHit button)`: Marks the node as one of the window's buttons, in a window with a custom title bar: the system gives it the button's behaviour (on Windows 11, hovering the maximise button opens snap layouts), and the node draws it; it still receives pointer moves for its hover look.
- `static T WindowDrag<T>(this T node)`: Marks the node as the window's drag area, in a window with a custom title bar (`Window.TitleBar`): pressing it moves the window, double-clicking it maximises or restores it, and the system's snapping and window menu work there. Clickable or text-taking nodes inside it stay ordinary content.
- `static TNode Provide<TNode, T>(this TNode node, ContextKey<T> key, Func<T> value)`: Provides a value that follows state: `value` is a binding, re-run when state it reads changes, and code below that read the key runs again with the new value.
- `static TNode Provide<TNode, T>(this TNode node, ContextKey<T> key, Signal<T> value)`: Provides the value of a signal to the node's subtree, followed as it changes.
- `static TNode Provide<TNode, T>(this TNode node, ContextKey<T> key, T value)`: Provides a value to the node's subtree: `ContextKey` below the node reads it instead of the key's default, and so does the content of popups and windows declared below it.
- `static TableViewNode<T, TKey> FrozenColumns<T, TKey>(this TableViewNode<T, TKey> table, int count)`: Keeps the first `count` columns in place while the table scrolls across.
- `static TableViewNode<T, TKey> OnColumnMenu<T, TKey>(this TableViewNode<T, TKey> table, Action<TableViewColumnMenuEventArgs> menu)`: Calls a handler when the user asks for a column's menu: the menu key or `Shift`+`F10` on a header, a secondary click or a long press on one (`TableViewColumnMenuEventArgs.ByKeyboard` tells which). The extension point for a column menu, which the application shows in a flyout anchored to the header.
- `static TableViewNode<T, TKey> OnRowInvoked<T, TKey>(this TableViewNode<T, TKey> table, Action<T> invoked)`: Calls a handler when a row is invoked: `Enter` on the current row, or a double click.
- `static TableViewNode<T, TKey> RowHeight<T, TKey>(this TableViewNode<T, TKey> table, float height)`: Sets the rows' height, 32 px by default (WinUI's `TableViewRowMinHeightMedium`). Every row then has exactly that height, which keeps scrolling and jumps exact over any number of rows; `Single.NaN` lets each row be as high as its tallest cell, measured as rows are created (the lazy list's estimating path).
- `static TableViewNode<T, TKey> Selects<T, TKey>(this TableViewNode<T, TKey> table, SelectionMode mode)`: Sets how many rows can be selected, the table keeping the selection.
- `static TableViewNode<T, TKey> Selects<T, TKey>(this TableViewNode<T, TKey> table, SelectionMode mode, Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)`: Sets how many rows can be selected and binds the selection to the application's state: the selected rows' keys, replaced by a new set on every change (`.Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)`).
- `static TableViewNode<T, TKey> Sort<T, TKey>(this TableViewNode<T, TKey> table, Func<TableViewSort> sort, Action<TableViewSort> setSort)`: Binds the sort the table shows: a click on a sortable header calls `setSort` with the requested sort, and the application orders the rows its source returns (it may sort a query on a server). The headers show whatever `sort` returns.
- `static TableViewNode<T, TKey> SortRows<T, TKey>(this TableViewNode<T, TKey> table)`: Has the table order the rows itself, in memory, by the sort columns' `SortBy` keys (stably, so equal rows keep the source's order), keeping the sort state itself.
- `static TableViewNode<T, TKey> SortRows<T, TKey>(this TableViewNode<T, TKey> table, Func<TableViewSort> sort, Action<TableViewSort> setSort)`: Has the table order the rows itself, as `Modifiers.SortRows`, by a sort the application keeps.
- `static TextNode Color(this TextNode node, Color color)`: Sets the text colour.
- `static TextNode Color(this TextNode node, ColorToken color)`: Sets the text colour to a theme token.
- `static TextNode Color(this TextNode node, Func<Color> color)`: Sets the text colour.
- `static TextNode Color(this TextNode node, Func<ColorToken> color)`: Sets the text colour to a theme token.
- `static TextNode Color(this TextNode node, Signal<Color> color)`: Sets the text colour.
- `static TextNode Color(this TextNode node, Signal<ColorToken> color)`: Sets the text colour to a theme token.
- `static TextNode Font(this TextNode node, FontDescriptor font)`: Sets a text node's font to one face exactly: one family name, a weight and a slant, which replace what the node inherits; a `null` family is the system's interface font.
- `static TextNode Font(this TextNode node, Func<FontDescriptor> font)`: Sets a text node's font to one face exactly: one family name, a weight and a slant, which replace what the node inherits; a `null` family is the system's interface font.
- `static TextNode Font(this TextNode node, Signal<FontDescriptor> font)`: Sets a text node's font to one face exactly: one family name, a weight and a slant, which replace what the node inherits; a `null` family is the system's interface font.
- `static TreeViewNode<T, TKey> Expanded<T, TKey>(this TreeViewNode<T, TKey> tree, Func<T, bool> isExpanded, Action<T, bool> setExpanded)`: Binds which items are expanded to the application's state: `isExpanded` is read (tracked) for the visible items, and the tree calls `setExpanded` when the user expands or collapses one. Without it the tree keeps the expansion itself, every item collapsed at first.
- `static TreeViewNode<T, TKey> OnItemInvoked<T, TKey>(this TreeViewNode<T, TKey> tree, Action<T> invoked)`: Calls a handler when an item is invoked: clicked, or `Enter` on the current item (WinUI's `ItemInvoked`).
- `static TreeViewNode<T, TKey> OnReorder<T, TKey>(this TreeViewNode<T, TKey> tree, Action<TreeViewReorderEventArgs<T>> reorder, Func<T, bool> canDrag, Func<TreeViewReorderEventArgs<T>, bool> canDrop)`: Enables drag-and-drop reordering of items in the tree.
- `static TreeViewNode<T, TKey> Selects<T, TKey>(this TreeViewNode<T, TKey> tree, SelectionMode mode)`: Sets how many items can be selected, the tree keeping the selection.
- `static TreeViewNode<T, TKey> Selects<T, TKey>(this TreeViewNode<T, TKey> tree, SelectionMode mode, Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)`: Sets how many items can be selected and binds the selection to the application's state: the selected items' keys, replaced by a new set on every change.
- `static TreeViewNode<T, TKey> TypeAheadText<T, TKey>(this TreeViewNode<T, TKey> tree, Func<T, string> text)`: Sets the text that type-ahead matches typed characters against; the item's `ToString()` by default.
- `static ViewboxNode AlignItems(this ViewboxNode node, Align alignment)`: Sets how a viewbox places its scaled child inside its content box, on both axes.
- `static ViewboxNode AlignItems(this ViewboxNode node, Align horizontal, Align vertical)`: Sets how a viewbox places its scaled child inside its content box, per axis.
- `static ViewboxNode AlignItems(this ViewboxNode node, Func<Align> alignment)`: Sets how a viewbox places its scaled child inside its content box, on both axes.
- `static ViewboxNode AlignItems(this ViewboxNode node, Func<bool> when, Align alignment, Align otherwise)`: Sets how a viewbox places its scaled child inside its content box, on both axes.
- `static ViewboxNode AlignItems(this ViewboxNode node, Signal<Align> alignment)`: Sets how a viewbox places its scaled child inside its content box, on both axes.
- `static ViewboxNode Stretch(this ViewboxNode node, Func<Stretch> stretch)`: Sets how a viewbox scales its child to the available space (`Stretch.Uniform` by default; `Stretch.Fill` is not supported).
- `static ViewboxNode Stretch(this ViewboxNode node, Func<bool> when, Stretch stretch, Stretch otherwise)`: Sets how a viewbox scales its child to the available space (`Stretch.Uniform` by default; `Stretch.Fill` is not supported).
- `static ViewboxNode Stretch(this ViewboxNode node, Signal<Stretch> stretch)`: Sets how a viewbox scales its child to the available space (`Stretch.Uniform` by default; `Stretch.Fill` is not supported).
- `static ViewboxNode Stretch(this ViewboxNode node, Stretch stretch)`: Sets how a viewbox scales its child to the available space (`Stretch.Uniform` by default; `Stretch.Fill` is not supported).
- `static ViewboxNode StretchDirection(this ViewboxNode node, Func<StretchDirection> direction)`: Sets whether a viewbox may scale up, down, or both (`StretchDirection.Both` by default).
- `static ViewboxNode StretchDirection(this ViewboxNode node, Func<bool> when, StretchDirection direction, StretchDirection otherwise)`: Sets whether a viewbox may scale up, down, or both (`StretchDirection.Both` by default).
- `static ViewboxNode StretchDirection(this ViewboxNode node, Signal<StretchDirection> direction)`: Sets whether a viewbox may scale up, down, or both (`StretchDirection.Both` by default).
- `static ViewboxNode StretchDirection(this ViewboxNode node, StretchDirection direction)`: Sets whether a viewbox may scale up, down, or both (`StretchDirection.Both` by default).
- `static WrapLayout AlignItems(this WrapLayout node, Align alignment)`: Sets how a wrapping container's children are placed across their line.
- `static WrapLayout AlignItems(this WrapLayout node, Func<Align> alignment)`: Sets how a wrapping container's children are placed across their line.
- `static WrapLayout AlignItems(this WrapLayout node, Func<bool> when, Align alignment, Align otherwise)`: Sets how a wrapping container's children are placed across their line.
- `static WrapLayout AlignItems(this WrapLayout node, Signal<Align> alignment)`: Sets how a wrapping container's children are placed across their line.
- `static WrapLayout Gap(this WrapLayout node, Func<float> gap)`: Sets the same space between a wrapping container's children and between its lines.
- `static WrapLayout Gap(this WrapLayout node, Signal<float> gap)`: Sets the same space between a wrapping container's children and between its lines.
- `static WrapLayout Gap(this WrapLayout node, float gap)`: Sets the same space between a wrapping container's children and between its lines.
- `static WrapLayout Gap(this WrapLayout node, float items, float lines)`: Sets the space between a wrapping container's children in a line and between its lines.
- `static WrapLayout Justify(this WrapLayout node, Func<Justify> justification)`: Sets how each line of a wrapping container distributes its free space.
- `static WrapLayout Justify(this WrapLayout node, Func<bool> when, Justify justification, Justify otherwise)`: Sets how each line of a wrapping container distributes its free space.
- `static WrapLayout Justify(this WrapLayout node, Justify justification)`: Sets how each line of a wrapping container distributes its free space.
- `static WrapLayout Justify(this WrapLayout node, Signal<Justify> justification)`: Sets how each line of a wrapping container distributes its free space.
- `static WrapLayout LineGap(this WrapLayout node, Func<float> gap)`: Sets the space between a wrapping container's lines.
- `static WrapLayout LineGap(this WrapLayout node, Signal<float> gap)`: Sets the space between a wrapping container's lines.
- `static WrapLayout LineGap(this WrapLayout node, float gap)`: Sets the space between a wrapping container's lines.
- `static WrapLayout Orientation(this WrapLayout node, Func<Orientation> orientation)`: Sets the axis a wrapping container flows along; lines follow each other across it.
- `static WrapLayout Orientation(this WrapLayout node, Func<bool> when, Orientation orientation, Orientation otherwise)`: Sets the axis a wrapping container flows along; lines follow each other across it.
- `static WrapLayout Orientation(this WrapLayout node, Orientation orientation)`: Sets the axis a wrapping container flows along; lines follow each other across it.
- `static WrapLayout Orientation(this WrapLayout node, Signal<Orientation> orientation)`: Sets the axis a wrapping container flows along; lines follow each other across it.


## NamedKey

`enum NamedKey`

A key that does not produce a character, as the layout and the system interpret it. Modelled on the named `key` values of the W3C UI Events specification; each member's name is the value that specification uses. Keys that produce characters are `Fuju.Key`s holding the character.

**Fields**

- `Alt`: `Alt`; `Option` on Apple keyboards.
- `AltGraph`: `AltGr`.
- `ArrowDown`: The down arrow.
- `ArrowLeft`: The left arrow.
- `ArrowRight`: The right arrow.
- `ArrowUp`: The up arrow.
- `AudioVolumeDown`: Volume down.
- `AudioVolumeMute`: Mute.
- `AudioVolumeUp`: Volume up.
- `Backspace`: `Backspace`; `Delete` on Apple keyboards.
- `BrowserBack`: Browser back.
- `BrowserFavorites`: Browser favourites.
- `BrowserForward`: Browser forward.
- `BrowserHome`: Browser home.
- `BrowserRefresh`: Browser refresh.
- `BrowserSearch`: Browser search.
- `BrowserStop`: Browser stop.
- `CapsLock`: `CapsLock`.
- `Character`: The key produces a character; see `Key.CodePoint`.
- `Clear`: `Clear`.
- `Compose`: Starts composing a character.
- `ContextMenu`: The context menu key.
- `Control`: `Control`.
- `Convert`: `変換`.
- `Dead`: A dead key: it produces nothing itself and changes the character typed next (`´` then `e` gives `é`).
- `Delete`: Forward delete.
- `Eisu`: `英数`: alphanumeric mode.
- `Eject`: Eject.
- `End`: `End`.
- `Enter`: `Enter` or `Return`, including the keypad's.
- `Escape`: `Escape`.
- `F1`: `F1`.
- `F10`: `F10`.
- `F11`: `F11`.
- `F12`: `F12`.
- `F13`: `F13`.
- `F14`: `F14`.
- `F15`: `F15`.
- `F16`: `F16`.
- `F17`: `F17`.
- `F18`: `F18`.
- `F19`: `F19`.
- `F2`: `F2`.
- `F20`: `F20`.
- `F21`: `F21`.
- `F22`: `F22`.
- `F23`: `F23`.
- `F24`: `F24`.
- `F3`: `F3`.
- `F4`: `F4`.
- `F5`: `F5`.
- `F6`: `F6`.
- `F7`: `F7`.
- `F8`: `F8`.
- `F9`: `F9`.
- `Fn`: `Fn`.
- `HangulMode`: `한/영`: switches between Hangul and Latin.
- `HanjaMode`: `한자`: converts to Hanja.
- `Help`: `Help`.
- `Home`: `Home`.
- `Insert`: `Insert`.
- `KanaMode`: `かな`, `カタカナ/ひらがな`: kana mode.
- `LaunchApplication1`: Launches the first application.
- `LaunchApplication2`: Launches the second application.
- `LaunchMail`: Launches mail.
- `MediaPlayPause`: Play or pause.
- `MediaStop`: Stop.
- `MediaTrackNext`: Next track.
- `MediaTrackPrevious`: Previous track.
- `Meta`: The Windows, `Command` or Super key.
- `ModeChange`: Cycles through input modes.
- `NonConvert`: `無変換`.
- `NumLock`: `NumLock`.
- `PageDown`: `Page Down`.
- `PageUp`: `Page Up`.
- `Pause`: `Pause`.
- `Power`: Power.
- `PrintScreen`: `PrintScreen`.
- `Process`: An input method is processing the key.
- `ScrollLock`: `ScrollLock`.
- `Shift`: `Shift`.
- `Standby`: Sleep.
- `Tab`: `Tab`.
- `Unidentified`: The platform could not identify the key.
- `WakeUp`: Wake up.


## Node

`abstract class Node : Observable`

An element of the interface tree. A node is created once and lives as long as it is on screen; updates change its properties and never rebuild it.

**Properties**

- `Align? HorizontalSelfAlignment { get; set; }`: How the parent places the node horizontally, overriding the parent's item alignment, or `null` (the default) to follow it. Used by columns (across their axis), stacks, grids, wrapping containers and vertical lists.
- `Align? VerticalSelfAlignment { get; set; }`: How the parent places the node vertically, overriding the parent's item alignment, or `null` (the default) to follow it. Used by rows (across their axis), stacks, grids, wrapping containers and horizontal lists.
- `Color BackgroundColor { get; set; }`: The fill colour behind the node's content, as last set as a fixed value (a token reads as transparent).
- `Color BorderColor { get; set; }`: The colour of the border, as last set as a fixed value (a token reads as transparent).
- `CornerRadii CornerRadii { get; set; }`: The radii of the background's and border's corners, and of the clip if the node clips, as last set as values: physical corners. Radii set in start/end terms (`Fuju.RelativeCornerRadii`) read as they resolve in the node's direction; setting this property makes them physical.
- `Edges ResolvedPadding { get; }`: The padding as physical edges, in the direction of the last layout.
- `ISemanticBehaviour SemanticBehaviour { get; set; }`: The behaviour that makes the node a control for assistive technology: the one `.Checkable`, `.Selectable`, `.Adjustable`, `.Flyout` and the others attach, or a control's own. It describes the node after the node describes itself and acts for it when the node's own handling leaves a request; a behaviour attached later with `??=` semantics (a tooltip's, a flyout's) does not replace one that is set.
- `Insets BorderWidths { get; set; }`: The border width on each side, in direction-relative terms (the start width is on the left in left-to-right layout, on the right in right-to-left layout). The border is drawn inside the node's bounds and takes no layout space.
- `Insets ContentPadding { get; set; }`: Space between the node's edges and its content, in direction-relative terms: the start inset is on the left in left-to-right layout and on the right in right-to-left layout.
- `LayoutDirection FlowDirection { get; set; }`: The direction set on this node for itself and its subtree, or `LayoutDirection.Inherit` (the default) to follow the parent.
- `LayoutDirection ResolvedDirection { get; }`: The direction the node was laid out in, as of the last layout: its own `Node.FlowDirection` if it sets one, else its parent's, else its window's.
- `Node AttachedFragment { get; }`: The first fragment attached to the node with `Node.AttachFragment`, if any.
- `Node Parent { get; }`: The parent, or `null` for a root or a detached node.
- `Node RelativeAbove { get; set; }`: Places this node above the given sibling in a `Fuju.RelativePanelLayout`, separated by row spacing.
- `Node RelativeAlignBottomWith { get; set; }`: Aligns this node's bottom edge with the given sibling's bottom edge in a `Fuju.RelativePanelLayout`.
- `Node RelativeAlignEndWith { get; set; }`: Aligns this node's end edge with the given sibling's end edge in a `Fuju.RelativePanelLayout`.
- `Node RelativeAlignHorizontalCenterWith { get; set; }`: Aligns this node's horizontal centre with the given sibling's horizontal centre in a `Fuju.RelativePanelLayout`.
- `Node RelativeAlignStartWith { get; set; }`: Aligns this node's start edge with the given sibling's start edge in a `Fuju.RelativePanelLayout`.
- `Node RelativeAlignTopWith { get; set; }`: Aligns this node's top edge with the given sibling's top edge in a `Fuju.RelativePanelLayout`.
- `Node RelativeAlignVerticalCenterWith { get; set; }`: Aligns this node's vertical centre with the given sibling's vertical centre in a `Fuju.RelativePanelLayout`.
- `Node RelativeBelow { get; set; }`: Places this node below the given sibling in a `Fuju.RelativePanelLayout`, separated by row spacing.
- `Node RelativeEndOf { get; set; }`: Places this node to the end of the given sibling in a `Fuju.RelativePanelLayout` (to the right in left-to-right layout, to the left in right-to-left layout), separated by the panel's column spacing.
- `Node RelativeStartOf { get; set; }`: Places this node to the start of the given sibling in a `Fuju.RelativePanelLayout` (to the left in left-to-right layout, to the right in right-to-left layout), separated by the panel's column spacing.
- `NodeColors ResolvedColors { get; }`: The colours the node paints with now: background, border and foreground (text and icons), with every token resolved against the theme in effect at the node (a subtree's `.Theme(...)` included) and the state styles of the states it is in (hovered, pressed, focused, disabled) applied, as they are once any transition has finished. For tests and diagnostics: Fuju.Testing reads it to check a look without comparing pixels.
- `ReadOnlySpan<Node> Children { get; }`: The children, in paint order (back to front).
- `Rect Bounds { get; }`: The rectangle occupied in the parent's coordinates, as of the last layout.
- `Rect BoundsInWindow { get; }`: The node's rectangle in logical pixels of its window's content, as of the last layout: where a popup anchored to it opens (`PopupOptions.AnchorRect`), where to show something beside it. Not tracked, and it does not include a paint-time transform (`.Translate`, `.Scale`); a node in a popup's content is measured in the popup's own content, and a node in no window has its position in the tree it is in.
- `Rect FrameBounds { get; }`: Where the node's style draws its frame (shadow, background, border, focus ring): its whole bounds, except in a control that puts something outside its frame, as a text box puts its header above it.
- `SemanticRole SemanticRoleHint { get; }`: Whether the node is exposed on its own by what it is, without modifiers: text, images with names, scroll containers, text fields.
- `WindowHost WindowHost { get; }`: The window the node is in while it is mounted, null otherwise: its clock (`WindowHost.Clock`), theme, focus and overlays, for a node of one's own.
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
- `float BackdropBlurRadius { get; set; }`: The standard deviation, in logical pixels, of a Gaussian blur of what is drawn behind the node, shown inside the node's bounds and corner radii, under its own background and content (an acrylic surface). Zero, the default, blurs nothing.
- `float FixedAspectRatio { get; set; }`: The width-to-height ratio the node keeps, or `Single.NaN` (the default) for none.
- `float FixedHeight { get; set; }`: A fixed height, or `Single.NaN` to size to the content. Clamped by the parent's constraints.
- `float FixedWidth { get; set; }`: A fixed width, or `Single.NaN` to size to the content. Clamped by the parent's constraints.
- `float GroupOpacity { get; set; }`: The opacity of the node and everything inside it, as one group: the subtree is drawn into an offscreen layer and composited at this opacity, so overlapping children do not show through each other. From 0 to 1; one, the default, draws directly.
- `float GrowFactor { get; set; }`: The share of a row's or column's free space this node takes, relative to its siblings' factors. Zero, the default, takes none.
- `float MaximumHeight { get; set; }`: The largest height the node takes, within the parent's constraints. Infinite by default.
- `float MaximumWidth { get; set; }`: The largest width the node takes, within the parent's constraints. Infinite by default.
- `float MinimumHeight { get; set; }`: The smallest height the node takes, within the parent's constraints. Zero by default.
- `float MinimumWidth { get; set; }`: The smallest width the node takes, within the parent's constraints. Zero by default.
- `int GridColumn { get; set; }`: The grid column the node starts in, or -1 (the default) to be placed automatically.
- `int GridColumnSpan { get; set; }`: How many grid columns the node spans; one by default.
- `int GridRow { get; set; }`: The grid row the node starts in, or -1 (the default) to be placed automatically.
- `int GridRowSpan { get; set; }`: How many grid rows the node spans; one by default.
- `string TestIdentifier { get; set; }`: The identifier tests find the node by, set with the `TestId` modifier; `null` if none. Not shown to users; the accessibility tree gives it to the system as the element's automation identifier (UI Automation's `AutomationId`, `accessibilityIdentifier` on macOS, the AT-SPI accessible id on Linux).

**Methods**

- `NodeInteraction GetInteraction()`: The node's interaction state now: hover, press (by the pointer or by `Space` or `Enter` held), keyboard focus and drag-over, as its state styles see it. For a node that draws or lays out by its own or a part's state.
- `Size Measure(LayoutPass pass, ref Constraints constraints)`: Measures the node under constraints, laying out its subtree, and returns its size.
- `bool Focus()`: Gives the node focus, if it can take it: it must be mounted, focusable (see `.Focusable()`; clickable nodes are), visible and enabled.
- `bool InvokeClick()`: Runs what a click on the node does (`.Clickable(...)`, or a behaviour's), as a click would: in the scope its handler was attached in. Nothing happens if the node has no click.
- `bool IsAncestorOrSelf(Node node)`: Whether this node is `node` or one of its ancestors.
- `int IndexOfChild(Node child)`: The index of a child, or -1.
- `protected virtual Node HitTestChildren(float lx, float ly)`: Finds the deepest child under a point in the node's own coordinates, in reverse paint order.
- `protected virtual Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: Measures and places the content inside the padding. The default overlays the children at the content's start-top corner, giving each the same constraints, which makes a single-child node transparent.
- `protected virtual bool HitsContent(float x, float y)`: Whether a point inside the node's bounds, in its own coordinates, hits the node itself: a link that wraps over two lines covers only its text, and a layer that only draws is never hit. Children are tested regardless.
- `protected virtual bool PerformSemanticAction(ref SemanticActionRequest request)`: Carries out an assistive technology's request that the built-in node type handles itself; whether it did.
- `protected virtual void DescribeSemantics(SemanticsBuilder semantics)`: Describes what the built-in node type exposes; the behaviour and the application's modifiers describe after it.
- `protected virtual void OnInheritedTextChanged()`: Drops what was resolved from inherited text properties; text nodes lay out again.
- `protected virtual void OnMount()`: Called when the node becomes part of a window's tree, before its children are mounted.
- `protected virtual void OnStateSourceChanged()`: The node whose interaction state this node follows (`.InteractionStateFrom(...)`) changed state: hover, press or focus. Repaints by default; a part whose layout depends on the state (a toggle switch's track, which sizes its knob) also lays itself out again here, before the frame's layout.
- `protected virtual void OnUnmount()`: Called when the node leaves a window's tree, after its children have been unmounted.
- `protected virtual void PaintChildren(PaintContext context)`: Paints the node's children in back-to-front order.
- `protected virtual void PaintContent(PaintContext context)`: Paints the node's own content, between its decoration and its children. Coordinates are relative to the node's top-left corner, in logical pixels.
- `protected void AddChild(Node child)`: Appends a child.
- `protected void InsertChild(int index, Node child)`: Inserts a child at an index.
- `protected void InvalidateLayout()`: Marks the node as needing layout because what it contains or how it arranges it changed. Also repaints.
- `protected void InvalidateOwnLayout()`: Marks the node as needing layout and has the window lay it out again on its own, with its last constraints and at its position, without visiting its ancestors. Only for a change that cannot alter the node's size, such as scrolling a list whose size its constraints fix; a node that has never been laid out, or a root, is invalidated normally.
- `protected void MarkAsFragment()`: Marks the node as a fragment: transparent to layout, painting and hit testing.
- `protected void RemoveChildAt(int index)`: Removes the child at an index, unmounting it.
- `void AddInteractionFollower(Node follower)`: Has `follower` hear about this node's interaction state (hover, press, focus, drag-over): its `Node.OnStateSourceChanged` runs whenever the state changes, as for a part that follows this node with `.InteractionStateFrom(...)`, without taking the state as its own. For a control that draws something for several of its parts.
- `void AttachFragment(Node fragment)`: Attaches a fragment to the node: it has the node as its parent and is mounted and unmounted with it, but it is not one of its children, so it is never laid out, painted or hit. How a popup, a tooltip or a context menu belongs to the node it is declared on (`.Flyout(...)`, `.ToolTip(...)`) without being part of its content.
- `void Detach(Node child)`: Unmounts a child and clears its parent without removing it from the child array. For use by `Node.ReplaceChildren` callers and `Node.RemoveChildAt`.
- `void InvalidatePaint()`: Marks the node as needing paint.
- `void InvalidateSemantics()`: Tells assistive technologies that something this node exposes changed in a way the semantic tree cannot see: a value a describer reads that is not tracked state. Tracked state, text, visibility, the enabled state, layout and focus are followed without it. Does nothing while no assistive technology is attached.
- `void ReplaceChildren(ReadOnlySpan<Node> children)`: Replaces the children with a new sequence in one step. Every node in it must be a current child or have no parent; current children left out must already have been detached with `Node.Detach`.
- `void SetPosition(Point position)`


## NodeColors

`readonly struct NodeColors : IEquatable<NodeColors>`

The colours a node paints with, resolved: every theme token looked up in the theme in effect at the node, and the state styles of the states it is in applied (`Node.ResolvedColors`).

**Properties**

- `Color Background { get; init; }`: The background fill; transparent when the node has none.
- `Color Foreground { get; init; }`: The colour of text and icons at the node: its own (`.Color(...)`) or the nearest ancestor's, else the theme's `ThemeColors.Foreground`. For a text node it is the colour of the text that sets none in its spans.
- `Stroke Border { get; init; }`: The border's colours (its `Stroke.Main` for a one-colour border); transparent when the node has none.

**Methods**

- `bool Equals(NodeColors other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(NodeColors left, NodeColors right)`: Whether two sets of colours differ.
- `static bool operator ==(NodeColors left, NodeColors right)`: Whether two sets of colours are equal.


## NodeInteraction

`readonly struct NodeInteraction : IEquatable<NodeInteraction>`

A node's interaction state at one moment: `Node.GetInteraction`.

**Properties**

- `bool IsDragOver { get; }`: Whether a drag the node accepts is over it.
- `bool IsFocusVisible { get; }`: Whether the node has keyboard focus that shows (focus that came from the keyboard).
- `bool IsHovered { get; }`: Whether the pointer is over the node.
- `bool IsKeyPressed { get; }`: Whether `Space` or `Enter` is held on the focused node.
- `bool IsPressed { get; }`: Whether a pointer press on the node is held.

**Methods**

- `bool Equals(NodeInteraction other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(NodeInteraction left, NodeInteraction right)`: Whether two states differ.
- `static bool operator ==(NodeInteraction left, NodeInteraction right)`: Whether two states are equal.


## Observable

`abstract class Observable`

The base class of every object with tracked state. A state property is written as `public int Count { get => Get(ref field); set => Set(ref field, value); }`.

**Methods**

- `protected T Get<T>(ref T field)`: Reads a state field. If a computation is evaluating, it is recorded as depending on the property.
- `protected bool Set<T>(ref T field, T value)`: Writes a state field. If the value changed, every computation that read the property is scheduled to run again at the next flush.
- `protected static void VerifyAccess()`: In development builds, throws if the caller is not on the UI thread; for state that is changed before it is reported, such as a collection. Removed entirely from published builds.
- `protected void Changed<T>(ref T field)`: Schedules every computation that read a property, whether or not its value changed. For state that is mutated in place.
- `protected void Track<T>(ref T field)`: Records a read of a property without returning a value. For state that is not a single field, such as a collection guarded by a version counter.


## Orientation

`enum Orientation`

The axis a wrapping container or a lazy list flows along.

**Fields**

- `Horizontal`: Along the horizontal axis, from the start edge.
- `Vertical`: Along the vertical axis, from the top.


## PathBuilder

`sealed class PathBuilder`

Builds a `Fuju.VectorPath` command by command. Coordinates are absolute, in path units, x to the right and y down.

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


## PixelRect

`readonly struct PixelRect : IEquatable<PixelRect>`

A rectangle of whole device pixels, given by its top-left corner and its size.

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
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PixelRect left, PixelRect right)`: Whether two rectangles differ.
- `static bool operator ==(PixelRect left, PixelRect right)`: Whether two rectangles are equal.


## PixelSize

`readonly struct PixelSize : IEquatable<PixelSize>`

A size in whole device pixels.

**Properties**

- `int Height { get; init; }`: The height, in device pixels.
- `int Width { get; init; }`: The width, in device pixels.

**Methods**

- `bool Equals(PixelSize other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PixelSize left, PixelSize right)`: Whether two sizes differ.
- `static bool operator ==(PixelSize left, PixelSize right)`: Whether two sizes are equal.


## Point

`readonly struct Point : IEquatable<Point>`

A point in two-dimensional space.

**Properties**

- `float X { get; init; }`: The horizontal coordinate.
- `float Y { get; init; }`: The vertical coordinate, increasing downwards.
- `static Point Zero { get; }`: The origin.

**Methods**

- `Point Offset(float dx, float dy)`: Returns this point moved by the given offsets.
- `bool Equals(Point other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Point left, Point right)`: Whether two points differ.
- `static bool operator ==(Point left, Point right)`: Whether two points are equal.


## PopupAlign

`enum PopupAlign`

How a popup lines up with its anchor along the side it opens on.

**Fields**

- `Center`: Centred on the anchor.
- `End`: The popup's end edge (or bottom, beside the anchor) on the anchor's.
- `Start`: The popup's start edge (or top, beside the anchor) on the anchor's.


## PopupDirection

`enum PopupDirection`

The side of its anchor a popup opens on. Start and end follow the anchor's layout direction.

**Fields**

- `Above`: Above the anchor: tooltips, menus of a status bar.
- `Below`: Below the anchor: drop-downs, menus of a menu bar.
- `End`: On the anchor's end side (right in left-to-right layout): submenus.
- `Start`: On the anchor's start side (left in left-to-right layout).


## PopupNode

`sealed class PopupNode : Node`

A popup that exists while a condition holds: a surface of its own, beside an anchor, that may extend past the window. Created with `UI.ShowPopup`.

**Properties**

- `PopupDirection OpeningDirection { get; }`: The side the popup opens on now: `PopupOptions.Direction`, or the alternate one while `PopupOptions.UseAlternatePlacement` holds.
- `PopupSide Side { get; }`: The side of the anchor the popup ended up on, after any flip; tracked, for controls that animate from the anchor or draw a pointer towards it. Meaningful while the popup is open.
- `Rect Placement { get; }`: Where the content is, relative to the declaring window's content, in logical pixels; tracked. Meaningful while the popup is open.
- `WindowHost Popup { get; }`: The popup's own window host while it is open, else `null`.
- `bool AnchorIsRightToLeft { get; }`: The direction start and end follow: the anchor's.
- `bool IsOpen { get; }`: Whether the popup is open now.
- `bool IsUnavailable { get; }`: Whether the popup could not open because the platform has none (`IPlatformWindow.CreatePopup` returned `null`); it is not tried again until its condition stops holding and holds again. Tracked.
- `object Behaviour { get; set; }`: The control that opens this popup (a flyout, a menu), for its `Of(node)` lookup.
- `static PopupNode Current { get; }`: The innermost popup whose content's code is running: a handler in it (a click on a button inside a flyout, say), its content's `Build`, a binding in it or an `await` continuation in its scope; `null` when the code does not run for a popup's content.

**Methods**

- `Rect AnchorBounds()`: The anchor in the declaring window's content coordinates.
- `protected override void OnInheritedTextChanged()`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `static PopupNode Of(Node node)`: The popup whose content a node is in (the innermost one), or `null` when it is in none or not mounted.
- `void Close()`: Closes the popup as the user dismissing it would: it closes now, stays closed until its condition stops holding, and `PopupOptions.Dismissed` is called so that the application updates the condition's state (a flyout or a menu does that itself). Does nothing while it is not open.


## PopupOptions

`sealed class PopupOptions`

How a popup opened with `UI.ShowPopup` is placed and dismissed.

**Properties**

- `Action Dismissed { get; init; }`: Called after the popup was dismissed by the user, so that the application updates the state its condition reads: `Dismissed = () => IsOpen = false`. The popup has closed already; until the condition stops holding and holds again, it stays closed.
- `Action<WindowHost> Opened { get; init; }`: Called when the popup has opened: its content is mounted in its own window, which is attached but has not drawn its first frame. A flyout moves focus into its content here. The argument is the popup's window.
- `Backdrop Backdrop { get; init; }`: A system's material behind the content, stated per system in that system's vocabulary (see `Fuju.Backdrop`), as each system's own menus and flyouts have one; `Backdrop.Solid` by default. It fills the content's shape: the root node's bounds, inside its border when its background stops at the border (`BackgroundInsideBorder`), with its corner radii, and it follows the root as it slides, fades and resizes. While the material is shown the root's background is not painted, since the material takes its place.
- `Func<Node> AnchorNode { get; init; }`: The node to anchor to, chosen while the popup is shown; tracked, so the popup moves to another node when what it reads changes: one menu for every column header of a table, opened at the header it was asked for (`AnchorNode = () => MenuHeader`). `null` from it, or no function, uses `PopupOptions.Anchor`.
- `Func<Point> Offset { get; init; }`: A shift of the content from where the direction, alignment and gap put it, in logical pixels, x to the right and y down whatever the layout direction, before the platform keeps it on screen (see `PopupRequest.Offset`). Tracked: the popup moves when what it reads changes; it is also read again whenever the popup is placed, after the window's layout, so it may use the anchor's size. A drop-down that opens over its anchor with the selected item on it returns that item's distance from the content's top, negated.
- `Func<Rect> AnchorRect { get; init; }`: Where to anchor, in logical pixels relative to the window's content, instead of a node: the pointer's position for a context menu, a caret. Tracked: the popup moves when what it reads changes.
- `Func<bool> UseAlternatePlacement { get; init; }`: A tracked condition that switches the popup to `PopupOptions.AlternateDirection` and `PopupOptions.AlternateAlign` while it holds, and back to `PopupOptions.Direction` and `PopupOptions.Align` when it stops: a popup whose side depends on application state. It is a condition rather than a function returning the direction because a delegate over an enum type costs every application that uses it tens of kilobytes (FUJU0205).
- `Node Anchor { get; init; }`: The node to anchor to, if not the popup's parent (the nearest enclosing node that is not a fragment).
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

**Properties**

- `Backdrop FlyoutBackdrop { get; }`: What shows behind a flyout; `Backdrop.Solid`, the surface's own fill, by default.
- `Backdrop MenuBackdrop { get; }`: What shows behind a menu.
- `Backdrop ToolTipBackdrop { get; }`: What shows behind a tooltip.
- `Style Surface { get; }`: The style of a popup's surface, which the default `PopupPresenter.Flyout` and `MenuPresenter.Surface` apply.
- `float ShadowMargin { get; }`: The room around a flyout's or menu's surface for its shadow, inside the popup.
- `float TargetGap { get; }`: The gap between a flyout or menu and the node it opens from.
- `float ToolTipShadowMargin { get; }`: The room around a tooltip's surface for its shadow.

**Methods**

- `protected static Style Frozen(Style style)`: Freezes a style made once, so that it can be shared.
- `virtual Node AnimateFlyout(Node surface, PopupNode popup)`: Gives a flyout's surface its entrance and exit, as it opens in `popup`; none by default.
- `virtual Node AnimateMenu(Node surface, PopupNode popup)`: Gives a menu's or submenu's surface its entrance and exit; none by default.
- `virtual Node AnimateToolTip(Node surface)`: Gives a tooltip's surface its entrance and exit; none by default.
- `virtual Node Flyout(Node content)`: A flyout's surface around the content the application gave it. Content taller or wider than the surface allows must scroll: the default puts it in a scroll view (`UI.ScrollView`) that takes no focus.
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

**Methods**

- `T Add<T>(T member, Func<bool> isSelected, Action select, Func<bool> isEnabled)`: Adds a choice to the group: `member`, which shows it and selects it when clicked, gets the group's keyboard behaviour (one `Tab` stop, the arrows moving focus and selection). A design's radio button is made this way; Fluent's is `group.RadioButton(label, isSelected, select)`.
- `static RadioGroup Vertical()`: Creates a group laid out as one column, as WinUI's `RadioButtons` is: only up and down move between its choices, and left and right are left to the page.


## RadioMenuFlyoutItemEntry

`sealed class RadioMenuFlyoutItemEntry : MenuEntry`

A menu item of a group of which one is selected (WinUI's `RadioMenuFlyoutItem`), shown with a dot.

**Properties**

- `Func<bool> IsSelected { get; }`: Whether it is the selected one of its group; tracked.


## RangeBehaviour

`sealed class RangeBehaviour : ISemanticBehaviour`

A value in a range that the keyboard adjusts: what `.Adjustable(...)` attaches, and what accessibility reads. Its stepping is WinUI's `RangeBase` and `Slider`: values snap to multiples of the step counted from zero, ties rounding down, and are clamped to the range.

**Properties**

- `Orientation Orientation { get; }`: Which arrows move the value along the range first: the horizontal ones or the vertical ones.
- `bool IsDirectionReversed { get; }`: Whether the value grows towards the start (horizontally) or downwards (vertically).
- `double LargeChange { get; }`: The large step accessibility reports (WinUI's slider uses it for no key).
- `double Maximum { get; }`: The largest value.
- `double Minimum { get; }`: The smallest value.
- `double SmallChange { get; }`: How far an arrow key moves the value.
- `double Value { get; }`: The value now. Reading it is tracked.

**Methods**

- `double ClosestStep(double step, double value)`: The multiple of `step` nearest to `value`, counted from zero and within the range, ties going down: WinUI's `Slider.GetClosestStep`.
- `void SetValue(double value)`: Sets the value, clamped to the range and not snapped, as accessibility's `SetValue` does.
- `void Step(bool forward)`: Moves by one small step forward (towards `RangeBehaviour.Maximum`) or back, snapped to the step, as an arrow key does.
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

- `Rect Deflate(ref Edges edges)`: Returns this rectangle shrunk by the given edges. The size never goes below zero.
- `Rect Intersect(ref Rect other)`: The area shared with another rectangle, or an empty rectangle if there is none.
- `Rect Offset(float dx, float dy)`: Returns this rectangle moved by the given offsets.
- `Rect Scale(float factor)`: Returns this rectangle with every coordinate multiplied by a factor.
- `bool Contains(Point point)`: Whether the point lies inside the rectangle. The right and bottom edges are exclusive.
- `bool Equals(Rect other)`: (Inherited documentation.)
- `bool Intersects(ref Rect other)`: Whether the two rectangles share any area.
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Rect left, Rect right)`: Whether two rectangles differ.
- `static bool operator ==(Rect left, Rect right)`: Whether two rectangles are equal.


## RelativeCornerRadii

`readonly struct RelativeCornerRadii : IEquatable<RelativeCornerRadii>`

Four per-corner radii in direction-relative terms: top-start, top-end, bottom-end and bottom-start, clockwise in left-to-right layout. They are to `Fuju.CornerRadii` what `Fuju.Insets` are to `Fuju.Edges`: a node resolves them to physical corners when it paints, from its `Fuju.LayoutDirection`, so a shape rounded on its start side (the first segment of a split button, the first tab) is rounded on the right in right-to-left layout.

**Properties**

- `float BottomEnd { get; init; }`: The radius of the bottom corner on the end side (bottom-right in left-to-right layout).
- `float BottomStart { get; init; }`: The radius of the bottom corner on the start side (bottom-left in left-to-right layout).
- `float TopEnd { get; init; }`: The radius of the top corner on the end side (top-right in left-to-right layout, top-left in right-to-left layout).
- `float TopStart { get; init; }`: The radius of the top corner on the start side (top-left in left-to-right layout, top-right in right-to-left layout).

**Methods**

- `CornerRadii Resolve(LayoutDirection direction)`: The physical corners these radii stand for in a direction.
- `RelativeCornerRadii Scale(float factor)`: Returns these radii with every value multiplied by a factor.
- `bool Equals(RelativeCornerRadii other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static RelativeCornerRadii End(float radius)`: Both end corners rounded, the start corners square: the last part of a segmented shape.
- `static RelativeCornerRadii Start(float radius)`: Both start corners rounded, the end corners square: the first part of a segmented shape.

**Operators**

- `static bool operator !=(RelativeCornerRadii left, RelativeCornerRadii right)`: Whether two sets of radii differ.
- `static bool operator ==(RelativeCornerRadii left, RelativeCornerRadii right)`: Whether two sets of radii are equal.


## RelativePanelLayout

`sealed class RelativePanelLayout : Layout`

A container that positions and sizes its children using constraints relative to sibling nodes and the panel's own edges. Created with `UI.RelativePanel`.

**Properties**

- `float ColumnSpacing { get; set; }`: The horizontal space between adjacent siblings placed by `StartOf` or `EndOf`, in logical pixels.
- `float RowSpacing { get; set; }`: The vertical space between adjacent siblings placed by `Above` or `Below`, in logical pixels.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `void Add(Node child)`: Appends a child.


## RepeatBehaviour

`sealed class RepeatBehaviour : ISemanticBehaviour, IAnimator`

The repeat behaviour (`.Repeating(...)`). Accessibility: the Invoke pattern, whose action is `RepeatBehaviour.Invoke` (one click).

**Methods**

- `void Invoke()`: Clicks once, as accessibility's Invoke does.


## Resource

`static class Resource`

Creates `Fuju.Resource` objects.

**Methods**

- `static Resource<T> Create<T>(Func<CancellationToken, Task<T>> load)`: Creates a resource from a tracked asynchronous loader. What the loader reads before its first `await` is tracked; when any of it changes, the running load is cancelled and the loader runs again.
- `static Resource<T> Create<TSource, T>(Func<TSource> source, Func<TSource, CancellationToken, Task<T>> load, TimeSpan debounce, TimeProvider timeProvider)`: Creates a resource that loads from a tracked source value: whenever the value `source` returns changes, the running load is cancelled and `load` runs again with the new value.


## Resource<T>

`sealed class Resource<T> : Observable, IDisposable`

Asynchronous derived data: the result of a load that runs again when its tracked inputs change, with tracked `Resource`, `Resource` and `Resource`. Created with `Resource.Create` or `Resource.Create`.

**Properties**

- `Exception Error { get; }`: How the last completed load failed, or `null`. Tracked.
- `T Value { get; }`: The last loaded value; `default` until a load has succeeded. Tracked.
- `bool HasValue { get; }`: Whether a load has succeeded. Tracked.
- `bool IsDisposed { get; }`: Whether the resource has been disposed, directly or with its scope.
- `bool IsLoading { get; }`: Whether a load is pending. Tracked.

**Methods**

- `void Dispose()`: Stops the resource: cancels a pending load and stops following the inputs.
- `void Reload()`: Loads again with the current inputs, at once, cancelling a pending load.


## RowLayout

`sealed class RowLayout : LinearLayout`

A container that places its children from the start edge to the end edge: left to right, or right to left in mirrored layout. Created with `UI.Row`.

**Methods**

- `void Add(Node child)`: Appends a child.


## Scope

`sealed class Scope : IDisposable`

An ownership scope for computations: a component, a `Show` branch and a `For` item each have one. Disposing a scope disposes every computation created in it and every scope nested in it, which removes all their subscriptions.

**Properties**

- `CancellationToken CancellationToken { get; }`: A token that is cancelled when the scope is disposed: when its component unmounts, its `Show` branch goes or its `For` item is removed. Read it on the UI thread.
- `bool IsDisposed { get; }`: Whether the scope has been disposed.
- `static Scope Current { get; }`: The scope of the code running now, which new computations and child scopes are created in; null outside any. Setting it on the UI thread while a UI dispatcher is installed also installs the scope's synchronization context.
- `static Scope CurrentScope { get; }`: The scope new computations are created in, or `null` outside any scope.

**Methods**

- `T Run<T>(Func<T> body)`: Runs code with this as the current scope and with no computation tracking reads, so that building a subtree inside a computation does not make the computation depend on what the build reads.
- `void Dispose()`: Disposes every computation and nested scope created in this scope.
- `void Run(Action body)`: (Inherited documentation.)


## ScrollAlignment

`enum ScrollAlignment`

Where scrolling puts something it brings into view.

**Fields**

- `Center`: Its centre at the viewport's centre.
- `End`: Its end at the viewport's end.
- `Nearest`: As little scrolling as possible: nothing if it is already fully visible, else its nearer edge at the viewport's nearer edge (its start, if it is larger than the viewport).
- `Start`: Its start (top, or start edge) at the viewport's start.


## ScrollAxes

`enum ScrollAxes`

The axes a scrolling container scrolls along.

**Fields**

- `Both`: Both axes.
- `Horizontal`: The horizontal axis.
- `None`: Neither axis.
- `Vertical`: The vertical axis.


## ScrollBar

`sealed class ScrollBar : Node, IAnimator`

One scroll bar of a `Fuju.Scroller`, in the Windows 11 look: an overlay along the container's end edge (vertical) or bottom (horizontal) that shows a thin indicator while the content moves or the pointer moves over the container, fades away when they stop, and expands into a full bar, with a track and arrows, while the pointer rests on it. Where the window's setting asks for bars that never hide (`ScrollBarMode.AlwaysShown`, `ScrollBarMode.AlwaysBeside`), the bar stays expanded instead, and beside the content in the second case.

**Fields**

- `const float DefaultThickness`: The thickness of a bar, in logical pixels: WinUI's `ScrollBarSize`.
- `const float EdgeMargin`: The space between the bar and the container's edges: `ScrollViewerScrollBarMargin`.

**Properties**

- `Node Owner { get; }`: The node the bar scrolls: a `Fuju.Scroller`, or a text area (`Fuju.TextEditorNode`).
- `ScrollBarThumb Thumb { get; }`: The thumb, whose length and position show the visible part of the content.
- `bool IsAlwaysShown { get; }`: Whether the bar never hides, as the system's setting asks (`Fuju.ScrollBarMode`); it is then always expanded.
- `bool IsDragging { get; }`: Whether the thumb is being dragged. Tracked.
- `bool IsExpanded { get; }`: Whether the bar is expanded (or expanding): the pointer rests on it.
- `bool IsIndicatorShown { get; }`: Whether the indicator is showing (or fading in or out).
- `bool IsVertical { get; }`: Whether the bar scrolls the vertical axis.
- `float MinimumThumbLength { get; set; }`: The shortest the thumb gets, however long the content, in logical pixels (30, as WinUI's).
- `float Thickness { get; set; }`: The bar's thickness across its axis, in logical pixels.
- `float ThumbInset { get; set; }`: Extra space between the arrows and the thumb's travel, in logical pixels; none by default.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## ScrollBarColors

`static class ScrollBarColors`

The colour tokens of the scroll bars, after WinUI's `ScrollBar_themeresources.xaml`: in light and dark the values of the Fluent tokens WinUI's keys name, in high contrast the user's system colours. Set them in a theme to restyle every scroll bar.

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

`enum ScrollBarMode`

How the system shows scroll bars: the user's "always show scroll bars" setting, together with where the system puts a bar that stays: over the content or beside it (`SystemAppearance.ScrollBars`).

**Fields**

- `AlwaysBeside`: Always shown as the full bar, beside the content: the viewport gives up the bar's space.
- `AlwaysShown`: Over the content, always shown as the full bar with its track and arrows.
- `AutoHide`: Over the content: a thin indicator while the content scrolls or the pointer moves over it, fading out after two seconds, expanding into a full bar under the pointer. The default.


## ScrollBarThumb

`sealed class ScrollBarThumb : Node`

The draggable part of a `Fuju.ScrollBar`.

**Properties**

- `ScrollBar Bar { get; }`: The bar the thumb belongs to.
- `bool IsDragging { get; }`: Whether the thumb is being dragged. Tracked.


## ScrollViewNode

`sealed class ScrollViewNode : Scroller`

A scrolling container: shows its content through a viewport, clipped to its bounds, and scrolls it vertically, horizontally or both. Created with `UI.ScrollView(content)`.

**Properties**

- `Action<float> OnZoomChanged { get; set; }`: Called when `ScrollViewNode.ZoomFactor` changes.
- `Node Content { get; }`: The content being scrolled.
- `ScrollZoomMode ZoomMode { get; set; }`: Whether interactive wheel and keyboard zooming is enabled.
- `float MaxZoomFactor { get; set; }`: The largest allowed `ScrollViewNode.ZoomFactor`; at least `ScrollViewNode.MinZoomFactor`.
- `float MinZoomFactor { get; set; }`: The smallest allowed `ScrollViewNode.ZoomFactor`; must be positive.
- `float ZoomFactor { get; set; }`: The scale factor applied to `ScrollViewNode.Content`, clamped to `ScrollViewNode.MinZoomFactor`..`ScrollViewNode.MaxZoomFactor`; tracked.

**Methods**

- `protected override Node HitTestChildren(float lx, float ly)`: (Inherited documentation.)
- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)
- `void ChangeZoom(float factor, Point? focalPoint)`: Sets `ScrollViewNode.ZoomFactor` clamped to `ScrollViewNode.MinZoomFactor`..`ScrollViewNode.MaxZoomFactor`, keeping the content under `focalPoint` (in viewport coordinates, or the viewport centre when `null`) stationary.
- `void ResetZoom()`: Resets `ScrollViewNode.ZoomFactor` to `1`.


## ScrollZoomMode

`enum ScrollZoomMode`

Whether a `Fuju.ScrollViewNode` lets the user zoom its content in and out.

**Fields**

- `Disabled`: Zooming is disabled; content stays at scale 1 (or the explicit `ScrollViewNode.ZoomFactor`).
- `Enabled`: The user can zoom with `Ctrl`/`Cmd` + scroll wheel and `Ctrl`/`Cmd` + `+`/`-`/`0`.


## Scroller

`abstract class Scroller : Node, IAnimator`

The base of scrolling containers: `Fuju.ScrollViewNode` and the lazy list (`Fuju.ListNode`). It owns the scroll offset and extents, reacts to the wheel, the trackpad and the keyboard, and shows scroll bars.

**Fields**

- `const float LineStep`: How far an arrow key scrolls, in logical pixels.
- `const float PageFraction`: The share of the viewport a page key scrolls.

**Properties**

- `Point MaxScrollOffset { get; }`: The largest offset on each axis: how far the content overflows the viewport. Tracked.
- `Point ScrollOffset { get; }`: How far the content is scrolled from its start, in logical pixels: x from the start edge, y from the top. Tracked: reading it in a computation follows it.
- `ScrollAxes Axes { get; }`: The axes the container scrolls along.
- `ScrollBar HorizontalBar { get; }`: The horizontal scroll bar, or `null` if the container does not scroll horizontally.
- `ScrollBar VerticalBar { get; }`: The vertical scroll bar, or `null` if the container does not scroll vertically.
- `SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `Size ContentSize { get; }`: The size of the content, as of the last layout. Tracked. For a lazy list it is an estimate that improves as items are measured.
- `Size ViewportSize { get; }`: The size of the area the content is seen through, as of the last layout. Tracked.
- `bool IsScrollAnimating { get; }`: Whether an animated scroll is in progress.
- `bool ShowsScrollBars { get; set; }`: Whether scroll bars are shown while the content overflows. On by default.
- `static Easing SmoothScrollEasing { get; }`: The curve of a programmatic animated scroll (cubic ease-out; discrete wheel notches use `IPlatform.WheelScrollProfile`).

**Methods**

- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `static TimeSpan SmoothScrollDuration(float distance)`: How long a glide over a distance takes: WinUI's `ScrollPresenter` default for an animated scroll, 5 ms per pixel, at least 50 ms and at most one second. A retarget starts a glide again from the current position, timed by the distance left.
- `static void BringIntoView(Node node, ScrollAlignment alignment)`: Scrolls every scrolling container around a node, innermost first, so that the node is visible. This is what keyboard focus moving onto a node should call (see the remarks on focus in the lazy list).
- `void ScrollBy(float dx, float dy)`: Scrolls by an amount, clamped to the content: positive x towards the end edge, positive y down.
- `void ScrollBy(float dx, float dy, bool animate)`: Scrolls by an amount as `Scroller.ScrollBy` does, animated as `Scroller.ScrollTo` is when `animate` is set; amounts add up while a glide is in progress, as successive wheel notches do.
- `void ScrollIntoView(Node descendant, ScrollAlignment alignment)`: Scrolls so that a descendant is visible, aligned as asked. If layout is pending, it happens after the next layout.
- `void ScrollTo(Point offset)`: (Inherited documentation.)
- `void ScrollTo(float x, float y)`: Scrolls to an offset, clamped to the content: x from the start edge, y from the top. Only repaints and moves the content; it does not lay it out again.
- `void ScrollTo(float x, float y, bool animate)`: Scrolls to an offset as `Scroller.ScrollTo` does, animated when `animate` is set: the content glides there (see `Scroller.SmoothScrollDuration`), and a later animated scroll retargets the glide from where it is. Under reduced motion, or in a window that is not showing, it jumps.


## SelectableBehaviour

`sealed class SelectableBehaviour : ISemanticBehaviour`

What a selectable node is, for accessibility and tests: whether it is selected and how to select it. Attached by `.Selectable(...)`, kept in the node's interaction data (`Interaction.Semantics`).

**Properties**

- `bool IsSelected { get; }`: Whether the node is selected. Reading it is tracked.

**Methods**

- `void Select()`: Selects the node, as a click does; selecting a selected node does nothing.


## SelectionArea

`sealed class SelectionArea`

A part of the tree with one text selection across all the text in it (`.SelectionArea()`), or a text node that is a selection of its own (`.Selectable()`): what code and tests use to read, change and copy the selection.

**Properties**

- `Node Container { get; }`: The node the area is on.
- `bool HasSelection { get; }`: Whether something is selected (not merely a caret).

**Methods**

- `bool Copy()`: Puts the selection on the clipboard, with the formats participants and containers supplied.
- `static SelectionArea Of(Node node)`: The selection area a node is in (the one on the node itself, if it has one), or `null`.
- `string GetText()`: The selected text as it is copied, with a line break between participants; empty when nothing is selected.
- `void Clear()`: Selects nothing.
- `void GetContent(SelectionContent content)`: Appends the selection's content: the selected part of each participant in order (a text's characters, a custom participant's `ISelectionParticipant.GetContent`), with a line break (`\n`) between two participants. A participant with nothing in it (empty text) adds neither. A container with `.SelectionContent(...)` that answers writes the content of its whole part instead.
- `void SelectAll()`: Selects everything in the area.


## SelectionAreaMode

`enum SelectionAreaMode`

How a selection area (`.SelectionArea(mode)`) stands to an area around it.

**Fields**

- `Independent`: An area of its own wherever it is: the selection of an area around it passes over it.
- `Joined`: An area of its own where none is around it; inside another area, part of that area.


## SelectionContent

`sealed class SelectionContent`

The content of a selection as it is copied: plain text, built by appending, and other formats by MIME type (`text/html`, `text/markdown`). `SelectionArea.GetContent` fills one; a participant (`ISelectionParticipant.GetContent`) and a container that supplies its own content (`.SelectionContent(...)`) write into it. It can be cleared and filled again.

**Properties**

- `int Length { get; }`: The length of the plain text so far, in UTF-16 code units.

**Methods**

- `string Get(string mimeType)`: The data of a format other than plain text, or `null` if none was set.
- `string GetText()`: The plain text so far.
- `void Append(ReadOnlySpan<char> text)`: Appends plain text.
- `void Clear()`: Empties it, plain text and formats.
- `void Set(string mimeType, string data)`: Sets a format besides the plain text, replacing what it held.


## SelectionMode

`enum SelectionMode`

How many items of a table or a tree can be selected.

**Fields**

- `Multiple`: Any number, as WinUI's `ListViewSelectionMode.Extended`: a click or an arrow selects one item; `Control` (`Command` on macOS) with a click or `Space` adds or removes one, and with the arrows moves without selecting; `Shift` selects the range from the anchor (the last item selected without `Shift`), with `Control` as well adding it to the selection; `Control`+`A` selects everything.
- `None`: None: clicks and keys move the current item only.
- `Single`: One item at most: a click, `Space` or moving with the arrows selects the item; `Control` (`Command` on macOS) with a click or `Space` deselects it.


## SelectionMovement

`enum SelectionMovement`

How far a keyboard movement goes inside a `Fuju.ISelectionParticipant`.

**Fields**

- `Character`: One character (a grapheme cluster).
- `Paragraph`: To the end of the paragraph going forward, to its start going back.
- `Word`: Forward to the start of the next word, as Windows' `Control`+`Right`; back to the start of a word.
- `WordEnd`: Forward to the end of a word, as macOS's `Option`+`Right`; back to the start of a word.


## SelectionPart

`readonly struct SelectionPart : IEquatable<SelectionPart>`

The part of a selection that lies inside a container that supplies its own content (`.SelectionContent(...)`): whether its whole subtree is selected, and otherwise the first and the last selected participants with their positions.

**Properties**

- `Node Container { get; }`: The container asked for its content.
- `Node EndNode { get; }`: The last participant in the container that is selected.
- `Node StartNode { get; }`: The first participant in the container that is selected: a text node, or a node with a participant attached.
- `bool IsWhole { get; }`: Whether everything in the container is selected.
- `int EndOffset { get; }`: Where the selection ends in `SelectionPart.EndNode`.
- `int StartOffset { get; }`: Where the selection starts in `SelectionPart.StartNode`: an index of a text's `TextNode.Content`, or a participant's position.

**Methods**

- `bool Equals(SelectionPart other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SelectionPart left, SelectionPart right)`: Whether two parts differ.
- `static bool operator ==(SelectionPart left, SelectionPart right)`: Whether two parts are the same.


## Setting<T>

`sealed class Setting<T> : Observable`

One of the application's settings (see `Fuju.AppSettings`): a typed value kept across runs, tracked.

**Properties**

- `T DefaultValue { get; }`: The value when nothing is stored.
- `T Value { get; set; }`: The value; tracked. Setting it stores it at once.
- `string Key { get; }`: The name the value is stored under.

**Methods**

- `void Reset()`: Forgets the stored value: the setting goes back to `Setting`.


## ShowNode

`sealed class ShowNode : Node`

Creates a subtree while a condition holds and destroys it when the condition stops holding. Created with `UI.Show`.

**Properties**

- `bool IsShowing { get; }`: Whether the condition held at the last evaluation.

**Methods**

- `protected override void OnUnmount()`: (Inherited documentation.)


## Signal<T>

`sealed class Signal<T> : Observable`

A single tracked value as an object of its own, for the cases where one piece of state has to be passed around. State normally lives in properties of an `Fuju.Observable`.

**Properties**

- `T Value { get; set; }`: The value. Reading it is tracked; writing a different value schedules its readers.

**Methods**

- `T Peek()`: Reads the value without recording a dependency.


## Size

`readonly struct Size : IEquatable<Size>`

A width and a height.

**Properties**

- `float Height { get; init; }`: The height.
- `float Width { get; init; }`: The width.
- `static Size Zero { get; }`: The empty size.

**Methods**

- `bool Equals(Size other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Size left, Size right)`: Whether two sizes differ.
- `static bool operator ==(Size left, Size right)`: Whether two sizes are equal.


## SpacerNode

`sealed class SpacerNode : Node`

An empty node that takes a share of a row's or column's free space. Created with `UI.Spacer`.


## SplitPanelNode

`sealed class SplitPanelNode : Layout`

A split panel; see `UI.SplitPanel`.

**Fields**

- `const float KeyboardStep`: How far an arrow key moves the divider.

**Properties**

- `Node Divider { get; }`: The divider, for tests and styling.
- `float StartSize { get; }`: The start pane's size now, as laid out.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## SplitPanelStyles

`static class SplitPanelStyles`

The look of `UI.SplitPanel`'s divider.

**Fields**

- `static readonly ColorToken Line`: The divider's line: `DividerStrokeColorDefault`; WindowText in high contrast.

**Properties**

- `static Style Divider { get; }`: The grip area: transparent, with the focus visual for keyboard focus.


## StackLayout

`sealed class StackLayout : Layout`

A container that places its children on top of each other, later ones in front. Created with `UI.Stack`.

**Properties**

- `Align ItemAlignment { get; set; }`: How children are placed, on both axes, unless they set their own alignment.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `void Add(Node child)`: Appends a child.


## StateAttribute

`sealed class StateAttribute : Attribute`

Makes a partial property a state property: the source generator supplies its implementation, `{ get => Get(ref field); set => Set(ref field, value); }`, the same body as a hand-written one.


## StateList<T>

`sealed class StateList<T> : Observable, IReadOnlyList<T>, IEnumerable<T>, IEnumerable, IReadOnlyCollection<T>`

A list that reports changes. Every read (count, indexer, enumeration) is tracked as one dependency.

**Properties**

- `T this[int index] { get; set; }`: Gets or replaces the item at an index.
- `int Count { get; }`: The number of items.

**Methods**

- `List.Enumerator<T> GetEnumerator()`: Returns an enumerator over the items. The read is tracked once, when this is called.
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
- `void Sort(IComparer<T> comparer)`: Sorts the items using a comparer.


## Stretch

`enum Stretch`

How an image fills its node's content box. The names and meanings are WinUI's `Stretch`.

**Fields**

- `Fill`: Scaled to the box in each direction on its own, so the aspect ratio may change.
- `None`: At its natural size, aligned in the box; what does not fit is cut off.
- `Uniform`: Scaled, keeping its aspect ratio, to the largest size that fits; aligned in the space left.
- `UniformToFill`: Scaled, keeping its aspect ratio, to the smallest size that covers the box; aligned, and cut off where it overflows.


## StretchDirection

`enum StretchDirection`

Which way a `Fuju.ViewboxNode` may scale its child relative to its natural size.

**Fields**

- `Both`: Scales both up and down to fit the space.
- `DownOnly`: Scales only down to fit smaller space; never grows above natural size.
- `UpOnly`: Scales only up to fill larger space; never shrinks below natural size.


## SystemMenuBar

`static class SystemMenuBar`

The application's menus in the system's menu bar: on macOS, the menu bar at the top of the screen.

**Properties**

- `static bool IsSupported { get; }`: Whether the system of the running application has a menu bar that `SystemMenuBar.Set` fills: `true` on macOS.

**Methods**

- `static void Set(params MenuBarItem[] items)`: Sets the application's menus in the system's menu bar, replacing those set before.


## SystemNotification

`sealed class SystemNotification`

A notification shown by the system: in Notification Centre on macOS, as a toast in the notification centre on Windows, by the desktop's notification service on Linux. It has a title, a text, and an action that runs when the user activates it.

**Properties**

- `Action Activated { get; }`: What runs when the user activates the notification; `null` for nothing.
- `Action<string> NotShown { get; }`: What runs when the notification is not shown, with the reason; `null` for nothing. See the remarks of `Fuju.SystemNotification` for when each system refuses.
- `bool IsWithdrawn { get; }`: Whether `SystemNotification.Withdraw` has been called.
- `static bool IsSupported { get; }`: Whether the system can show the running application's notifications: on macOS when it runs from an application bundle, on Windows always, on Linux when the session bus has a notification service.
- `string Body { get; }`: The text below the title, or `null`.
- `string Title { get; }`: The title.

**Methods**

- `static SystemNotification Show(string title, string body, Action activated, Action<string> notShown)`: Asks the system to show a notification.
- `void Withdraw()`: Removes the notification from the screen and from the system's list of notifications, if it is still there. `SystemNotification.Activated` does not run afterwards.


## TableViewColumn<T>

`sealed class TableViewColumn<T>`

A column of a table; see `UI.TableViewColumn`.

**Fields**

- `const float DefaultMinimumWidth`: The smallest width a column gets by resizing or as a share, unless its track says otherwise: WinUI's `TableViewColumn.MinWidth` default (`TableView.idl`).

**Properties**

- `Align CellAlignment { get; }`: How the cells' content is placed across the column. `Align.Start` by default.
- `GridTrack Width { get; }`: The declared width.
- `bool IsResizable { get; }`: Whether the header's end edge can be dragged to resize the column. True by default.
- `bool IsSortable { get; }`: Whether a click on the header asks for a sort by this column.
- `string Header { get; }`: The header's text.

**Methods**

- `TableViewColumn<T> AlignCells(Align alignment)`: Places the cells' content across the column: `Align.End` for numbers, say.
- `TableViewColumn<T> Resizable(bool resizable)`: Lets the user resize the column, or not.
- `TableViewColumn<T> SortBy(Comparison<T> comparison)`: Makes the column sortable by a comparison of two rows; see `TableViewColumn`.
- `TableViewColumn<T> SortBy<TValue>(Func<T, TValue> key, IComparer<TValue> comparer)`: Makes the column sortable by a key read from each row, compared with the key type's default comparer. The table uses it when it sorts rows itself (`.SortRows()`); otherwise a click only reports the requested sort.
- `TableViewColumn<T> Sortable(bool sortable)`: Makes the header clickable for sorting without a key: the table reports the requested sort and the application orders the rows it supplies (from a database query, say).


## TableViewColumnHeaderSemantics

`sealed class TableViewColumnHeaderSemantics : ISemanticBehaviour`

What a table's header cell is: a column header (UI Automation HeaderItem, ARIA `columnheader`) with Invoke when the column sorts, and its sort state (`aria-sort`).

**Properties**

- `bool IsSortable { get; }`: Whether a click sorts by the column (Invoke is available).
- `bool? SortsDescending { get; }`: Whether the column sorts the rows and in which direction: `null` when it does not; tracked.
- `int Column { get; }`: The column's index.
- `string Name { get; }`: The header's text: the column header's name.

**Methods**

- `void Invoke()`: Sorts by the column, as a click does (Invoke).


## TableViewColumnMenuEventArgs

`sealed class TableViewColumnMenuEventArgs`

What a request for a column's menu carries; see `.OnColumnMenu(…)`.

**Properties**

- `Node Header { get; }`: The column's header cell, to anchor a menu or flyout to.
- `bool ByKeyboard { get; }`: Whether the menu key or `Shift`+`F10` asked for it; `false` for a secondary click or a long press on the header.
- `int Column { get; }`: The column's index.


## TableViewNode

`abstract class TableViewNode : Node`

The non-generic part of a table, for its internal parts and for accessibility.

**Fields**

- `const float CellPadding`: The padding at each side of a cell and a header cell: WinUI's `TableViewCellPaddingMedium` and `TableViewHeaderCellPaddingMedium` (12 at the sides).
- `const float DefaultRowHeight`: The rows' height unless `.RowHeight(…)` changes it: WinUI's `TableViewRowMinHeightMedium`, the standard density.
- `const float HeaderHeight`: The header row's height: WinUI's `TableViewHeaderCellPaddingMedium` (12,6,12,6) around a 20 px line of the 14 px `TableViewHeaderFontSize` (`TableView_themeresources.xaml`).
- `const float OuterBorder`: The table's outer border: WinUI's `TableView``BorderThickness` 1.
- `const float ResizeLargeStepFactor`: What `Shift` multiplies `TableViewNode.ResizeStep` by: WinUI's `ResizeGripper``c_largeIncrementMultiplier`.
- `const float ResizeStep`: How far an `Alt`+arrow resizes the current column: WinUI's `ResizeGripper``c_defaultKeyboardIncrement`.

**Properties**

- `int ColumnCount { get; }`: The number of columns.

**Methods**

- `float ColumnWidth(int column)`: A column's current width, as laid out.


## TableViewNode<T, TKey>

`sealed class TableViewNode<T, TKey> : TableViewNode`

A table; see `UI.TableView`.

**Properties**

- `(bool, TKey, int) CurrentCell { get; }`: The current row's key and whether there is one; tracked.
- `IReadOnlySet<TKey> SelectedKeys { get; }`: The selected rows' keys; tracked.
- `ListNode<T, TKey> Rows { get; }`: The list of rows inside the table: its scroll position, visible range and materialised rows.
- `ReadOnlySpan<TableViewColumn<T>> Columns { get; }`: The columns.
- `SelectionMode SelectionKind { get; set; }`: How many rows can be selected.
- `TableViewSort CurrentSort { get; }`: The sort the table shows (and applies, with `.SortRows()`); tracked.
- `bool SortsRows { get; }`: Whether the table orders the rows itself by the columns' sort keys.
- `float RowExtent { get; set; }`: The rows' height, or `Single.NaN` for rows as high as their content (measured, a slower path).
- `int ColumnCount { get; }`: (Inherited documentation.)
- `int FrozenColumnCount { get; set; }`: How many leading columns stay in place while the others scroll across.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: The table's border: 1 px of `TableViewStyles.Divider` (`TabularSurfaceOuterBorderBrush`), rounded `ControlCornerRadius`.
- `void MoveCurrent(TKey key, int column)`: Makes a row current, as a click does without selecting, and scrolls it into view.


## TableViewRowSemantics

`sealed class TableViewRowSemantics : ISemanticBehaviour`

What a table row is: a data item (UI Automation DataItem, ARIA `row`) with SelectionItem, at an index of the whole source (`aria-rowindex`, counted from 1 by ARIA, from 0 here).

**Properties**

- `bool IsSelected { get; }`: Whether the row is selected (SelectionItem.IsSelected, `aria-selected`).
- `int Index { get; }`: The row's index in the whole source; -1 once it has left.

**Methods**

- `void Select()`: Selects the row alone, as a click does (SelectionItem.Select).


## TableViewSemantics

`sealed class TableViewSemantics : ISemanticBehaviour`

What a table is, for accessibility and tests, kept in its interaction data (`Interaction.Semantics`): UI Automation's DataGrid control type with the Grid, Table and Selection patterns (ARIA's `grid`).

**Properties**

- `(int, int) VisibleRows { get; }`: The first and last row indices on screen, for a screen reader's position and for scrolling into view.
- `SelectionMode SelectionMode { get; }`: The selection mode: whether several rows can be selected (Selection.CanSelectMultiple, `aria-multiselectable`).
- `int ColumnCount { get; }`: The number of columns (Grid.ColumnCount, `aria-colcount`).
- `int RowCount { get; }`: The number of rows in the whole source, not only those created (Grid.RowCount, `aria-rowcount`).

**Methods**

- `string ColumnHeader(int column)`: A column's header text, the name of its column header (Table.GetColumnHeaders).


## TableViewSort

`sealed class TableViewSort : IEquatable<TableViewSort>`

A table's sort order: the columns it sorts by, the first deciding first. Immutable: clicking a header produces a new one (`TableViewSort.Toggle`), which the table reports through its sort binding.

**Properties**

- `TableViewSortColumn this[int index] { get; }`: The sort column at a position, the first deciding first.
- `int Count { get; }`: How many columns it sorts by.
- `static TableViewSort None { get; }`: No sort: the rows in the source's order.

**Methods**

- `TableViewSort ThenBy(int column, bool descending)`: This sort with another column after the existing ones, deciding where they tie.
- `TableViewSort Toggle(int column, bool add)`: What a click on a column's header makes of this sort: the column cycles ascending, descending, unsorted. Without `add` the column becomes the only one (starting ascending unless it was the only one already); with it (`Shift` held) the column is added at the end, or cycles where it is, and the others stay.
- `bool Equals(TableViewSort other)`: (Inherited documentation.)
- `int IndexOf(int column)`: Where a column is in the sort, or -1 if it is not sorted by.
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static TableViewSort By(int column, bool descending)`: A sort by one column.


## TableViewSortColumn

`readonly struct TableViewSortColumn : IEquatable<TableViewSortColumn>`

One column of a table's sort: which column, and in which direction.

**Properties**

- `bool Descending { get; }`: Whether it sorts from the largest value down; ascending otherwise.
- `int Column { get; }`: The column's index among the table's columns.

**Methods**

- `bool Equals(TableViewSortColumn other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TableViewSortColumn left, TableViewSortColumn right)`: Whether two sort columns differ.
- `static bool operator ==(TableViewSortColumn left, TableViewSortColumn right)`: Whether two sort columns are equal.


## TextAlignment

`enum TextAlignment`

How lines are placed across the width of their text: see `.TextAlign(...)`.

**Fields**

- `Center`: Centred.
- `End`: At the end edge of the node: the right in a left-to-right layout.
- `Justify`: Justified: every wrapped line is stretched from the start edge to the end edge, except a paragraph's last line (the one a hard line break or the end of the text ends) and a line cut short with an ellipsis, which are placed at the start. Applies to text that wraps (`.Wrap()`); unwrapped text has only last lines.
- `Start`: At the start edge of the node: the left in a left-to-right layout.


## TextChange

`readonly struct TextChange`

One change of a `Fuju.TextDocument`: the characters from `TextChange.Start`, `TextChange.RemovedLength` of them, were replaced by `TextChange.InsertedLength` new ones; in lines, the `TextChange.RemovedLines` lines from `TextChange.FirstLine` are now `TextChange.InsertedLines` lines.

**Properties**

- `bool IsComposition { get; }`: Whether this is an input method's provisional text, which a later change replaces when it ends.
- `int FirstLine { get; }`: The first line touched.
- `int InsertedLength { get; }`: How many code units took their place.
- `int InsertedLines { get; }`: How many lines are there now in their place (at least one).
- `int RemovedLength { get; }`: How many code units were removed.
- `int RemovedLines { get; }`: How many lines, from `TextChange.FirstLine`, the change replaced (at least one).
- `int Start { get; }`: Where the change starts, in UTF-16 code units.


## TextDecorations

`enum TextDecorations`

Lines drawn with text: see `TextSpan.Underline` and `TextSpan.Strikethrough`.

**Fields**

- `None`: None.
- `Strikethrough`: A line through the text, at the font's strikethrough position.
- `Underline`: A line under the text, at the font's underline position.


## TextDirection

`enum TextDirection`

How the base direction of each paragraph of a text is chosen: see `.TextDirection(...)`.

**Fields**

- `Auto`: From the paragraph's first strong character (UAX #9 rules P2 and P3); a paragraph without one takes the node's layout direction. The default.
- `Inherit`: The node's layout direction, whatever the text.
- `LeftToRight`: Left to right.
- `RightToLeft`: Right to left.


## TextDocument

`sealed class TextDocument : Observable`

A plain-text document that text areas edit in place, for documents too large to rebuild as a string on every keystroke: `TextArea(document)`. It is tracked state, like a `Fuju.StateList`: a computation that reads it (`TextDocument.Text`, `TextDocument.Length`, `TextDocument.LineCount`, `TextDocument.GetText`...) runs again after every change; and it reports each change precisely through `TextDocument.TextChanged`, with the range and the lines replaced.

**Properties**

- `bool CanRedo { get; }`: Whether there is an undone edit to redo.
- `bool CanUndo { get; }`: Whether there is an edit to undo.
- `int Length { get; }`: The length of the text, in UTF-16 code units.
- `int LineCount { get; }`: The number of lines: one more than the line breaks.
- `int Version { get; }`: A number that increases with every change, for a computation that only needs to know that something changed.
- `string Text { get; set; }`: The whole text, with `\n` between lines. Reading it builds the string once after each change (for a large document that is the cost the string binding pays on every keystroke; prefer `TextDocument.GetText` or `TextDocument.GetLine`). Setting it replaces the content, clears the undo history and puts each text area's caret at the end.

**Events**

- `event Action<TextChange> TextChanged`: Reported after every change, whoever made it (the user in a text area, an undo, or code), once the document and every text area showing it are up to date. The argument says which range and which lines were replaced.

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


## TextEditorNode

`sealed class TextEditorNode : Node, ITextInputTarget`

An editable plain-text area: the node behind `UI.TextField`, `UI.TextArea` and `UI.PasswordBox`. It takes focus, typed text and input-method compositions, draws its text, selection, composition and a blinking caret, scrolls to keep the caret in view, and handles the platform's editing keys, the pointer and the clipboard.

**Properties**

- `(int, int) Selection { get; }`: The selection: where it started and where the caret is, in UTF-16 code units.
- `Rect FrameBounds { get; }`: (Inherited documentation.)
- `ScrollBar VerticalBar { get; }`: The text area's vertical scroll bar; none for a single-line field.
- `SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `Validation ValidationStatus { get; set; }`: The box's validation, shown below it; `Validation.None` for none.
- `bool IsComposing { get; }`: Whether an input method is composing text in the field: keys then belong to the input method.
- `bool IsMultiline { get; }`: Whether the field takes several lines.
- `bool IsPassword { get; }`: Whether the field masks its text.
- `bool IsReadOnly { get; set; }`: Whether the text can be selected and copied but not changed.
- `bool ShowsInnerButton { get; set; }`: Whether the field shows its built-in button: the clear button of a text field, the reveal button of a password box. On by default; a text area has none.
- `bool WrapsLines { get; set; }`: Whether lines wrap at the field's width; only a multi-line field wraps. On by default for one.
- `int EndButtonCount { get; }`: The number of buttons added at the field's end with `.EndButton(...)`.
- `int LengthLimit { get; set; }`: The most UTF-16 code units the text may hold; zero, the default, for no limit.
- `string DescriptionText { get; set; }`: The text shown below the field, which also describes it for assistive technology; empty for none.
- `string HeaderText { get; set; }`: The text shown above the field, which also names it for assistive technology; empty for none.
- `string PlaceholderText { get; set; }`: Text shown while the field is empty.
- `string Text { get; set; }`: The text, with `\n` between lines. Setting it from code replaces the text, clears the undo history and puts the caret at the end, without calling the binding's change handler; a single-line field drops the line breaks of text set this way.

**Methods**

- `Node EndButtonAt(int index)`: The button added at the field's end with `.EndButton(...)` at an index, from the first added.
- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected override bool PerformSemanticAction(ref SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnInheritedTextChanged()`: An inherited font, size, line height, text style or theme metric changed: lay out and paint every chunk again.
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)
- `void Select(int anchor, int caret)`: Selects a range; the caret goes to `caret`.
- `void SelectAll()`: Selects all the text.


## TextEffect

`abstract class TextEffect`

How each grapheme cluster of a range revealed with `TextNode.Reveal` looks, as a function of the time since the reveal: its opacity, translation, scale and colour. Built-in effects are in `Fuju.TextEffects`.

**Properties**

- `bool UsesLines { get; }`: Whether the effect reads the clusters' lines: `TextEffectContext.LineIndex` and `TextEffectCounts.Lines` are zero unless it does. Read once, when a range is revealed.
- `bool UsesWords { get; }`: Whether the effect reads the clusters' words: `TextEffectContext.WordIndex` and `TextEffectCounts.Words` are zero unless it does. Read once, when a range is revealed.

**Methods**

- `abstract TimeSpan GetDuration(ref TextEffectCounts counts)`: How long after the reveal every cluster of a range has reached its final look: opacity 1, no translation, scale 1 and its own colour. The range is dropped then. Asked again when the counts change: after an edit inside the range, and, for an effect that `TextEffect.UsesLines`, when the text is laid out again.
- `abstract void Apply(ref TextEffectContext context, ref TextEffectState state)`: The look of one cluster at a moment of its range's effect.


## TextEffectContext

`readonly struct TextEffectContext : IEquatable<TextEffectContext>`

What a `Fuju.TextEffect` knows of one grapheme cluster at one moment.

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
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextEffectContext left, TextEffectContext right)`: Whether two contexts differ.
- `static bool operator ==(TextEffectContext left, TextEffectContext right)`: Whether two contexts are equal.


## TextEffectCounts

`readonly struct TextEffectCounts : IEquatable<TextEffectCounts>`

The numbers of clusters, words and lines in a range revealed with a `Fuju.TextEffect`.

**Properties**

- `int Clusters { get; }`: The number of grapheme clusters in the range.
- `int Lines { get; }`: The number of lines the range is laid out on, from the line it starts on to the line it ends on; zero unless the effect `TextEffect.UsesLines`.
- `int Words { get; }`: The number of words in the range (see `TextEffectUnit.Word`); zero unless the effect `TextEffect.UsesWords`.

**Methods**

- `bool Equals(TextEffectCounts other)`: (Inherited documentation.)
- `int CountOf(TextEffectUnit unit)`: The count of `unit`: `TextEffectCounts.Clusters`, `TextEffectCounts.Words` or `TextEffectCounts.Lines`.
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextEffectCounts left, TextEffectCounts right)`: Whether two counts differ.
- `static bool operator ==(TextEffectCounts left, TextEffectCounts right)`: Whether two counts are equal.


## TextEffectState

`struct TextEffectState : IEquatable<TextEffectState>`

How a `Fuju.TextEffect` draws one grapheme cluster: its opacity, translation, scale and colour.

**Properties**

- `Color Color { get; set; }`: The colour of the cluster's glyphs; arrives as its own (`TextEffectContext.Color`).
- `Point Translation { get; set; }`: How far the cluster is moved from its place, in logical pixels, y downwards.
- `float Opacity { get; set; }`: The opacity, from 0 (not drawn) to 1; values outside are clamped.
- `float Scale { get; set; }`: The scale, about the centre of the cluster's advance on its baseline; 1 is its size.

**Methods**

- `bool Equals(TextEffectState other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextEffectState left, TextEffectState right)`: Whether two states differ.
- `static bool operator ==(TextEffectState left, TextEffectState right)`: Whether two states are equal.


## TextEffectUnit

`enum TextEffectUnit`

What a `Fuju.TextEffect` staggers by: each cluster, each word or each line of a range.

**Fields**

- `Cluster`: Each grapheme cluster: a letter, an emoji, a letter with its accents.
- `Line`: Each line the text is laid out on.
- `Word`: Each word with the punctuation, symbols and white space after it: what white space separates, and also a run of ideographs, kana or Hangul, which are written without spaces and start a word after punctuation.


## TextEffects

`static class TextEffects`

The built-in `Fuju.TextEffect`s, made from a motion and the distances you choose.

**Methods**

- `static TextEffect Fade(Motion motion, TimeSpan stagger, TextEffectUnit unit)`: Each cluster fades in from transparent over `motion`; each `unit` (a cluster, a word or a line) starts `stagger` after the one before it in reading order.
- `static TextEffect FadeAndRise(Motion motion, float distance, TimeSpan stagger, TextEffectUnit unit)`: Each cluster fades in from transparent and rises into place from `distance` below it over `motion`; each `unit` (a cluster, a word or a line) starts `stagger` after the one before it in reading order.


## TextFieldPresenter

`class TextFieldPresenter`

How the core's text fields look (`TextField`, `TextArea`, `PasswordBox`): the frame around the text, the header above it and the description below, a validation message, and the buttons inside the frame's end (clear, reveal, `EndButton`). The core keeps the editing: the caret and selection, input methods, the keyboard and the clipboard, undo, scrolling, what assistive technology is told.

**Properties**

- `ColorToken ErrorBorder { get; }`: The frame's border while the field shows an error, at rest and under the pointer.
- `Style Description { get; }`: The description's style (`.HelpText(...)`).
- `Style Field { get; }`: The frame: fill, border and corners in every state, the padding around the text and the text cursor.
- `Style Header { get; }`: The header's style (`.Header(...)`).
- `Style InnerButton { get; }`: A button inside the frame's end: its fill and glyph colour in every state.
- `Style ValidationText { get; }`: The style of a validation message's text (`.Validation(...)`), whose colour `TextFieldPresenter.ValidationMessageColor` gives.
- `float HeaderGap { get; }`: The space between the header and the frame.
- `float InnerButtonGap { get; }`: The space between two buttons inside the frame.
- `float InnerButtonInset { get; }`: How far the buttons inside the frame keep from its end, top and bottom.
- `float InnerButtonWidth { get; }`: The width of a button inside the frame.
- `float MinHeight { get; }`: The least height of a field.
- `float MinWidth { get; }`: The least width of a field.
- `float ValidationGap { get; }`: The space between the frame and a validation message.

**Methods**

- `protected static Style Freeze(Style style)`: Freezes a style made once, so that it can be shared.
- `virtual ColorToken ValidationIconColor(ValidationState state)`: The colour of a validation message's icon of a state.
- `virtual ColorToken ValidationMessageColor(ValidationState state)`: The colour of a validation message of a state.


## TextModifiers

`static class TextModifiers`

The modifiers of text nodes and text fields.

**Methods**

- `static TextEditorNode ClearButton(this TextEditorNode node, Func<bool> shown)`: Shows or hides a text field's clear button (WinUI's `DeleteButton`), which otherwise appears while the field has focus and text. Does nothing to a password box or a text area.
- `static TextEditorNode ClearButton(this TextEditorNode node, Signal<bool> shown)`: Shows or hides a text field's clear button (WinUI's `DeleteButton`), which otherwise appears while the field has focus and text. Does nothing to a password box or a text area.
- `static TextEditorNode ClearButton(this TextEditorNode node, bool shown)`: Shows or hides a text field's clear button (WinUI's `DeleteButton`), which otherwise appears while the field has focus and text. Does nothing to a password box or a text area.
- `static TextEditorNode EndButton(this TextEditorNode node, VectorPath glyph, string accessibleName, Action onClick)`: Adds a button inside a single-line field's end, after its clear or reveal button, as WinUI's `AutoSuggestBox` has its query button: a search, a picker, a copy button. It is always shown, has the look of the field's own buttons (30 px wide, a 12 px glyph in `TextFillColorSecondary`, the subtle fills under the pointer and when pressed), and never takes focus, so the field keeps it; give its action a keyboard path as well (`Enter` through `OnKeyDown`, or a shortcut). Each call adds one more, outward; in right-to-left layout they are on the left.
- `static TextEditorNode Header(this TextEditorNode node, Func<string> text)`: Shows a header above the field, as WinUI's `TextBox.Header`: body text in the design's header style (`TextFieldPresenter.Header`), wrapping, 8 px above the frame. It is also the field's accessible name.
- `static TextEditorNode Header(this TextEditorNode node, Signal<string> text)`: Shows a header above the field, as WinUI's `TextBox.Header`: body text in the design's header style (`TextFieldPresenter.Header`), wrapping, 8 px above the frame. It is also the field's accessible name.
- `static TextEditorNode Header(this TextEditorNode node, string text)`: Shows a header above the field, as WinUI's `TextBox.Header`: body text in the design's header style (`TextFieldPresenter.Header`), wrapping, 8 px above the frame. It is also the field's accessible name.
- `static TextEditorNode HelpText(this TextEditorNode node, Func<string> text)`: Shows a description below the field, as WinUI's `TextBox.Description`: body text in the design's description style (`TextFieldPresenter.Description`), wrapping. It is also the field's accessible description.
- `static TextEditorNode HelpText(this TextEditorNode node, Signal<string> text)`: Shows a description below the field, as WinUI's `TextBox.Description`: body text in the design's description style (`TextFieldPresenter.Description`), wrapping. It is also the field's accessible description.
- `static TextEditorNode HelpText(this TextEditorNode node, string text)`: Shows a description below the field, as WinUI's `TextBox.Description`: body text in the design's description style (`TextFieldPresenter.Description`), wrapping. It is also the field's accessible description.
- `static TextEditorNode MaxLength(this TextEditorNode node, Func<int> length)`: Limits a field's text to this many UTF-16 code units; typing and pasting stop there, at whole characters.
- `static TextEditorNode MaxLength(this TextEditorNode node, Signal<int> length)`: Limits a field's text to this many UTF-16 code units; typing and pasting stop there, at whole characters.
- `static TextEditorNode MaxLength(this TextEditorNode node, int length)`: Limits a field's text to this many UTF-16 code units; typing and pasting stop there, at whole characters.
- `static TextEditorNode OnTextChanged(this TextEditorNode node, Action<string> handler)`: Calls `handler` with the text after each change the user makes (not a change made by setting `TextEditorNode.Text`), replacing the one `TextField(text, onChanged)` was given.
- `static TextEditorNode Placeholder(this TextEditorNode node, Func<string> text)`: Sets the text a field shows while it is empty.
- `static TextEditorNode Placeholder(this TextEditorNode node, Signal<string> text)`: Sets the text a field shows while it is empty.
- `static TextEditorNode Placeholder(this TextEditorNode node, string text)`: Sets the text a field shows while it is empty.
- `static TextEditorNode ReadOnly(this TextEditorNode node, Func<bool> readOnly)`: Makes a field read-only: its text can be selected and copied but not changed.
- `static TextEditorNode ReadOnly(this TextEditorNode node, Signal<bool> readOnly)`: Makes a field read-only: its text can be selected and copied but not changed.
- `static TextEditorNode ReadOnly(this TextEditorNode node, bool readOnly)`: Makes a field read-only: its text can be selected and copied but not changed.
- `static TextEditorNode RevealButton(this TextEditorNode node, Func<bool> shown)`: Shows or hides a password box's reveal button (WinUI's `RevealButton`, `PasswordRevealMode` Peek or Hidden), which otherwise appears while the box has focus and text. Does nothing to another field.
- `static TextEditorNode RevealButton(this TextEditorNode node, Signal<bool> shown)`: Shows or hides a password box's reveal button (WinUI's `RevealButton`, `PasswordRevealMode` Peek or Hidden), which otherwise appears while the box has focus and text. Does nothing to another field.
- `static TextEditorNode RevealButton(this TextEditorNode node, bool shown)`: Shows or hides a password box's reveal button (WinUI's `RevealButton`, `PasswordRevealMode` Peek or Hidden), which otherwise appears while the box has focus and text. Does nothing to another field.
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
- `static TextNode Wrap(this TextNode node)`: Wraps lines between words at the node's width (`TextWrapping.Wrap`).
- `static TextNode Wrap(this TextNode node, Func<TextWrapping> wrapping)`: Sets how lines wider than the node continue.
- `static TextNode Wrap(this TextNode node, Func<bool> when, TextWrapping wrapping, TextWrapping otherwise)`: Sets how lines wider than the node continue.
- `static TextNode Wrap(this TextNode node, Signal<TextWrapping> wrapping)`: Sets how lines wider than the node continue.
- `static TextNode Wrap(this TextNode node, TextWrapping wrapping)`: Sets how lines wider than the node continue.


## TextNode

`sealed class TextNode : Node`

Text: one or more paragraphs, plain or with styled spans and links. Created with `UI.Text`.

**Fields**

- `const float DefaultFontSize`: The size used when none is set or inherited, in logical pixels (WinUI's `ControlContentThemeFontSize`).

**Properties**

- `Color TextColor { get; set; }`: The node's own text colour, or transparent when it inherits its colour (or uses a token).
- `FontDescriptor FontDescriptor { get; set; }`: The node's own font, as a description the text system resolves; overrides the inherited family, weight and slant.
- `ReadOnlySpan<TextSpan> Spans { get; }`: The spans, for a node made of them; otherwise empty. Change them with `TextNode.SetSpans` and the methods beside it.
- `SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `TextAlignment TextAlignment { get; set; }`: How lines are placed across the node's width. Set with `.TextAlign(...)`.
- `TextDirection ReadingDirection { get; set; }`: How each paragraph's base direction is chosen. Set with `.TextDirection(...)`.
- `TextWrapping Wrapping { get; set; }`: How lines wider than the space continue; `TextWrapping.NoWrap` by default. Set with `.Wrap(...)`.
- `bool HasActiveEffects { get; }`: Whether a range revealed with `TextNode.Reveal` is still running.
- `bool IsTrimmed { get; }`: Whether the last layout left text out (a line limit or an ellipsis).
- `float TextLineHeight { get; set; }`: The node's own line height in logical pixels, or `Single.NaN` to inherit it.
- `float TextSize { get; set; }`: The font size, in logical pixels: the node's own if set, else the size it resolved at its last layout (the inherited one), else `TextNode.DefaultFontSize`. Setting it overrides what is inherited.
- `int LineCount { get; }`: The number of lines as of the last layout.
- `int LineLimit { get; set; }`: The most lines shown, or zero for no limit. Text beyond the last line is left out and the last line ends with an ellipsis; with it, a line wider than the space is cut short with an ellipsis rather than overflowing. Set with `.MaxLines(...)`.
- `string Content { get; set; }`: The text. For a node made of spans, their texts joined.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected override bool PerformSemanticAction(ref SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnInheritedTextChanged()`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)
- `void AppendSpan(TextSpan span)`: Adds a span at the end. See `TextNode.ReplaceSpans`.
- `void ClearEffects()`: Drops every revealed range at once: the text shows its final look.
- `void InsertSpans(int index, params ReadOnlySpan<TextSpan> spans)`: Inserts spans before the span at `index`. See `TextNode.ReplaceSpans`.
- `void RemoveSpans(int index, int count)`: Removes `count` spans from `index` on, and the nodes of their links. See `TextNode.ReplaceSpans`.
- `void ReplaceSpans(int index, int count, params ReadOnlySpan<TextSpan> spans)`: Replaces `count` spans from `index` on with `spans`; the other ways of changing the spans are this one.
- `void Reveal(int start, int end, TextEffect effect, TimeSpan delay)`: Reveals the text from `start` to `end` (indices into `TextNode.Content`) with an effect, which starts at the first frame after the call plus `delay`.
- `void SetSpans(params ReadOnlySpan<TextSpan> spans)`: Makes the node's content these spans. Spans that are already the node's (the same objects) stay, with their links' focus and hover; the others are added, and the node's spans not among them are removed. The node lays out only the text the change reaches, and a selection outside it stays. On a node made from plain text, the spans take the text's place.


## TextSpan

`class TextSpan`

A stretch of a rich text paragraph with its own weight, slant, size, colour or decorations. Created with `UI.Span` and passed to `UI.Text(params TextSpan[])`; what it does not set it takes from the text node.

**Properties**

- `TextDecorations Decorations { get; }`: The decorations drawn with the span.
- `bool? IsItalic { get; }`: The span's own slant, or `null` to take the node's.
- `float BackgroundCornerRadius { get; }`: The radius of the background's corners, in logical pixels.
- `float HorizontalPadding { get; }`: The padding at each end of the span, in logical pixels.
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
- `TextSpan FontSize(float size)`: Sets the size, in logical pixels.
- `TextSpan FontWeight(int weight)`: Sets the weight on the usual 100 to 900 scale.
- `TextSpan Italic(bool italic)`: Sets the slant.
- `TextSpan Padding(float horizontal)`: Sets the space before the span's first character and after its last, inside its background, in logical pixels. It takes part in layout as part of those characters' advances: line widths, wrapping, hit testing, the caret, selection and links' rectangles all count it. Changing it lays the text out again.
- `TextSpan SemiBold()`: Semibold, 600, the weight of Fluent's strong text styles.
- `TextSpan Strikethrough(bool strikethrough)`: Strikes the span through.
- `TextSpan Underline(bool underline)`: Underlines the span.


## TextWrapping

`enum TextWrapping`

How text that is wider than its space continues: see `.Wrap(...)`.

**Fields**

- `NoWrap`: Lines break only at hard line breaks, and a line wider than the space overflows it (or is cut short with an ellipsis under `.MaxLines(...)`). The default, as for a WinUI `TextBlock`.
- `Wrap`: Lines break between words, where the Unicode line breaking rules (UAX #14) allow; a word wider than the space is broken between grapheme clusters.
- `WrapAnywhere`: Lines break between any two grapheme clusters, as needed to fill each line.


## TitleBarStyle

`enum TitleBarStyle`

Who draws a window's title bar.

**Fields**

- `Custom`: The application draws it: its content reaches the top of the window, and regions of it are marked as the drag area or as window buttons (`IWindowEvents.HitTestFrame`). The system keeps moving, resizing, snapping, its window menu and double-click behaviour. On macOS the system's own window buttons (the traffic lights) stay and the content must keep clear of `IPlatformWindow.SystemTitleBarControls`.
- `System`: The system draws it.


## ToggleMenuFlyoutItemEntry

`sealed class ToggleMenuFlyoutItemEntry : MenuEntry`

A menu item with a check mark that a click turns on and off (WinUI's `ToggleMenuFlyoutItem`).

**Properties**

- `Func<bool> IsChecked { get; }`: Whether it is checked; tracked.


## ToolTipBehaviour

`sealed class ToolTipBehaviour : ISemanticBehaviour, IAnimator`

A tooltip attached with `.ToolTip(...)`, for accessibility and tests. Accessibility: the owner's help text (and "described by" relation) is the tooltip's text; the popup is a tooltip (role tooltip, not focusable).

**Fields**

- `const int HoverTimeMilliseconds`: The hover time when the system reports none. Source: WinUI's `DEFAULT_SPI_GETMOUSEHOVERTIME`. Where the system has the setting (Windows' `SPI_GETMOUSEHOVERTIME`, which WinUI's `ToolTipService::GetInitialShowDelay` reads), `SystemAppearance.HoverTimeMilliseconds` is used instead.
- `const int ReshowWindowMilliseconds`: The window after a tooltip closes within which the next opens sooner. Source: `BETWEEN_SHOW_DELAY_MS` (`ToolTipService_Partial.h`).

**Properties**

- `PopupNode Popup { get; }`: The popup the tooltip opens in.
- `bool IsOpen { get; }`: Whether the tooltip is open or opening; tracked.

**Methods**

- `static ToolTipBehaviour Of(Node node)`: The tooltip attached to a node with `.ToolTip(...)`, if any.
- `void Close()`: Closes the tooltip, if it is open or waiting to open.


## TrayIcon

`sealed class TrayIcon : IDisposable`

An icon of the application in the system's tray: the status area of the menu bar on macOS, the notification area of the taskbar on Windows, the panel's tray of the desktops that host StatusNotifierItems on Linux. It has an image, a tooltip, a menu and an action, each of which can change while it is shown.

**Properties**

- `Action Activated { get; set; }`: What runs when the user activates the icon, by the system's convention (see the remarks of `Fuju.TrayIcon`).
- `ImageSource Icon { get; set; }`: The image, or `null` (the default) for none, which leaves the icon out of the tray. A square image fills the tray's slot; another is fitted into it. Changing it reads and decodes the new image, and the old one shows until the new one is ready.
- `MenuEntry[] Menu { get; set; }`: The menu the icon opens, described with the same entries as a drawn menu; `null` (the default) for none. The array is read when it is set: set a new one to change the entries' texts or structure.
- `bool IsTemplate { get; set; }`: On macOS, whether the image is a template image: only its opacity is used, and the system draws it in the menu bar's colour, light or dark, as it draws its own status items. Elsewhere it does nothing. `false` by default.
- `bool KeepsApplicationRunning { get; set; }`: Whether the application keeps running after its last window has closed while the system shows this icon; `false` by default. It then runs until `App.Quit` is called, or until no icon shown with this setting is left: disposing the icon, setting this to `false` or `TrayIcon.Icon` to `null` then ends it. Where the system has no tray (`TrayIcon.IsSupported` is `false`) nothing is shown, and the application ends with its last window. A hidden window (`AppWindow.Hide`) is not a closed one: it keeps the application running whatever this says.
- `static bool IsSupported { get; }`: Whether the system of the running application has a tray that shows the icon now: `true` on macOS and Windows; on Linux while the desktop has a panel that hosts tray icons, which can change while the application runs.
- `string ToolTip { get; set; }`: The text the system shows when the pointer rests on the icon; `null` (the default) for none.

**Methods**

- `void Dispose()`: Removes the icon from the tray. Later changes to the properties are kept but show nothing.


## TreeViewDropPosition

`enum TreeViewDropPosition`

Where a dragged tree item is positioned relative to the hovered target row.

**Fields**

- `After`: Insert after the target item as its sibling.
- `Before`: Insert before the target item as its sibling.
- `Into`: Move into the target item as its child.


## TreeViewItemSemantics

`sealed class TreeViewItemSemantics : ISemanticBehaviour`

What a tree item is: UI Automation's TreeItem with ExpandCollapse and SelectionItem, and its place in the hierarchy (Level, PositionInSet, SizeOfSet; ARIA's `aria-level`, `aria-posinset`, `aria-setsize`, `aria-expanded`).

**Properties**

- `(int, int) PositionInSet { get; }`: The item's position among its siblings, from 1, and their number (PositionInSet, SizeOfSet); (0, 0) once it has left.
- `bool CanExpand { get; }`: Whether the item can be expanded: false for a leaf (ExpandCollapseState.LeafNode); tracked.
- `bool IsExpanded { get; }`: Whether the item is expanded (ExpandCollapse.ExpandCollapseState, `aria-expanded`); tracked.
- `bool IsLoading { get; }`: Whether its children are loading (busy, `aria-busy`); tracked.
- `bool IsSelected { get; }`: Whether the item is selected (SelectionItem.IsSelected); tracked.
- `int Level { get; }`: The item's level, 1 for a root (UIA Level, `aria-level`).

**Methods**

- `void Select()`: Selects the item alone, as a click does (SelectionItem.Select).
- `void SetExpanded(bool expanded)`: Expands or collapses the item (ExpandCollapse.Expand and Collapse).


## TreeViewNode

`abstract class TreeViewNode : Node`

The non-generic part of a tree, for its rows.

**Fields**

- `const float ChevronWidth`: The chevron area's width: a 12 px box with 14 px of padding on each side.
- `const float GlyphSize`: The chevron's size (`GlyphSize`).
- `const float Indentation`: The indentation per level (`TreeViewItem::UpdateIndentation`).
- `const float RowHeight`: A row's height: `TreeViewItemMinHeight` (28) and the backplate's 2 px margins.


## TreeViewNode<T, TKey>

`sealed class TreeViewNode<T, TKey> : TreeViewNode`

A tree; see `UI.TreeView`.

**Fields**

- `static readonly TimeSpan TypeAheadTimeout`: How long typed characters add up for type-ahead. Ours: WinUI's tree has no type-ahead and the WAI-ARIA tree pattern names no time; this is WinUI's combo box's 1 s (`ComboBox::HasSearchStringTimedOut`).

**Properties**

- `(bool, TKey) CurrentItem { get; }`: The current item's key, if there is one; tracked.
- `HierarchyListNode<T, TKey> Rows { get; }`: The list of visible rows inside the tree: its rows, scroll position and visible range.
- `IReadOnlySet<TKey> SelectedKeys { get; }`: The selected items' keys; tracked.
- `SelectionMode SelectionKind { get; set; }`: How many items can be selected.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `void MoveCurrent(TKey key)`: Makes an item current and scrolls it into view; it must be visible (its ancestors expanded).


## TreeViewReorderEventArgs<T>

`sealed class TreeViewReorderEventArgs<T>`

Information about a proposed or completed tree drag-reorder operation.

**Properties**

- `T Item { get; }`: The item being moved.
- `T SourceParent { get; }`: The current parent of `TreeViewReorderEventArgs`, or `default` when it is a root.
- `T Target { get; }`: The item anchoring the drop location.
- `T TargetParent { get; }`: The destination parent item, or `default` when dropping at the root level.
- `TreeViewDropPosition Position { get; }`: Where `TreeViewReorderEventArgs` is dropped relative to `TreeViewReorderEventArgs`.
- `bool HasSourceParent { get; }`: Whether `TreeViewReorderEventArgs` currently has a parent item rather than being a root.
- `bool HasTargetParent { get; }`: Whether the destination is inside a parent item rather than at the root level.
- `int SourceIndex { get; }`: The zero-based index of `TreeViewReorderEventArgs` among its current parent's children (or roots).
- `int TargetIndex { get; }`: The zero-based insertion index among `TreeViewReorderEventArgs`'s children (or roots) after removing `TreeViewReorderEventArgs` from its source position. When `TreeViewReorderEventArgs` is `TreeViewDropPosition.Into`, this is the number of currently expanded direct children of `TreeViewReorderEventArgs` (or `0` if collapsed or empty).


## TreeViewSemantics

`sealed class TreeViewSemantics : ISemanticBehaviour`

What a tree is: UI Automation's Tree control type with the Selection pattern (ARIA `tree`).

**Properties**

- `SelectionMode SelectionMode { get; }`: The selection mode (Selection.CanSelectMultiple, `aria-multiselectable`).
- `int VisibleCount { get; }`: The number of visible rows (the flattened tree).


## UI

`static class UI`

Factory functions for asynchronous work: `Await`.

**Properties**

- `static GridTrack Auto { get; }`: A grid track sized to its content; see `Fuju.GridTrack`.
- `static GridTrack Star { get; }`: A grid track that takes one share of the remaining space; `2 * Star` takes two. See `Fuju.GridTrack`.

**Methods**

- `static AwaitNode<T> Await<T>(Func<CancellationToken, Task<T>> loader, Func<Node> loading, Func<Exception, Node> error, Func<T, Node> content)`: Shows a tracked asynchronous loader's progress as structure: `loading` while it runs, `error` if it failed, `content` with its result.
- `static AwaitNode<T> Await<T>(Resource<T> resource, Func<Node> loading, Func<Exception, Node> error, Func<T, Node> content)`: Shows an existing resource's state as structure: `loading` while it loads, `error` if it failed, `content` with its value.
- `static AwaitNode<T> Await<TSource, T>(Func<TSource> source, Func<TSource, CancellationToken, Task<T>> load, Func<Node> loading, Func<Exception, Node> error, Func<T, Node> content)`: Shows the loading of data for a tracked source value as structure: `loading` while it runs, `error` if it failed, `content` with its result.
- `static CanvasNode Canvas(Action<CanvasContext> paint)`: A node the application paints itself: the callback draws through a `Graphics.CanvasContext` in the node's content box and runs again when state it read changes, so a chart that reads its data from state follows it. Size it with `.Width`, `.Height` or `.Grow`; see `Fuju.CanvasNode` for when it paints.
- `static ColumnLayout Column(params ReadOnlySpan<Node> children)`: A container that places its children from top to bottom.
- `static DynamicNode Dynamic(Func<Node> content)`: A block of ordinary code (`if`/`else`, `switch`) that returns the subtree to show, run again whenever state it read changes. Each run destroys the previous subtree and creates the new one, even when the block takes the same branch, so focus, scroll position, input and animations inside it are lost; use it for coarse state such as the current page and `UI.Show` for fine-grained conditions. Returning the same instance as the previous run keeps it; see `Fuju.DynamicNode`.
- `static ForNode<T, TKey> For<T, TKey>(Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template)`: One node per item of a tracked sequence, matched by key across changes.
- `static GridLayout Grid(ReadOnlySpan<GridTrack> columns, ReadOnlySpan<GridTrack> rows, params ReadOnlySpan<Node> children)`: A grid with declared columns and rows: `Grid(columns: [Auto, Star], rows: [Auto, Star], ...)`.
- `static GridLayout Grid(ReadOnlySpan<GridTrack> columns, params ReadOnlySpan<Node> children)`: A grid with declared columns and as many Auto rows as its children need: `Grid(columns: [Auto, Star, 2 * Star, 120], ...)`.
- `static GridViewNode<T, TKey> GridView<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, Node> template, float itemWidth, float itemHeight, float spacing, SelectionMode selectionMode, Func<IReadOnlySet<TKey>> selectedKeys, Action<IReadOnlySet<TKey>> setSelectedKeys, Action<T> onItemInvoked)`: A Fluent 2 / WinUI `GridView`: a vertically scrolling, virtualized grid of uniform tiles supporting keyed reuse across source updates, single or extended multi-selection, responsive column wrapping, and 2D keyboard navigation.
- `static HierarchyListNode<T, TKey> HierarchyList<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, CancellationToken, Task<IEnumerable<T>>> loadChildren, Func<HierarchyEntry<T>, Node> template, Func<T, bool> hasChildren)`: A lazy list over a hierarchy whose children are loaded asynchronously, the first time an item is expanded; a placeholder row (`HierarchyEntry`) stands under it meanwhile.
- `static HierarchyListNode<T, TKey> HierarchyList<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>> children, Func<HierarchyEntry<T>, Node> template, Func<T, bool> hasChildren)`: A lazy list over a hierarchy flattened to its visible rows: the roots and, under each expanded item, its children, creating nodes only for the rows in or near view. See `Fuju.HierarchyListNode`; the tree control is built on it.
- `static HyperlinkSpan Hyperlink(Func<string> text, Action onClick)`: A hyperlink span whose text follows a tracked function.
- `static HyperlinkSpan Hyperlink(string text, Action onClick)`: A hyperlink span: Fluent's hyperlink colours and states, a `Tab` stop, activated by a click, `Enter` or `Space`.
- `static IconNode Icon(Func<VectorPath> path)`: A vector icon whose path follows a tracked function, such as a chevron that turns with an expander.
- `static IconNode Icon(VectorPath path)`: A vector icon, 16 by 16 logical pixels unless sized otherwise, in the inherited foreground colour unless `.Color(...)` sets one: `Icon(Glyphs.Checkmark)`. See `Fuju.IconNode`.
- `static ImageNode Image(Func<ImageSource> source)`: An image whose source follows a tracked function; a new source cancels the running load.
- `static ImageNode Image(ImageSource source)`: An image: a raster file (`ImageSource.File`), bytes, a stream, an embedded resource or an address, or an SVG document (`Imaging.SvgSource`), loaded off the UI thread and drawn at the size it is shown.
- `static ImageNode Image(string path)`: An image from a raster file: `Image(ImageSource.File(path))`.
- `static InlineObjectSpan InlineObject(Node node, string alternativeText)`: A node placed in the middle of a text, as one character: an image in a sentence, a formula. See `Fuju.InlineObjectSpan`.
- `static ListNode<T, TKey> List<T, TKey>(Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template, Orientation orientation)`: A scrolling list that creates nodes only for the items in or near its viewport, matched by key across changes. It takes the same parameters as `For`, which always creates every item. Items that scroll out of range are destroyed with their state, except the one that holds the keyboard focus.
- `static MenuBarItem MenuBarItem(string title, Func<bool> isEnabled, params MenuEntry[] items)`: A top-level item of `UI.MenuBar` whose availability is tracked.
- `static MenuBarItem MenuBarItem(string title, params MenuEntry[] items)`: A top-level item of `UI.MenuBar`.
- `static MenuBarNode MenuBar(params MenuBarItem[] items)`: A horizontal bar of top-level menu items: WinUI's `MenuBar`.
- `static MenuFlyoutItemEntry MenuFlyoutItem(string text, Action onClick, VectorPath icon, string accelerator, Func<bool> isEnabled)`: A menu item that runs an action when it is clicked or invoked from the keyboard; the menu then closes.
- `static MenuFlyoutSeparatorEntry MenuFlyoutSeparator()`: A line between groups of menu entries.
- `static MenuFlyoutSubItemEntry MenuFlyoutSubItem(string text, VectorPath icon, Func<bool> isEnabled, params MenuEntry[] items)`: An entry with an icon that opens a submenu, enabled while `isEnabled` says so.
- `static MenuFlyoutSubItemEntry MenuFlyoutSubItem(string text, VectorPath icon, params MenuEntry[] items)`: An entry with an icon that opens a submenu.
- `static MenuFlyoutSubItemEntry MenuFlyoutSubItem(string text, params MenuEntry[] items)`: An entry that opens a submenu: under the pointer after a short rest, or with `Enter`, `Space` or the arrow pointing to the end.
- `static PopupNode ShowPopup(Func<bool> when, Func<Node> content, PopupOptions options)`: Shows a popup while a condition holds: content of its own beside an anchor (the enclosing node, by default), on a surface that may extend past the window. It opens when the condition becomes true and is torn down, with its state, when it becomes false; see `Fuju.PopupNode` for focus, keyboard and dismissal.
- `static RadioMenuFlyoutItemEntry RadioMenuFlyoutItem(string text, Func<bool> isSelected, Action select, VectorPath icon, string accelerator, Func<bool> isEnabled)`: A menu item of a group of which one is selected, bound as `RadioButton` is.
- `static RelativePanelLayout RelativePanel(params ReadOnlySpan<Node> children)`: A container that places and sizes its children relative to its own edges and to sibling nodes.
- `static RowLayout Row(params ReadOnlySpan<Node> children)`: A container that places its children from the start edge to the end edge: left to right, or right to left in mirrored layout.
- `static ScrollViewNode ScrollView(Node content, ScrollAxes axes)`: A scrolling container that shows its content through a clipped viewport. It scrolls where its own size is limited, so give it `.Grow()` in a column or a fixed size.
- `static ShowNode Show(Func<bool> when, Func<Node> then, Func<Node> otherwise)`: Shows a subtree while a condition holds. It is created when the condition becomes true and destroyed, with its state, when it becomes false.
- `static SpacerNode Spacer()`: An empty node that takes a row's or column's free space (a grow factor of one).
- `static SplitPanelNode SplitPanel(Node start, Node end, Orientation orientation, float startMinimum, float endMinimum, Func<float> position, Action<float> setPosition)`: Two panes side by side (or one above the other) with a divider between them that the pointer drags and the keyboard moves; the start pane keeps its own size and the end pane takes the rest.
- `static StackLayout Stack(params ReadOnlySpan<Node> children)`: A container that places its children on top of each other, later ones in front.
- `static TableViewColumn<T> TableViewColumn<T>(string header, Func<T, Node> cell, GridTrack? width)`: A column of `UI.TableView`: its header, the node each row shows in it, and its width. Name the row's type in the cell's lambda, which is how the column learns it: `TableViewColumn("Name", (Order o) => Text(o.Name), Star)`.
- `static TableViewNode<T, TKey> TableView<T, TKey>(Func<IEnumerable<T>> rows, Func<T, TKey> key, params TableViewColumn<T>[] columns)`: A table: rows from a keyed source under a header of columns, creating only the rows and cells in or near view, so that it stays fast over hundreds of thousands of rows and dozens of columns.
- `static TextEditorNode PasswordBox(Func<string> password, Action<string> onChanged)`: A password box: the text is shown as bullets (U+25CF), cannot be copied or cut, is moved through as one word, and input methods are told it is a password.
- `static TextEditorNode PasswordBox(string password)`: A password box holding its own text.
- `static TextEditorNode TextArea(Func<string> text, Action<string> onChanged)`: A multi-line text box that wraps its lines, bound two ways to a value. `Enter` inserts a line break.
- `static TextEditorNode TextArea(TextDocument document)`: A multi-line text box that edits a `Fuju.TextDocument` in place, for large documents: a keystroke changes one line of the document and nothing is rebuilt as a string. The document reports each change (`TextDocument.TextChanged`) and is tracked state; its undo history is shared by every text area showing it. `TextArea(() => Notes, v => Notes = v)` remains the simple form for text of ordinary size.
- `static TextEditorNode TextArea(string text)`: A multi-line text box holding its own text.
- `static TextEditorNode TextField(Func<string> text, Action<string> onChanged)`: A single-line text box in Fluent's look, bound two ways to a value.
- `static TextEditorNode TextField(string text)`: A single-line text box holding its own text, starting with `text`.
- `static TextNode Text(Func<string> content)`: Text that follows a tracked function: it is set again whenever state the function read changes.
- `static TextNode Text(params TextSpan[] spans)`: One paragraph (or several, at line breaks) of rich text: spans with their own weight, slant, size, colour and decorations, and links.
- `static TextNode Text(string content)`: Text that does not change: one or more paragraphs, laid out as `Fuju.TextNode` describes.
- `static TextSpan Span(Func<string> text)`: A span whose text follows a tracked function; the node lays out again when it changes.
- `static TextSpan Span(string text)`: A span of fixed text, for `UI.Text`.
- `static ToggleMenuFlyoutItemEntry ToggleMenuFlyoutItem(string text, Func<bool> isChecked, Action<bool> setChecked, VectorPath icon, string accelerator, Func<bool> isEnabled)`: A menu item with a check mark, bound as `CheckBox` is.
- `static TreeViewNode<T, TKey> TreeView<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, CancellationToken, Task<IEnumerable<T>>> loadChildren, Func<T, Node> content, Func<T, bool> hasChildren)`: A tree whose children are loaded asynchronously, the first time an item is expanded, with a progress ring under it meanwhile; see `UI.TreeView`.
- `static TreeViewNode<T, TKey> TreeView<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>> children, Func<T, Node> content, Func<T, bool> hasChildren)`: A tree: WinUI's `TreeView` over a keyed hierarchy, creating only the rows in or near view (a lazy list of the visible rows, `Fuju.HierarchyListNode`), so that it stays fast over millions of items.
- `static ViewboxNode Viewbox(Node child)`: A container that scales its single child uniformly to fit the space it is given, keeping its aspect ratio.
- `static WindowNode ShowWindow(Func<bool> when, Window window, Action closed)`: Shows a desktop window while a condition holds: it opens when the condition becomes true and closes, with its tree, when it becomes false, when this node leaves the tree, or when the window that declares it closes. See `Fuju.WindowNode`.
- `static WrapLayout Wrap(params ReadOnlySpan<Node> children)`: A container that places its children from the start edge and wraps them onto new lines when they no longer fit; `.Orientation(Orientation.Vertical)` flows top to bottom instead.


## UriLauncher

`static class UriLauncher`

Opens a URI in the program the system has for it: a web address in the user's default browser, a `mailto:` address in the mail program.

**Properties**

- `static bool IsSupported { get; }`: Whether the system can open URIs for the running application: always on macOS, Windows and the web; on Linux with a desktop portal on the session bus or `xdg-open` installed.

**Methods**

- `static Task<bool> Open(Uri uri)`: Opens an `http`, `https` or `mailto` URI in the system's program for it.
- `static Task<bool> Open(Uri uri, params ReadOnlySpan<string> schemes)`: Opens a URI of one of the schemes the caller allows in the system's program for it.
- `static Task<bool> Open(string uri)`: Opens an `http`, `https` or `mailto` URI, given as text, in the system's program for it.
- `static Task<bool> Open(string uri, params ReadOnlySpan<string> schemes)`: Opens a URI, given as text, of one of the schemes the caller allows in the system's program for it.


## Validation

`readonly struct Validation : IEquatable<Validation>`

A text box's validation: a state and the message shown below the box, as Fluent 2's `Field` shows its `validationMessage`. WinUI has no validation of its own; this is the Fluent 2 design.

**Properties**

- `ValidationState State { get; }`: The state.
- `static Validation None { get; }`: No validation message: the box looks as it does without one.
- `string Message { get; }`: The message; empty for `Validation.None`.

**Methods**

- `bool Equals(Validation other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Validation Error(string message)`: An error: the value is not acceptable, for the reason the message gives.
- `static Validation Success(string message)`: A confirmation that the value is good.
- `static Validation Warning(string message)`: A warning about an acceptable value.

**Operators**

- `static bool operator !=(Validation left, Validation right)`: Whether two validations differ.
- `static bool operator ==(Validation left, Validation right)`: Whether two validations are equal.


## ValidationState

`enum ValidationState`

What a text box's validation message says about its value; see `Fuju.Validation`.

**Fields**

- `Error`: The value is not acceptable: the frame's border turns red and the message is red.
- `None`: No message.
- `Success`: The value was checked and is good.
- `Warning`: The value is acceptable but deserves a look.


## VectorPaint

`sealed class VectorPaint : IEquatable<VectorPaint>`

How a shape in a colour vector path is filled: a solid colour, a linear gradient, or a radial gradient, each with an optional opacity multiplier.

**Methods**

- `VectorPaint WithOpacity(float opacity)`: Returns this paint with its alpha multiplied by `opacity` (clamped to [0, 1]).
- `bool Equals(VectorPaint other)`: (Inherited documentation.)
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static VectorPaint LinearGradient(Point start, Point end, params GradientStop[] stops)`: A linear gradient in path units (`gradientUnits="userSpaceOnUse"`, pad spread).
- `static VectorPaint RadialGradient(Point center, float radius, params GradientStop[] stops)`: A circular radial gradient in path units (`gradientUnits="userSpaceOnUse"`, pad spread).
- `static VectorPaint RadialGradient(float a, float b, float c, float d, float e, float f, params GradientStop[] stops)`: A radial gradient mapped from the unit circle (`cx=0, cy=0, r=1`) to path units by the affine transform `x = a*u + c*v + e`, `y = b*u + d*v + f` (SVG `gradientTransform`).
- `static VectorPaint Solid(Color color)`: A solid colour fill.


## VectorPath

`sealed class VectorPath : IEquatable<VectorPath>`

An immutable vector shape: contours of straight lines and quadratic and cubic Bézier curves, filled with `PaintContext.FillPath` or stroked with `PaintContext.StrokePath` and drawn by `UI.Icon`. Built with a `Fuju.PathBuilder` or parsed from SVG path data with `VectorPath.Parse`.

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
- `VectorPath WithMirroredWhenRightToLeft(bool mirrored)`: The same geometry with `VectorPath.MirroredWhenRightToLeft` set as given. Shares the geometry and its cached rasterisations.
- `VectorPath WithViewBox(Rect viewBox)`: The same geometry with a different `VectorPath.ViewBox`. Shares the geometry and its cached rasterisations.
- `bool Equals(VectorPath other)`: Whether two paths have the same geometry, view box and mirroring.
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static VectorPath FromEncoded(ReadOnlySpan<byte> data, Rect viewBox, bool mirroredWhenRightToLeft)`: Decodes a path from the compact form that `tools/icons/fluent-icons.cs` writes, on the given view box.
- `static VectorPath FromEncoded(ReadOnlySpan<byte> data, float viewBoxSize, bool mirroredWhenRightToLeft)`: Decodes a path from the compact form that `tools/icons/fluent-icons.cs` writes, the form `Fuju.Glyphs` and the Fuju.Icons.Fluent package store their icons in, on a square view box of the given size at the origin.
- `static VectorPath FromEncodedColor(ReadOnlySpan<byte> data, Rect viewBox, bool mirroredWhenRightToLeft)`: Decodes a multi-colour or gradient vector path from the compact encoding written by `tools/icons/fluent-icons.cs`, on `viewBox`.
- `static VectorPath FromEncodedColor(ReadOnlySpan<byte> data, float viewBoxSize, bool mirroredWhenRightToLeft)`: Decodes a multi-colour or gradient vector path from the compact encoding written by `tools/icons/fluent-icons.cs`, on a square view box of `viewBoxSize`.
- `static VectorPath Parse(string data, FillRule fillRule)`: Parses SVG path data, such as `"M4 8l3 3 5-6"`.


## ViewboxNode

`sealed class ViewboxNode : Node`

A container that scales its single child uniformly to the space it is given. Created with `UI.Viewbox`.

**Properties**

- `Align HorizontalContentAlignment { get; set; }`: How the scaled child is placed horizontally in the content box: start, centre or end, following the layout direction. `Align.Center` by default; `Align.Stretch` centres.
- `Align VerticalContentAlignment { get; set; }`: How the scaled child is placed vertically in the content box. `Align.Center` by default; `Align.Stretch` centres.
- `Node Child { get; set; }`: The single child scaled by this viewbox, or `null` for none.
- `Stretch StretchMode { get; set; }`: How the child is scaled to the available space. `Stretch.Uniform` by default; `Stretch.Fill` is not supported because a viewbox scales uniformly.
- `StretchDirection StretchDirectionMode { get; set; }`: Whether the child may scale up, down, or both. `StretchDirection.Both` by default.
- `float AppliedScale { get; }`: The uniform scale factor computed by the last layout pass.

**Methods**

- `protected override Node HitTestChildren(float lx, float ly)`: (Inherited documentation.)
- `protected override Size MeasureContent(LayoutPass pass, ref Constraints constraints, ref Edges padding)`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)


## Window

`sealed class Window`

Describes a window an application wants: its title, initial size and content.

**Fields**

- `static readonly Size DefaultSize`: The initial content size used when none is given, in logical pixels.

**Properties**

- `AppWindow Control { get; init; }`: The window's size, position and state as application state; one is created for it if none is given.
- `Backdrop Backdrop { get; init; }`: What shows behind the content, per system (see `Fuju.Backdrop`). With no `Window.Background`, the window is cleared to transparent when the backdrop is `Backdrop.Transparent` or the platform shows the material stated for its system, so that the material (or the desktop) shows where the content does not paint; otherwise to the background colour, as for a solid backdrop.
- `Color? Background { get; init; }`: The colour the window is cleared to behind its content, or `null` (the default) for the theme's `ThemeColors.WindowBackground`, which follows light and dark.
- `Func<Node> Content { get; }`: Creates the root node.
- `Func<Task<bool>> CanCloseAsync { get; init; }`: `Window.CanClose` as a conversation: asked in the window's scope, so it can show a dialog and await the answer (`CanCloseAsync = async () => await Dialog.Show(...) != ContentDialogResult.None`); the window closes if the task's result is `true`. A request that arrives while the question is being asked waits for the same answer instead of asking again. A failure goes to `App.OnUnhandledException` and keeps the window open.
- `Func<bool> CanClose { get; init; }`: Asked before the window closes at anyone's request but the application's own tree: the user's (its close button, Alt+F4, Cmd+W), the application's (`AppWindow.Close`, `App.Quit`) and the system's (Cmd+Q or the Dock's Quit on macOS, a log-off on Windows). Returning `false` keeps it open. `null` (the default) lets it close. For a question that waits for the user, such as a dialog asking to save, use `Window.CanCloseAsync` instead; a window has one or the other.
- `LayoutDirection Direction { get; init; }`: The layout direction the window starts with (see `WindowHost.Direction`); left to right by default.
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
- `string Language { get; init; }`: The language of the window's text, as a BCP 47 tag such as `"ja"`, `"zh-Hans"` or `"en-GB"`; `null` (the default) for the user's own language as the system reports it.
- `string PlacementKey { get; init; }`: A name under which the window's position, size and state are remembered across runs; see `WindowOptions.PlacementKey`. `null` remembers nothing.
- `string Title { get; }`: The window title.


## WindowExtension

`abstract class WindowExtension`

What a feature keeps per window, attached through a `Fuju.WindowExtensionSlot`, when it needs to hear about the window's frames and life: it overrides only the calls it uses.

**Methods**

- `virtual void OnAfterLayout()`: Called after layout and before painting.
- `virtual void OnAfterPaint()`: Called after painting the scene and before presenting.
- `virtual void OnBeforePaint()`: Called before painting the window's node tree.
- `virtual void OnClosed()`: Called when the window has closed and its tree has been torn down.
- `virtual void OnClosing()`: Called when the window begins closing, before `WindowHost.IsClosed` becomes true.
- `virtual void OnDirectionChanged()`: Called when the window's layout direction changes.
- `virtual void OnFocusChanged(bool focused)`: Called when the window's keyboard focus changes.
- `virtual void OnFrameStart(TimeSpan timestamp)`: Called at the start of a frame before the animation clock advances.
- `virtual void OnMoved()`: Called when the window moves.
- `virtual void OnResized(Size size)`: Called when the window's size changes.
- `virtual void OnSafeAreaChanged()`: Called when the window's safe-area or on-screen keyboard insets change.
- `virtual void OnStateChanged(WindowState state)`: Called when the window state changes.
- `virtual void OnThemeChanged()`: Called when the window's theme changes.


## WindowExtensionSlot<T>

`sealed class WindowExtensionSlot<T>`

The key of something a feature keeps per window, such as the stack of a window's toasts: one static instance per feature (`static readonly WindowExtensionSlot<MyState> s_slot = new();`), read with `WindowHost.GetOrCreateExtension`. There is no global registry: a feature an application never uses leaves no slot and no type behind in a Native AOT binary.


## WindowHost

`sealed class WindowHost : IWindowEvents`

The window's semantic tree: connecting it to the platform, flushing it after frames, popups' share in it.

**Properties**

- `AnimationClock Clock { get; }`: The clock that advances this window's animations and transitions.
- `AppWindow AppWindow { get; }`: The window as application code sees it (see `Fuju.AppWindow`), created the first time it is read; it is `Window.Control` when the description has one. A popup's is the one of the window that opened it.
- `IClipboard Clipboard { get; }`: The system clipboard, or `null` where the platform has none.
- `IPlatformWindow Window { get; }`: The platform window.
- `IReadOnlyList<WindowHost> OpenPopupHosts { get; }`: The popups this window has open now, in the order they opened.
- `LayoutDirection Direction { get; set; }`: The layout direction of the whole window: what the root inherits, and with it every node that does not set its own. Starts as `Window.Direction`; changing it lays the tree out again. `LayoutDirection.Inherit` counts as left to right.
- `Node FocusedNode { get; }`: The node that has focus in this window, if any.
- `Node LastFocused { get; }`: The node that last had focus and is still in the window: where focus goes back to when an overlay closes.
- `Node Root { get; }`: The root of the tree, or `null` once the window is closed.
- `PixelSize PixelSize { get; }`: The size of the window's surface in device pixels, as the platform reports it.
- `ReadOnlySpan<Node> OverlayRoots { get; }`: The roots of the window's overlays (a dialog with its smoke, the toasts), bottom first, for tools that look at everything the window shows (`UITest`, accessibility).
- `Scope RootScope { get; }`: The scope of the window's tree: what is started in it lives as long as the window.
- `Size Size { get; }`: The content size in logical pixels.
- `Theme Theme { get; }`: The theme of the window: `Theming.AppTheme`'s choice for the system's appearance. Subtrees can use another with the `.Theme(...)` modifier.
- `WindowHost Owner { get; }`: For a popup, the window that opened it (a window or another popup); otherwise `null`.
- `WindowHost TopLevel { get; }`: The top-level window this one belongs to: itself, or for a popup the window its chain of owners starts at.
- `bool IsClosed { get; }`: Whether the window has closed.
- `bool IsFocused { get; }`: Whether the window has keyboard focus: it is the window that receives key presses.
- `bool IsPopup { get; }`: Whether this window is a popup.
- `bool IsShowing { get; }`: Whether the window's tree has been built and mounted: nodes mounted from now on enter.
- `float Scale { get; }`: Device pixels per logical pixel.
- `static WindowHost Current { get; }`: The window of the code running now: the current scope's (a build, a binding, a handler, a continuation), else the window whose event is being handled; a popup's own window, not its top-level one (`WindowHost.TopLevel`). Null outside any window.

**Events**

- `event Action<WindowHost> Closed`: Raised once the window is gone and the tree has been torn down.

**Methods**

- `AccessibleElement ReadAccessibility()`: Reads the window's semantic tree as assistive technologies see it, activating it if no assistive technology has yet: for testing an application's accessibility without one (Fuju.Testing's `UITest.Accessibility`). Returns `null` when the application does not keep accessibility or the platform has none. Once activated, the tree is kept current as if an assistive technology were attached.
- `FrameHit HitTestFrame(Point position)`: (Inherited documentation.)
- `Node HitTest(Point point)`: The deepest visible node under a point in logical window coordinates, if any.
- `T GetExtension<T>(WindowExtensionSlot<T> slot)`: Returns what is kept in `slot` for this window, or `null` if nothing is yet.
- `T GetOrCreateExtension<T>(WindowExtensionSlot<T> slot, Func<T> factory)`: Returns what is kept in `slot` for this window, making it with `factory` on first use.
- `T GetOrCreateExtension<T>(WindowExtensionSlot<T> slot, Func<WindowHost, T> factory)`: Returns what is kept in `slot` for this window, making it with `factory` on first use.
- `bool MoveFocus(bool backward)`: Moves focus to the next (or previous) focusable node in traversal order, as `Tab` does.
- `bool OnKey(ref KeyEvent keyEvent)`: (Inherited documentation.)
- `bool OnTextCommand(TextCommand command, bool extendSelection)`: (Inherited documentation.)
- `bool PerformAccessibilityAction(AccessibleElement element, ref SemanticActionRequest request)`: Asks an element to perform an action as an assistive technology would (through the same paths as the pointer and the keyboard); whether the element still exists and handled it.
- `static WindowHost Open(IPlatform platform, Window description)`: Opens a window and builds its content.
- `void Announce(string message, LiveRegion urgency)`: Announces a message to assistive technologies (a screen reader reads it) without moving focus: "Saved", "3 results". Does nothing while no assistive technology is attached.
- `void CancelPress()`: Ends the current press as if the platform had cancelled it: nothing is clicked when it is released.
- `void CancelWake(IAnimator animator)`: Forgets a wait that `WindowHost.WakeAt` started.
- `void Close()`: Closes the window. The tree is torn down when the platform reports it closed.
- `void OnCloseRequested()`: (Inherited documentation.)
- `void OnClosed()`: (Inherited documentation.)
- `void OnCompositionEnd()`: (Inherited documentation.)
- `void OnCompositionStart()`: (Inherited documentation.)
- `void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)`: (Inherited documentation.)
- `void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)`: (Inherited documentation.)
- `void OnFocusChanged(bool focused)`: (Inherited documentation.)
- `void OnFrame(TimeSpan timestamp)`: (Inherited documentation.)
- `void OnMaterialSupportChanged()`: (Inherited documentation.)
- `void OnMoved()`: (Inherited documentation.)
- `void OnPlacementChanged()`: (Inherited documentation.)
- `void OnPointer(ref PointerEvent pointerEvent)`: (Inherited documentation.)
- `void OnRendererReset()`: (Inherited documentation.)
- `void OnResize(Size size, float scale)`: (Inherited documentation.)
- `void OnSafeAreaChanged()`: (Inherited documentation.)
- `void OnScroll(ref ScrollEvent scrollEvent)`: (Inherited documentation.)
- `void OnStateChanged(WindowState state)`: (Inherited documentation.)
- `void OnTextInput(ReadOnlySpan<char> text)`: (Inherited documentation.)
- `void ReleaseSubtree(Node subtree, Node parent)`: Tells the window that a mounted subtree is about to be removed, so that nothing keeps pointing into it: focus leaves it (for `parent`, or where it was before), and so do a press and the pointer. Removing a child does this itself; a control that takes nodes out in its own way calls it first.
- `void RemoveOverlay(Node root)`: Removes an overlay: unmounts its tree; focus inside it goes back to where it was before.
- `void SetExtension<T>(WindowExtensionSlot<T> slot, T value)`: Keeps `value` in `slot` for this window, or clears the slot for `null`.
- `void SetOverlayPassive(Node root)`: Makes an overlay that is going away (playing its exit) passive: still painted, but no longer hit, modal or holding focus, which goes back to where it was before it was shown.
- `void ShowOverlay(Node root, bool modal)`: Shows a tree over the window's content, as a dialog or a toast is: mounts it in the window, lays it out over the whole content in the next frame and paints it above everything shown before.
- `void WakeAt(IAnimator animator, TimeSpan moment)`: Wakes `animator` at a moment of the window's clock: it goes back on the clock in the first frame at or after it.


## WindowNode

`sealed class WindowNode : Node`

A desktop window that exists while a condition holds. Created with `UI.ShowWindow`.

**Properties**

- `Window Description { get; }`: What the window is.
- `WindowHost Window { get; }`: The window's host while it is open, else `null`.
- `bool IsOpen { get; }`: Whether the window is open now.

**Methods**

- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)


## WindowState

`enum WindowState`

How a window is shown: normally, maximised, minimised or full screen.

**Fields**

- `FullScreen`: Covering its whole screen without a frame (on macOS, in a full-screen space of its own).
- `Maximized`: Filling the work area of its screen (on macOS, "zoomed").
- `Minimized`: Minimised to the task bar or the Dock.
- `Normal`: At its own size and position ("restored").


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
- `override bool Equals(object obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(WindowsBackdrop left, WindowsBackdrop right)`: Whether two backdrops differ.
- `static bool operator ==(WindowsBackdrop left, WindowsBackdrop right)`: Whether two backdrops are equal.


## WindowsMaterial

`enum WindowsMaterial`

Windows' system backdrop materials (Windows 11), by Microsoft's names.

**Fields**

- `Acrylic`: Acrylic: the translucent, blurred material of transient, light-dismiss surfaces (flyouts, menus) and of windows that are not the main one (`DWMSBT_TRANSIENTWINDOW` for a window; behind a popup, WinUI's acrylic recipe with `WindowsBackdrop.AcrylicTint`).
- `Mica`: Mica: an opaque material tinted by the desktop wallpaper, for the base layer of long-lived windows (`DWMSBT_MAINWINDOW`; `MicaBackdrop` in WinUI). Behind a popup it is not offered: the popup gets the solid colour.
- `MicaAlt`: Mica Alt: the more strongly tinted variant, for windows with tabs in the title bar (`DWMSBT_TABBEDWINDOW`; `MicaKind.BaseAlt`). Not offered behind a popup.
- `None`: None: the solid colour.


## WrapLayout

`sealed class WrapLayout : Layout`

A container that places its children one after another along an axis and starts a new line when the next child would not fit. Created with `UI.Wrap`.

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
