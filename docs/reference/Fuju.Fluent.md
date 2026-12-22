# `Fuju.Fluent`

Generated from Fuju.Fluent by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`AnnotatedScrollBarDetailEventArgs`](#annotatedscrollbardetaileventargs) | Provides the scroll offset and customizable text for the floating detail callout shown while scrubbing an `Fluent.AnnotatedScrollBarNode`. |
| [`AnnotatedScrollBarLabel`](#annotatedscrollbarlabel) | One section label displayed along an `Fluent.AnnotatedScrollBarNode`. |
| [`AnnotatedScrollBarNode`](#annotatedscrollbarnode) | A Fluent 2 vertical annotated scroll bar made by `FluentUI.AnnotatedScrollBar`: interactive section labels beside a scrubbable vertical track with a floating detail callout. |
| [`AnnotatedScrollBarStyles`](#annotatedscrollbarstyles) | The Fluent 2 looks, tokens, and geometry of `Fluent.AnnotatedScrollBarNode`. |
| [`AppBarButtonEntry`](#appbarbuttonentry) | A primary or secondary command button in a `Fluent.CommandBarNode`: WinUI's `AppBarButton`. |
| [`AppBarSeparatorEntry`](#appbarseparatorentry) | A vertical separator between groups of commands in a `Fluent.CommandBarNode`: WinUI's `AppBarSeparator`. |
| [`AppBarToggleButtonEntry`](#appbartogglebuttonentry) | A checkable toggle button in a `Fluent.CommandBarNode`: WinUI's `AppBarToggleButton`. |
| [`AutoSuggestBoxNode<T>`](#autosuggestboxnodet) | A text box with live suggestions and query submission: WinUI's `AutoSuggestBox`. Made by `FluentUI.AutoSuggestBox` or `FluentUI.AutoSuggestBox`. |
| [`AutoSuggestBoxStyles`](#autosuggestboxstyles) | The looks and geometry of an `Fluent.AutoSuggestBoxNode` drop-down, sharing Fluent's flyout and combo-box styles. |
| [`BreadcrumbBarNode<T>`](#breadcrumbbarnodet) | A breadcrumb navigation bar that packs items from the end towards the start and collapses overflowing leading items into an ellipsis drop-down menu: WinUI's `BreadcrumbBar`. Made by `FluentUI.BreadcrumbBar`. |
| [`BreadcrumbBarStyles`](#breadcrumbbarstyles) | The looks of `FluentUI.BreadcrumbBar`, from WinUI's `BreadcrumbBar_themeresources.xaml`. |
| [`ButtonStyles`](#buttonstyles) | The Fluent button styles, as WinUI defines them in `Button_themeresources.xaml`: standard, accent and subtle, each with its rest, pointer-over, pressed and disabled looks, the 83 ms background transition and the keyboard focus visual. Apply one with `.Style(ButtonStyles.Accent)` to any node; `FluentUI.Button`, `FluentUI.AccentButton` and `FluentUI.SubtleButton` do. |
| [`CalendarDatePickerNode`](#calendardatepickernode) | A button that shows a formatted date (or placeholder) and opens a `Fluent.CalendarViewNode` inside a light-dismissed popup: WinUI's `CalendarDatePicker`. Made by `FluentUI.CalendarDatePicker` or `FluentUI.CalendarDatePicker`. |
| [`CalendarDatePickerStyles`](#calendardatepickerstyles) | The Fluent 2 looks and geometry of `Fluent.CalendarDatePickerNode`. |
| [`CalendarDisplayMode`](#calendardisplaymode) | Which level of granularity a `Fluent.CalendarViewNode` is currently displaying. |
| [`CalendarViewNode`](#calendarviewnode) | A calendar view with Month, Year and Decade views, keyboard navigation, date range bounds and today/selection highlights: WinUI's `CalendarView`. Made by `FluentUI.CalendarView` or `FluentUI.CalendarView`. |
| [`CalendarViewStyles`](#calendarviewstyles) | The Fluent 2 looks and geometry of `Fluent.CalendarViewNode`, from WinUI's `CalendarView_themeresources.xaml`. |
| [`CheckBoxStyles`](#checkboxstyles) | The looks of `FluentUI.CheckBox`, from WinUI's `CheckBox_themeresources.xaml`: the row's style and one style of the box per value, each with its pointer-over, pressed and disabled layers. The colours are tokens that alias Fluent's global tokens in light and dark and the user's system colours in high contrast; set them in a theme to restyle every checkbox. |
| [`CheckBoxTokens`](#checkboxtokens) | The checkbox's colour tokens (`CheckBoxCheckBackgroundFill*`, `*Stroke*`, `CheckBoxCheckGlyphForeground*`). |
| [`CheckBoxTokens.Look`](#checkboxtokenslook) | The box's fill, stroke and glyph tokens for one value. |
| [`ColorPickerNode`](#colorpickernode) | A colour picker: WinUI's `ColorPicker`, combining a 2D saturation/value spectrum, hue slider, optional alpha slider, preview swatch, hex text field and RGBA numeric channel inputs. Made by `FluentUI.ColorPicker` or `FluentUI.ColorPicker`. |
| [`ColorPickerStyles`](#colorpickerstyles) | The looks, dimensions and tokens of `FluentUI.ColorPicker`, matching WinUI 3's `ColorPicker`. |
| [`ComboBoxNode<T, TKey>`](#comboboxnodet-tkey) | The drop-down selection made by `FluentUI.ComboBox`: the box, its drop-down, keyboard and type-ahead. |
| [`ComboBoxStyles`](#comboboxstyles) | The looks of the drop-down selection, from WinUI's `ComboBox_themeresources.xaml`. |
| [`CommandBarEntry`](#commandbarentry) | An entry in a `Fluent.CommandBarNode`: a command button, a toggle button or a separator. Made by `FluentUI.AppBarButton`, `FluentUI.AppBarToggleButton` and `FluentUI.AppBarSeparator`. |
| [`CommandBarFlyoutBehaviour`](#commandbarflyoutbehaviour) | A WinUI-style `CommandBarFlyout` attached with `FluentModifiers.CommandBarFlyout` or `FluentModifiers.CommandBarContextFlyout`: a compact row of primary icon/toggle commands above an expandable menu of secondary commands. |
| [`CommandBarFlyoutShowMode`](#commandbarflyoutshowmode) | Whether a `Fluent.CommandBarFlyoutBehaviour` opens with its secondary command menu already expanded. |
| [`CommandBarFlyoutStyles`](#commandbarflyoutstyles) | The Fluent 2 looks and geometry of `Fluent.CommandBarFlyoutBehaviour`, matching WinUI's `CommandBarFlyout_themeresources.xaml`. |
| [`CommandBarLabelPosition`](#commandbarlabelposition) | Where labels appear on primary commands inside a `Fluent.CommandBarNode`. |
| [`CommandBarNode`](#commandbarnode) | A responsive command toolbar with an optional start-side content slot, primary commands that overflow into a "More" menu when horizontal space runs short, and optional secondary commands in that menu: WinUI's `CommandBar`. Made by `FluentUI.CommandBar`. |
| [`CommandBarStyles`](#commandbarstyles) | The Fluent 2 looks of `Fluent.CommandBarNode`, from WinUI's `CommandBar_themeresources.xaml` and `AppBarButton_themeresources.xaml`. |
| [`ContentDialog`](#contentdialog) | What a dialog shows: WinUI's `ContentDialog` properties. Shown with `Dialog.Show`. |
| [`ContentDialogButton`](#contentdialogbutton) | Which of a dialog's buttons is its default: shown as the accent button and pressed by `Enter`. |
| [`ContentDialogOperation`](#contentdialogoperation) | A dialog being shown, to `await` for its result: `var result = await Dialog.Show(...)`. The code after the `await` runs on the UI thread, after the event that closed the dialog. |
| [`ContentDialogOperation.Awaiter`](#contentdialogoperationawaiter) | What `await` uses. |
| [`ContentDialogResult`](#contentdialogresult) | Which button closed a dialog: `ContentDialogResult.None`, `ContentDialogResult.Primary` or `ContentDialogResult.Secondary`. |
| [`ContentDialogStyles`](#contentdialogstyles) | The looks of dialogs, from WinUI's `ContentDialog_themeresources.xaml`. |
| [`DatePickerNode`](#datepickernode) | A segmented Month \| Day \| Year date button that opens a three-column scrollable flyout with Accept and Dismiss actions: WinUI's `DatePicker`. Made by `FluentUI.DatePicker` or `FluentUI.DatePicker`. |
| [`DatePickerStyles`](#datepickerstyles) | The Fluent 2 looks and geometry of `Fluent.DatePickerNode` and shared picker flyout columns. |
| [`Dialog`](#dialog) | Modal dialogs inside a window: `var result = await Dialog.Show(new ContentDialog { ... })`. |
| [`ExpanderStyles`](#expanderstyles) | The looks of `FluentUI.Expander`, from WinUI's `Expander_themeresources.xaml`. |
| [`FluentColors`](#fluentcolors) | The Fluent colour tokens, named after WinUI's resource keys (`Common_themeresources_any.xaml`), followed by the control-family tokens of buttons, which alias global tokens in light and dark and follow WinUI's high-contrast button brushes there. See `FluentTokens.md` for the sources. |
| [`FluentDesign`](#fluentdesign) | Fluent Design 2 as a `Theming.Design`: WinUI's values for the core's tokens and Fluent's look for what the core draws. An application that changes part of it derives from it (and from the presenter it changes) and installs the result in `AppTheme.Design` at start-up. |
| [`FluentElevation`](#fluentelevation) | The Fluent depths (the layering page): what casts which shadow. |
| [`FluentMenuPresenter`](#fluentmenupresenter) | Fluent's menus: WinUI's `MenuFlyoutPresenter`, `MenuFlyoutItem` and `MenuBarItem`. |
| [`FluentMetrics`](#fluentmetrics) | The Fluent lengths, in logical pixels: corner radii, strokes, the focus visual and spacing. |
| [`FluentModifiers`](#fluentmodifiers) | The modifiers of the Fluent controls: `group.RadioButton(...)`, `.TeachingTip(...)` and the others. |
| [`FluentMotion`](#fluentmotion) | The Fluent durations and curves (see `FluentTokens.md`). |
| [`FluentPopupPresenter`](#fluentpopuppresenter) | Fluent's popups: WinUI's flyout, menu and tooltip presenters, their materials and their transitions. |
| [`FluentStrokes`](#fluentstrokes) | The Fluent border brushes. The elevation borders are WinUI's gradient brushes reduced to a main colour and one edge (see `FluentTokens.md`); the control-family ones are the brushes each button state uses. |
| [`FluentTextFieldPresenter`](#fluenttextfieldpresenter) | Fluent's text fields: WinUI's `TextBox`, its header, description, inner buttons and Fluent 2's validation message. |
| [`FluentTextStyles`](#fluenttextstyles) | The Fluent type ramp (see `FluentTokens.md`). |
| [`FluentUI`](#fluentui) | The buttons with asynchronous handlers. |
| [`FlyoutStyles`](#flyoutstyles) | The looks shared by the overlay controls (flyouts, menus, drop-downs, tooltips): WinUI's `FlyoutPresenter` resources (`FlyoutPresenter_themeresources.xaml`) and the in-app acrylic brush they name (`AcrylicBrush_themeresources.xaml`). |
| [`HyperlinkButtonStyles`](#hyperlinkbuttonstyles) | The look of `FluentUI.HyperlinkButton`, from `HyperlinkButton_themeresources.xaml`. |
| [`InfoBadgeNode`](#infobadgenode) | A compact status badge: WinUI's `InfoBadge`, shown as a dot, a numeric value (formatted as `"99+"` above 99 and hidden below zero), or an icon. Made by `FluentUI.InfoBadge` and its overloads. |
| [`InfoBadgeSeverity`](#infobadgeseverity) | The urgency or status of an `Fluent.InfoBadgeNode`, which picks its background and foreground colours. |
| [`InfoBadgeStyles`](#infobadgestyles) | The looks of `FluentUI.InfoBadge`, from WinUI's `InfoBadge_themeresources.xaml`. |
| [`InfoBarNode`](#infobarnode) | An info bar: WinUI's `InfoBar`, an inline message of a severity with a title, a message, an optional action and a close button. Made by `FluentUI.InfoBar`. |
| [`InfoBarSeverity`](#infobarseverity) | How serious an info bar's or a toast's message is; it picks the colours and the icon. |
| [`InfoBarStyles`](#infobarstyles) | The looks of info bars, from WinUI's `InfoBar_themeresources.xaml`. |
| [`KeyedTabViewNode<T, TKey>`](#keyedtabviewnodet-tkey) | The tabs made by `FluentUI.TabView`. |
| [`MenuBarStyles`](#menubarstyles) | The looks of menu bars, from WinUI's `MenuBar_themeresources.xaml` and `MenuBarItem_themeresources.xaml`. |
| [`MenuStyles`](#menustyles) | The looks of menus, from WinUI's `MenuFlyout_themeresources.xaml`. |
| [`NavigationEntry`](#navigationentry) | Base class for entries in a `Fluent.NavigationViewNode`: an item, a section header, or a separator. |
| [`NavigationPaneMode`](#navigationpanemode) | How a `Fluent.NavigationViewNode` arranges and adapts its navigation pane. |
| [`NavigationViewItem`](#navigationviewitem) | A selectable navigation destination (optionally containing nested child items) in a `Fluent.NavigationViewNode`. |
| [`NavigationViewItemHeader`](#navigationviewitemheader) | A section heading separating groups of items in a `Fluent.NavigationViewNode`. |
| [`NavigationViewItemSeparator`](#navigationviewitemseparator) | A divider line separating groups of items in a `Fluent.NavigationViewNode`. |
| [`NavigationViewNode`](#navigationviewnode) | A responsive navigation shell: WinUI's `NavigationView`. Made by `FluentUI.NavigationView`. |
| [`NavigationViewStyles`](#navigationviewstyles) | The looks of `Fluent.NavigationViewNode`, from WinUI's `NavigationView_themeresources.xaml`. |
| [`NumberBoxNode`](#numberboxnode) | A numeric input box: WinUI's `NumberBox`, supporting formatted display, clamping, optional arithmetic expressions, keyboard stepping, mouse-wheel stepping, and inline or compact spin buttons. Made by `FluentUI.NumberBox`. |
| [`NumberBoxSpinButtonPlacement`](#numberboxspinbuttonplacement) | Where a `Fluent.NumberBoxNode` places its increment and decrement spin buttons. |
| [`NumberBoxStyles`](#numberboxstyles) | The looks and geometry of a `Fluent.NumberBoxNode`'s spin buttons, from WinUI's `NumberBox_themeresources.xaml`. |
| [`PagerControlButtonVisibility`](#pagercontrolbuttonvisibility) | When one of a `Fluent.PagerControlNode`'s first, previous, next, or last buttons is shown. |
| [`PagerControlDisplayMode`](#pagercontroldisplaymode) | How a `Fluent.PagerControlNode` lets the user pick a page number. |
| [`PagerControlNode`](#pagercontrolnode) | A Fluent 2 pager control made by `FluentUI.PagerControl`: first/previous/next/last navigation buttons paired with a combo box, number box, or numbered button panel (WinUI's `PagerControl`). |
| [`PagerControlStyles`](#pagercontrolstyles) | The Fluent 2 looks, glyphs, and geometry of `Fluent.PagerControlNode`, from WinUI's `PagerControl_themeresources.xaml`. |
| [`PersonPictureNode`](#personpicturenode) | A circular user avatar showing a profile picture, fallback initials, or a person silhouette glyph, with an optional `Fluent.InfoBadgeNode` overlaid at the bottom-end corner. Made by `FluentUI.PersonPicture` and its tracked overload. |
| [`PersonPictureStyles`](#personpicturestyles) | The looks and metrics of `FluentUI.PersonPicture`, following Fluent 2 / WinUI's `PersonPicture_themeresources.xaml`. |
| [`PipsPagerButtonVisibility`](#pipspagerbuttonvisibility) | When the previous and next navigation buttons of a `Fluent.PipsPagerNode` are shown. |
| [`PipsPagerNode`](#pipspagernode) | A compact page-indicator strip displaying a sliding window of selectable pips with shrinking edge overflow pips and optional previous/next navigation buttons: WinUI's `PipsPager`. Made by `FluentUI.PipsPager` and its overloads. |
| [`PipsPagerStyles`](#pipspagerstyles) | The looks, colours, and metrics of `FluentUI.PipsPager`, following Fluent 2 / WinUI's `PipsPager_themeresources.xaml`. |
| [`ProgressBarNode`](#progressbarnode) | A progress bar; see `FluentUI.ProgressBar`. Draws itself from theme tokens. |
| [`ProgressRingNode`](#progressringnode) | A progress ring; see `FluentUI.ProgressRing`. |
| [`ProgressStatus`](#progressstatus) | What a progress bar reports besides its value. |
| [`ProgressTokens`](#progresstokens) | The colour tokens of the progress bar and the progress ring, from WinUI's `ProgressBar_themeresources.xaml` and `ProgressRing_themeresources.xaml`. Defined on first use: a progress bar alone defines these few, nothing else. |
| [`RadioButtonStyles`](#radiobuttonstyles) | The looks of `FluentUI.RadioButton`, from WinUI's `RadioButton_themeresources.xaml`: the row, the circle unselected and selected, and the dot. The dot's sizes (12 px at rest, 14 under the pointer, 10 pressed; the pressed dot of an unselected button from 4 to 10) are drawn as paint-time scales of a 12 px dot, so they animate without layout. |
| [`RadioButtonTokens`](#radiobuttontokens) | The radio button's colour tokens (`RadioButtonOuterEllipse*`, `RadioButtonCheckGlyphFill*`, `RadioButtonForeground*`). |
| [`SegmentedItem`](#segmenteditem) | One segment of `FluentUI.Segmented`: its label, optional icon and enabled condition. |
| [`SegmentedNode`](#segmentednode) | A Fluent 2 segmented control made by `FluentUI.Segmented`: a pill track of mutually exclusive segments with single-tab-stop roving focus and arrow-key navigation. |
| [`SegmentedStyles`](#segmentedstyles) | The Fluent 2 looks of `FluentUI.Segmented`. |
| [`SelectorBarItem`](#selectorbaritem) | One item in a `Fluent.SelectorBarNode`: its label, optional icon, and enabled condition. |
| [`SelectorBarNode`](#selectorbarnode) | A Fluent 2 selector bar made by `FluentUI.SelectorBar`: a horizontal row of selectable items with an animated bottom selection indicator and single-tab-stop roving keyboard focus (WinUI's `SelectorBar`). |
| [`SelectorBarStyles`](#selectorbarstyles) | The Fluent 2 looks and geometry of `Fluent.SelectorBarNode`, from WinUI's `SelectorBar_themeresources.xaml` and `SelectorBarItem_themeresources.xaml`. |
| [`SemanticZoomNode`](#semanticzoomnode) | A Fluent 2 semantic zoom control made by `FluentUI.SemanticZoom`: switches between a zoomed-in collection view and a zoomed-out group index view via two-finger touch pinch, `Control`/`Command` + scroll wheel, keyboard shortcuts, group header or tile invocation, and an optional toggle button. |
| [`SemanticZoomStyles`](#semanticzoomstyles) | The Fluent 2 looks, glyphs, tokens, and geometry of `Fluent.SemanticZoomNode`. |
| [`SemanticZoomViewChangedEventArgs`](#semanticzoomviewchangedeventargs) | Provides data for view transition events on a `Fluent.SemanticZoomNode`. |
| [`SeparatorNode`](#separatornode) | A separator; see `FluentUI.Separator`. |
| [`SettingsCardNode`](#settingscardnode) | A Fluent 2 settings row card with an optional leading icon, header, wrapping description, trailing control slot and optional click action with an action icon: WinUI Community Toolkit's `SettingsCard`. Made by `FluentUI.SettingsCard`. |
| [`SettingsCardStyles`](#settingscardstyles) | The Fluent 2 looks of `FluentUI.SettingsCard` and `FluentUI.SettingsExpander`, matching WinUI Community Toolkit's `SettingsCard` and `SettingsExpander`. |
| [`SettingsExpanderNode`](#settingsexpandernode) | A Fluent 2 expandable settings card with a `Fluent.SettingsCardNode`-style header and a collapsible stack of item rows separated by 1 px dividers: WinUI Community Toolkit's `SettingsExpander`. Made by `FluentUI.SettingsExpander`. |
| [`SliderNode`](#slidernode) | The slider node made by `FluentUI.Slider`: lays out its track, value fill, tick marks and thumb from the value, and handles the pointer. The parts are ordinary nodes styled with `Fluent.SliderStyles`. |
| [`SliderStyles`](#sliderstyles) | The looks of `FluentUI.Slider`, from WinUI's `Slider_themeresources.xaml`. The track, the value fill and the thumb's dot take their colours from the slider's state (WinUI swaps them at once, without transitions); the dot's size follows the thumb's own state, as WinUI's `Thumb` does: 0.86, 1.167 under the pointer and 0.71 while pressed, of 12 px. |
| [`SliderTokens`](#slidertokens) | The slider's colour tokens. In high contrast each takes the system colour of the `SystemControl*Brush` that WinUI's high-contrast dictionary names, resolved through `generic.xaml` (for example `SystemControlForegroundAccentBrush`, the thumb at rest, is ButtonText). |
| [`SplitButtonNode`](#splitbuttonnode) | A button split into a primary action (or toggle) half and a secondary drop-down half, separated by a 1 px divider: WinUI's `SplitButton` and `ToggleSplitButton`. Made by `FluentUI.SplitButton` and `FluentUI.ToggleSplitButton`. |
| [`SplitButtonStyles`](#splitbuttonstyles) | The looks of `FluentUI.SplitButton`, `FluentUI.ToggleSplitButton` and `FluentUI.DropDownButton`, from WinUI's `SplitButton_themeresources.xaml` and `ToggleSplitButton_themeresources.xaml`. |
| [`SplitViewDisplayMode`](#splitviewdisplaymode) | How a `Fluent.SplitViewNode` shows its pane alongside or over its content. |
| [`SplitViewNode`](#splitviewnode) | A Fluent 2 split view made by `FluentUI.SplitView`: a collapsible pane beside or over main content with inline, overlay, and compact modes (WinUI's `SplitView`). |
| [`SplitViewPanePlacement`](#splitviewpaneplacement) | Which edge of a `Fluent.SplitViewNode` the pane sits against, in flow-relative terms. |
| [`SplitViewStyles`](#splitviewstyles) | The Fluent 2 looks and default geometry of `Fluent.SplitViewNode`, matching WinUI's `SplitView_themeresources.xaml` and `Fluent.NavigationViewStyles`. |
| [`TabTearOutEventArgs<T>`](#tabtearouteventargst) | Provides data when a tab is dragged outside a `Fluent.KeyedTabViewNode` strip to tear out into a window. |
| [`TabViewItem`](#tabviewitem) | One tab of `FluentUI.TabView`: its header, how to create its content, and whether it can be closed. |
| [`TabViewNode`](#tabviewnode) | The tabs made by `FluentUI.TabView`: the strip and the selected tab's content. |
| [`TabViewStyles`](#tabviewstyles) | The looks of `FluentUI.TabView` and of the keyed tabs (`FluentUI.TabView`), from WinUI's `TabView_themeresources.xaml`. |
| [`TagAppearance`](#tagappearance) | The visual appearance of a `FluentUI.Tag` or `FluentUI.ToggleTag`. |
| [`TagStyles`](#tagstyles) | The Fluent 2 looks of `FluentUI.Tag`, `FluentUI.ToggleTag` and a tag's dismiss button. |
| [`TeachingTipNode`](#teachingtipnode) | A non-modal contextual callout or instructional tip: WinUI's `TeachingTip`, shown in an overlay popup either pointing at a `TeachingTipNode.Target` with an optional directional tail or anchored at the bottom centre of the host window. Made by `FluentUI.TeachingTip` or `FluentModifiers.TeachingTip`. |
| [`TeachingTipPlacement`](#teachingtipplacement) | Where a targeted `Fluent.TeachingTipNode` opens relative to its target. |
| [`TeachingTipStyles`](#teachingtipstyles) | The looks, dimensions and tokens of `FluentUI.TeachingTip`, matching WinUI 3's `TeachingTip`. |
| [`TeachingTipTailVisibility`](#teachingtiptailvisibility) | Whether a targeted `Fluent.TeachingTipNode` displays a directional tail pointing towards its target. |
| [`TextFieldStyles`](#textfieldstyles) | The Fluent text box style, from WinUI's `TextBox_themeresources.xaml` and `Common_themeresources_any.xaml`. |
| [`TickPlacement`](#tickplacement) | Where a slider draws its tick marks. |
| [`TimePickerNode`](#timepickernode) | A segmented Hour \| Minute (\| AM/PM) time button with a clock glyph that opens a scrollable column flyout with Accept and Dismiss actions: WinUI's `TimePicker`. Made by `FluentUI.TimePicker` or `FluentUI.TimePicker`. |
| [`TimePickerStyles`](#timepickerstyles) | The Fluent 2 looks and geometry of `Fluent.TimePickerNode`. |
| [`TitleBarNode`](#titlebarnode) | A custom window title bar: WinUI's `TitleBar`. Made by `FluentUI.TitleBar`. |
| [`TitleBarStyles`](#titlebarstyles) | The looks of custom window title bars, from WinUI's `TitleBar_themeresources.xaml`. |
| [`Toast`](#toast) | Transient messages over a window that go away by themselves: `Toast.Show("Saved")`. |
| [`ToastStyles`](#toaststyles) | The looks of toasts. Fluent UI's toast is drawn with its web tokens; WinUI has none for a toast, so each is the WinUI token of the same role (the mapping is Fuju's own; `FluentTokens.md`, "Toast"). |
| [`ToggleButtonStyles`](#togglebuttonstyles) | The looks of `FluentUI.ToggleButton`, after WinUI's `ToggleButton_themeresources.xaml`: unchecked (and indeterminate) as the standard button, checked as the accent button with its fill under the border (`OuterBorderEdge`). Only the background fades, over 83 ms. Paint properties only: the padding, radius and border width are set on the node. |
| [`ToggleSwitchStyles`](#toggleswitchstyles) | The looks of `FluentUI.ToggleSwitch`, from WinUI's `ToggleSwitch_themeresources.xaml`: the track off and on and the knob off and on, each with its pointer-over, pressed and disabled layers. The off track's colours fade over 83 ms, as WinUI's colour animations do; the on track and the knobs switch at once. |
| [`ToggleSwitchTokens`](#toggleswitchtokens) | The toggle switch's colour tokens. |
| [`ToolTipStyles`](#tooltipstyles) | The looks of tooltips, from WinUI's `ToolTip_themeresources.xaml`. |

## AnnotatedScrollBarDetailEventArgs

`sealed class AnnotatedScrollBarDetailEventArgs`

Provides the scroll offset and customizable text for the floating detail callout shown while scrubbing an `Fluent.AnnotatedScrollBarNode`.

**Constructors**

None that is public or protected.

**Properties**

- `float ScrollOffset { get; }`: The vertical scroll offset currently scrubbed to, in logical pixels.
- `string? Text { get; set; }`: The text shown inside the floating detail callout beside the thumb, initialized to the active section label. Set to `null` or empty to suppress the callout for this offset.


## AnnotatedScrollBarLabel

`sealed class AnnotatedScrollBarLabel`

One section label displayed along an `Fluent.AnnotatedScrollBarNode`.

**Constructors**

- `AnnotatedScrollBarLabel(string content, float scrollOffset)`: Creates a section label mapped to a vertical scroll offset.

**Properties**

- `float ScrollOffset { get; }`: The vertical scroll offset associated with this label, in logical pixels.
- `string Content { get; }`: The label text shown along the bar.


## AnnotatedScrollBarNode

`sealed class AnnotatedScrollBarNode : Layout, ISemanticBehaviour`

A Fluent 2 vertical annotated scroll bar made by `FluentUI.AnnotatedScrollBar`: interactive section labels beside a scrubbable vertical track with a floating detail callout.

**Constructors**

None that is public or protected.

**Properties**

- `AnnotatedScrollBarLabel? ActiveLabel { get; }`: The active label corresponding to the current scroll offset, or `null` when no labels exist.
- `IReadOnlyList<AnnotatedScrollBarLabel> VisibleLabels { get; }`: The subset of labels currently visible after collision culling, ordered by scroll offset.
- `Node Thumb { get; }`: The draggable thumb node.
- `Node Track { get; }`: The vertical track rail node.
- `bool IsDetailVisible { get; }`: Whether the floating detail callout is currently open.
- `float LabelAreaWidth { get; set; }`: The width reserved for the section label rail, in logical pixels.
- `string? DetailText { get; }`: The current detail callout text, if any.

**Events**

- `event Action<AnnotatedScrollBarDetailEventArgs>? DetailLabelRequested`: Raised when computing the floating detail callout text for a scrubbed scroll offset.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)


## AnnotatedScrollBarStyles

`static class AnnotatedScrollBarStyles`

The Fluent 2 looks, tokens, and geometry of `Fluent.AnnotatedScrollBarNode`.

**Fields**

- `const float DetailTooltipGap = 8f`: Horizontal gap between the bar and the floating detail callout popup, in logical pixels.
- `const float LabelAreaWidth = 48f`: The default width reserved for section labels beside the track rail, in logical pixels.
- `const float LabelHeight = 20f`: The height allocated to each placed section label, in logical pixels.
- `const float MinThumbLength = 30f`: The minimum length of the scroll thumb, in logical pixels (matching WinUI's `ScrollBar`).
- `const float ThumbActiveWidth = 6f`: The active thumb width while dragging, in logical pixels.
- `const float ThumbRestWidth = 4f`: The resting thumb width inside the track rail, in logical pixels.
- `const float TrackPadding = 4f`: Vertical padding at the top and bottom ends of the track rail, in logical pixels.
- `const float TrackWidth = 12f`: The width of the vertical scroll track rail, in logical pixels (matching `ScrollBarSize`).
- `static readonly ColorToken ActiveLabelBackground`: Active section label background: `SubtleFillColorSecondary`, Highlight in high contrast.
- `static readonly ColorToken ActiveLabelForeground`: Active section label foreground: `AccentTextFillColorPrimary`, HighlightText in high contrast.
- `static readonly ColorToken DetailBorder`: Floating detail callout border stroke: `SurfaceStrokeColorFlyout`, WindowText in high contrast.
- `static readonly ColorToken DetailForeground`: Floating detail callout text foreground: `TextFillColorPrimary`, WindowText in high contrast.
- `static readonly ColorToken DetailSurface`: Floating detail callout surface fill: `ControlSolidFillColorDefault`, Window in high contrast.
- `static readonly ColorToken ThumbActiveFill`: Active thumb fill while scrubbing: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly ColorToken ThumbFill`: Resting thumb fill: `ControlStrongFillColorDefault`, ButtonText in high contrast.
- `static readonly ColorToken TrackFill`: Track rail background fill: `SubtleFillColorSecondary`, Window in high contrast.
- `static readonly StateTokens LabelBackground`: Section label backgrounds across rest, hover, pressed, and disabled states.
- `static readonly StateTokens LabelForeground`: Section label foregrounds across rest, hover, pressed, and disabled states.

**Properties**

- `static Style ActiveLabel { get; }`: Active section label style.
- `static Style DetailCallout { get; }`: Floating detail callout tooltip style.
- `static Style Label { get; }`: Inactive section label button style.
- `static Style Root { get; }`: Root container style with focus visual.
- `static Style Thumb { get; }`: Resting thumb pill style.
- `static Style ThumbActive { get; }`: Active thumb pill style while dragging.
- `static Style Track { get; }`: Vertical track rail style.


## AppBarButtonEntry

`sealed class AppBarButtonEntry : CommandBarEntry`

A primary or secondary command button in a `Fluent.CommandBarNode`: WinUI's `AppBarButton`.

**Constructors**

- `AppBarButtonEntry(string label, Action onClick, VectorPath? icon = null, Func<bool>? isEnabled = null)`: Creates a command bar button entry.

**Properties**

- `Action OnClick { get; }`: Called when the button is clicked or invoked.
- `Func<bool>? IsEnabled { get; }`: Whether the button is enabled; tracked. `null` for always enabled.
- `VectorPath? Icon { get; }`: The 16 px icon, if any.
- `string Label { get; }`: The button's label.


## AppBarSeparatorEntry

`sealed class AppBarSeparatorEntry : CommandBarEntry`

A vertical separator between groups of commands in a `Fluent.CommandBarNode`: WinUI's `AppBarSeparator`.

**Constructors**

- `AppBarSeparatorEntry()`: Creates a command bar separator entry.


## AppBarToggleButtonEntry

`sealed class AppBarToggleButtonEntry : CommandBarEntry`

A checkable toggle button in a `Fluent.CommandBarNode`: WinUI's `AppBarToggleButton`.

**Constructors**

- `AppBarToggleButtonEntry(string label, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon = null, Func<bool>? isEnabled = null)`: Creates a command bar toggle button entry.

**Properties**

- `Action<bool> SetChecked { get; }`: Writes the new checked state when toggled.
- `Func<bool> IsChecked { get; }`: Reads whether the button is checked; tracked.
- `Func<bool>? IsEnabled { get; }`: Whether the button is enabled; tracked. `null` for always enabled.
- `VectorPath? Icon { get; }`: The 16 px icon, if any.
- `string Label { get; }`: The button's label.


## AutoSuggestBoxNode<T>

`sealed class AutoSuggestBoxNode<T> : Layout, ISemanticBehaviour`

A text box with live suggestions and query submission: WinUI's `AutoSuggestBox`. Made by `FluentUI.AutoSuggestBox` or `FluentUI.AutoSuggestBox`.

**Constructors**

None that is public or protected.

**Properties**

- `PopupNode Popup { get; }`: The suggestion list popup.
- `ReadOnlySpan<Node> ItemRows { get; }`: The suggestion rows currently materialized in the open popup, for tests.
- `TextEditorNode Field { get; }`: The underlying single-line text field.
- `bool IsSuggestionListOpen { get; }`: Whether the suggestion list popup is open; tracked.
- `int HighlightedIndex { get; }`: The index of the keyboard-highlighted suggestion, or -1 for none; tracked.
- `string? PlaceholderText { get; }`: The placeholder shown while the field is empty, if any.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `void Close()`: Closes the suggestion list and clears the active highlight.
- `void Open()`: Opens the suggestion list if enabled and suggestions are available.


## AutoSuggestBoxStyles

`static class AutoSuggestBoxStyles`

The looks and geometry of an `Fluent.AutoSuggestBoxNode` drop-down, sharing Fluent's flyout and combo-box styles.

**Fields**

- `const float ItemHeight = 32f`: The height of each suggestion row, in logical pixels.
- `const float ItemStride = 36f`: The distance from one suggestion row's top to the next, in logical pixels.
- `const float ListMargin = 4f`: The top and bottom margin inside the suggestion list, in logical pixels.
- `const float MaxDropDownHeight = 360f`: The tallest the suggestion list grows, in logical pixels, before it scrolls.

**Properties**

- `static Style Item { get; }`: A suggestion row's base style (`ComboBoxStyles.Item`).
- `static Style Presenter { get; }`: The drop-down presenter style (`FlyoutStyles.Presenter`).
- `static Style SelectedItem { get; }`: A highlighted suggestion row's fills (`ComboBoxStyles.SelectedItem`).
- `static Style SelectionPill { get; }`: The highlighted suggestion row's accent pill (`ComboBoxStyles.SelectionPill`).
- `static Style UnselectedItem { get; }`: An unhighlighted suggestion row's fills (`ComboBoxStyles.UnselectedItem`).


## BreadcrumbBarNode<T>

`sealed class BreadcrumbBarNode<T> : Layout`

A breadcrumb navigation bar that packs items from the end towards the start and collapses overflowing leading items into an ellipsis drop-down menu: WinUI's `BreadcrumbBar`. Made by `FluentUI.BreadcrumbBar`.

**Constructors**

None that is public or protected.

**Properties**

- `Node EllipsisButton { get; }`: The overflow ellipsis button, shown when leading items collapse.
- `int CollapsedCount { get; }`: How many leading items are currently collapsed into the ellipsis menu; tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## BreadcrumbBarStyles

`static class BreadcrumbBarStyles`

The looks of `FluentUI.BreadcrumbBar`, from WinUI's `BreadcrumbBar_themeresources.xaml`.

**Fields**

- `const float EllipsisIconSize = 16f`: The ellipsis overflow glyph's size, in logical pixels.
- `const float FontSize = 14f`: The item label font size, in logical pixels.
- `const float SeparatorSize = 12f`: The chevron separator glyph's size, in logical pixels.
- `const int CurrentItemFontWeight = 600`: The semibold font weight of the current (last) breadcrumb item.
- `static readonly ColorToken CurrentItemForeground`: The current (last) item's text colour: `TextFillColorPrimary`, WindowText in high contrast.
- `static readonly ColorToken DisabledForeground`: The disabled colour for the current item and separators: `TextFillColorDisabled`, GrayText in high contrast.
- `static readonly ColorToken SeparatorForeground`: The chevron separator's colour: `TextFillColorSecondary`, WindowText in high contrast.
- `static readonly StateTokens ItemBackground`: Item and ellipsis backgrounds: subtle transparent, secondary on hover, tertiary pressed.
- `static readonly StateTokens ItemForeground`: Ancestor item and ellipsis foregrounds: secondary at rest, primary on hover/press, disabled when disabled.

**Properties**

- `static Insets ItemPadding { get; }`: The padding of each breadcrumb item and of the ellipsis button: 6 horizontal, 4 vertical.
- `static Insets SeparatorPadding { get; }`: The symmetric horizontal padding around each chevron separator.
- `static Style CurrentItem { get; }`: The current (last) breadcrumb label: primary foreground and 6 x 4 padding, non-interactive.
- `static Style EllipsisButton { get; }`: The ellipsis overflow button: shares the ancestor button look.
- `static Style Item { get; }`: An ancestor breadcrumb button: subtle hover/pressed fills, 6 x 4 padding, control corner radius and focus visual.
- `static Style Separator { get; }`: A chevron separator: secondary foreground and symmetric horizontal padding.


## ButtonStyles

`static class ButtonStyles`

The Fluent button styles, as WinUI defines them in `Button_themeresources.xaml`: standard, accent and subtle, each with its rest, pointer-over, pressed and disabled looks, the 83 ms background transition and the keyboard focus visual. Apply one with `.Style(ButtonStyles.Accent)` to any node; `FluentUI.Button`, `FluentUI.AccentButton` and `FluentUI.SubtleButton` do.

**Properties**

- `static Insets IconPadding { get; }`: The padding of a button with only an icon (`FluentUI.IconButton`): 8 around a 16 px icon, a 32 px square with the border, Fluent 2's medium icon-only button, about as tall as a button with a label beside it.
- `static Insets Padding { get; }`: WinUI's `ButtonPadding` (11, 5, 11, 6) plus the 1 px border, which takes layout space in WinUI and none here, around content at the font's own line height.
- `static Style Accent { get; }`: The accent button: `AccentButtonStyle`, filled with the accent colour.
- `static Style Standard { get; }`: The standard button: `DefaultButtonStyle`.
- `static Style Subtle { get; }`: The subtle button: `SubtleButtonStyle`, transparent until the pointer is over it.


## CalendarDatePickerNode

`sealed class CalendarDatePickerNode : Layout, ISemanticBehaviour`

A button that shows a formatted date (or placeholder) and opens a `Fluent.CalendarViewNode` inside a light-dismissed popup: WinUI's `CalendarDatePicker`. Made by `FluentUI.CalendarDatePicker` or `FluentUI.CalendarDatePicker`.

**Constructors**

None that is public or protected.

**Properties**

- `DateOnly? Date { get; }`: The currently selected date, or `null` for none; tracked.
- `DateOnly? MaxDate { get; }`: The latest selectable date, or `null` for none.
- `DateOnly? MinDate { get; }`: The earliest selectable date, or `null` for none.
- `PopupNode Popup { get; }`: The calendar drop-down popup.
- `bool IsOpen { get; }`: Whether the calendar popup is open; tracked.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `string DateFormat { get; }`: The explicit date format or the region's short date pattern.
- `string PlaceholderText { get; }`: The placeholder shown when no date is selected: the application's, or `ControlStrings.PickADate`; tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override bool PerformSemanticAction(in SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `void Close()`: Closes the calendar popup.
- `void Open()`: Opens the calendar popup.


## CalendarDatePickerStyles

`static class CalendarDatePickerStyles`

The Fluent 2 looks and geometry of `Fluent.CalendarDatePickerNode`.

**Fields**

- `const float IconSize = 16f`: The side length of the trailing calendar icon, in logical pixels.
- `const float MinHeight = 32f`: The minimum height of the calendar date picker button, in logical pixels.
- `const float MinWidth = 160f`: The default minimum width of the calendar date picker button, in logical pixels.

**Properties**

- `static Style IconStyle { get; }`: The trailing calendar or clock icon style: secondary at rest/hover, tertiary pressed, disabled when disabled.


## CalendarDisplayMode

`enum CalendarDisplayMode : byte`

Which level of granularity a `Fluent.CalendarViewNode` is currently displaying.

**Fields**

- `Decade = 2`: Shows 12 years spanning a decade in a 4-column by 3-row grid.
- `Month = 0`: Shows the days of a single month in a 7-column by 6-row grid.
- `Year = 1`: Shows the 12 months of a single year in a 4-column by 3-row grid.


## CalendarViewNode

`sealed class CalendarViewNode : Layout`

A calendar view with Month, Year and Decade views, keyboard navigation, date range bounds and today/selection highlights: WinUI's `CalendarView`. Made by `FluentUI.CalendarView` or `FluentUI.CalendarView`.

**Constructors**

None that is public or protected.

**Properties**

- `CalendarDisplayMode DisplayMode { get; set; }`: The current view level (`CalendarDisplayMode.Month`, `CalendarDisplayMode.Year` or `CalendarDisplayMode.Decade`); tracked.
- `DateOnly DisplayDate { get; set; }`: The date whose month, year or decade is currently displayed; tracked.
- `DateOnly? MaxDate { get; }`: The latest selectable date, or `null` for no upper bound.
- `DateOnly? MinDate { get; }`: The earliest selectable date, or `null` for no lower bound.
- `DateOnly? SelectedDate { get; }`: The currently selected date, or `null` when none is selected; tracked.
- `Node HeaderButton { get; }`: The clickable title button in the header bar.
- `Node NextButton { get; }`: The button that navigates to the next month, year or decade.
- `Node PreviousButton { get; }`: The button that navigates to the previous month, year or decade.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## CalendarViewStyles

`static class CalendarViewStyles`

The Fluent 2 looks and geometry of `Fluent.CalendarViewNode`, from WinUI's `CalendarView_themeresources.xaml`.

**Fields**

- `const float DayCellCornerRadius = 20f`: The corner radius of a circular day cell button, in logical pixels.
- `const float DayCellSize = 40f`: The side length of each day cell button in month view, in logical pixels.
- `const float DayOfWeekHeight = 32f`: The height of the day-of-week column header row, in logical pixels.
- `const float DefaultWidth = 294f`: The default width of a calendar view card, in logical pixels.
- `const float GridCellCornerRadius = 32f`: The corner radius of a circular month or year cell button, in logical pixels.
- `const float GridCellSize = 64f`: The side length of each month or year cell button in year and decade views, in logical pixels.
- `const float HeaderHeight = 40f`: The height of the header bar containing the title and navigation buttons, in logical pixels.
- `const float NavButtonSize = 32f`: The side length of the Previous and Next navigation buttons, in logical pixels.
- `const float NavGlyphSize = 12f`: The side length of the navigation caret glyphs, in logical pixels.
- `const float YearDecadeRowGap = 4f`: The vertical spacing between rows in the 4-by-3 year and decade grids, in logical pixels.
- `const float YearDecadeRowHeight = 88f`: The height of each row in the 4-by-3 year and decade grids, in logical pixels.
- `static readonly ColorToken DayOfWeekForeground`: The day-of-week column header text colour: `TextFillColorPrimary`, WindowText in high contrast.
- `static readonly ColorToken DividerColor`: The 1 px horizontal divider below the header: `DividerStrokeColorDefault`, WindowText in high contrast.
- `static readonly ColorToken SurfaceBackground`: The card background of a standalone calendar view: `CardBackgroundFillColorDefault`, Window in high contrast.
- `static readonly ColorToken SurfaceBorder`: The card border of a standalone calendar view: `ControlStrokeColorDefault`, WindowText in high contrast.
- `static readonly ColorToken TodayBorder`: The border colour of the today ring indicator: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly ColorToken TodayForeground`: The text colour for today when unselected: `AccentTextFillColorPrimary`, WindowText in high contrast.
- `static readonly ColorToken TransparentBorder`: A transparent border token used to keep border thickness uniform across cell states.
- `static readonly StateTokens CellBackground`: Unselected cell and navigation button backgrounds across interaction states.
- `static readonly StateTokens CellForeground`: In-scope cell and header button text colours across interaction states.
- `static readonly StateTokens OutOfScopeForeground`: Out-of-month and out-of-decade cell text colours across interaction states.
- `static readonly StateTokens SelectedBackground`: Selected cell backgrounds across interaction states: `AccentFillColorDefault` family.
- `static readonly StateTokens SelectedForeground`: Selected cell text colours across interaction states: `TextOnAccentFillColorPrimary` family.

**Properties**

- `static Style CurrentPeriodCell { get; }`: An unselected current-month or current-year cell style with a 1 px `CalendarViewStyles.TodayBorder` ring.
- `static Style DayCell { get; }`: An unselected in-month day cell style.
- `static Style GridCell { get; }`: An unselected in-scope month or year cell style.
- `static Style HeaderButton { get; }`: The clickable header title button style.
- `static Style NavButton { get; }`: The Previous and Next 32 by 32 navigation button style.
- `static Style OutOfDecadeCell { get; }`: An unselected out-of-decade year cell style with dimmed text.
- `static Style OutOfMonthCell { get; }`: An unselected out-of-month day cell style with dimmed text.
- `static Style SelectedCell { get; }`: A selected day cell style filled with `CalendarViewStyles.SelectedBackground`.
- `static Style SelectedGridCell { get; }`: A selected month or year cell style filled with `CalendarViewStyles.SelectedBackground`.
- `static Style Surface { get; }`: The standalone calendar card style: `CalendarViewStyles.SurfaceBackground`, 1 px border and 8 px corner radius.
- `static Style TodayCell { get; }`: An unselected today cell style with a 1 px `CalendarViewStyles.TodayBorder` ring.


## CheckBoxStyles

`static class CheckBoxStyles`

The looks of `FluentUI.CheckBox`, from WinUI's `CheckBox_themeresources.xaml`: the row's style and one style of the box per value, each with its pointer-over, pressed and disabled layers. The colours are tokens that alias Fluent's global tokens in light and dark and the user's system colours in high contrast; set them in a theme to restyle every checkbox.

**Fields**

- `const float BoxSize = 20f`: The box's side: `CheckBoxSize`.
- `const float MinHeight = 32f`: The row's minimum height: `CheckBoxHeight`.
- `const float MinWidth = 120f`: The minimum width of a checkbox with a label: `CheckBoxMinWidth`.

**Properties**

- `static Style Checked { get; }`: The box when checked.
- `static Style Indeterminate { get; }`: The box when indeterminate.
- `static Style Root { get; }`: The row: the label's colour (`CheckBoxForeground*`), the focus visual.
- `static Style Unchecked { get; }`: The box when unchecked.


## CheckBoxTokens

`static class CheckBoxTokens`

The checkbox's colour tokens (`CheckBoxCheckBackgroundFill*`, `*Stroke*`, `CheckBoxCheckGlyphForeground*`).

**Fields**

- `static readonly CheckBoxTokens.Look Checked`: The checked box.
- `static readonly CheckBoxTokens.Look Indeterminate`: The indeterminate box.
- `static readonly CheckBoxTokens.Look Unchecked`: The unchecked box.
- `static readonly ColorToken Foreground`: `CheckBoxForegroundUnchecked` (and the other values'): the label.
- `static readonly ColorToken ForegroundDisabled`: `CheckBoxForeground*Disabled`.


## CheckBoxTokens.Look

`sealed class CheckBoxTokens.Look`

The box's fill, stroke and glyph tokens for one value.

**Constructors**

- `Look(StateTokens fill, StateTokens stroke, StateTokens glyph)`: The box's fill, stroke and glyph tokens for one value.

**Properties**

- `StateTokens Fill { get; }`: The box's fill.
- `StateTokens Glyph { get; }`: The check mark or dash.
- `StateTokens Stroke { get; }`: The box's border.


## ColorPickerNode

`sealed class ColorPickerNode : Layout`

A colour picker: WinUI's `ColorPicker`, combining a 2D saturation/value spectrum, hue slider, optional alpha slider, preview swatch, hex text field and RGBA numeric channel inputs. Made by `FluentUI.ColorPicker` or `FluentUI.ColorPicker`.

**Constructors**

None that is public or protected.

**Properties**

- `CanvasNode HueSlider { get; }`: The horizontal hue slider canvas.
- `CanvasNode PreviewSwatch { get; }`: The colour preview swatch canvas beside the spectrum.
- `CanvasNode Spectrum { get; }`: The 2D saturation/value spectrum canvas.
- `CanvasNode? AlphaSlider { get; }`: The horizontal alpha slider canvas, or `null` when `ColorPickerNode.IsAlphaEnabled` is `false`.
- `Color CurrentColor { get; }`: The currently selected colour; reading it is tracked.
- `NumberBoxNode? AlphaBox { get; }`: The alpha channel input, or `null` when `ColorPickerNode.IsChannelInputsVisible` or `ColorPickerNode.IsAlphaEnabled` is `false`.
- `NumberBoxNode? BlueBox { get; }`: The blue channel input, or `null` when `ColorPickerNode.IsChannelInputsVisible` is `false`.
- `NumberBoxNode? GreenBox { get; }`: The green channel input, or `null` when `ColorPickerNode.IsChannelInputsVisible` is `false`.
- `NumberBoxNode? RedBox { get; }`: The red channel input, or `null` when `ColorPickerNode.IsChannelInputsVisible` is `false`.
- `TextEditorNode? HexField { get; }`: The hexadecimal text field, or `null` when `ColorPickerNode.IsHexInputVisible` is `false`.
- `bool IsAlphaEnabled { get; }`: Whether alpha editing (slider, alpha channel box and 8-digit hex) is enabled.
- `bool IsChannelInputsVisible { get; }`: Whether the RGBA numeric channel inputs are shown.
- `bool IsHexInputVisible { get; }`: Whether the hexadecimal text field is shown.
- `byte Alpha { get; }`: The current alpha channel, from 0 to 255; reading it is tracked.
- `double Hue { get; }`: The current hue, in degrees from 0 to 360; reading it is tracked.
- `double Saturation { get; }`: The current saturation, from 0 to 1; reading it is tracked.
- `double Value { get; }`: The current value (brightness), from 0 to 1; reading it is tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)


## ColorPickerStyles

`static class ColorPickerStyles`

The looks, dimensions and tokens of `FluentUI.ColorPicker`, matching WinUI 3's `ColorPicker`.

**Fields**

- `const float ChannelLabelSpacing = 4f`: The vertical gap between a channel label and its input field, in logical pixels.
- `const float InputSpacing = 8f`: The spacing between inputs in a row, in logical pixels.
- `const float PreviewWidth = 44f`: The width of the colour preview swatch beside the spectrum, in logical pixels.
- `const float ReticleRadius = 6f`: The radius of the spectrum's selection reticle, in logical pixels.
- `const float SectionSpacing = 12f`: The spacing between major sections of the picker, in logical pixels.
- `const float SliderHeight = 14f`: The height of the hue and alpha colour bars, in logical pixels.
- `const float SliderHitHeight = 20f`: The interactive height of each colour slider row (including its thumb), in logical pixels.
- `const float SpectrumHeight = 200f`: The height of the 2D saturation/value spectrum, in logical pixels.
- `const float SpectrumMinWidth = 200f`: The minimum width of the 2D saturation/value spectrum, in logical pixels.
- `const float ThumbRadius = 8f`: The radius of each slider's circular thumb, in logical pixels.
- `static readonly ColorToken CardStrokeColorDefault`: Border around the spectrum, sliders and preview swatch: `CardStrokeColorDefault`, WindowText in high contrast.
- `static readonly ColorToken CheckerDark`: Dark square of the transparency checkerboard, ButtonFace in high contrast.
- `static readonly ColorToken CheckerLight`: Light square of the transparency checkerboard, Window in high contrast.
- `static readonly ColorToken LabelForeground`: Foreground of the Hex and R/G/B/A labels: `TextFillColorSecondary`, WindowText in high contrast.
- `static readonly ColorToken ThumbBorder`: Border of the hue and alpha slider thumbs: `ControlStrongStrokeColorDefault`, ButtonText in high contrast.
- `static readonly ColorToken ThumbFill`: Fill of the hue and alpha slider thumbs: `ControlSolidFillColorDefault`, ButtonFace in high contrast.


## ComboBoxNode<T, TKey>

`sealed class ComboBoxNode<T, TKey> : Layout, ISemanticBehaviour where TKey : notnull`

The drop-down selection made by `FluentUI.ComboBox`: the box, its drop-down, keyboard and type-ahead.

**Constructors**

None that is public or protected.

**Properties**

- `PopupNode Popup { get; }`: The drop-down's popup.
- `ReadOnlySpan<Node> ItemRows { get; }`: The drop-down's item rows while it is open, for tests.
- `T? Selected { get; }`: The selected item, if any; tracked.
- `bool IsDropDownOpen { get; }`: Whether the drop-down is open; tracked.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `string? PlaceholderText { get; }`: The placeholder shown while nothing is selected.
- `string? SelectedText { get; }`: The selected item's text, or `null`: the value accessibility reports; tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override bool PerformSemanticAction(in SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `void Close()`: Closes the drop-down.
- `void Open()`: Opens the drop-down.


## ComboBoxStyles

`static class ComboBoxStyles`

The looks of the drop-down selection, from WinUI's `ComboBox_themeresources.xaml`.

**Fields**

- `const float ItemStride = 36f`: The distance from one item's top to the next: 32 px items with a 2 px margin above and below.
- `const float ListMargin = 4f`: The items' top and bottom margin inside the list (`ComboBoxItemsMargin` 0, 4).
- `const float MaxDropDownHeight = 504f`: The tallest the drop-down grows (`MaxDropDownHeight`), before it scrolls.
- `static readonly ColorToken Chevron`: The chevron: `TextFillColorSecondary`, ButtonText in high contrast.
- `static readonly ColorToken Pill`: The selected item's pill: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly ColorToken Placeholder`: The placeholder: `TextFillColorSecondary`, WindowText in high contrast.
- `static readonly StateTokens ItemBackground`: Item backgrounds: transparent, the subtle fills under the pointer and pressed; Highlight in high contrast.
- `static readonly StateTokens ItemForeground`: Item text: primary, secondary pressed, disabled; ButtonText, HighlightText, HighlightText, GrayText in high contrast.
- `static readonly StateTokens SelectedBackground`: A selected item's backgrounds: secondary at rest, tertiary under the pointer, secondary pressed.

**Properties**

- `static Style Item { get; }`: A drop-down item: radius 3, padding 11, 5, 11, 7, its text colours per state, the focus visual.
- `static Style SelectedItem { get; }`: The selected item's fills.
- `static Style SelectionPill { get; }`: The selected item's 3 x 16 pill at its start, radius 1.5.
- `static Style UnselectedItem { get; }`: An unselected item's fills.


## CommandBarEntry

`abstract class CommandBarEntry`

An entry in a `Fluent.CommandBarNode`: a command button, a toggle button or a separator. Made by `FluentUI.AppBarButton`, `FluentUI.AppBarToggleButton` and `FluentUI.AppBarSeparator`.

**Constructors**

None that is public or protected.


## CommandBarFlyoutBehaviour

`sealed class CommandBarFlyoutBehaviour : ISemanticBehaviour`

A WinUI-style `CommandBarFlyout` attached with `FluentModifiers.CommandBarFlyout` or `FluentModifiers.CommandBarContextFlyout`: a compact row of primary icon/toggle commands above an expandable menu of secondary commands.

**Constructors**

None that is public or protected.

**Properties**

- `CommandBarFlyoutShowMode ShowMode { get; set; }`: Whether opening reveals secondary commands immediately (`CommandBarFlyoutShowMode.Standard`) or waits for More/Down (`CommandBarFlyoutShowMode.Transient`).
- `Node Target { get; }`: The node this command bar flyout is attached to.
- `PopupNode Popup { get; }`: The popup node managing this flyout.
- `ReadOnlySpan<CommandBarEntry> PrimaryCommands { get; }`: The primary commands shown in the top bar.
- `ReadOnlySpan<CommandBarEntry> SecondaryCommands { get; }`: The secondary commands shown in the expandable menu.
- `bool IsExpanded { get; }`: Whether the secondary commands menu is expanded; tracked.
- `bool IsOpen { get; }`: Whether the flyout is open; tracked.

**Methods**

- `static CommandBarFlyoutBehaviour? Of(Node node)`: Returns the `Fluent.CommandBarFlyoutBehaviour` attached to `node`, if any.
- `void Close()`: Closes the flyout.
- `void Collapse()`: Collapses the secondary commands menu back to the primary bar.
- `void Expand()`: Expands the secondary commands menu when secondary commands exist.
- `void Open()`: Opens the flyout anchored to `CommandBarFlyoutBehaviour.Target`.
- `void OpenAt(Point point)`: Opens the flyout with its anchor corner at `point` in window coordinates.


## CommandBarFlyoutShowMode

`enum CommandBarFlyoutShowMode : byte`

Whether a `Fluent.CommandBarFlyoutBehaviour` opens with its secondary command menu already expanded.

**Fields**

- `Standard = 0`: Opens with both the primary command bar and the secondary command menu visible (when secondary commands exist).
- `Transient = 1`: Opens collapsed to the primary command bar; clicking the More button or pressing Down reveals secondary commands.


## CommandBarFlyoutStyles

`static class CommandBarFlyoutStyles`

The Fluent 2 looks and geometry of `Fluent.CommandBarFlyoutBehaviour`, matching WinUI's `CommandBarFlyout_themeresources.xaml`.

**Fields**

- `const float PrimaryButtonHeight = 32f`: The height of primary command buttons, in logical pixels.
- `const float PrimaryButtonWidth = 36f`: The minimum width of compact primary icon buttons, in logical pixels.
- `const float PrimaryGap = 2f`: The gap between adjacent primary commands, in logical pixels.
- `const float PrimaryIconSize = 16f`: The icon size inside primary and secondary command items, in logical pixels.
- `const float SecondaryMinWidth = 148f`: The minimum width of the expandable secondary command menu, in logical pixels.
- `const float SeparatorHeight = 20f`: The vertical divider height between groups of primary commands, in logical pixels.
- `static readonly ColorToken Divider`: The divider stroke between primary and secondary sections: `DividerStrokeColorDefault`.
- `static readonly ColorToken RowBackground`: The primary row surface background: transparent; parent presenter paints acrylic/flyout fallback.

**Properties**

- `static Insets PrimaryPadding { get; }`: Padding around the primary command row: 4 px on every side.
- `static Insets SecondaryItemMargin { get; }`: Margin outside each secondary item backplate (4, 2, 4, 2).
- `static Insets SecondaryItemPadding { get; }`: The secondary item padding (11, 4, 11, 5), matching `Fluent.MenuStyles`.
- `static Insets SecondaryPadding { get; }`: Vertical padding around the secondary command menu items: 4 px top and bottom.


## CommandBarLabelPosition

`enum CommandBarLabelPosition : byte`

Where labels appear on primary commands inside a `Fluent.CommandBarNode`.

**Fields**

- `Bottom = 0`: Labels appear below each button's icon.
- `Collapsed = 2`: Labels are hidden on icon buttons (exposed as tooltips and accessible names); text-only buttons keep their label.
- `Right = 1`: Labels appear beside each button's icon, towards the end edge.


## CommandBarNode

`sealed class CommandBarNode : Layout`

A responsive command toolbar with an optional start-side content slot, primary commands that overflow into a "More" menu when horizontal space runs short, and optional secondary commands in that menu: WinUI's `CommandBar`. Made by `FluentUI.CommandBar`.

**Constructors**

None that is public or protected.

**Properties**

- `CommandBarLabelPosition LabelPosition { get; }`: Where labels are displayed on primary command buttons.
- `Node OverflowButton { get; }`: The overflow "More" button, shown when primary commands overflow or secondary commands are present.
- `Node? Content { get; }`: The optional leading content node at the start of the bar.
- `ReadOnlySpan<CommandBarEntry> PrimaryCommands { get; }`: The primary command entries.
- `ReadOnlySpan<CommandBarEntry> SecondaryCommands { get; }`: The secondary command entries, if any.
- `int OverflowCount { get; }`: How many primary commands (excluding separators) are currently overflowed into the "More" menu; tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## CommandBarStyles

`static class CommandBarStyles`

The Fluent 2 looks of `Fluent.CommandBarNode`, from WinUI's `CommandBar_themeresources.xaml` and `AppBarButton_themeresources.xaml`.

**Fields**

- `const float BottomButtonMinHeight = 48f`: The minimum height of buttons in `CommandBarLabelPosition.Bottom` mode, in logical pixels.
- `const float BottomIconLabelSpacing = 2f`: The vertical gap between an icon and its label in `CommandBarLabelPosition.Bottom` mode, in logical pixels.
- `const float BottomLabelMinHeight = 56f`: The bar's minimum height when labels are placed below icons, in logical pixels.
- `const float BottomLabelMinWidth = 48f`: The minimum width of buttons in `CommandBarLabelPosition.Bottom` mode, in logical pixels.
- `const float ButtonMinHeight = 32f`: The minimum height of buttons in `CommandBarLabelPosition.Right` and `CommandBarLabelPosition.Collapsed` modes, in logical pixels.
- `const float IconSize = 16f`: The icon size inside command bar buttons and the overflow button, in logical pixels.
- `const float ItemSpacing = 4f`: The horizontal gap between adjacent elements in the command strip, in logical pixels.
- `const float MinHeight = 40f`: The bar's minimum height when labels are beside icons or collapsed, in logical pixels.
- `const float OverflowButtonWidth = 40f`: The overflow button's fixed width, in logical pixels.
- `const float RightIconLabelSpacing = 8f`: The horizontal gap between an icon and its label in `CommandBarLabelPosition.Right` mode, in logical pixels.
- `const float SeparatorHeight = 24f`: The separator line's height, in logical pixels.
- `const float SeparatorWidth = 1f`: The separator line's width, in logical pixels.
- `static readonly ColorToken BarBackground`: Bar background: `SubtleFillColorTransparent`, transparent in high contrast.
- `static readonly ColorToken SeparatorFill`: The separator colour: `DividerStrokeColorDefault`, WindowText in high contrast.
- `static readonly StateTokens ButtonBackground`: Command button backgrounds: transparent at rest, subtle secondary on hover, subtle tertiary pressed, subtle disabled.
- `static readonly StateTokens ButtonForeground`: Command button foregrounds: primary at rest/hover, secondary pressed, disabled when disabled.
- `static readonly StateTokens CheckedButtonBackground`: Checked toggle button backgrounds: accent fills in light and dark, Highlight in high contrast.
- `static readonly StateTokens CheckedButtonForeground`: Checked toggle button foregrounds: inverse text on accent fills.

**Properties**

- `static Insets BarPadding { get; }`: Padding inside the command bar container: 4 on every side.
- `static Insets BottomLabelPadding { get; }`: Padding inside a button when labels are below icons: 12 horizontal, 6 vertical.
- `static Insets CollapsedPadding { get; }`: Padding inside an icon-only button when labels are collapsed: 12 horizontal, 8 vertical.
- `static Insets RightLabelPadding { get; }`: Padding inside a button when labels are to the end of icons: 10 horizontal, 6 vertical.
- `static Insets SeparatorPadding { get; }`: Horizontal padding around a vertical separator line: 4 on each side.
- `static Style Bar { get; }`: The command bar surface: subtle transparent background, control corner radius and 4 px padding.
- `static Style Button { get; }`: A primary command button or unchecked toggle button: subtle fills, 4 px corner radius, 83 ms transition and focus visual.
- `static Style CheckedButton { get; }`: A checked primary toggle button: accent fill indicator with 83 ms background transition and focus visual.
- `static Style OverflowButton { get; }`: The overflow "More" button: shares the subtle command button look.


## ContentDialog

`sealed class ContentDialog : ISemanticBehaviour`

What a dialog shows: WinUI's `ContentDialog` properties. Shown with `Dialog.Show`.

**Constructors**

- `ContentDialog()`

**Properties**

- `ContentDialogButton DefaultButton { get; init; }`: The default button. `ContentDialogButton.None` by default, as in WinUI.
- `Func<Node>? Content { get; init; }`: Creates the content below the title, each time the dialog is shown.
- `Func<bool>? IsPrimaryButtonEnabled { get; init; }`: Whether the primary button is enabled; tracked. Always, if `null`.
- `Func<bool>? IsSecondaryButtonEnabled { get; init; }`: Whether the secondary button is enabled; tracked. Always, if `null`.
- `string? CloseButtonText { get; init; }`: The close button's text; no close button if empty (`Escape` still closes the dialog).
- `string? PrimaryButtonText { get; init; }`: The primary button's text; no primary button if empty.
- `string? SecondaryButtonText { get; init; }`: The secondary button's text; no secondary button if empty.
- `string? Title { get; init; }`: The title, 20 px semibold, at most two lines; none if empty.


## ContentDialogButton

`enum ContentDialogButton : byte`

Which of a dialog's buttons is its default: shown as the accent button and pressed by `Enter`.

**Fields**

- `Close = 3`: The close button.
- `None = 0`: None: `Enter` does nothing.
- `Primary = 1`: The primary button.
- `Secondary = 2`: The secondary button.


## ContentDialogOperation

`sealed class ContentDialogOperation`

A dialog being shown, to `await` for its result: `var result = await Dialog.Show(...)`. The code after the `await` runs on the UI thread, after the event that closed the dialog.

**Constructors**

None that is public or protected.

**Properties**

- `ContentDialogResult Result { get; }`: The button that closed it; `ContentDialogResult.None` until it has.
- `bool IsCompleted { get; }`: Whether the dialog has closed.

**Methods**

- `ContentDialogOperation.Awaiter GetAwaiter()`: For `await`.


## ContentDialogOperation.Awaiter

`readonly struct ContentDialogOperation.Awaiter : ICriticalNotifyCompletion, INotifyCompletion`

What `await` uses.

**Properties**

- `bool IsCompleted { get; }`: Whether the dialog has closed.

**Methods**

- `ContentDialogResult GetResult()`: The result.
- `void OnCompleted(Action continuation)`: (Inherited documentation.)
- `void UnsafeOnCompleted(Action continuation)`: (Inherited documentation.)


## ContentDialogResult

`readonly struct ContentDialogResult : IEquatable<ContentDialogResult>`

Which button closed a dialog: `ContentDialogResult.None`, `ContentDialogResult.Primary` or `ContentDialogResult.Secondary`.

**Properties**

- `static ContentDialogResult None { get; }`: The close button, `Escape`, or the window closing.
- `static ContentDialogResult Primary { get; }`: The primary button.
- `static ContentDialogResult Secondary { get; }`: The secondary button.

**Methods**

- `bool Equals(ContentDialogResult other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(ContentDialogResult left, ContentDialogResult right)`: Whether two results differ.
- `static bool operator ==(ContentDialogResult left, ContentDialogResult right)`: Whether two results are the same.


## ContentDialogStyles

`static class ContentDialogStyles`

The looks of dialogs, from WinUI's `ContentDialog_themeresources.xaml`.

**Fields**

- `static readonly ColorToken Background`: `ContentDialogBackground`: `SolidBackgroundFillColorBase`, Window in high contrast.
- `static readonly ColorToken Border`: `ContentDialogBorderBrush`: `SurfaceStrokeColorDefault`, WindowText in high contrast.
- `static readonly ColorToken Foreground`: `ContentDialogForeground`: `TextFillColorPrimary`, WindowText in high contrast.
- `static readonly ColorToken Separator`: `ContentDialogSeparatorBorderBrush`: `CardStrokeColorDefault`, WindowText in high contrast.
- `static readonly ColorToken Smoke`: `ContentDialogSmokeFill`: `SmokeFillColorDefault`; the window colour in high contrast (WinUI also makes it 80 % opaque there, which a system colour role cannot express).
- `static readonly ColorToken TopOverlay`: `ContentDialogTopOverlay`: `LayerFillColorAlt`, transparent in high contrast.

**Properties**

- `static Style Card { get; }`: The dialog: its fill inside a 1 px border, radius 8, depth 128.
- `static Style ContentArea { get; }`: The content area: the top overlay fill, its 1 px bottom separator; the top corners rounded with the card's.
- `static Style SmokeLayer { get; }`: The smoke over the window.


## DatePickerNode

`sealed class DatePickerNode : Layout, ISemanticBehaviour`

A segmented Month | Day | Year date button that opens a three-column scrollable flyout with Accept and Dismiss actions: WinUI's `DatePicker`. Made by `FluentUI.DatePicker` or `FluentUI.DatePicker`.

**Constructors**

None that is public or protected.

**Properties**

- `DateOnly Date { get; }`: The current date value; tracked.
- `PopupNode Popup { get; }`: The date picker flyout popup.
- `bool IsOpen { get; }`: Whether the date picker flyout is open; tracked.
- `int MaxYear { get; }`: The latest selectable year.
- `int MinYear { get; }`: The earliest selectable year.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override bool PerformSemanticAction(in SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `void Close()`: Closes the date picker flyout without committing uncommitted edits.
- `void Open()`: Opens the date picker flyout.


## DatePickerStyles

`static class DatePickerStyles`

The Fluent 2 looks and geometry of `Fluent.DatePickerNode` and shared picker flyout columns.

**Fields**

- `const float ActionBarHeight = 40f`: The height of the bottom Accept and Dismiss button bar in the picker flyout, in logical pixels.
- `const float ActionGlyphSize = 14f`: The side length of the Accept and Dismiss glyphs, in logical pixels.
- `const float FlyoutColumnHeight = 280f`: The height of the scrollable column area inside the picker flyout, in logical pixels.
- `const float FlyoutItemHeight = 36f`: The height of each selectable row inside a picker flyout column, in logical pixels.
- `const float MinHeight = 32f`: The minimum height of the segmented date picker button, in logical pixels.
- `const float MinWidth = 240f`: The default minimum width of the segmented date picker button, in logical pixels.
- `static readonly ColorToken SegmentDividerColor`: The 1 px vertical divider colour between button segments: `ControlStrokeColorDefault`.

**Properties**

- `static Style ActionButton { get; }`: The Accept and Dismiss button style in the bottom bar of a picker flyout.
- `static Style FlyoutDivider { get; }`: The 1 px divider between columns and action buttons inside the picker flyout.
- `static Style FlyoutItem { get; }`: An unselected row inside a picker flyout column.
- `static Style SegmentDivider { get; }`: The 1 px vertical divider between segments of the closed picker button.
- `static Style SelectedFlyoutItem { get; }`: The selected row inside a picker flyout column.


## Dialog

`static class Dialog`

Modal dialogs inside a window: `var result = await Dialog.Show(new ContentDialog { ... })`.

**Methods**

- `static ContentDialogOperation Show(ContentDialog dialog)`: Shows a dialog in the window whose code is running (a click handler's), and completes when it closes.
- `static ContentDialogOperation Show(Node node, ContentDialog dialog)`: Shows a dialog in the window a node is in.
- `static ContentDialogOperation Show(string title, string text, string? primary = null, string? secondary = null, string? close = "\0", ContentDialogButton defaultButton = ContentDialogButton.None)`: Shows a dialog with a title, a text and buttons. An omitted `close` uses `ControlStrings.Close`.


## ExpanderStyles

`static class ExpanderStyles`

The looks of `FluentUI.Expander`, from WinUI's `Expander_themeresources.xaml`.

**Fields**

- `static readonly ColorToken ContentBackground`: `ExpanderContentBackground`: `CardBackgroundFillColorSecondary`.
- `static readonly ColorToken ContentBorder`: `ExpanderContentBorderBrush`: `CardStrokeColorDefault`.
- `static readonly ColorToken HeaderBackground`: `ExpanderHeaderBackground`: `CardBackgroundFillColorDefault`.
- `static readonly StateTokens ChevronBackground`: `ExpanderChevron*Background`: transparent, the subtle fills under the pointer and pressed.
- `static readonly StateTokens HeaderBorder`: `ExpanderHeaderBorderBrush`: `CardStrokeColorDefault`.
- `static readonly StateTokens HeaderForeground`: `ExpanderHeaderForeground`: `TextFillColorPrimary`.

**Properties**

- `static Style Chevron { get; }`: The 32 px chevron button, which follows the header's state.
- `static Style Content { get; }`: The content: the secondary card fill, the card border on three sides, the bottom corners rounded.
- `static Style Header { get; }`: The header: its fill, border and text colours in every state, the focus visual.
- `static Style HeaderCollapsed { get; }`: The header while collapsed: rounded at every corner (at once, as in WinUI, while the content still slides away).
- `static Style HeaderExpanded { get; }`: The header while expanded: rounded at the top only, the content below closing the card.


## FluentColors

`static class FluentColors`

The Fluent colour tokens, named after WinUI's resource keys (`Common_themeresources_any.xaml`), followed by the control-family tokens of buttons, which alias global tokens in light and dark and follow WinUI's high-contrast button brushes there. See `FluentTokens.md` for the sources.

**Fields**

- `static readonly ColorToken AccentButtonBackground`: `AccentButtonBackground`: `FluentColors.AccentFillColorDefault` in light and dark, Highlight in high contrast.
- `static readonly ColorToken AccentButtonBackgroundDisabled`: `AccentButtonBackgroundDisabled`: `FluentColors.AccentFillColorDisabled` in light and dark, ButtonFace in high contrast.
- `static readonly ColorToken AccentButtonBackgroundPointerOver`: `AccentButtonBackgroundPointerOver`: `FluentColors.AccentFillColorSecondary` in light and dark, HighlightText in high contrast.
- `static readonly ColorToken AccentButtonBackgroundPressed`: `AccentButtonBackgroundPressed`: `FluentColors.AccentFillColorTertiary` in light and dark, HighlightText in high contrast.
- `static readonly ColorToken AccentButtonForeground`: `AccentButtonForeground`: `FluentColors.TextOnAccentFillColorPrimary` in light and dark, HighlightText in high contrast.
- `static readonly ColorToken AccentButtonForegroundDisabled`: `AccentButtonForegroundDisabled`: `FluentColors.TextOnAccentFillColorDisabled` in light and dark, GrayText in high contrast.
- `static readonly ColorToken AccentButtonForegroundPointerOver`: `AccentButtonForegroundPointerOver`: `FluentColors.TextOnAccentFillColorPrimary` in light and dark, Highlight in high contrast.
- `static readonly ColorToken AccentButtonForegroundPressed`: `AccentButtonForegroundPressed`: `FluentColors.TextOnAccentFillColorSecondary` in light and dark, Highlight in high contrast.
- `static readonly ColorToken AccentFillColorDefault`: `AccentFillColorDefault`: a shade of the accent colour; Window in high contrast.
- `static readonly ColorToken AccentFillColorDisabled`: `AccentFillColorDisabled`: `#37000000` light, `#28FFFFFF` dark, Window in high contrast.
- `static readonly ColorToken AccentFillColorSecondary`: `AccentFillColorSecondary`: a shade of the accent colour; Window in high contrast.
- `static readonly ColorToken AccentFillColorSelectedTextBackground`: `AccentFillColorSelectedTextBackground`: a shade of the accent colour; Window in high contrast.
- `static readonly ColorToken AccentFillColorTertiary`: `AccentFillColorTertiary`: a shade of the accent colour; Window in high contrast.
- `static readonly ColorToken AccentTextFillColorDisabled`: `AccentTextFillColorDisabled`: `#5C000000` light, `#5DFFFFFF` dark, GrayText in high contrast.
- `static readonly ColorToken AccentTextFillColorPrimary`: `AccentTextFillColorPrimary`: a shade of the accent colour; WindowText in high contrast.
- `static readonly ColorToken AccentTextFillColorSecondary`: `AccentTextFillColorSecondary`: a shade of the accent colour; WindowText in high contrast.
- `static readonly ColorToken AccentTextFillColorTertiary`: `AccentTextFillColorTertiary`: a shade of the accent colour; WindowText in high contrast.
- `static readonly ColorToken ButtonBackground`: `ButtonBackground`: `FluentColors.ControlFillColorDefault` in light and dark, ButtonFace in high contrast.
- `static readonly ColorToken ButtonBackgroundDisabled`: `ButtonBackgroundDisabled`: `FluentColors.ControlFillColorDisabled` in light and dark, ButtonFace in high contrast.
- `static readonly ColorToken ButtonBackgroundPointerOver`: `ButtonBackgroundPointerOver`: `FluentColors.ControlFillColorSecondary` in light and dark, HighlightText in high contrast.
- `static readonly ColorToken ButtonBackgroundPressed`: `ButtonBackgroundPressed`: `FluentColors.ControlFillColorTertiary` in light and dark, HighlightText in high contrast.
- `static readonly ColorToken ButtonForeground`: `ButtonForeground`: `FluentColors.TextFillColorPrimary` in light and dark, ButtonText in high contrast.
- `static readonly ColorToken ButtonForegroundDisabled`: `ButtonForegroundDisabled`: `FluentColors.TextFillColorDisabled` in light and dark, GrayText in high contrast.
- `static readonly ColorToken ButtonForegroundPointerOver`: `ButtonForegroundPointerOver`: `FluentColors.TextFillColorPrimary` in light and dark, Highlight in high contrast.
- `static readonly ColorToken ButtonForegroundPressed`: `ButtonForegroundPressed`: `FluentColors.TextFillColorSecondary` in light and dark, Highlight in high contrast.
- `static readonly ColorToken CardBackgroundFillColorDefault`: `CardBackgroundFillColorDefault`: `#B3FFFFFF` light, `#0DFFFFFF` dark, Window in high contrast.
- `static readonly ColorToken CardBackgroundFillColorSecondary`: `CardBackgroundFillColorSecondary`: `#80F6F6F6` light, `#08FFFFFF` dark, Window in high contrast.
- `static readonly ColorToken CardBackgroundFillColorTertiary`: `CardBackgroundFillColorTertiary`: `#FFFFFFFF` light, `#12FFFFFF` dark, Window in high contrast.
- `static readonly ColorToken CardStrokeColorDefault`: `CardStrokeColorDefault`: `#0F000000` light, `#19000000` dark, WindowText in high contrast.
- `static readonly ColorToken CardStrokeColorDefaultSolid`: `CardStrokeColorDefaultSolid`: `#FFEBEBEB` light, `#FF1C1C1C` dark, WindowText in high contrast.
- `static readonly ColorToken ControlAltFillColorDisabled`: `ControlAltFillColorDisabled`: `#00FFFFFF` light, `#00FFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlAltFillColorQuarternary`: `ControlAltFillColorQuarternary`: `#18000000` light, `#12FFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlAltFillColorSecondary`: `ControlAltFillColorSecondary`: `#06000000` light, `#19000000` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlAltFillColorTertiary`: `ControlAltFillColorTertiary`: `#0F000000` light, `#0BFFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlAltFillColorTransparent`: `ControlAltFillColorTransparent`: `#00FFFFFF` light, `#00FFFFFF` dark, transparent in high contrast.
- `static readonly ColorToken ControlFillColorDefault`: `ControlFillColorDefault`: `#B3FFFFFF` light, `#0FFFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlFillColorDisabled`: `ControlFillColorDisabled`: `#4DF9F9F9` light, `#0BFFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlFillColorInputActive`: `ControlFillColorInputActive`: `#FFFFFFFF` light, `#B31E1E1E` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlFillColorQuarternary`: `ControlFillColorQuarternary`: `#C2F3F3F3` light, `#0FFFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlFillColorSecondary`: `ControlFillColorSecondary`: `#80F9F9F9` light, `#15FFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlFillColorTertiary`: `ControlFillColorTertiary`: `#4DF9F9F9` light, `#08FFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlFillColorTransparent`: `ControlFillColorTransparent`: `#00FFFFFF` light, `#00FFFFFF` dark, transparent in high contrast.
- `static readonly ColorToken ControlOnImageFillColorDefault`: `ControlOnImageFillColorDefault`: `#C9FFFFFF` light, `#B31C1C1C` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlOnImageFillColorDisabled`: `ControlOnImageFillColorDisabled`: `#00FFFFFF` light, `#FF1E1E1E` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlOnImageFillColorSecondary`: `ControlOnImageFillColorSecondary`: `#FFF3F3F3` light, `#FF1A1A1A` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlOnImageFillColorTertiary`: `ControlOnImageFillColorTertiary`: `#FFEBEBEB` light, `#FF131313` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlSolidFillColorDefault`: `ControlSolidFillColorDefault`: `#FFFFFFFF` light, `#FF454545` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlStrokeColorDefault`: `ControlStrokeColorDefault`: `#0F000000` light, `#12FFFFFF` dark, ButtonText in high contrast.
- `static readonly ColorToken ControlStrokeColorForStrongFillWhenOnImage`: `ControlStrokeColorForStrongFillWhenOnImage`: `#59FFFFFF` light, `#6B000000` dark, ButtonText in high contrast.
- `static readonly ColorToken ControlStrokeColorOnAccentDefault`: `ControlStrokeColorOnAccentDefault`: `#14FFFFFF` light, `#14FFFFFF` dark, ButtonText in high contrast.
- `static readonly ColorToken ControlStrokeColorOnAccentDisabled`: `ControlStrokeColorOnAccentDisabled`: `#0F000000` light, `#33000000` dark, GrayText in high contrast.
- `static readonly ColorToken ControlStrokeColorOnAccentSecondary`: `ControlStrokeColorOnAccentSecondary`: `#66000000` light, `#23000000` dark, ButtonText in high contrast.
- `static readonly ColorToken ControlStrokeColorOnAccentTertiary`: `ControlStrokeColorOnAccentTertiary`: `#37000000` light, `#37000000` dark, ButtonText in high contrast.
- `static readonly ColorToken ControlStrokeColorSecondary`: `ControlStrokeColorSecondary`: `#29000000` light, `#18FFFFFF` dark, ButtonText in high contrast.
- `static readonly ColorToken ControlStrongFillColorDefault`: `ControlStrongFillColorDefault`: `#72000000` light, `#8BFFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlStrongFillColorDisabled`: `ControlStrongFillColorDisabled`: `#51000000` light, `#3FFFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken ControlStrongStrokeColorDefault`: `ControlStrongStrokeColorDefault`: `#72000000` light, `#8BFFFFFF` dark, ButtonText in high contrast.
- `static readonly ColorToken ControlStrongStrokeColorDisabled`: `ControlStrongStrokeColorDisabled`: `#37000000` light, `#28FFFFFF` dark, ButtonText in high contrast.
- `static readonly ColorToken DividerStrokeColorDefault`: `DividerStrokeColorDefault`: `#0F000000` light, `#15FFFFFF` dark, WindowText in high contrast.
- `static readonly ColorToken FocusStrokeColorInner`: `FocusStrokeColorInner`: `#B3FFFFFF` light, `#B3000000` dark, Window in high contrast.
- `static readonly ColorToken FocusStrokeColorOuter`: `FocusStrokeColorOuter`: `#E4000000` light, `#FFFFFFFF` dark, WindowText in high contrast.
- `static readonly ColorToken InlineCodeBackground`: The background of inline code in running text (`Span(...).Background(...)`): `FluentColors.SubtleFillColorSecondary` in light and dark, Window in high contrast, under `FluentColors.InlineCodeForeground`. Not a WinUI key; see `FluentTokens.md`, "Inline code".
- `static readonly ColorToken InlineCodeForeground`: The text colour of inline code: `FluentColors.TextFillColorPrimary` in light and dark, WindowText in high contrast, so that it reads on `FluentColors.InlineCodeBackground` in every theme. Not a WinUI key; see `FluentTokens.md`.
- `static readonly ColorToken LayerFillColorAlt`: `LayerFillColorAlt`: `#FFFFFFFF` light, `#0DFFFFFF` dark, Window in high contrast.
- `static readonly ColorToken LayerFillColorDefault`: `LayerFillColorDefault`: `#80FFFFFF` light, `#4C3A3A3A` dark, Window in high contrast.
- `static readonly ColorToken LayerOnAccentAcrylicFillColorDefault`: `LayerOnAccentAcrylicFillColorDefault`: `#40FFFFFF` light, `#09FFFFFF` dark, Window in high contrast.
- `static readonly ColorToken LayerOnAcrylicFillColorDefault`: `LayerOnAcrylicFillColorDefault`: `#40FFFFFF` light, `#09FFFFFF` dark, Window in high contrast.
- `static readonly ColorToken LayerOnMicaBaseAltFillColorDefault`: `LayerOnMicaBaseAltFillColorDefault`: `#B3FFFFFF` light, `#733A3A3A` dark, Window in high contrast.
- `static readonly ColorToken LayerOnMicaBaseAltFillColorSecondary`: `LayerOnMicaBaseAltFillColorSecondary`: `#0A000000` light, `#0FFFFFFF` dark, Window in high contrast.
- `static readonly ColorToken LayerOnMicaBaseAltFillColorTertiary`: `LayerOnMicaBaseAltFillColorTertiary`: `#FFF9F9F9` light, `#FF2C2C2C` dark, Window in high contrast.
- `static readonly ColorToken LayerOnMicaBaseAltFillColorTransparent`: `LayerOnMicaBaseAltFillColorTransparent`: `#00000000` light, `#00FFFFFF` dark, Window in high contrast.
- `static readonly ColorToken SmokeFillColorDefault`: `SmokeFillColorDefault`: `#4D000000` light, `#4D000000` dark, Window in high contrast.
- `static readonly ColorToken SolidBackgroundFillColorBase`: `SolidBackgroundFillColorBase`: `#FFF3F3F3` light, `#FF202020` dark, Window in high contrast.
- `static readonly ColorToken SolidBackgroundFillColorBaseAlt`: `SolidBackgroundFillColorBaseAlt`: `#FFDADADA` light, `#FF0A0A0A` dark, Window in high contrast.
- `static readonly ColorToken SolidBackgroundFillColorQuarternary`: `SolidBackgroundFillColorQuarternary`: `#FFFFFFFF` light, `#FF2C2C2C` dark, Window in high contrast.
- `static readonly ColorToken SolidBackgroundFillColorQuinary`: `SolidBackgroundFillColorQuinary`: `#FFFDFDFD` light, `#FF333333` dark, Window in high contrast.
- `static readonly ColorToken SolidBackgroundFillColorSecondary`: `SolidBackgroundFillColorSecondary`: `#FFEEEEEE` light, `#FF1C1C1C` dark, Window in high contrast.
- `static readonly ColorToken SolidBackgroundFillColorSenary`: `SolidBackgroundFillColorSenary`: `#FFFFFFFF` light, `#FF373737` dark, Window in high contrast.
- `static readonly ColorToken SolidBackgroundFillColorTertiary`: `SolidBackgroundFillColorTertiary`: `#FFF9F9F9` light, `#FF282828` dark, Window in high contrast.
- `static readonly ColorToken SolidBackgroundFillColorTransparent`: `SolidBackgroundFillColorTransparent`: `#00F3F3F3` light, `#00202020` dark, transparent in high contrast.
- `static readonly ColorToken SubtleButtonBackground`: `SubtleButtonBackground`: `FluentColors.SubtleFillColorTransparent` in light and dark, transparent in high contrast.
- `static readonly ColorToken SubtleButtonBackgroundDisabled`: `SubtleButtonBackgroundDisabled`: `FluentColors.SubtleFillColorDisabled` in light and dark, transparent in high contrast.
- `static readonly ColorToken SubtleButtonBackgroundPointerOver`: `SubtleButtonBackgroundPointerOver`: `FluentColors.SubtleFillColorSecondary` in light and dark, HighlightText in high contrast.
- `static readonly ColorToken SubtleButtonBackgroundPressed`: `SubtleButtonBackgroundPressed`: `FluentColors.SubtleFillColorTertiary` in light and dark, HighlightText in high contrast.
- `static readonly ColorToken SubtleFillColorDisabled`: `SubtleFillColorDisabled`: `#00FFFFFF` light, `#00FFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken SubtleFillColorSecondary`: `SubtleFillColorSecondary`: `#09000000` light, `#0FFFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken SubtleFillColorTertiary`: `SubtleFillColorTertiary`: `#06000000` light, `#0AFFFFFF` dark, ButtonFace in high contrast.
- `static readonly ColorToken SubtleFillColorTransparent`: `SubtleFillColorTransparent`: `#00FFFFFF` light, `#00FFFFFF` dark, transparent in high contrast.
- `static readonly ColorToken SurfaceStrokeColorDefault`: `SurfaceStrokeColorDefault`: `#66757575` light, `#66757575` dark, WindowText in high contrast.
- `static readonly ColorToken SurfaceStrokeColorFlyout`: `SurfaceStrokeColorFlyout`: `#0F000000` light, `#33000000` dark, WindowText in high contrast.
- `static readonly ColorToken SurfaceStrokeColorInverse`: `SurfaceStrokeColorInverse`: `#15FFFFFF` light, `#0F000000` dark, WindowText in high contrast.
- `static readonly ColorToken SystemAccentColor`: `SystemAccentColor`: a shade of the accent colour; Highlight in high contrast.
- `static readonly ColorToken SystemFillColorAttention`: `SystemFillColorAttention`: a shade of the accent colour; WindowText in high contrast.
- `static readonly ColorToken SystemFillColorAttentionBackground`: `SystemFillColorAttentionBackground`: `#80F6F6F6` light, `#08FFFFFF` dark, Window in high contrast.
- `static readonly ColorToken SystemFillColorCaution`: `SystemFillColorCaution`: `#FF9D5D00` light, `#FFFCE100` dark, WindowText in high contrast.
- `static readonly ColorToken SystemFillColorCautionBackground`: `SystemFillColorCautionBackground`: `#FFFFF4CE` light, `#FF433519` dark, Window in high contrast.
- `static readonly ColorToken SystemFillColorCritical`: `SystemFillColorCritical`: `#FFC42B1C` light, `#FFFF99A4` dark, WindowText in high contrast.
- `static readonly ColorToken SystemFillColorCriticalBackground`: `SystemFillColorCriticalBackground`: `#FFFDE7E9` light, `#FF442726` dark, Window in high contrast.
- `static readonly ColorToken SystemFillColorNeutral`: `SystemFillColorNeutral`: `#72000000` light, `#8BFFFFFF` dark, WindowText in high contrast.
- `static readonly ColorToken SystemFillColorNeutralBackground`: `SystemFillColorNeutralBackground`: `#06000000` light, `#08FFFFFF` dark, Window in high contrast.
- `static readonly ColorToken SystemFillColorSolidAttentionBackground`: `SystemFillColorSolidAttentionBackground`: `#FFF7F7F7` light, `#FF2E2E2E` dark, Window in high contrast.
- `static readonly ColorToken SystemFillColorSolidNeutral`: `SystemFillColorSolidNeutral`: `#FF8A8A8A` light, `#FF9D9D9D` dark, WindowText in high contrast.
- `static readonly ColorToken SystemFillColorSolidNeutralBackground`: `SystemFillColorSolidNeutralBackground`: `#FFF3F3F3` light, `#FF2E2E2E` dark, Window in high contrast.
- `static readonly ColorToken SystemFillColorSuccess`: `SystemFillColorSuccess`: `#FF0F7B0F` light, `#FF6CCB5F` dark, WindowText in high contrast.
- `static readonly ColorToken SystemFillColorSuccessBackground`: `SystemFillColorSuccessBackground`: `#FFDFF6DD` light, `#FF393D1B` dark, Window in high contrast.
- `static readonly ColorToken TextFillColorDisabled`: `TextFillColorDisabled`: `#5C000000` light, `#5DFFFFFF` dark, GrayText in high contrast.
- `static readonly ColorToken TextFillColorInverse`: `TextFillColorInverse`: `#FFFFFFFF` light, `#E4000000` dark, WindowText in high contrast.
- `static readonly ColorToken TextFillColorPrimary`: `TextFillColorPrimary`: `#E4000000` light, `#FFFFFFFF` dark, WindowText in high contrast.
- `static readonly ColorToken TextFillColorSecondary`: `TextFillColorSecondary`: `#9E000000` light, `#C5FFFFFF` dark, WindowText in high contrast.
- `static readonly ColorToken TextFillColorTertiary`: `TextFillColorTertiary`: `#72000000` light, `#87FFFFFF` dark, WindowText in high contrast.
- `static readonly ColorToken TextOnAccentFillColorDisabled`: `TextOnAccentFillColorDisabled`: `#FFFFFFFF` light, `#87FFFFFF` dark, GrayText in high contrast.
- `static readonly ColorToken TextOnAccentFillColorPrimary`: `TextOnAccentFillColorPrimary`: `#FFFFFFFF` light, `#FF000000` dark, WindowText in high contrast.
- `static readonly ColorToken TextOnAccentFillColorSecondary`: `TextOnAccentFillColorSecondary`: `#B3FFFFFF` light, `#80000000` dark, WindowText in high contrast.
- `static readonly ColorToken TextOnAccentFillColorSelectedText`: `TextOnAccentFillColorSelectedText`: `#FFFFFFFF` light, `#FFFFFFFF` dark, WindowText in high contrast.


## FluentDesign

`class FluentDesign : Design`

Fluent Design 2 as a `Theming.Design`: WinUI's values for the core's tokens and Fluent's look for what the core draws. An application that changes part of it derives from it (and from the presenter it changes) and installs the result in `AppTheme.Design` at start-up.

**Constructors**

- `protected FluentDesign()`: Creates the design; `FluentDesign.Instance` is the one Fuju.Fluent installs.

**Properties**

- `override MenuPresenter Menus { get; }`: (Inherited documentation.)
- `override PopupPresenter Popups { get; }`: (Inherited documentation.)
- `override TextFieldPresenter TextFields { get; }`: (Inherited documentation.)
- `static FluentDesign Instance { get; }`: The Fluent design.

**Methods**

- `override Node LoadingIndicator(float size)`: (Inherited documentation.)
- `protected override void SetTokens(ThemeBuilder theme, ThemeVariant variant)`: (Inherited documentation.)
- `static void Install()`: Makes Fluent the application's design (`AppTheme.Design`). The build calls it before `Main` in an application that references Fuju.Fluent.


## FluentElevation

`static class FluentElevation`

The Fluent depths (the layering page): what casts which shadow.

**Fields**

- `static readonly ElevationToken Card`: Cards, depth 8.
- `static readonly ElevationToken Control`: Controls, depth 2: no shadow (the elevation border stands in for it).
- `static readonly ElevationToken Dialog`: Dialogs and windows, depth 128.
- `static readonly ElevationToken Flyout`: Flyouts, menus, drop-downs and popups, depth 32.
- `static readonly ElevationToken Layer`: Layers, depth 1: no shadow.
- `static readonly ElevationToken Tooltip`: Tooltips, depth 16.


## FluentMenuPresenter

`class FluentMenuPresenter : MenuPresenter`

Fluent's menus: WinUI's `MenuFlyoutPresenter`, `MenuFlyoutItem` and `MenuBarItem`.

**Constructors**

- `FluentMenuPresenter()`

**Properties**

- `override Insets BarPadding { get; }`: (Inherited documentation.)
- `override Point SubMenuOffset { get; }`: (Inherited documentation.)
- `override float BarGap { get; }`: (Inherited documentation.)
- `override float BarMinHeight { get; }`: (Inherited documentation.)
- `override float SubMenuGap { get; }`: (Inherited documentation.)
- `protected override Insets ItemMargin { get; }`: (Inherited documentation.)
- `protected override Insets ItemPadding { get; }`: (Inherited documentation.)
- `protected override Style ItemStyle { get; }`: (Inherited documentation.)
- `protected override Style SecondaryStyle { get; }`: (Inherited documentation.)
- `protected override Style SeparatorStyle { get; }`: (Inherited documentation.)
- `protected override float CheckGap { get; }`: (Inherited documentation.)
- `protected override float IconGap { get; }`: (Inherited documentation.)
- `protected override float ItemMinHeight { get; }`: (Inherited documentation.)
- `protected override float TrailingGap { get; }`: (Inherited documentation.)

**Methods**

- `override Node Header(MenuEntry entry)`: (Inherited documentation.)
- `override Node Separator()`: (Inherited documentation.)
- `override Node Surface(ScrollViewNode scroll, ColumnLayout entries)`: (Inherited documentation.)
- `override Style BarItem(bool open)`: (Inherited documentation.)


## FluentMetrics

`static class FluentMetrics`

The Fluent lengths, in logical pixels: corner radii, strokes, the focus visual and spacing.

**Fields**

- `static readonly MetricToken ButtonSpacing`: Space between buttons, 8.
- `static readonly MetricToken ContentSpacing`: Space between content areas, 12.
- `static readonly MetricToken ControlCornerRadius`: `ControlCornerRadius`, 4: buttons, text boxes, list items, tooltips, bars.
- `static readonly MetricToken ControlStrokeWidth`: The width of control borders, 1.
- `static readonly MetricToken FocusVisualMargin`: How far outside a control its focus visual starts, 3 (WinUI's `FocusVisualMargin="-3"`).
- `static readonly MetricToken FocusVisualPrimaryThickness`: `FocusVisualPrimaryThickness`, 2: the outer ring of the focus visual.
- `static readonly MetricToken FocusVisualSecondaryThickness`: `FocusVisualSecondaryThickness`, 1: the inner ring of the focus visual.
- `static readonly MetricToken HeaderSpacing`: Space between a control and its header, 8.
- `static readonly MetricToken LabelSpacing`: Space between a control and its label, 12.
- `static readonly MetricToken OverlayCornerRadius`: `OverlayCornerRadius`, 8: windows, flyouts, dialogs, teaching tips.
- `static readonly MetricToken SurfacePadding`: Space between a surface's edge and its text, 16.
- `static readonly MetricToken TextControlFocusedBorderBottom`: The bottom border of a focused text box, 2 (`TextControlBorderThemeThicknessFocused`).


## FluentModifiers

`static class FluentModifiers`

The modifiers of the Fluent controls: `group.RadioButton(...)`, `.TeachingTip(...)` and the others.

**Methods**

- `static AnnotatedScrollBarNode DetailLabel(this AnnotatedScrollBarNode bar, Action<AnnotatedScrollBarDetailEventArgs> handler)`: Registers a handler to customize or suppress the floating detail callout shown while scrubbing an `Fluent.AnnotatedScrollBarNode`.
- `static KeyedTabViewNode<T, TKey> OnTabTearOut<T, TKey>(this KeyedTabViewNode<T, TKey> tabs, Action<TabTearOutEventArgs<T>> onTearOut, Func<T, bool>? canTearOut = null, float threshold = 40f) where TKey : notnull`: Enables tearing tabs vertically outside the strip of a `Fluent.KeyedTabViewNode` and calls `onTearOut` on drop when the pointer is at least `threshold` logical pixels outside the strip bounds.
- `static KeyedTabViewNode<T, TKey> TearOutToWindow<T, TKey>(this KeyedTabViewNode<T, TKey> tabs, Action<T> removeFromSource, Func<TabTearOutEventArgs<T>, Window>? createWindow = null, Size? defaultWindowSize = null, Func<T, bool>? canTearOut = null, Action<T, WindowHost>? onWindowOpened = null, float threshold = 40f) where TKey : notnull`: Configures a `Fluent.KeyedTabViewNode` so dragging a tab outside the strip removes it from the source collection via `removeFromSource` and opens it in a new top-level window via `WindowHost.OpenWindow`. Where the application can open no other window (`WindowHost.CanOpenWindows`: an iPhone, an Android phone showing one application) no tab tears out.
- `static NavigationViewNode OpenPaneLength(this NavigationViewNode node, Func<float> length)`: Sets the width of the navigation view's open pane, in logical pixels.
- `static NavigationViewNode OpenPaneLength(this NavigationViewNode node, Signal<float> length)`: Sets the width of the navigation view's open pane, in logical pixels.
- `static NavigationViewNode OpenPaneLength(this NavigationViewNode node, float length)`: Sets the width of the navigation view's open pane, in logical pixels.
- `static NavigationViewNode PaneAccessibleName(this NavigationViewNode node, Func<string?> name)`: Sets what assistive technologies call the navigation view's pane, a navigation landmark.
- `static NavigationViewNode PaneAccessibleName(this NavigationViewNode node, Signal<string?> name)`: Sets what assistive technologies call the navigation view's pane, a navigation landmark.
- `static NavigationViewNode PaneAccessibleName(this NavigationViewNode node, string? name)`: Sets what assistive technologies call the navigation view's pane, a navigation landmark.
- `static NavigationViewNode PaneResizable(this NavigationViewNode node, float minimumLength = 200f, float maximumLength = 480f)`: Lets the user resize the navigation view's open pane by dragging its end edge, or with the arrow keys on it, between two widths in logical pixels; see `NavigationViewNode.MakePaneResizable`.
- `static NavigationViewNode PaneToggleButtonVisible(this NavigationViewNode node, Func<bool> visible)`: Sets whether the navigation view's pane shows its own toggle button. Without it the application opens and closes the pane with `NavigationViewNode.TogglePane`, from a title bar's pane button for one.
- `static NavigationViewNode PaneToggleButtonVisible(this NavigationViewNode node, Signal<bool> visible)`: Sets whether the navigation view's pane shows its own toggle button. Without it the application opens and closes the pane with `NavigationViewNode.TogglePane`, from a title bar's pane button for one.
- `static NavigationViewNode PaneToggleButtonVisible(this NavigationViewNode node, bool visible)`: Sets whether the navigation view's pane shows its own toggle button. Without it the application opens and closes the pane with `NavigationViewNode.TogglePane`, from a title bar's pane button for one.
- `static PagerControlNode DisplayMode(this PagerControlNode node, Func<PagerControlDisplayMode> mode)`: Sets how the pager control's page selector is displayed.
- `static PagerControlNode DisplayMode(this PagerControlNode node, Func<bool> when, PagerControlDisplayMode mode, PagerControlDisplayMode otherwise)`: Sets how the pager control's page selector is displayed.
- `static PagerControlNode DisplayMode(this PagerControlNode node, PagerControlDisplayMode mode)`: Sets how the pager control's page selector is displayed.
- `static PagerControlNode DisplayMode(this PagerControlNode node, Signal<PagerControlDisplayMode> mode)`: Sets how the pager control's page selector is displayed.
- `static PagerControlNode FirstButtonVisibility(this PagerControlNode node, Func<PagerControlButtonVisibility> visibility)`: Sets the visibility rule for the First button.
- `static PagerControlNode FirstButtonVisibility(this PagerControlNode node, Func<bool> when, PagerControlButtonVisibility visibility, PagerControlButtonVisibility otherwise)`: Sets the visibility rule for the First button.
- `static PagerControlNode FirstButtonVisibility(this PagerControlNode node, PagerControlButtonVisibility visibility)`: Sets the visibility rule for the First button.
- `static PagerControlNode FirstButtonVisibility(this PagerControlNode node, Signal<PagerControlButtonVisibility> visibility)`: Sets the visibility rule for the First button.
- `static PagerControlNode LastButtonVisibility(this PagerControlNode node, Func<PagerControlButtonVisibility> visibility)`: Sets the visibility rule for the Last button.
- `static PagerControlNode LastButtonVisibility(this PagerControlNode node, Func<bool> when, PagerControlButtonVisibility visibility, PagerControlButtonVisibility otherwise)`: Sets the visibility rule for the Last button.
- `static PagerControlNode LastButtonVisibility(this PagerControlNode node, PagerControlButtonVisibility visibility)`: Sets the visibility rule for the Last button.
- `static PagerControlNode LastButtonVisibility(this PagerControlNode node, Signal<PagerControlButtonVisibility> visibility)`: Sets the visibility rule for the Last button.
- `static PagerControlNode NextButtonVisibility(this PagerControlNode node, Func<PagerControlButtonVisibility> visibility)`: Sets the visibility rule for the Next button.
- `static PagerControlNode NextButtonVisibility(this PagerControlNode node, Func<bool> when, PagerControlButtonVisibility visibility, PagerControlButtonVisibility otherwise)`: Sets the visibility rule for the Next button.
- `static PagerControlNode NextButtonVisibility(this PagerControlNode node, PagerControlButtonVisibility visibility)`: Sets the visibility rule for the Next button.
- `static PagerControlNode NextButtonVisibility(this PagerControlNode node, Signal<PagerControlButtonVisibility> visibility)`: Sets the visibility rule for the Next button.
- `static PagerControlNode PrefixText(this PagerControlNode node, Func<string?> text)`: Sets custom label text shown before the pager selector (`""` hides it).
- `static PagerControlNode PrefixText(this PagerControlNode node, Signal<string?> text)`: Sets custom label text shown before the pager selector (`""` hides it).
- `static PagerControlNode PrefixText(this PagerControlNode node, string? text)`: Sets custom label text shown before the pager selector (`""` hides it).
- `static PagerControlNode PreviousButtonVisibility(this PagerControlNode node, Func<PagerControlButtonVisibility> visibility)`: Sets the visibility rule for the Previous button.
- `static PagerControlNode PreviousButtonVisibility(this PagerControlNode node, Func<bool> when, PagerControlButtonVisibility visibility, PagerControlButtonVisibility otherwise)`: Sets the visibility rule for the Previous button.
- `static PagerControlNode PreviousButtonVisibility(this PagerControlNode node, PagerControlButtonVisibility visibility)`: Sets the visibility rule for the Previous button.
- `static PagerControlNode PreviousButtonVisibility(this PagerControlNode node, Signal<PagerControlButtonVisibility> visibility)`: Sets the visibility rule for the Previous button.
- `static PagerControlNode SuffixText(this PagerControlNode node, Func<string?> text)`: Sets custom label text shown after the pager selector (`""` hides it).
- `static PagerControlNode SuffixText(this PagerControlNode node, Signal<string?> text)`: Sets custom label text shown after the pager selector (`""` hides it).
- `static PagerControlNode SuffixText(this PagerControlNode node, string? text)`: Sets custom label text shown after the pager selector (`""` hides it).
- `static RowLayout RadioButton(this RadioGroup group, string? label, Func<bool> isSelected, Action select, Func<bool>? isEnabled = null)`: A radio button in a group: `FluentUI.RadioButton`'s look and accessibility, with the group's keyboard behaviour.
- `static SemanticZoomNode CanChangeViews(this SemanticZoomNode node, Func<bool> canChangeViews)`: Binds whether a `Fluent.SemanticZoomNode` can switch views to a tracked condition.
- `static SemanticZoomNode CanChangeViews(this SemanticZoomNode node, bool canChangeViews)`: Sets whether the user can switch views interactively or programmatically on a `Fluent.SemanticZoomNode`.
- `static SemanticZoomNode OnViewChangeStarted(this SemanticZoomNode node, Action<SemanticZoomViewChangedEventArgs> handler)`: Registers a handler invoked just before the active view of a `Fluent.SemanticZoomNode` changes.
- `static SemanticZoomNode OnViewChanged(this SemanticZoomNode node, Action<SemanticZoomViewChangedEventArgs> handler)`: Registers a handler invoked once the active view of a `Fluent.SemanticZoomNode` has changed.
- `static SemanticZoomNode ShowsZoomToggle(this SemanticZoomNode node, bool show = true)`: Sets whether the floating bottom-end zoom toggle button is shown while zoomed in.
- `static SplitViewNode CompactPaneLength(this SplitViewNode node, Func<float> length)`: Sets the width of the split view's compact strip when closed in a compact mode, in logical pixels.
- `static SplitViewNode CompactPaneLength(this SplitViewNode node, Signal<float> length)`: Sets the width of the split view's compact strip when closed in a compact mode, in logical pixels.
- `static SplitViewNode CompactPaneLength(this SplitViewNode node, float length)`: Sets the width of the split view's compact strip when closed in a compact mode, in logical pixels.
- `static SplitViewNode DimContentInOverlay(this SplitViewNode node, Func<bool> dim)`: Sets whether an open overlay pane dims the content area.
- `static SplitViewNode DimContentInOverlay(this SplitViewNode node, Signal<bool> dim)`: Sets whether an open overlay pane dims the content area.
- `static SplitViewNode DimContentInOverlay(this SplitViewNode node, bool dim = true)`: Sets whether an open overlay pane dims the content area.
- `static SplitViewNode DisplayMode(this SplitViewNode node, Func<SplitViewDisplayMode> mode)`: Sets how the split view's pane interacts with its content.
- `static SplitViewNode DisplayMode(this SplitViewNode node, Func<bool> when, SplitViewDisplayMode mode, SplitViewDisplayMode otherwise)`: Sets how the split view's pane interacts with its content.
- `static SplitViewNode DisplayMode(this SplitViewNode node, Signal<SplitViewDisplayMode> mode)`: Sets how the split view's pane interacts with its content.
- `static SplitViewNode DisplayMode(this SplitViewNode node, SplitViewDisplayMode mode)`: Sets how the split view's pane interacts with its content.
- `static SplitViewNode OpenPaneLength(this SplitViewNode node, Func<float> length)`: Sets the width of the split view's open pane, in logical pixels.
- `static SplitViewNode OpenPaneLength(this SplitViewNode node, Signal<float> length)`: Sets the width of the split view's open pane, in logical pixels.
- `static SplitViewNode OpenPaneLength(this SplitViewNode node, float length)`: Sets the width of the split view's open pane, in logical pixels.
- `static SplitViewNode PaneAccessibleName(this SplitViewNode node, Func<string?> name)`: Sets what assistive technologies call the split view's pane, a navigation landmark.
- `static SplitViewNode PaneAccessibleName(this SplitViewNode node, Signal<string?> name)`: Sets what assistive technologies call the split view's pane, a navigation landmark.
- `static SplitViewNode PaneAccessibleName(this SplitViewNode node, string? name)`: Sets what assistive technologies call the split view's pane, a navigation landmark.
- `static SplitViewNode PanePlacement(this SplitViewNode node, Func<SplitViewPanePlacement> placement)`: Sets which edge holds the split view's pane.
- `static SplitViewNode PanePlacement(this SplitViewNode node, Func<bool> when, SplitViewPanePlacement placement, SplitViewPanePlacement otherwise)`: Sets which edge holds the split view's pane.
- `static SplitViewNode PanePlacement(this SplitViewNode node, Signal<SplitViewPanePlacement> placement)`: Sets which edge holds the split view's pane.
- `static SplitViewNode PanePlacement(this SplitViewNode node, SplitViewPanePlacement placement)`: Sets which edge holds the split view's pane.
- `static T CommandBarContextFlyout<T>(this T node, CommandBarEntry[] primaryCommands, CommandBarEntry[]? secondaryCommands = null, CommandBarFlyoutShowMode showMode = CommandBarFlyoutShowMode.Standard) where T : Node`: Attaches a `Fluent.CommandBarFlyoutBehaviour` as a context flyout on `node`, opened by a secondary click, long press, or keyboard context request.
- `static T CommandBarFlyout<T>(this T node, CommandBarEntry[] primaryCommands, CommandBarEntry[]? secondaryCommands = null, FlyoutPlacement placement = FlyoutPlacement.Top, CommandBarFlyoutShowMode showMode = CommandBarFlyoutShowMode.Standard) where T : Node`: Attaches a `Fluent.CommandBarFlyoutBehaviour` to `node`: clicking opens a compact toolbar of primary commands above an optional expandable menu of secondary commands.
- `static T TeachingTip<T>(this T target, string? title = null, string? subtitle = null, Node? heroContent = null, VectorPath? icon = null, string? actionButtonContent = null, Action? onActionClick = null, string? closeButtonContent = null, Action? onCloseClick = null, TeachingTipPlacement placement = TeachingTipPlacement.Auto, TeachingTipTailVisibility tailVisibility = TeachingTipTailVisibility.Auto, bool isLightDismissEnabled = false, Func<bool>? isOpen = null, Action? onClosed = null) where T : Node`: Attaches a `Fluent.TeachingTipNode` to `target`, mounted and unmounted with it without taking layout space. Retrieve it later with `TeachingTipNode.Of`.


## FluentMotion

`static class FluentMotion`

The Fluent durations and curves (see `FluentTokens.md`).

**Fields**

- `static readonly MotionToken ButtonBackground`: A button's background between states: 83 ms, linear (WinUI's `BrushTransition`).
- `static readonly MotionToken ControlFast`: `ControlFastAnimationDuration`, 167 ms, fast out slow in.
- `static readonly MotionToken ControlFaster`: `ControlFasterAnimationDuration`, 83 ms, linear: opacity and colour changes.
- `static readonly MotionToken ControlNormal`: `ControlNormalAnimationDuration`, 250 ms, fast out slow in.
- `static readonly MotionToken ControlSlow`: 333 ms, fast out slow in: larger entrances.
- `static readonly MotionToken DirectExit`: A direct exit: 167 ms, fast out slow in, combined with a fade.
- `static readonly MotionToken GentleExit`: A gentle exit: 167 ms, slow out fast in.
- `static readonly MotionToken PointToPoint`: An existing element moving: 250 ms, point to point.


## FluentPopupPresenter

`class FluentPopupPresenter : PopupPresenter`

Fluent's popups: WinUI's flyout, menu and tooltip presenters, their materials and their transitions.

**Constructors**

- `FluentPopupPresenter()`

**Properties**

- `override Backdrop FlyoutBackdrop { get; }`: (Inherited documentation.)
- `override Backdrop MenuBackdrop { get; }`: (Inherited documentation.)
- `override Backdrop ToolTipBackdrop { get; }`: (Inherited documentation.)
- `override Style Surface { get; }`: (Inherited documentation.)
- `override float ShadowMargin { get; }`: (Inherited documentation.)
- `override float TargetGap { get; }`: (Inherited documentation.)
- `override float ToolTipShadowMargin { get; }`: (Inherited documentation.)

**Methods**

- `override Node AnimateFlyout(Node surface, PopupNode popup)`: (Inherited documentation.)
- `override Node AnimateMenu(Node surface, PopupNode popup)`: (Inherited documentation.)
- `override Node AnimateToolTip(Node surface)`: (Inherited documentation.)
- `override Node Flyout(Node content)`: (Inherited documentation.)
- `override Node ToolTip(Node content)`: (Inherited documentation.)


## FluentStrokes

`static class FluentStrokes`

The Fluent border brushes. The elevation borders are WinUI's gradient brushes reduced to a main colour and one edge (see `FluentTokens.md`); the control-family ones are the brushes each button state uses.

**Fields**

- `static readonly StrokeToken AccentButtonBorder`: An accent button's border at rest.
- `static readonly StrokeToken AccentButtonBorderDisabled`: An accent button's border while disabled.
- `static readonly StrokeToken AccentButtonBorderPointerOver`: An accent button's border under the pointer.
- `static readonly StrokeToken AccentButtonBorderPressed`: An accent button's border while pressed.
- `static readonly StrokeToken AccentControlElevationBorder`: `AccentControlElevationBorderBrush`: ControlStrokeColorOnAccentDefault, with ControlStrokeColorOnAccentSecondary at the bottom.
- `static readonly StrokeToken ButtonBorder`: A standard button's border at rest.
- `static readonly StrokeToken ButtonBorderDisabled`: A standard button's border while disabled.
- `static readonly StrokeToken ButtonBorderPointerOver`: A standard button's border under the pointer.
- `static readonly StrokeToken ButtonBorderPressed`: A standard button's border while pressed.
- `static readonly StrokeToken CircleElevationBorder`: `CircleElevationBorderBrush`: ControlStrokeColorDefault, with ControlStrokeColorSecondary at the bottom.
- `static readonly StrokeToken ControlElevationBorder`: `ControlElevationBorderBrush`: ControlStrokeColorDefault, with ControlStrokeColorSecondary on the bottom edge (top in dark).
- `static readonly StrokeToken SubtleButtonBorder`: A subtle button's border at rest.
- `static readonly StrokeToken SubtleButtonBorderDisabled`: A subtle button's border while disabled.
- `static readonly StrokeToken SubtleButtonBorderPointerOver`: A subtle button's border under the pointer.
- `static readonly StrokeToken SubtleButtonBorderPressed`: A subtle button's border while pressed.
- `static readonly StrokeToken TextControlElevationBorder`: `TextControlElevationBorderBrush`: ControlStrokeColorDefault, with ControlStrongStrokeColorDefault at the bottom.
- `static readonly StrokeToken TextControlElevationBorderFocused`: `TextControlElevationBorderFocusedBrush`: ControlStrokeColorDefault, with the accent fill at the bottom.


## FluentTextFieldPresenter

`class FluentTextFieldPresenter : TextFieldPresenter`

Fluent's text fields: WinUI's `TextBox`, its header, description, inner buttons and Fluent 2's validation message.

**Constructors**

- `FluentTextFieldPresenter()`

**Properties**

- `override ColorToken ErrorBorder { get; }`: (Inherited documentation.)
- `override Style Description { get; }`: (Inherited documentation.)
- `override Style Field { get; }`: (Inherited documentation.)
- `override Style Header { get; }`: (Inherited documentation.)
- `override Style InnerButton { get; }`: (Inherited documentation.)
- `override Style ValidationText { get; }`: (Inherited documentation.)
- `override float HeaderGap { get; }`: (Inherited documentation.)
- `override float InnerButtonGap { get; }`: (Inherited documentation.)
- `override float InnerButtonInset { get; }`: (Inherited documentation.)
- `override float InnerButtonWidth { get; }`: (Inherited documentation.)
- `override float MinHeight { get; }`: (Inherited documentation.)
- `override float MinWidth { get; }`: (Inherited documentation.)
- `override float ValidationGap { get; }`: (Inherited documentation.)

**Methods**

- `override ColorToken ValidationIconColor(ValidationState state)`: (Inherited documentation.)
- `override ColorToken ValidationMessageColor(ValidationState state)`: (Inherited documentation.)


## FluentTextStyles

`static class FluentTextStyles`

The Fluent type ramp (see `FluentTokens.md`).

**Fields**

- `static readonly FontFamily DisplayFamily`: Segoe UI Variable's display optical size, then Segoe UI, then the interface font.
- `static readonly FontFamily SmallFamily`: Segoe UI Variable's small optical size, then Segoe UI, then the interface font.
- `static readonly FontFamily TextFamily`: Segoe UI Variable's text optical size, then Segoe UI, then the interface font.
- `static readonly TextStyleToken Body`: Body: 14/20 regular.
- `static readonly TextStyleToken BodyLarge`: Body large: 18/24 regular.
- `static readonly TextStyleToken BodyLargeStrong`: Body large strong: 18/24 semibold.
- `static readonly TextStyleToken BodyStrong`: Body strong: 14/20 semibold.
- `static readonly TextStyleToken Caption`: Caption: 12/16 regular.
- `static readonly TextStyleToken Code`: Code: body's 14/20 regular in the system's monospaced family (Cascadia Mono, else Consolas, on Windows; SF Mono on Apple systems), as an editor or a terminal shows text. The type ramp has no code style; this is the core's.
- `static readonly TextStyleToken Default`: Text without a style: 14 at the font's own line height, regular, as a WinUI `TextBlock`.
- `static readonly TextStyleToken Display`: Display: 68/92 semibold.
- `static readonly TextStyleToken Subtitle`: Subtitle: 20/28 semibold.
- `static readonly TextStyleToken Title`: Title: 28/36 semibold.
- `static readonly TextStyleToken TitleLarge`: Title large: 40/52 semibold.


## FluentUI

`static class FluentUI`

The buttons with asynchronous handlers.

**Methods**

- `static AnnotatedScrollBarNode AnnotatedScrollBar(Func<IReadOnlyList<AnnotatedScrollBarLabel>> labels, Func<float> scrollOffset, Func<float> maximumOffset, Func<float> viewportHeight, Action<float> scrollTo, float smallChange = 40f, float labelAreaWidth = 48f)`: Creates an annotated vertical scroll bar that displays clickable section labels beside the thumb track and shows a floating detail callout while scrubbing (WinUI's `AnnotatedScrollBar`).
- `static AnnotatedScrollBarNode AnnotatedScrollBar(Scroller scroller, Func<IReadOnlyList<AnnotatedScrollBarLabel>> labels, float smallChange = 40f, float labelAreaWidth = 48f)`: Creates an `Fluent.AnnotatedScrollBarNode` synchronized to a scrolling container or lazy list.
- `static AnnotatedScrollBarNode AnnotatedScrollBar<T, TKey>(ListViewNode<T, TKey> listView, Func<IReadOnlyList<AnnotatedScrollBarLabel>> labels, float smallChange = 40f, float labelAreaWidth = 48f) where TKey : notnull`: Creates an `Fluent.AnnotatedScrollBarNode` synchronized to a `Fuju.ListViewNode`.
- `static AppBarButtonEntry AppBarButton(string label, Action onClick, VectorPath? icon = null, Func<bool>? isEnabled = null)`: Creates a command button entry for `FluentUI.CommandBar`: WinUI's `AppBarButton`.
- `static AppBarSeparatorEntry AppBarSeparator()`: Creates a vertical separator entry for `FluentUI.CommandBar`: WinUI's `AppBarSeparator`.
- `static AppBarToggleButtonEntry AppBarToggleButton(string label, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon = null, Func<bool>? isEnabled = null)`: Creates a toggle command button entry for `FluentUI.CommandBar`: WinUI's `AppBarToggleButton`.
- `static AutoSuggestBoxNode<T> AutoSuggestBox<T>(Func<string> text, Action<string> onTextChanged, Func<IEnumerable<T>> suggestions, Func<T, string> itemText, Action<T>? onSuggestionChosen = null, Action<string>? onQuerySubmitted = null, string? placeholder = null, VectorPath? queryIcon = null)`: A text box with live suggestions and query submission: WinUI's `AutoSuggestBox`.
- `static AutoSuggestBoxNode<string> AutoSuggestBox(Func<string> text, Action<string> onTextChanged, Func<IEnumerable<string>> suggestions, Action<string>? onQuerySubmitted = null, string? placeholder = null, VectorPath? queryIcon = null)`: A text box with live string suggestions and query submission: WinUI's `AutoSuggestBox`.
- `static BreadcrumbBarNode<T> BreadcrumbBar<T>(Func<IEnumerable<T>> items, Func<T, string> label, Action<T, int> onItemClicked)`: A breadcrumb navigation bar over a tracked sequence of items: WinUI's `BreadcrumbBar`. Ancestor items invoke `onItemClicked` when clicked; leading items that overflow collapse into an ellipsis menu.
- `static BreadcrumbBarNode<string> BreadcrumbBar(Func<IEnumerable<string>> items, Action<string, int> onItemClicked)`: A breadcrumb navigation bar over a tracked sequence of strings: WinUI's `BreadcrumbBar`.
- `static CalendarDatePickerNode CalendarDatePicker(DateOnly? initialDate = null, string? placeholder = null, DateOnly? minDate = null, DateOnly? maxDate = null, string? dateFormat = null)`: An uncontrolled calendar date picker that keeps its own selected date, starting at `initialDate`.
- `static CalendarDatePickerNode CalendarDatePicker(Func<DateOnly?> date, Action<DateOnly?> setDate, string? placeholder = null, DateOnly? minDate = null, DateOnly? maxDate = null, string? dateFormat = null)`: A date picker button that displays the selected date or placeholder and opens a `Fluent.CalendarViewNode` inside a light-dismissed popup: WinUI's `CalendarDatePicker`.
- `static CalendarViewNode CalendarView(DateOnly? initialDate = null, DateOnly? minDate = null, DateOnly? maxDate = null)`: An uncontrolled calendar view that keeps its own selected date, starting at `initialDate`.
- `static CalendarViewNode CalendarView(Func<DateOnly?> selectedDate, Action<DateOnly?> select, DateOnly? minDate = null, DateOnly? maxDate = null)`: A calendar view with Month, Year and Decade views, bound two ways to `selectedDate` and `select`: WinUI's `CalendarView`.
- `static ColorPickerNode ColorPicker(Color initialColor, bool isAlphaEnabled = true, bool isHexInputVisible = true, bool isChannelInputsVisible = true)`: A colour picker holding its own colour, starting at `initialColor`.
- `static ColorPickerNode ColorPicker(Func<Color> color, Action<Color> setColor, bool isAlphaEnabled = true, bool isHexInputVisible = true, bool isChannelInputsVisible = true)`: A colour picker: WinUI's `ColorPicker`, bound two ways to a `Fuju.Color` value.
- `static ColumnLayout Expander(string header, Func<Node> content, Func<bool>? isExpanded = null, Action<bool>? setExpanded = null)`: A header that shows and hides content below it: WinUI's `Expander`, expanding downwards.
- `static ColumnLayout RadioButtons(Func<int> selectedIndex, Action<int> select, params string[] labels)`: A group of radio buttons selecting an index, as WinUI's `RadioButtons` control: one column, 8 px apart, one `Tab` stop (the selected button, or the first if none is), and the up and down arrows move focus and select as they go (with `Control` held they only move focus), without wrapping, skipping disabled buttons.
- `static ColumnLayout RadioButtons(Func<int> selectedIndex, Action<int> select, string[] labels, Func<int, bool>? isEnabled)`: A group of radio buttons selecting an index, some of which may be disabled: as `FluentUI.RadioButtons`, with `isEnabled` saying which buttons can be chosen. A disabled button is greyed and skipped by `Tab` and the arrows.
- `static ColumnLayout ToggleSwitch(Func<bool> isOn, Action<bool> setOn)`: A toggle switch bound to a value, with WinUI's default "On" and "Off" labels: `ToggleSwitch(() => Wifi, v => Wifi = v)`.
- `static ColumnLayout ToggleSwitch(string? header, Func<bool> isOn, Action<bool> setOn, string? onContent = null, string? offContent = null)`: A toggle switch: WinUI's `ToggleSwitch`, a 40 x 20 track whose knob slides between off and on, with an optional header above and the state's label after it.
- `static ComboBoxNode<T, TKey> ComboBox<T, TKey>(Func<T?> selected, Action<T> select, Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, string> text, string? placeholder = null) where TKey : notnull`: A drop-down selection: WinUI's `ComboBox` (not editable). The box shows the selected item's text, or the placeholder; a click, `Enter`, `Space`, `F4` or `Alt`+`Down` opens the list.
- `static ComboBoxNode<string, string> ComboBox(Func<string?> selected, Action<string> select, string[] items, string? placeholder = null)`: A drop-down selection of strings, bound to the selected string (`null` for none).
- `static CommandBarNode CommandBar(CommandBarEntry[] primaryCommands, CommandBarEntry[]? secondaryCommands = null, Node? content = null, CommandBarLabelPosition labelPosition = CommandBarLabelPosition.Right)`: A Fluent 2 command toolbar: WinUI's `CommandBar`, with an optional start-side content slot, primary commands that overflow into a "More" menu when space is constrained, and optional secondary commands.
- `static CommandBarNode CommandBar(params CommandBarEntry[] primaryCommands)`: A Fluent 2 command toolbar from a variable list of primary commands: WinUI's `CommandBar`.
- `static DatePickerNode DatePicker(DateOnly initialDate, int minYear = 1900, int maxYear = 2100)`: An uncontrolled segmented date picker keeping its own date, starting at `initialDate`.
- `static DatePickerNode DatePicker(Func<DateOnly> date, Action<DateOnly> setDate, int minYear = 1900, int maxYear = 2100)`: A segmented Month | Day | Year date picker button opening a scrollable three-column flyout: WinUI's `DatePicker`.
- `static InfoBadgeNode InfoBadge(Func<int> value, InfoBadgeSeverity severity = InfoBadgeSeverity.Attention)`: A numeric info badge bound to a tracked value: automatically hidden while negative and formatted as `"99+"` above 99.
- `static InfoBadgeNode InfoBadge(InfoBadgeSeverity severity = InfoBadgeSeverity.Attention)`: A dot info badge: WinUI's `InfoBadge` in its 10 x 10 dot form.
- `static InfoBadgeNode InfoBadge(VectorPath icon, InfoBadgeSeverity severity = InfoBadgeSeverity.Attention)`: An icon info badge: a 16 x 16 pill holding a 10 x 10 icon.
- `static InfoBadgeNode InfoBadge(int value, InfoBadgeSeverity severity = InfoBadgeSeverity.Attention)`: A numeric info badge showing `value` (formatted as `"99+"` above 99, hidden below zero).
- `static KeyedTabViewNode<T, TKey> TabView<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, TabViewItem> tab, Func<TKey> selected, Action<TKey> select, Action<T, int>? move = null, Action? add = null) where TKey : notnull`: Tabs made from the application's own list: WinUI's `TabView` with an items source. The application removes a tab (its close button calls the `FluentUI.TabViewItem`'s close request), reorders the list (a tab dragged along the strip calls `move`) and adds to it (the add button calls `add`); the strip follows.
- `static NavigationViewItem NavigationViewItem(string key, string label, VectorPath? icon = null, InfoBadgeNode? badge = null, Func<bool>? isEnabled = null, params NavigationViewItem[] children)`: A selectable item for `FluentUI.NavigationView`.
- `static NavigationViewItemHeader NavigationViewItemHeader(string title)`: A section heading for `FluentUI.NavigationView`.
- `static NavigationViewItemSeparator NavigationViewItemSeparator()`: A horizontal (or vertical in top mode) divider line for `FluentUI.NavigationView`.
- `static NavigationViewNode NavigationView(Func<string?> selectedKey, Action<string> select, NavigationEntry[] items, Func<Node> content, NavigationEntry[]? footerItems = null, bool showBackButton = false, Action? onBack = null, bool showSettings = false, string settingsKey = "settings", NavigationPaneMode paneMode = NavigationPaneMode.Auto, Node? paneHeader = null, Node? autoSuggestBox = null, float compactThreshold = 640f, float expandedThreshold = 1008f, Func<bool>? isBackEnabled = null)`: A responsive navigation shell with collapsible pane, optional top mode, nested items, animated selection indicator, footer items, optional back and settings entries, and content frame: WinUI's `NavigationView`.
- `static Node InfoBar(InfoBarSeverity severity, string? title, string? message, Func<bool>? isOpen = null, Action? closed = null, Node? action = null)`: An info bar: WinUI's `InfoBar`. Shown while `isOpen` holds (always, if it is `null`); its close button, if `closed` is given, calls it so that the application closes it (WinUI sets `IsOpen` to false; here the application's state does).
- `static NumberBoxNode NumberBox(Func<double> value, Action<double> onChanged, double minimum = double.NegativeInfinity, double maximum = double.PositiveInfinity, double smallChange = 1, double largeChange = 10, string? numberFormat = null, NumberBoxSpinButtonPlacement spinButtonPlacement = NumberBoxSpinButtonPlacement.Inline, bool acceptsExpression = false, string? placeholder = null)`: A numeric input box: WinUI's `NumberBox`, bound two ways to a `System.Double` value.
- `static NumberBoxNode NumberBox(double initialValue = 0, double minimum = double.NegativeInfinity, double maximum = double.PositiveInfinity, double smallChange = 1, double largeChange = 10, string? numberFormat = null, NumberBoxSpinButtonPlacement spinButtonPlacement = NumberBoxSpinButtonPlacement.Inline, bool acceptsExpression = false, string? placeholder = null)`: A numeric input box holding its own value, starting at `initialValue` clamped to [`minimum`, `maximum`].
- `static PagerControlNode PagerControl(Func<int> numberOfPages, Func<int> selectedPageIndex, Action<int> selectPage, PagerControlDisplayMode displayMode = PagerControlDisplayMode.Auto, PagerControlButtonVisibility firstButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility previousButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility nextButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility lastButtonVisibility = PagerControlButtonVisibility.Visible, string? prefixText = null, string? suffixText = null)`: A pager control bound to a reactive page count and selection (WinUI's `PagerControl`): first/previous/next/last buttons around a combo box, number box, or numbered button panel.
- `static PagerControlNode PagerControl(int numberOfPages, Func<int> selectedPageIndex, Action<int> selectPage, PagerControlDisplayMode displayMode = PagerControlDisplayMode.Auto, PagerControlButtonVisibility firstButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility previousButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility nextButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility lastButtonVisibility = PagerControlButtonVisibility.Visible, string? prefixText = null, string? suffixText = null)`: A pager control with a fixed page count bound to `selectedPageIndex` and `selectPage`.
- `static PagerControlNode PagerControl(int numberOfPages, PagerControlDisplayMode displayMode = PagerControlDisplayMode.Auto, PagerControlButtonVisibility firstButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility previousButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility nextButtonVisibility = PagerControlButtonVisibility.Visible, PagerControlButtonVisibility lastButtonVisibility = PagerControlButtonVisibility.Visible, string? prefixText = null, string? suffixText = null)`: An uncontrolled pager control that keeps its own zero-based current page index starting at zero.
- `static PersonPictureNode PersonPicture(Func<ImageSource?> profilePicture, string? displayName = null, string? initials = null, float size = 48f, InfoBadgeNode? badge = null)`: A Fluent 2 / WinUI `PersonPicture` avatar whose image follows a tracked function `profilePicture`, falling back smoothly to initials or a person glyph while the source is `null`, loading, or failed.
- `static PersonPictureNode PersonPicture(string? displayName = null, ImageSource? profilePicture = null, string? initials = null, float size = 48f, InfoBadgeNode? badge = null)`: A Fluent 2 / WinUI `PersonPicture` avatar displaying `profilePicture` when available, otherwise `initials` or initials extracted from `displayName`, otherwise a person silhouette glyph, with an optional status `badge` overlaid at the bottom-end corner.
- `static PipsPagerNode PipsPager(Func<int> numberOfPages, Func<int> selectedPageIndex, Action<int> selectPage, int maxVisiblePips = 5, Orientation orientation = Orientation.Horizontal, PipsPagerButtonVisibility previousButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver, PipsPagerButtonVisibility nextButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver)`: A Fluent 2 / WinUI `PipsPager` displaying a sliding window of selectable page indicator pips with previous/next navigation buttons.
- `static PipsPagerNode PipsPager(Func<int> numberOfPages, int maxVisiblePips = 5, Orientation orientation = Orientation.Horizontal, PipsPagerButtonVisibility previousButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver, PipsPagerButtonVisibility nextButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver)`: An uncontrolled Fluent 2 / WinUI `PipsPager` with a tracked page count that tracks its own selected page index, starting at page `0`.
- `static PipsPagerNode PipsPager(int numberOfPages, Func<int> selectedPageIndex, Action<int> selectPage, int maxVisiblePips = 5, Orientation orientation = Orientation.Horizontal, PipsPagerButtonVisibility previousButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver, PipsPagerButtonVisibility nextButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver)`: A Fluent 2 / WinUI `PipsPager` with a fixed page count and externally bound active page index.
- `static PipsPagerNode PipsPager(int numberOfPages, int maxVisiblePips = 5, Orientation orientation = Orientation.Horizontal, PipsPagerButtonVisibility previousButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver, PipsPagerButtonVisibility nextButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver)`: An uncontrolled Fluent 2 / WinUI `PipsPager` with a fixed page count that tracks its own selected page index, starting at page `0`.
- `static ProgressBarNode ProgressBar(Func<bool>? showPaused = null, Func<bool>? showError = null)`: An indeterminate progress bar: WinUI's two bars, 40 % and 60 % of the width, sweeping across in a 2 s loop (`cubic-bezier(0.4, 0, 0.6, 1)`). Paused or in error it shows a full bar in the caution or critical colour that slides in from the start.
- `static ProgressBarNode ProgressBar(Func<double> value, double minimum = 0, double maximum = 100, Func<bool>? showPaused = null, Func<bool>? showError = null)`: A determinate progress bar: WinUI's `ProgressBar` showing a value between a minimum and a maximum.
- `static ProgressRingNode ProgressRing()`: An indeterminate progress ring: WinUI's `ProgressRing`, 32 px, an arc that grows to half the circle while it turns and shrinks from its tail, in a 2 s loop.
- `static ProgressRingNode ProgressRing(Func<double> value, double minimum = 0, double maximum = 100)`: A determinate progress ring: an arc from twelve o'clock, clockwise, as long as the value's share of the range. An increase sweeps over 2 s per full ring, linearly; a decrease jumps, as WinUI's does.
- `static RowLayout CheckBox(Func<bool> isChecked, Action<bool> setChecked)`: A two-state checkbox without a label, bound to a value: `CheckBox(() => Done, v => Done = v)`.
- `static RowLayout CheckBox(Func<bool?> state, Action<bool?> setState)`: A three-state checkbox without a label.
- `static RowLayout CheckBox(string? label, Func<bool> isChecked, Action<bool> setChecked)`: A two-state checkbox with a label, bound to a value: `CheckBox("Done", () => Done, v => Done = v)`.
- `static RowLayout CheckBox(string? label, Func<bool?> state, Action<bool?> setState)`: A three-state checkbox bound to a nullable value: checked, unchecked or indeterminate (`null`). A click cycles unchecked, checked, indeterminate, as WinUI's `IsThreeState` checkbox does.
- `static RowLayout RadioButton(string? label, Func<bool> isSelected, Action select)`: A radio button: WinUI's `RadioButton`, selected when `isSelected` says so and selecting with `select`. Radio buttons bound to one value form a group: `RadioButton("Red", () => Colour == Red, () => Colour = Red)`.
- `static RowLayout Tag(string label, VectorPath? icon = null, Action? onDismiss = null, TagAppearance appearance = TagAppearance.Filled)`: A compact Fluent 2 tag chip with a 12 px label, an optional 12 px leading icon, and an optional dismiss button.
- `static RowLayout ToggleTag(string label, Func<bool> isChecked, Action<bool> setChecked, VectorPath? icon = null, TagAppearance appearance = TagAppearance.Filled)`: A toggleable Fluent 2 tag chip bound to a boolean value, transitioning smoothly to the accent look when checked.
- `static SegmentedItem SegmentedItem(string label, VectorPath? icon = null, Func<bool>? isEnabled = null)`: Creates an item for `FluentUI.Segmented`.
- `static SegmentedNode Segmented(Func<int> selectedIndex, Action<int> select, params SegmentedItem[] items)`: A segmented control bound to `selectedIndex` and `select`: a single `Tab` stop with Left/Right and Home/End navigation (mirrored in right-to-left layout, `Control`+arrow moving focus without changing selection, disabled items skipped).
- `static SegmentedNode Segmented(params SegmentedItem[] items)`: An uncontrolled segmented control that keeps its own selection, starting at the first item.
- `static SelectorBarItem SelectorBarItem(string text, VectorPath? icon = null, Func<bool>? isEnabled = null)`: Creates an item for `FluentUI.SelectorBar`.
- `static SelectorBarNode SelectorBar(Func<int> selectedIndex, Action<int> select, params SelectorBarItem[] items)`: A selector bar bound to `selectedIndex` and `select`: a horizontal strip of items with a sliding bottom selection indicator and single-`Tab`-stop roving arrow navigation.
- `static SelectorBarNode SelectorBar(params SelectorBarItem[] items)`: An uncontrolled selector bar that keeps its own selection, starting at the first item.
- `static SemanticZoomNode SemanticZoom(Func<Node> zoomedInView, Func<Node> zoomedOutView, bool isZoomedInView = true)`: Creates an uncontrolled `Fluent.SemanticZoomNode` from parameterless view builders.
- `static SemanticZoomNode SemanticZoom(Func<SemanticZoomNode, Node> zoomedInView, Func<SemanticZoomNode, Node> zoomedOutView, bool isZoomedInView = true)`: Creates a Fluent 2 semantic zoom container (WinUI's `SemanticZoom`) switching between a detailed `zoomedInView` and a group index `zoomedOutView`. Both builders receive the `Fluent.SemanticZoomNode` so group headers and overview tiles can call `SemanticZoomNode.ZoomOut` and `SemanticZoomNode.ZoomIn` directly.
- `static SemanticZoomNode SemanticZoom(Func<bool> isZoomedInView, Action<bool> setIsZoomedInView, Func<Node> zoomedInView, Func<Node> zoomedOutView)`: Creates a controlled `Fluent.SemanticZoomNode` from parameterless view builders.
- `static SemanticZoomNode SemanticZoom(Func<bool> isZoomedInView, Action<bool> setIsZoomedInView, Func<SemanticZoomNode, Node> zoomedInView, Func<SemanticZoomNode, Node> zoomedOutView)`: Creates a controlled `Fluent.SemanticZoomNode` whose active view state is synchronized with caller state.
- `static SeparatorNode Separator(Orientation orientation = Orientation.Horizontal)`: A 1 px divider in `DividerStrokeColorDefault` (WindowText in high contrast), as WinUI's app-bar and menu separators draw: horizontal by default, filling the width it is given; vertical, the height. It is not focusable and takes no input.
- `static SettingsCardNode SettingsCard(string header, string? description = null, VectorPath? icon = null, Node? content = null, Action? onClick = null, VectorPath? actionIcon = null)`: A Fluent 2 settings card: WinUI Community Toolkit's `SettingsCard`, presenting a header, optional description, optional 20 px leading icon, optional trailing content control and optional click action.
- `static SettingsExpanderNode SettingsExpander(string header, Func<Node[]> items, string? description = null, VectorPath? icon = null, Node? headerContent = null, Func<bool>? isExpanded = null, Action<bool>? setExpanded = null)`: A Fluent 2 expandable settings card: WinUI Community Toolkit's `SettingsExpander`, whose header expands and collapses a vertical stack of child item rows separated by 1 px dividers.
- `static SettingsExpanderNode SettingsExpander(string header, Node[] items, string? description = null, VectorPath? icon = null, Node? headerContent = null, Func<bool>? isExpanded = null, Action<bool>? setExpanded = null)`: A Fluent 2 expandable settings card with a fixed array of child item rows: WinUI Community Toolkit's `SettingsExpander`.
- `static SliderNode Slider(Func<double> value, Action<double> setValue, double minimum = 0, double maximum = 100, double step = 1, Orientation orientation = Orientation.Horizontal, double tickFrequency = 0, TickPlacement ticks = TickPlacement.Inline, double? smallChange = null, double largeChange = 10, bool reversed = false)`: A slider: WinUI's `Slider`, bound to a value: `Slider(() => Volume, v => Volume = v)`.
- `static SplitButtonNode SplitButton(string label, Action onClick, Func<Node> flyoutContent, FlyoutPlacement placement = FlyoutPlacement.BottomStart)`: A split button whose primary half runs `onClick` and whose secondary chevron half opens a flyout: WinUI's `SplitButton`.
- `static SplitButtonNode SplitButton(string label, Action onClick, params MenuEntry[] items)`: A split button whose primary half runs `onClick` and whose secondary chevron half opens a menu: WinUI's `SplitButton`.
- `static SplitButtonNode ToggleSplitButton(string label, Func<bool> isChecked, Action<bool> setChecked, Func<Node> flyoutContent, FlyoutPlacement placement = FlyoutPlacement.BottomStart)`: A toggle split button whose primary half toggles a Boolean value and whose secondary chevron half opens a flyout: WinUI's `ToggleSplitButton`.
- `static SplitButtonNode ToggleSplitButton(string label, Func<bool> isChecked, Action<bool> setChecked, params MenuEntry[] items)`: A toggle split button whose primary half toggles a Boolean value and whose secondary chevron half opens a menu: WinUI's `ToggleSplitButton`.
- `static SplitViewNode SplitView(Func<bool> isPaneOpen, Action<bool> setPaneOpen, Node pane, Node content, SplitViewDisplayMode displayMode = SplitViewDisplayMode.Overlay, SplitViewPanePlacement panePlacement = SplitViewPanePlacement.Start, float openPaneLength = 320f, float compactPaneLength = 48f, bool dimContentInOverlay = false)`: A split view bound to `isPaneOpen` and `setPaneOpen`: a pane beside or over main content in overlay, inline, compact overlay, or compact inline mode (WinUI's `SplitView`).
- `static SplitViewNode SplitView(Node pane, Node content, bool initiallyOpen = false, SplitViewDisplayMode displayMode = SplitViewDisplayMode.Overlay, SplitViewPanePlacement panePlacement = SplitViewPanePlacement.Start, float openPaneLength = 320f, float compactPaneLength = 48f, bool dimContentInOverlay = false)`: An uncontrolled split view that keeps its own open state.
- `static StackLayout AccentButton(Func<string> label)`: A button with a tracked label for a flyout or menu.
- `static StackLayout AccentButton(Func<string> label, Action onClick)`: An accent button with a label that follows the state it reads.
- `static StackLayout AccentButton(Func<string> label, Command command)`: A button with a tracked label and a command.
- `static StackLayout AccentButton(Func<string> label, Func<CancellationToken, Task> onClick)`: A button with a tracked label and a cancellable asynchronous handler.
- `static StackLayout AccentButton(Func<string> label, Func<Task> onClick)`: A button with a tracked label and an asynchronous handler.
- `static StackLayout AccentButton(string label)`: An accent button with no action of its own, for one that opens a flyout or a menu.
- `static StackLayout AccentButton(string label, Action onClick)`: A push button in Fluent's accent look: filled with the accent colour, for the primary action.
- `static StackLayout AccentButton(string label, Command command)`: An accent push button that executes a command and is enabled exactly while the command can execute.
- `static StackLayout AccentButton(string label, Func<CancellationToken, Task> onClick)`: An accent push button whose click handler is asynchronous and takes a cancellation token.
- `static StackLayout AccentButton(string label, Func<Task> onClick)`: An accent push button whose click handler is asynchronous.
- `static StackLayout Button(Func<string> label)`: A button with a tracked label for a flyout or menu.
- `static StackLayout Button(Func<string> label, Action onClick)`: A standard button with a label that follows the state it reads.
- `static StackLayout Button(Func<string> label, Command command)`: A button with a tracked label and a command.
- `static StackLayout Button(Func<string> label, Func<CancellationToken, Task> onClick)`: A button with a tracked label and a cancellable asynchronous handler.
- `static StackLayout Button(Func<string> label, Func<Task> onClick)`: A button with a tracked label and an asynchronous handler.
- `static StackLayout Button(string label)`: A push button with no action of its own, for one that opens what is attached to it: `Button("Options").Flyout(...)`, `Button("File").MenuFlyout(...)`.
- `static StackLayout Button(string label, Action onClick)`: A push button with a text label in Fluent's standard look.
- `static StackLayout Button(string label, Command command)`: A push button that executes a command and is enabled exactly while the command can execute.
- `static StackLayout Button(string label, Func<CancellationToken, Task> onClick)`: A push button whose click handler is asynchronous and takes a cancellation token.
- `static StackLayout Button(string label, Func<Task> onClick)`: A push button whose click handler is asynchronous.
- `static StackLayout DropDownButton(string label, VectorPath? icon, params MenuEntry[] items)`: A standard push button with an optional 16 px leading icon, a label and a trailing 12 px chevron that opens a menu: WinUI's `DropDownButton`.
- `static StackLayout DropDownButton(string label, params MenuEntry[] items)`: A standard push button with a trailing chevron that opens a menu: WinUI's `DropDownButton`.
- `static StackLayout HyperlinkButton(string label, Action onClick)`: A button that looks like a link: WinUI's `HyperlinkButton`, accent-coloured text on a background that shows only under the pointer, with the pointing-hand cursor.
- `static StackLayout IconButton(VectorPath icon, string name)`: An icon button with no action of its own, for one that opens a flyout or a menu attached to it.
- `static StackLayout IconButton(VectorPath icon, string name, Action onClick)`: A push button with an icon and no label, in Fluent's standard look.
- `static StackLayout RepeatButton(string label, Action onClick)`: A button that clicks repeatedly while it is held: WinUI's `RepeatButton`, in the standard button's look. It clicks at once when pressed, again after 500 ms and then every 33 ms (WinUI's `Delay` and `Interval`) while the pointer stays over it, or while `Space` is held.
- `static StackLayout SubtleButton(Func<string> label)`: A button with a tracked label for a flyout or menu.
- `static StackLayout SubtleButton(Func<string> label, Action onClick)`: A subtle button with a label that follows the state it reads.
- `static StackLayout SubtleButton(Func<string> label, Command command)`: A button with a tracked label and a command.
- `static StackLayout SubtleButton(Func<string> label, Func<CancellationToken, Task> onClick)`: A button with a tracked label and a cancellable asynchronous handler.
- `static StackLayout SubtleButton(Func<string> label, Func<Task> onClick)`: A button with a tracked label and an asynchronous handler.
- `static StackLayout SubtleButton(string label)`: A subtle button with no action of its own, for one that opens a flyout or a menu.
- `static StackLayout SubtleButton(string label, Action onClick)`: A push button in Fluent's subtle look: transparent until the pointer is over it.
- `static StackLayout SubtleButton(string label, Command command)`: A subtle push button that executes a command and is enabled exactly while the command can execute.
- `static StackLayout SubtleButton(string label, Func<CancellationToken, Task> onClick)`: A subtle push button whose click handler is asynchronous and takes a cancellation token.
- `static StackLayout SubtleButton(string label, Func<Task> onClick)`: A subtle push button whose click handler is asynchronous.
- `static StackLayout SubtleIconButton(VectorPath icon, string name)`: A subtle icon button with no action of its own, for one that opens a flyout or a menu ("More options").
- `static StackLayout SubtleIconButton(VectorPath icon, string name, Action onClick)`: An icon button in Fluent's subtle look, transparent until the pointer is over it: a toolbar's or a find bar's.
- `static StackLayout ToggleButton(string label, Func<bool> isChecked, Action<bool> setChecked)`: A button that stays pressed: WinUI's `ToggleButton`, bound to a value. Unchecked it looks like `FluentUI.Button`; checked, like `FluentUI.AccentButton`.
- `static StackLayout ToggleButton(string label, Func<bool?> state, Action<bool?> setState)`: A three-state toggle button: a click cycles unchecked, checked, indeterminate (which looks unchecked).
- `static StackLayout ToggleIconButton(VectorPath icon, string name, Func<bool> isChecked, Action<bool> setChecked)`: A toggle button with an icon and no label: a find bar's "Match case", a toolbar's "Bold". It looks and behaves as `FluentUI.ToggleButton`: unchecked as the standard button, checked as the accent one.
- `static TabViewItem TabViewItem(string header, Func<Node> content, Action? onClose = null)`: A tab of `FluentUI.TabView`.
- `static TabViewNode TabView(Func<int> selectedIndex, Action<int> select, params TabViewItem[] tabs)`: WinUI's `TabView` in its simple form: a strip of tab headers above the selected tab's content.
- `static TabViewNode TabView(params TabViewItem[] tabs)`: Tabs that keep their own selection, the first selected at first.
- `static TeachingTipNode TeachingTip(string? title = null, string? subtitle = null, Node? target = null, Node? heroContent = null, VectorPath? icon = null, string? actionButtonContent = null, Action? onActionClick = null, string? closeButtonContent = null, Action? onCloseClick = null, TeachingTipPlacement placement = TeachingTipPlacement.Auto, TeachingTipTailVisibility tailVisibility = TeachingTipTailVisibility.Auto, bool isLightDismissEnabled = false, Func<bool>? isOpen = null, Action? onClosed = null)`: A contextual teaching tip: WinUI's `TeachingTip`, shown in an overlay popup pointing at `target` (or anchored at the bottom centre of the host window when `target` is `null`).
- `static TimePickerNode TimePicker(Func<TimeOnly> time, Action<TimeOnly> setTime, bool use24HourClock, int minuteIncrement = 1)`: A controlled time picker with an explicit choice of clock.
- `static TimePickerNode TimePicker(Func<TimeOnly> time, Action<TimeOnly> setTime, bool? use24HourClock = null, int minuteIncrement = 1)`: A segmented Hour | Minute (| AM/PM) time picker button opening a scrollable column flyout: WinUI's `TimePicker`.
- `static TimePickerNode TimePicker(TimeOnly initialTime, bool use24HourClock, int minuteIncrement = 1)`: An uncontrolled time picker with an explicit choice of clock.
- `static TimePickerNode TimePicker(TimeOnly initialTime, bool? use24HourClock = null, int minuteIncrement = 1)`: An uncontrolled segmented time picker keeping its own time, starting at `initialTime`.
- `static TitleBarNode TitleBar(Func<string> title, string? subtitle = null, Node? icon = null, Node? content = null, Node? rightHeader = null, Action? onBack = null, Func<bool>? isBackEnabled = null, Action? onPaneToggle = null)`: A custom window title bar whose title follows a tracked function: WinUI's `TitleBar`.
- `static TitleBarNode TitleBar(string? title = null, string? subtitle = null, Node? icon = null, Node? content = null, Node? rightHeader = null, Action? onBack = null, Func<bool>? isBackEnabled = null, Action? onPaneToggle = null)`: A custom window title bar: WinUI's `TitleBar`, with drag strip, optional navigation buttons, icon, title, subtitle, center content, right header, dynamic system button insets, and caption buttons where the system does not draw them.


## FlyoutStyles

`static class FlyoutStyles`

The looks shared by the overlay controls (flyouts, menus, drop-downs, tooltips): WinUI's `FlyoutPresenter` resources (`FlyoutPresenter_themeresources.xaml`) and the in-app acrylic brush they name (`AcrylicBrush_themeresources.xaml`).

**Fields**

- `const float SurfaceMargin = 28f`: The room around a flyout's content for its shadow (depth 32: blur 17 and offset 8 by WinUI's recipe, and the ambient shadow), with some to spare.
- `const float TargetGap = 4f`: The gap between a flyout and its target (WinUI's `FlyoutMargin`, 4).
- `static readonly Backdrop FlyoutBackdrop`: What shows behind a flyout and a drop-down's list, each system's material for that kind of surface. Windows: acrylic (Source: `FlyoutPresenter_themeresources.xaml` and `ComboBox_themeresources.xaml`, `AcrylicInAppFillColorDefaultBrush`). macOS: regular Liquid Glass (Source: Apple's Human Interface Guidelines, "Materials": "use the regular variant ... when components have a significant amount of text, such as alerts, sidebars, or popovers"; "Adopting Liquid Glass": popovers adopt it). iOS: regular Liquid Glass, as UIKit's popovers and menus have it (Source: "Adopting Liquid Glass": popovers and menus adopt it). Linux: the compositor's blur.
- `static readonly Backdrop MenuBackdrop`: What shows behind a menu, each system's material for menus. Windows: acrylic (Source: `MenuFlyout_themeresources.xaml`, `MenuFlyoutSystemBackdrop`, a `DesktopAcrylicBackdrop`, with the `AcrylicBackgroundFillColorDefaultBrush` tint). macOS: regular Liquid Glass (Source: "Adopting Liquid Glass", "Menus and toolbars": menus "adopt Liquid Glass"). iOS: regular Liquid Glass, as UIKit's context and pop-up menus have it (the same source). Linux: the compositor's blur.
- `static readonly ColorToken Background`: Source: `AcrylicBrush_themeresources.xaml`, `AcrylicInAppFillColorDefaultBrush`'s fallback colour: `#F9F9F9` light, `#2C2C2C` dark, Window in high contrast. Painted only where the system material is not shown.
- `static readonly ColorToken Border`: `FlyoutBorderThemeBrush`: `SurfaceStrokeColorFlyout`, WindowText in high contrast.
- `static readonly ColorToken Foreground`: The flyout's text: `TextFillColorPrimary`, WindowText in high contrast.

**Properties**

- `static Style Presenter { get; }`: The presenter: the fallback fill inside a 1 px border, radius 8 (`OverlayCornerRadius`), depth 32. WinUI's high-contrast border is 2 px; here it is 1 px in every theme, since a style cannot change a width by theme.


## HyperlinkButtonStyles

`static class HyperlinkButtonStyles`

The look of `FluentUI.HyperlinkButton`, from `HyperlinkButton_themeresources.xaml`.

**Fields**

- `static readonly ColorToken BackgroundPointerOver`: `HyperlinkButtonBackgroundPointerOver`: `SubtleFillColorSecondary`; transparent in high contrast.
- `static readonly ColorToken BackgroundPressed`: `HyperlinkButtonBackgroundPressed`: `SubtleFillColorTertiary`; transparent in high contrast.
- `static readonly ColorToken Foreground`: `HyperlinkButtonForeground`: `AccentTextFillColorPrimary`; Hotlight in high contrast.
- `static readonly ColorToken ForegroundDisabled`: `HyperlinkButtonForegroundDisabled`: `AccentTextFillColorDisabled`; GrayText in high contrast.
- `static readonly ColorToken ForegroundPointerOver`: `HyperlinkButtonForegroundPointerOver`: `AccentTextFillColorSecondary`; WindowText in high contrast.
- `static readonly ColorToken ForegroundPressed`: `HyperlinkButtonForegroundPressed`: `AccentTextFillColorTertiary`; Highlight in high contrast.

**Properties**

- `static Style Standard { get; }`: The style: button padding (`ButtonPadding` plus the transparent 1 px border), radius 4, the pointing hand, the 83 ms background fade, the focus visual.


## InfoBadgeNode

`sealed class InfoBadgeNode : Layout`

A compact status badge: WinUI's `InfoBadge`, shown as a dot, a numeric value (formatted as `"99+"` above 99 and hidden below zero), or an icon. Made by `FluentUI.InfoBadge` and its overloads.

**Constructors**

None that is public or protected.

**Properties**

- `InfoBadgeSeverity Severity { get; }`: The severity that picks the badge's colours.
- `VectorPath? Glyph { get; }`: The icon path if in icon mode, else `null`.
- `int? Value { get; }`: The numeric value if in value mode, else `null`; tracked when bound to a function.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)


## InfoBadgeSeverity

`enum InfoBadgeSeverity : byte`

The urgency or status of an `Fluent.InfoBadgeNode`, which picks its background and foreground colours.

**Fields**

- `Attention = 0`: Attention: the theme's accent colour.
- `Caution = 3`: Caution: amber.
- `Critical = 4`: Critical: red.
- `Informational = 1`: Informational: solid neutral fill.
- `Success = 2`: Success: green.


## InfoBadgeStyles

`static class InfoBadgeStyles`

The looks of `FluentUI.InfoBadge`, from WinUI's `InfoBadge_themeresources.xaml`.

**Fields**

- `const float DotSize = 10f`: The dot badge's diameter, in logical pixels.
- `const float IconGlyphSize = 10f`: The glyph side length inside an icon badge, in logical pixels.
- `const float PillSize = 16f`: The value and icon badges' minimum side length, in logical pixels.
- `static readonly ColorToken AttentionBackground`: Attention badge background: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly ColorToken AttentionForeground`: Attention badge foreground: `TextOnAccentFillColorPrimary`, HighlightText in high contrast.
- `static readonly ColorToken CautionBackground`: Caution badge background: `SystemFillColorCaution`, Highlight in high contrast.
- `static readonly ColorToken CriticalBackground`: Critical badge background: `SystemFillColorCritical`, Highlight in high contrast.
- `static readonly ColorToken InformationalBackground`: Informational badge background: `SystemFillColorSolidNeutral`, WindowText in high contrast.
- `static readonly ColorToken SeverityForeground`: Severity badge foreground for non-attention severities: `TextFillColorInverse`, HighlightText in high contrast.
- `static readonly ColorToken SuccessBackground`: Success badge background: `SystemFillColorSuccess`, Highlight in high contrast.

**Properties**

- `static Style Dot { get; }`: A dot badge: a 10 x 10 pill (radius 5).
- `static Style Icon { get; }`: An icon badge: a 16 x 16 pill (radius 8).
- `static Style Value { get; }`: A numeric value badge: pill radius 8, horizontal padding 4, 11 px semibold text.

**Methods**

- `static ColorToken Background(InfoBadgeSeverity severity)`: The background colour token for a severity.
- `static ColorToken Foreground(InfoBadgeSeverity severity)`: The foreground colour token for a severity.


## InfoBarNode

`sealed class InfoBarNode : Layout, ISemanticBehaviour`

An info bar: WinUI's `InfoBar`, an inline message of a severity with a title, a message, an optional action and a close button. Made by `FluentUI.InfoBar`.

**Constructors**

None that is public or protected.

**Properties**

- `InfoBarSeverity Severity { get; }`: The severity.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `string? Message { get; }`: The message, if any.
- `string? Title { get; }`: The title, if any.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)


## InfoBarSeverity

`enum InfoBarSeverity : byte`

How serious an info bar's or a toast's message is; it picks the colours and the icon.

**Fields**

- `Error = 3`: An error: red.
- `Informational = 0`: Information: the accent colour.
- `Success = 1`: Success: green.
- `Warning = 2`: A warning: amber.


## InfoBarStyles

`static class InfoBarStyles`

The looks of info bars, from WinUI's `InfoBar_themeresources.xaml`.

**Fields**

- `static readonly ColorToken Border`: `InfoBarBorderBrush`: `CardStrokeColorDefault`, ButtonText in high contrast.
- `static readonly ColorToken ErrorBackground`: (Inherited documentation.)
- `static readonly ColorToken ErrorIcon`: (Inherited documentation.)
- `static readonly ColorToken Foreground`: The title and message: `TextFillColorPrimary`, WindowText in high contrast.
- `static readonly ColorToken IconGlyph`: The glyph on the icon's circle: `TextFillColorInverse`, HighlightText in high contrast.
- `static readonly ColorToken InformationalBackground`: Backgrounds per severity (`SystemFillColor*Background`), Window in high contrast.
- `static readonly ColorToken InformationalIcon`: The icon's circle per severity (`SystemFillColorAttention`, `Success`, `Caution`, `Critical`), Highlight in high contrast.
- `static readonly ColorToken SuccessBackground`: (Inherited documentation.)
- `static readonly ColorToken SuccessIcon`: (Inherited documentation.)
- `static readonly ColorToken WarningBackground`: (Inherited documentation.)
- `static readonly ColorToken WarningIcon`: (Inherited documentation.)

**Properties**

- `static Style CloseButton { get; }`: The close button: 38 x 38, the subtle button's fills.

**Methods**

- `static ColorToken Background(InfoBarSeverity severity)`: The background for a severity.
- `static ColorToken IconBackground(InfoBarSeverity severity)`: The icon's circle for a severity.


## KeyedTabViewNode<T, TKey>

`sealed class KeyedTabViewNode<T, TKey> : Layout, ISemanticBehaviour where TKey : notnull`

The tabs made by `FluentUI.TabView`.

**Constructors**

None that is public or protected.

**Fields**

- `const float DefaultTearOutThreshold = 40f`: The default vertical distance outside the tab strip that begins tearing a tab out, in logical pixels.

**Properties**

- `Node? AddButton { get; }`: The add button, if there is one.
- `Node[] Headers { get; }`: The tab headers in order, for tests and styling.
- `bool IsTearingOut { get; }`: Whether a tab is currently being dragged past the tear-out threshold outside the strip.
- `int SelectedIndex { get; }`: The index of the selected tab, or -1.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnStateSourceChanged()`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## MenuBarStyles

`static class MenuBarStyles`

The looks of menu bars, from WinUI's `MenuBar_themeresources.xaml` and `MenuBarItem_themeresources.xaml`.

**Fields**

- `const float MinHeight = 40f`: The menu bar's minimum height (`MenuBarHeight`).
- `static readonly StateTokens ItemBackground`: Top-level item background: transparent, the subtle fills under the pointer and pressed/open; Highlight in high contrast.
- `static readonly StateTokens ItemForeground`: Top-level item text: primary, disabled; ButtonText, HighlightText, HighlightText, GrayText in high contrast.

**Properties**

- `static Insets ItemPadding { get; }`: Padding inside each top-level menu item.
- `static Style Item { get; }`: A closed top-level menu bar item: radius 4, padding 12, 6, 12, 7, subtle fills, 83 ms background transition, and keyboard focus visual.
- `static Style OpenItem { get; }`: A top-level menu bar item while its menu popup is open: the pressed/selected subtle fill.


## MenuStyles

`static class MenuStyles`

The looks of menus, from WinUI's `MenuFlyout_themeresources.xaml`.

**Fields**

- `static readonly ColorToken SeparatorFill`: The separator: `DividerStrokeColorDefault`, WindowText in high contrast.
- `static readonly StateTokens ItemBackground`: Item background: transparent, the subtle fills under the pointer and pressed; Highlight in high contrast.
- `static readonly StateTokens ItemForeground`: Item text: primary, disabled; ButtonText, HighlightText, HighlightText, GrayText in high contrast.
- `static readonly StateTokens Secondary`: Accelerator text and the chevron: secondary text (WindowText, HighlightText, HighlightText, GrayText in high contrast).

**Properties**

- `static Style Item { get; }`: An item: radius 4, padding 11, 4, 11, 5 (WinUI's narrow padding for mouse, pen and keyboard), its fill and text per state; keyboard focus shows the pointer-over fill and the focus visual.
- `static Style Presenter { get; }`: The presenter: as a flyout's (`FlyoutStyles.Presenter`).
- `static Style Separator { get; }`: A separator: 1 px high.


## NavigationEntry

`abstract class NavigationEntry`

Base class for entries in a `Fluent.NavigationViewNode`: an item, a section header, or a separator.

**Constructors**

None that is public or protected.


## NavigationPaneMode

`enum NavigationPaneMode : byte`

How a `Fluent.NavigationViewNode` arranges and adapts its navigation pane.

**Fields**

- `Auto = 0`: Adapts automatically between expanded, compact, and minimal left panes based on available width.
- `Left = 1`: Always displays the navigation pane on the start side, toggling inline between expanded and compact.
- `LeftCompact = 2`: Displays a compact icon-only pane on the start side that opens as an expanded overlay pane when toggled.
- `Top = 3`: Displays top-level navigation items in a horizontal bar above the content.


## NavigationViewItem

`sealed class NavigationViewItem : NavigationEntry`

A selectable navigation destination (optionally containing nested child items) in a `Fluent.NavigationViewNode`.

**Constructors**

- `NavigationViewItem(string key, string label, VectorPath? icon = null, InfoBadgeNode? badge = null, Func<bool>? isEnabled = null, params NavigationViewItem[] children)`: Creates a navigation item.

**Properties**

- `Func<bool>? IsEnabled { get; }`: Whether the item is enabled; tracked. `null` for always enabled.
- `InfoBadgeNode? Badge { get; }`: The optional badge node shown at the trailing edge of the item.
- `NavigationViewItem[]? Children { get; }`: Nested child items under this item, or `null` if none.
- `VectorPath? Icon { get; }`: The optional 16 px icon path.
- `string Key { get; }`: The unique key identifying this destination.
- `string Label { get; }`: The display label.


## NavigationViewItemHeader

`sealed class NavigationViewItemHeader : NavigationEntry`

A section heading separating groups of items in a `Fluent.NavigationViewNode`.

**Constructors**

- `NavigationViewItemHeader(string title)`: Creates a navigation section header.

**Properties**

- `string Title { get; }`: The section heading text.


## NavigationViewItemSeparator

`sealed class NavigationViewItemSeparator : NavigationEntry`

A divider line separating groups of items in a `Fluent.NavigationViewNode`.

**Constructors**

- `NavigationViewItemSeparator()`: Creates a navigation separator.


## NavigationViewNode

`sealed class NavigationViewNode : Layout`

A responsive navigation shell: WinUI's `NavigationView`. Made by `FluentUI.NavigationView`.

**Constructors**

None that is public or protected.

**Properties**

- `NavigationPaneMode PaneMode { get; }`: The pane display mode configured for this navigation view.
- `Node? PaneResizeGrip { get; }`: The grip at the open pane's end edge that resizes it, once the pane is resizable; for tests and styling.
- `bool IsPaneOpen { get; set; }`: Whether the navigation pane is open; tracked.
- `bool IsPaneToggleButtonVisible { get; set; }`: Whether the pane shows its own toggle button; tracked. Hidden, the pane opens and closes through `NavigationViewNode.TogglePane` or `NavigationViewNode.IsPaneOpen` alone, from a button elsewhere (a title bar's, say). A minimal pane's header strip, left with nothing in it, takes no room. Top mode has no toggle button.
- `float CompactThreshold { get; }`: The minimum width for compact mode when `NavigationViewNode.PaneMode` is `NavigationPaneMode.Auto`.
- `float ExpandedThreshold { get; }`: The minimum width for expanded mode when `NavigationViewNode.PaneMode` is `NavigationPaneMode.Auto`.
- `float OpenPaneLength { get; set; }`: The pane's width when open, in logical pixels; tracked. It is more than `NavigationViewStyles.CompactPaneWidth` and starts at `NavigationViewStyles.ExpandedPaneWidth`. An open pane takes a new width at once, and dragging the grip of a resizable pane writes it. Top mode has no pane to size.
- `string? PaneAccessibleName { get; set; }`: What assistive technologies call the pane, a navigation landmark ("Sections"), at the side or at the top; tracked. A window with several navigation landmarks (a pager or a breadcrumb bar in the page) names each, so that a screen reader's list of landmarks tells them apart.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `void MakePaneResizable(float minimumLength, float maximumLength)`: Lets the user resize the open pane between two widths: a 9 px grip at its end edge shows the column resize cursor and is dragged, and takes focus, where the keyboard is `.Adjustable`'s: the arrow keys move the edge to the next multiple of 8 px (left and right mirrored in right-to-left layout) and `Home` and `End` take it to the limits. The width is `NavigationViewNode.OpenPaneLength`. Does nothing in top mode.
- `void TogglePane()`: Opens the pane when it is closed and closes it when it is open, as its toggle button does.


## NavigationViewStyles

`static class NavigationViewStyles`

The looks of `Fluent.NavigationViewNode`, from WinUI's `NavigationView_themeresources.xaml`.

**Fields**

- `const float CompactPaneWidth = 48f`: The navigation pane's width when compact (icons only), in logical pixels.
- `const float ExpandedPaneWidth = 280f`: The navigation pane's width when expanded, in logical pixels.
- `const float ItemHeight = 36f`: The height of a navigation item row, in logical pixels.
- `const float MinimalHeaderHeight = 40f`: The minimal mode header strip height, in logical pixels.
- `const float PillLength = 16f`: The resting length of the selection indicator pill, in logical pixels.
- `const float PillRadius = 1.5f`: The corner radius of the selection indicator pill, in logical pixels.
- `const float PillThickness = 3f`: The thickness of the selection indicator pill, in logical pixels.
- `const float TopBarHeight = 48f`: The top navigation strip's height in `NavigationPaneMode.Top`, in logical pixels.
- `static readonly ColorToken ContentBackground`: Content host fill: `LayerFillColorDefault`, Window in high contrast.
- `static readonly ColorToken ContentBorder`: Content host border: `CardStrokeColorDefault`, WindowText in high contrast.
- `static readonly ColorToken HeaderForeground`: Section header foreground: `TextFillColorSecondary`, WindowText in high contrast.
- `static readonly ColorToken OverlayPaneBackground`: Overlay pane background in compact/minimal modes: `SolidBackgroundFillColorBase`, Window in high contrast.
- `static readonly ColorToken OverlayPaneBorder`: Overlay pane border: `SurfaceStrokeColorFlyout`, WindowText in high contrast.
- `static readonly ColorToken SelectionIndicator`: Selection indicator pill fill: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly StateTokens ItemBackground`: Unselected navigation item backgrounds: transparent, subtle secondary on hover, subtle tertiary when pressed.
- `static readonly StateTokens ItemForeground`: Unselected navigation item foregrounds: primary, secondary pressed, disabled.
- `static readonly StateTokens SelectedItemBackground`: Selected navigation item backgrounds: subtle secondary at rest, subtle tertiary on hover and press.
- `static readonly StateTokens SelectedItemForeground`: Selected navigation item foregrounds.

**Properties**

- `static Style ContentFrame { get; }`: Content host in left modes: `LayerFillColorDefault`, 1 px top-start card border, and 8 px top-start radius.
- `static Style FlatContentFrame { get; }`: Content host in minimal and top modes: `LayerFillColorDefault` with a 1 px top border.
- `static Style Item { get; }`: An unselected navigation item: radius 4, subtle fills, 83 ms transition, and keyboard focus visual.
- `static Style OverlayPane { get; }`: Overlay pane look when opened over content in compact or minimal mode.
- `static Style PaneButton { get; }`: Pane navigation buttons (back and hamburger toggle): subtle fills, radius 4, 83 ms transition, and keyboard focus visual.
- `static Style SelectedItem { get; }`: A selected navigation item: secondary subtle fill at rest, tertiary on hover/press.


## NumberBoxNode

`sealed class NumberBoxNode : Layout, ISemanticBehaviour`

A numeric input box: WinUI's `NumberBox`, supporting formatted display, clamping, optional arithmetic expressions, keyboard stepping, mouse-wheel stepping, and inline or compact spin buttons. Made by `FluentUI.NumberBox`.

**Constructors**

None that is public or protected.

**Properties**

- `Node? DownButton { get; }`: The inline decrement button in `NumberBoxSpinButtonPlacement.Inline` mode, or `null` otherwise.
- `Node? UpButton { get; }`: The inline increment button in `NumberBoxSpinButtonPlacement.Inline` mode, or `null` otherwise.
- `NumberBoxSpinButtonPlacement SpinButtonPlacement { get; }`: Where the spin buttons are placed.
- `PopupNode? Popup { get; }`: The floating spin-button popup in `NumberBoxSpinButtonPlacement.Compact` mode, or `null` otherwise.
- `TextEditorNode Field { get; }`: The underlying single-line text field.
- `bool AcceptsExpression { get; }`: Whether arithmetic expressions (such as `2 * (3 + 4)`) are evaluated when committed.
- `double LargeChange { get; }`: The increment or decrement applied by `Page Up` and `Page Down`.
- `double Maximum { get; }`: The largest allowed value.
- `double Minimum { get; }`: The smallest allowed value.
- `double SmallChange { get; }`: The increment or decrement applied by spin buttons, arrow keys and the scroll wheel.
- `double Value { get; }`: The current numeric value; reading it is tracked.
- `string? NumberFormat { get; }`: The standard or custom numeric format string applied with `CultureInfo.InvariantCulture`, or `null` for general formatting.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)


## NumberBoxSpinButtonPlacement

`enum NumberBoxSpinButtonPlacement : byte`

Where a `Fluent.NumberBoxNode` places its increment and decrement spin buttons.

**Fields**

- `Compact = 1`: A floating popup with stacked up and down buttons appears beside the box's end edge while focused.
- `Hidden = 0`: No spin buttons are shown; the value is edited by typing, arrow/page keys or the scroll wheel.
- `Inline = 2`: Up and down repeat buttons sit inline beside the box's end edge.


## NumberBoxStyles

`static class NumberBoxStyles`

The looks and geometry of a `Fluent.NumberBoxNode`'s spin buttons, from WinUI's `NumberBox_themeresources.xaml`.

**Fields**

- `const float CompactButtonHeight = 28f`: The height of each button in the compact spin popup, in logical pixels.
- `const float CompactButtonWidth = 34f`: The width of each button in the compact spin popup, in logical pixels.
- `const float CompactPopupPadding = 4f`: The padding inside the compact spin popup presenter, in logical pixels.
- `const float GlyphSize = 12f`: The side length of the chevron glyph inside a spin button, in logical pixels.
- `const float InlineGap = 4f`: The gap between the text field and inline spin buttons, in logical pixels.
- `const float SpinButtonGap = 2f`: The gap between the up and down spin buttons, in logical pixels.
- `const float SpinButtonWidth = 30f`: The width of an inline spin button, in logical pixels (matching `Fuju.TextFieldButton`).
- `static readonly ColorToken SpinButtonBackground`: Spin button background at rest: `SubtleFillColorTransparent`, Transparent in high contrast.
- `static readonly ColorToken SpinButtonBackgroundDisabled`: Spin button background while disabled: `SubtleFillColorTransparent`, Transparent in high contrast.
- `static readonly ColorToken SpinButtonBackgroundPointerOver`: Spin button background under the pointer: `SubtleFillColorSecondary`, Highlight in high contrast.
- `static readonly ColorToken SpinButtonBackgroundPressed`: Spin button background while pressed: `SubtleFillColorTertiary`, Highlight in high contrast.
- `static readonly ColorToken SpinButtonForeground`: Spin button glyph colour at rest: `TextFillColorSecondary`, ButtonText in high contrast.
- `static readonly ColorToken SpinButtonForegroundDisabled`: Spin button glyph colour while disabled: `TextFillColorDisabled`, GrayText in high contrast.
- `static readonly ColorToken SpinButtonForegroundPointerOver`: Spin button glyph colour under the pointer: `TextFillColorSecondary`, HighlightText in high contrast.
- `static readonly ColorToken SpinButtonForegroundPressed`: Spin button glyph colour while pressed: `TextFillColorTertiary`, HighlightText in high contrast.

**Properties**

- `static Style SpinButton { get; }`: The subtle button style used by inline and compact spin buttons.


## PagerControlButtonVisibility

`enum PagerControlButtonVisibility : byte`

When one of a `Fluent.PagerControlNode`'s first, previous, next, or last buttons is shown.

**Fields**

- `Hidden = 2`: Never shown and takes no layout space.
- `HiddenOnEdge = 1`: Hidden when at the edge where navigation in that direction is unavailable.
- `Visible = 0`: Always shown, disabled when at the edge.


## PagerControlDisplayMode

`enum PagerControlDisplayMode : byte`

How a `Fluent.PagerControlNode` lets the user pick a page number.

**Fields**

- `Auto = 0`: Uses a combo box up to `PagerControlStyles.AutoComboBoxThreshold` pages and a number box beyond that.
- `ButtonPanel = 1`: Shows numbered page buttons between the previous and next navigation buttons.
- `ComboBox = 2`: Shows a drop-down combo box listing all page numbers.
- `NumberBox = 3`: Shows a numeric spin box for typing or stepping to a page number.


## PagerControlNode

`sealed class PagerControlNode : Layout`

A Fluent 2 pager control made by `FluentUI.PagerControl`: first/previous/next/last navigation buttons paired with a combo box, number box, or numbered button panel (WinUI's `PagerControl`).

**Constructors**

None that is public or protected.

**Properties**

- `ComboBoxNode<string, string> ComboBoxSelector { get; }`: The combo box page selector, for tests and styling.
- `Layout ButtonPanel { get; }`: The horizontal row of numeric buttons when `PagerControlDisplayMode.ButtonPanel` is active, for tests.
- `Node FirstButton { get; }`: The First page button, for tests and styling.
- `Node LastButton { get; }`: The Last page button, for tests and styling.
- `Node NextButton { get; }`: The Next page button, for tests and styling.
- `Node NumberBoxSlot { get; }`: The container holding the number box selector when active, for tests.
- `Node PreviousButton { get; }`: The Previous page button, for tests and styling.
- `PagerControlButtonVisibility FirstButtonVisibility { get; set; }`: Visibility rule for the First button; tracked.
- `PagerControlButtonVisibility LastButtonVisibility { get; set; }`: Visibility rule for the Last button; tracked.
- `PagerControlButtonVisibility NextButtonVisibility { get; set; }`: Visibility rule for the Next button; tracked.
- `PagerControlButtonVisibility PreviousButtonVisibility { get; set; }`: Visibility rule for the Previous button; tracked.
- `PagerControlDisplayMode DisplayMode { get; set; }`: How the page selector is presented; tracked.
- `PagerControlDisplayMode EffectiveDisplayMode { get; }`: The selector mode actually active after resolving `PagerControlDisplayMode.Auto`; tracked.
- `int NumberOfPages { get; }`: Total number of pages, clamped at zero; tracked.
- `int SelectedPageIndex { get; }`: Zero-based index of the current page, clamped to `[0, NumberOfPages - 1]`, or `-1` when empty; tracked.
- `string? PrefixText { get; set; }`: Custom label shown before the selector; `null` uses the localized "Page" string, `""` hides it; tracked.
- `string? SuffixText { get; set; }`: Custom label shown after the selector; `null` uses the localized "of N" string, `""` hides it; tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## PagerControlStyles

`static class PagerControlStyles`

The Fluent 2 looks, glyphs, and geometry of `Fluent.PagerControlNode`, from WinUI's `PagerControl_themeresources.xaml`.

**Fields**

- `const float ButtonSize = 32f`: The minimum square side length of navigation and numeric page buttons, in logical pixels.
- `const float ComboBoxMinWidth = 68f`: The minimum width of the page combo box, in logical pixels.
- `const float GlyphSize = 12f`: The glyph size inside navigation buttons, in logical pixels.
- `const float ItemSpacing = 4f`: The horizontal gap between controls in the pager strip, in logical pixels.
- `const float NumberBoxMinWidth = 84f`: The minimum width of the page number box, in logical pixels.
- `const int AutoComboBoxThreshold = 10`: The maximum page count that `PagerControlDisplayMode.Auto` displays as a combo box before switching to a number box.
- `const int MaxVisibleButtons = 7`: The maximum number of numeric page buttons shown at once in `PagerControlDisplayMode.ButtonPanel`.
- `static readonly ColorToken LabelForeground`: Muted foreground on prefix, suffix, and ellipsis labels.
- `static readonly ColorToken SelectedPageBackground`: Accent fill on the selected page button in `PagerControlDisplayMode.ButtonPanel`.
- `static readonly ColorToken SelectedPageForeground`: Foreground on the selected page button in `PagerControlDisplayMode.ButtonPanel`.
- `static readonly StateTokens NavigationButtonBackground`: Subtle button backgrounds across states.
- `static readonly StateTokens NavigationButtonForeground`: Navigation and page button foregrounds across states.

**Properties**

- `static Style Label { get; }`: Style for prefix, suffix, and ellipsis text.
- `static Style NavigationButton { get; }`: Icon navigation button style.
- `static Style PageButton { get; }`: Unselected numeric button style inside `PagerControlDisplayMode.ButtonPanel`.
- `static Style SelectedPageButton { get; }`: Selected numeric button style inside `PagerControlDisplayMode.ButtonPanel`.
- `static VectorPath FirstGlyph { get; }`: Filled 12 px chevron-to-bar glyph for the First button, mirrored automatically in right-to-left layout.
- `static VectorPath LastGlyph { get; }`: Filled 12 px chevron-to-bar glyph for the Last button, mirrored automatically in right-to-left layout.


## PersonPictureNode

`sealed class PersonPictureNode : Layout`

A circular user avatar showing a profile picture, fallback initials, or a person silhouette glyph, with an optional `Fluent.InfoBadgeNode` overlaid at the bottom-end corner. Made by `FluentUI.PersonPicture` and its tracked overload.

**Constructors**

None that is public or protected.

**Properties**

- `InfoBadgeNode? Badge { get; }`: The optional status badge overlaid at the bottom-end corner outside the circular clip.
- `float AvatarSize { get; }`: The diameter of the avatar circle, in logical pixels.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)
- `string? DisplayName { get; }`: The display name supplied to the control, if any.
- `string? Initials { get; }`: The resolved initials (explicit `initials` or extracted from `PersonPictureNode.DisplayName`), if any.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `static string ExtractInitials(string? displayName)`: Extracts up to two initials, the first code point of the first and of the last whitespace-delimited words of `displayName` upper-cased by the invariant culture (for example, `"Ada Lovelace"` becomes `"AL"`, `"Fuju"` becomes `"F"`). A code point outside the BMP is taken whole, never half of it.


## PersonPictureStyles

`static class PersonPictureStyles`

The looks and metrics of `FluentUI.PersonPicture`, following Fluent 2 / WinUI's `PersonPicture_themeresources.xaml`.

**Fields**

- `const float BadgeSpacing = 0f`: The overlay offset between the avatar outer bounds and the optional badge.
- `const float BorderWidth = 1f`: The 1 px circular border thickness around the avatar.
- `const float DefaultSize = 48f`: The default diameter of the avatar circle, in logical pixels.
- `const float FallbackIconScale = 0.55f`: The fallback person glyph size multiplier relative to `PersonPictureNode.AvatarSize`.
- `const float InitialsFontScale = 0.4f`: The initials font size multiplier relative to `PersonPictureNode.AvatarSize`.
- `const float MinimumInitialsFontSize = 10f`: The minimum font size of fallback initials, in logical pixels.
- `const int InitialsFontWeight = 600`: The semibold font weight of fallback initials.
- `static readonly ColorToken CircleBorder`: Avatar circle 1 px border: `ControlStrokeColorDefault`, ButtonText in high contrast.
- `static readonly ColorToken CircleDisabledForeground`: Avatar initials and glyph foreground while disabled: `TextFillColorDisabled`, GrayText in high contrast.
- `static readonly ColorToken CircleFill`: Avatar circle fill: `ControlFillColorSecondary`, ButtonFace in high contrast.
- `static readonly ColorToken CircleForeground`: Avatar initials and glyph foreground: `TextFillColorPrimary`, ButtonText in high contrast.

**Properties**

- `static Style Circle { get; }`: The shared style applied to the circular avatar frame.


## PipsPagerButtonVisibility

`enum PipsPagerButtonVisibility : byte`

When the previous and next navigation buttons of a `Fluent.PipsPagerNode` are shown.

**Fields**

- `Collapsed = 2`: Never shown and takes no layout space.
- `Visible = 0`: Always shown while navigation in that direction is possible.
- `VisibleOnPointerOver = 1`: Shown while the pointer is over the pager, from a finger's touch on it until focus leaves it, and while it has keyboard focus (and navigation in that direction is possible).


## PipsPagerNode

`sealed class PipsPagerNode : Layout`

A compact page-indicator strip displaying a sliding window of selectable pips with shrinking edge overflow pips and optional previous/next navigation buttons: WinUI's `PipsPager`. Made by `FluentUI.PipsPager` and its overloads.

**Constructors**

None that is public or protected.

**Properties**

- `Node NextButton { get; }`: The navigation button that steps to the next page.
- `Node PreviousButton { get; }`: The navigation button that steps to the previous page.
- `Orientation Orientation { get; }`: The axis along which the navigation buttons and pips are laid out.
- `PipsPagerButtonVisibility NextButtonVisibility { get; }`: How the visibility of `PipsPagerNode.NextButton` is controlled.
- `PipsPagerButtonVisibility PreviousButtonVisibility { get; }`: How the visibility of `PipsPagerNode.PreviousButton` is controlled.
- `int MaxVisiblePips { get; }`: The maximum number of pips shown at once in the sliding window.
- `int NumberOfPages { get; }`: The total number of pages clamped to zero or greater; reading it is tracked.
- `int SelectedPageIndex { get; }`: The active zero-based page index clamped to `[0, NumberOfPages - 1]`, or `-1` when empty; reading it is tracked.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)


## PipsPagerStyles

`static class PipsPagerStyles`

The looks, colours, and metrics of `FluentUI.PipsPager`, following Fluent 2 / WinUI's `PipsPager_themeresources.xaml`.

**Fields**

- `const float EdgePipSize = 3f`: The reduced diameter of a boundary overflow pip dot when pages extend beyond the window, in logical pixels.
- `const float HoveredPipSize = 6f`: The expanded diameter of a hovered pip dot, in logical pixels.
- `const float NavigationButtonSize = 20f`: The square side length of the previous and next navigation buttons, in logical pixels.
- `const float NavigationButtonSpacing = 4f`: The spacing between a navigation button slot and the pip strip, in logical pixels.
- `const float NavigationGlyphSize = 10f`: The caret glyph size inside the previous and next navigation buttons, in logical pixels.
- `const float NormalPipSize = 4f`: The resting diameter of a non-selected, non-overflow pip dot, in logical pixels.
- `const float PipSlotSize = 12f`: The interactive layout cell side length for each pip dot, in logical pixels.
- `const float SelectedPipSize = 6f`: The diameter of the selected pip dot, in logical pixels.
- `const int DefaultMaxVisiblePips = 5`: The default maximum number of simultaneously visible pips.
- `static readonly ColorToken SelectedPipDisabledFill`: Selected pip dot fill when disabled: `AccentFillColorDisabled`, GrayText in high contrast.
- `static readonly ColorToken SelectedPipFill`: Selected pip dot fill: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly StateTokens NavigationButtonBackground`: Navigation button background across states: subtle transparent, secondary on hover, tertiary pressed.
- `static readonly StateTokens NavigationButtonForeground`: Navigation button caret foreground across states: secondary at rest, primary hovered, tertiary pressed.
- `static readonly StateTokens NormalPipFill`: Normal pip dot colours across rest, hover, pressed, and disabled states: `ControlStrongFillColorDefault` (ButtonText / Highlight in high contrast) and `ControlStrongFillColorDisabled` when disabled.

**Properties**

- `static Style NavigationButton { get; }`: The subtle 20 x 20 navigation button style for `PipsPagerNode.PreviousButton` and `PipsPagerNode.NextButton`.
- `static Style NormalPip { get; }`: The visual pill style for an unselected pip indicator dot.
- `static Style PipContainer { get; }`: The hit-target container style for each pip button, including its circular corner radius and focus visual.
- `static Style SelectedPip { get; }`: The visual pill style for the currently selected pip indicator dot.


## ProgressBarNode

`sealed class ProgressBarNode : Node, IAnimator`

A progress bar; see `FluentUI.ProgressBar`. Draws itself from theme tokens.

**Constructors**

None that is public or protected.

**Properties**

- `ProgressStatus Status { get; }`: The status now.
- `bool IsIndeterminate { get; }`: Whether the bar shows no value.
- `double Value { get; }`: The value now, or NaN for an indeterminate bar.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## ProgressRingNode

`sealed class ProgressRingNode : Node, IAnimator`

A progress ring; see `FluentUI.ProgressRing`.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsIndeterminate { get; }`: Whether the ring shows no value.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## ProgressStatus

`enum ProgressStatus : byte`

What a progress bar reports besides its value.

**Fields**

- `Error = 2`: Failed (WinUI's `ShowError`): the critical colour.
- `Normal = 0`: Running: the accent colour.
- `Paused = 1`: Paused (WinUI's `ShowPaused`): the caution colour.


## ProgressTokens

`static class ProgressTokens`

The colour tokens of the progress bar and the progress ring, from WinUI's `ProgressBar_themeresources.xaml` and `ProgressRing_themeresources.xaml`. Defined on first use: a progress bar alone defines these few, nothing else.

**Fields**

- `static readonly ColorToken Border`: `ProgressBarBorderBrush`, drawn only in high contrast (1 px there, 0 otherwise): WindowText.
- `static readonly ColorToken Error`: `ProgressBarErrorForegroundColor`: `SystemFillColorCritical`; Hotlight in high contrast.
- `static readonly ColorToken Foreground`: `ProgressBarForeground`, `ProgressRingForegroundThemeBrush`: `AccentFillColorDefault`; Highlight in high contrast.
- `static readonly ColorToken Paused`: `ProgressBarPausedForegroundColor`: `SystemFillColorCaution`; WindowText in high contrast.
- `static readonly ColorToken RingTrack`: `ProgressRingBackgroundThemeBrush`: transparent (no visible track); ButtonFace in high contrast.
- `static readonly ColorToken Track`: `ProgressBarBackground`, the 1 px track: `ControlStrongStrokeColorDefault`; Window in high contrast.


## RadioButtonStyles

`static class RadioButtonStyles`

The looks of `FluentUI.RadioButton`, from WinUI's `RadioButton_themeresources.xaml`: the row, the circle unselected and selected, and the dot. The dot's sizes (12 px at rest, 14 under the pointer, 10 pressed; the pressed dot of an unselected button from 4 to 10) are drawn as paint-time scales of a 12 px dot, so they animate without layout.

**Fields**

- `const float CircleSize = 20f`: The circle's diameter.
- `const float DotSize = 12f`: The dot's diameter at rest: `RadioButtonCheckGlyphSize`.
- `const float MinHeight = 32f`: The row's minimum height: the 32 px cell of the circle.
- `const float MinWidth = 120f`: A labelled radio button's minimum width.
- `const float RowSpacing = 8f`: The space between the buttons of a group: `RadioButtonsRowSpacing`.

**Properties**

- `static Style CheckedCircle { get; }`: The circle of a selected button: `RadioButtonOuterEllipseChecked*`.
- `static Style CheckedDot { get; }`: The dot of a selected button: `CheckGlyph`, 12 px, 14 under the pointer and when disabled, 10 pressed.
- `static Style Root { get; }`: The row: the label's colour and the focus visual.
- `static Style UncheckedCircle { get; }`: The circle of an unselected button: `RadioButtonOuterEllipse*`.
- `static Style UncheckedDot { get; }`: The dot of an unselected button: hidden, except while pressed (`PressedCheckGlyph`, 4 to 10 px over 167 ms).


## RadioButtonTokens

`static class RadioButtonTokens`

The radio button's colour tokens (`RadioButtonOuterEllipse*`, `RadioButtonCheckGlyphFill*`, `RadioButtonForeground*`).

**Fields**

- `static readonly ColorToken Foreground`: `RadioButtonForeground`: the label.
- `static readonly ColorToken ForegroundDisabled`: `RadioButtonForegroundDisabled`.
- `static readonly StateTokens CheckedFill`: `RadioButtonOuterEllipseCheckedFill*`.
- `static readonly StateTokens CheckedStroke`: `RadioButtonOuterEllipseCheckedStroke*`.
- `static readonly StateTokens Fill`: `RadioButtonOuterEllipseFill*`.
- `static readonly StateTokens Glyph`: `RadioButtonCheckGlyphFill*`: the dot.
- `static readonly StateTokens Stroke`: `RadioButtonOuterEllipseStroke*`.


## SegmentedItem

`sealed class SegmentedItem`

One segment of `FluentUI.Segmented`: its label, optional icon and enabled condition.

**Constructors**

None that is public or protected.

**Properties**

- `Func<bool>? IsEnabled { get; }`: Whether the segment can be chosen; tracked. `null` for always enabled.
- `VectorPath? Icon { get; }`: The 16 px icon before the label, if any.
- `string Label { get; }`: The segment's label.


## SegmentedNode

`sealed class SegmentedNode : Layout`

A Fluent 2 segmented control made by `FluentUI.Segmented`: a pill track of mutually exclusive segments with single-tab-stop roving focus and arrow-key navigation.

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<Node> SegmentButtons { get; }`: The segment buttons in item order, for styling and tests.
- `int Selected { get; }`: The selected segment index, clamped to the items (or -1 when empty); tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)


## SegmentedStyles

`static class SegmentedStyles`

The Fluent 2 looks of `FluentUI.Segmented`.

**Fields**

- `const float IconSize = 16f`: A segment icon's side length, in logical pixels.
- `const float IndicatorHeight = 3f`: The selected segment's bottom accent pill height, in logical pixels.
- `const float IndicatorWidth = 16f`: The selected segment's bottom accent pill width, in logical pixels.
- `const float SegmentCornerRadius = 3f`: Each segment's corner radius, in logical pixels.
- `const float SegmentHeight = 28f`: Each segment's height, in logical pixels.
- `const float SegmentSpacing = 2f`: The horizontal gap between adjacent segments, in logical pixels.
- `const float TrackPadding = 2f`: The padding inside the track around the segments, in logical pixels.
- `static readonly ColorToken SegmentBorder`: Unselected segment transparent border.
- `static readonly ColorToken SelectedBorderDisabled`: Selected segment border while disabled.
- `static readonly ColorToken SelectionIndicator`: The selected segment's bottom accent pill: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly ColorToken SelectionIndicatorDisabled`: The selected segment's bottom accent pill while disabled.
- `static readonly ColorToken TrackBackground`: The track background: `ControlFillColorSecondary`, ButtonFace in high contrast.
- `static readonly ColorToken TrackBorder`: The track border: `ControlStrokeColorDefault`, ButtonText in high contrast.
- `static readonly StateTokens SegmentBackground`: Unselected segment backgrounds: transparent at rest, subtle fills on hover and pressed.
- `static readonly StateTokens SegmentForeground`: Unselected segment foregrounds.
- `static readonly StateTokens SelectedBackground`: Selected segment backgrounds: elevated `ControlFillColorDefault`, secondary on hover, tertiary pressed.
- `static readonly StateTokens SelectedForeground`: Selected segment foregrounds.

**Properties**

- `static Insets SegmentPadding { get; }`: The padding inside each segment: 12 horizontal.
- `static Style SelectedSegment { get; }`: The selected segment button style.
- `static Style Track { get; }`: The outer track style.
- `static Style UnselectedSegment { get; }`: The unselected segment button style.


## SelectorBarItem

`sealed class SelectorBarItem`

One item in a `Fluent.SelectorBarNode`: its label, optional icon, and enabled condition.

**Constructors**

None that is public or protected.

**Properties**

- `Func<bool>? IsEnabled { get; }`: Whether the item can be selected; tracked. `null` for always enabled.
- `VectorPath? Icon { get; }`: The optional 16 px icon shown before the text.
- `string Text { get; }`: The item's display text.


## SelectorBarNode

`sealed class SelectorBarNode : Layout`

A Fluent 2 selector bar made by `FluentUI.SelectorBar`: a horizontal row of selectable items with an animated bottom selection indicator and single-tab-stop roving keyboard focus (WinUI's `SelectorBar`).

**Constructors**

None that is public or protected.

**Properties**

- `ReadOnlySpan<Node> ItemButtons { get; }`: The item buttons in order, for styling and tests.
- `int SelectedIndex { get; }`: The selected item index, clamped to the items (or -1 when empty); tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)


## SelectorBarStyles

`static class SelectorBarStyles`

The Fluent 2 looks and geometry of `Fluent.SelectorBarNode`, from WinUI's `SelectorBar_themeresources.xaml` and `SelectorBarItem_themeresources.xaml`.

**Fields**

- `const float IconSize = 16f`: The side length of an item's icon, in logical pixels.
- `const float IconSpacing = 8f`: The gap between an item's icon and its text, in logical pixels.
- `const float IndicatorHeight = 3f`: The height of the bottom selection indicator pill, in logical pixels.
- `const float IndicatorInset = 12f`: The horizontal inset from each edge of the selected item to the selection indicator pill, in logical pixels.
- `const float IndicatorMinWidth = 16f`: The minimum width of the bottom selection indicator pill, in logical pixels.
- `const float ItemMinHeight = 36f`: The minimum height of a selector bar item, in logical pixels.
- `const float ItemSpacing = 4f`: The horizontal gap between adjacent selector bar items, in logical pixels.
- `static readonly ColorToken SelectionIndicator`: Bottom selection indicator pill fill: `AccentFillColorDefault`, Highlight in high contrast.
- `static readonly ColorToken SelectionIndicatorDisabled`: Bottom selection indicator pill fill when disabled.
- `static readonly StateTokens ItemBackground`: Item backgrounds across rest, hover, pressed and disabled states.
- `static readonly StateTokens ItemForeground`: Unselected item text and icon foregrounds across states.
- `static readonly StateTokens SelectedForeground`: Selected item text and icon foregrounds across states.

**Properties**

- `static Insets ItemPadding { get; }`: The padding inside each selector bar item: 12 horizontal, 6 vertical.
- `static Style Item { get; }`: The unselected item style.
- `static Style SelectedItem { get; }`: The selected item style, with semibold text.


## SemanticZoomNode

`sealed class SemanticZoomNode : Layout, ISemanticBehaviour`

A Fluent 2 semantic zoom control made by `FluentUI.SemanticZoom`: switches between a zoomed-in collection view and a zoomed-out group index view via two-finger touch pinch, `Control`/`Command` + scroll wheel, keyboard shortcuts, group header or tile invocation, and an optional toggle button.

**Constructors**

None that is public or protected.

**Properties**

- `Node ToggleButton { get; }`: The floating zoom toggle button node.
- `Node ZoomedInView { get; }`: The detailed zoomed-in view node.
- `Node ZoomedOutView { get; }`: The overview zoomed-out group index node.
- `bool CanChangeViews { get; set; }`: Whether view switching via gestures, keyboard, or code is enabled; tracked.
- `bool IsZoomedInView { get; set; }`: Whether the zoomed-in detail view is currently active; tracked. Setting writes back if `SemanticZoomNode.CanChangeViews` is `true`.
- `bool ShowsZoomToggle { get; set; }`: Whether the bottom-end toggle button is shown while zoomed in; tracked.
- `object? ActiveGroup { get; }`: The most recent group value supplied to a zoom transition, if any.

**Events**

- `event Action<SemanticZoomViewChangedEventArgs>? ViewChangeStarted`: Raised before the active view changes.
- `event Action<SemanticZoomViewChangedEventArgs>? ViewChanged`: Raised after the active view has changed.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `void ToggleView(object? group = null)`: Toggles between the zoomed-in and zoomed-out views.
- `void ZoomIn(object? group = null)`: Switches to the zoomed-in detail view, optionally passing a selected `group` for callers to scroll into view.
- `void ZoomOut(object? group = null)`: Switches to the zoomed-out group index view, optionally recording the source `group`.


## SemanticZoomStyles

`static class SemanticZoomStyles`

The Fluent 2 looks, glyphs, tokens, and geometry of `Fluent.SemanticZoomNode`.

**Fields**

- `const float PinchRatioThreshold = 0.2f`: Proportional two-finger touch distance change required to trigger a pinch zoom switch.
- `const float ToggleButtonInset = 12f`: Inset from the bottom-end corner to the floating toggle button, in logical pixels.
- `const float ToggleButtonSize = 32f`: Square side length of the floating zoom-out toggle button, in logical pixels.
- `const float ZoomedInScale = 1.08f`: Initial entrance scale factor for the zoomed-in detail view.
- `const float ZoomedOutScale = 0.92f`: Initial entrance scale factor for the zoomed-out index view.
- `static readonly ColorToken GroupTileBorder`: Zoomed-out index tile border stroke: `CardStrokeColorDefault`, WindowText in high contrast.
- `static readonly ColorToken ToggleButtonBorder`: Floating zoom toggle button border stroke: `ControlStrokeColorDefault`, ButtonText in high contrast.
- `static readonly StateTokens GroupHeaderBackground`: Subtle clickable group header backgrounds across states.
- `static readonly StateTokens GroupTileBackground`: Zoomed-out index tile backgrounds across states.
- `static readonly StateTokens ToggleButtonBackground`: Floating zoom toggle button backgrounds across states.
- `static readonly StateTokens ToggleButtonForeground`: Floating zoom toggle button icon foregrounds across states.

**Properties**

- `static Style GroupHeader { get; }`: Style helper for interactive group headers inside a zoomed-in list or grid.
- `static Style GroupTile { get; }`: Style helper for group index tiles in the zoomed-out overview.
- `static Style ToggleButton { get; }`: Style for the floating zoom toggle button.
- `static VectorPath ZoomInGlyph { get; }`: 16 px magnifying glass glyph with a plus sign for zooming in.
- `static VectorPath ZoomOutGlyph { get; }`: 16 px magnifying glass glyph with a minus sign for zooming out.


## SemanticZoomViewChangedEventArgs

`sealed class SemanticZoomViewChangedEventArgs`

Provides data for view transition events on a `Fluent.SemanticZoomNode`.

**Constructors**

None that is public or protected.

**Properties**

- `bool IsSourceZoomedInView { get; }`: `true` when transitioning out from the zoomed-in items view to the zoomed-out index view; `false` when zooming back in to the items view.
- `object? Group { get; }`: The optional group value passed to `SemanticZoomNode.ZoomOut`, `SemanticZoomNode.ZoomIn`, or `SemanticZoomNode.ToggleView`.


## SeparatorNode

`sealed class SeparatorNode : Node`

A separator; see `FluentUI.Separator`.

**Constructors**

None that is public or protected.

**Properties**

- `Orientation FlowOrientation { get; }`: The line's direction.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## SettingsCardNode

`sealed class SettingsCardNode : Layout`

A Fluent 2 settings row card with an optional leading icon, header, wrapping description, trailing control slot and optional click action with an action icon: WinUI Community Toolkit's `SettingsCard`. Made by `FluentUI.SettingsCard`.

**Constructors**

None that is public or protected.

**Properties**

- `Node? Content { get; }`: The trailing control or content node, if any.
- `bool IsClickable { get; }`: Whether clicking the card invokes an action.
- `string Header { get; }`: The primary header text.
- `string? Description { get; }`: The secondary description text, if any.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## SettingsCardStyles

`static class SettingsCardStyles`

The Fluent 2 looks of `FluentUI.SettingsCard` and `FluentUI.SettingsExpander`, matching WinUI Community Toolkit's `SettingsCard` and `SettingsExpander`.

**Fields**

- `const float ActionChevronSize = 12f`: The default trailing action chevron glyph's side length, in logical pixels.
- `const float ActionIconSize = 16f`: A custom trailing action icon's side length, in logical pixels.
- `const float ChevronBoxSize = 32f`: The expander chevron button's side length, in logical pixels.
- `const float ChevronGlyphSize = 12f`: The expander chevron glyph's side length, in logical pixels.
- `const float ContentSpacing = 16f`: The horizontal gap between a card's leading icon, text block, content and trailing icon, in logical pixels.
- `const float DescriptionSpacing = 2f`: The vertical gap between the header and the description, in logical pixels.
- `const float IconSize = 20f`: The leading icon's side length, in logical pixels.
- `const float MinHeight = 56f`: The minimum height of a settings card without a description, in logical pixels.
- `const float MinHeightWithDescription = 68f`: The minimum height of a settings card with a description, in logical pixels.
- `static readonly ColorToken ExpandedBackground`: Expanded items container background: `CardBackgroundFillColorSecondary`, Window in high contrast.
- `static readonly ColorToken ExpandedBorder`: Expanded items container border: `CardStrokeColorDefault`, WindowText in high contrast.
- `static readonly StateTokens CardBackground`: Card background: `CardBackgroundFillColorDefault` at rest, `ControlFillColorSecondary` on hover, `ControlFillColorTertiary` pressed, `ControlFillColorDisabled` disabled.
- `static readonly StateTokens CardBorder`: Card border: `CardStrokeColorDefault` in light and dark; ButtonText, Highlight and GrayText in high contrast.
- `static readonly StateTokens CardForeground`: Card header foreground: `TextFillColorPrimary` across interactive states, `TextFillColorDisabled` when disabled.
- `static readonly StateTokens DescriptionForeground`: Card description foreground: `TextFillColorSecondary` at rest, HighlightText on high-contrast hover/press, disabled when disabled.

**Properties**

- `static Insets CardPadding { get; }`: The padding inside a settings card or expander header: 16 horizontal, 12 vertical.
- `static Insets ExpandedBorderWidths { get; }`: The border widths of an expanded items container: 1 px on the start, end and bottom edges, none on top.
- `static Style Card { get; }`: A non-interactive settings card: default card fill, 1 px card border inside bounds, control corner radius and primary foreground.
- `static Style ClickableCard { get; }`: An interactive settings card: hover and pressed fills, 83 ms background transition, control corner radius and keyboard focus visual.
- `static Style Description { get; }`: The card description text: 12 px `FluentTextStyles.Caption` in secondary text colour.
- `static Style ExpandedItems { get; }`: The expanded items container: secondary card fill, 1 px border on sides and bottom, bottom corners rounded 4 px.
- `static Style ExpanderChevron { get; }`: The 32 px chevron button inside a settings expander header.
- `static Style ExpanderHeader { get; }`: The settings expander's header card without corner radii, which follow expanded/collapsed state.
- `static Style ExpanderHeaderCollapsed { get; }`: The expander header while collapsed: rounded at all four corners.
- `static Style ExpanderHeaderExpanded { get; }`: The expander header while expanded: rounded at the top only, meeting the expanded items below.
- `static Style Header { get; }`: The card header text: 14 px `FluentTextStyles.Body` inheriting the card's primary foreground.


## SettingsExpanderNode

`sealed class SettingsExpanderNode : Layout`

A Fluent 2 expandable settings card with a `Fluent.SettingsCardNode`-style header and a collapsible stack of item rows separated by 1 px dividers: WinUI Community Toolkit's `SettingsExpander`. Made by `FluentUI.SettingsExpander`.

**Constructors**

None that is public or protected.

**Properties**

- `Node? HeaderContent { get; }`: The inline trailing header content node, if any.
- `bool IsExpanded { get; }`: Whether the expander is currently expanded; tracked.
- `string Header { get; }`: The primary header text.
- `string? Description { get; }`: The secondary description text, if any.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## SliderNode

`sealed class SliderNode : Layout`

The slider node made by `FluentUI.Slider`: lays out its track, value fill, tick marks and thumb from the value, and handles the pointer. The parts are ordinary nodes styled with `Fluent.SliderStyles`.

**Constructors**

None that is public or protected.

**Properties**

- `Node Thumb { get; }`: The thumb, for tests and styling.
- `Node Track { get; }`: The track, for tests and styling.
- `Node ValueFill { get; }`: The value fill, for tests and styling.
- `RangeBehaviour Range { get; }`: The value, range and keyboard behaviour.

**Methods**

- `SliderNode OnDrag(Action<DragEventArgs> handler)`: Calls a handler through each drag of the value by the pointer, a press on the track included, so that an application can take the values of one drag as one change (one step to undo, one edit). The values themselves go to the setter: `DragPhase.Started` comes before the first of them, and every other phase after the value it set. Each drag that started ends once, with `DragPhase.Ended` or `DragPhase.Cancelled`.
- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## SliderStyles

`static class SliderStyles`

The looks of `FluentUI.Slider`, from WinUI's `Slider_themeresources.xaml`. The track, the value fill and the thumb's dot take their colours from the slider's state (WinUI swaps them at once, without transitions); the dot's size follows the thumb's own state, as WinUI's `Thumb` does: 0.86, 1.167 under the pointer and 0.71 while pressed, of 12 px.

**Properties**

- `static Style Dot { get; }`: The thumb's dot: `SliderThumbBackground*`.
- `static Style DotScale { get; }`: The dot's size, from the thumb's own state.
- `static Style Root { get; }`: The slider: the focus visual.
- `static Style Thumb { get; }`: The thumb's outer circle: `SliderOuterThumbBackground` with the control elevation border, 22 px, radius 11.
- `static Style Track { get; }`: The track: `SliderTrackFill*`, radius 2.
- `static Style ValueFill { get; }`: The value's part of the track: `SliderTrackValueFill*`, radius 2.


## SliderTokens

`static class SliderTokens`

The slider's colour tokens. In high contrast each takes the system colour of the `SystemControl*Brush` that WinUI's high-contrast dictionary names, resolved through `generic.xaml` (for example `SystemControlForegroundAccentBrush`, the thumb at rest, is ButtonText).

**Fields**

- `static readonly ColorToken InlineTick`: `SliderInlineTickBarFill`: `ControlFillColorInputActive`.
- `static readonly ColorToken OuterThumb`: `SliderOuterThumbBackground`: `ControlSolidFillColorDefault`.
- `static readonly ColorToken Tick`: `SliderTickBarFill`.
- `static readonly ColorToken TickDisabled`: `SliderTickBarFillDisabled`.
- `static readonly StateTokens ThumbFill`: `SliderThumbBackground*`: the dot.
- `static readonly StateTokens TrackFill`: `SliderTrackFill*`: `ControlStrongFillColorDefault` (disabled: `ControlStrongFillColorDisabled`).
- `static readonly StateTokens ValueFill`: `SliderTrackValueFill*`: the accent fills.


## SplitButtonNode

`sealed class SplitButtonNode : Layout`

A button split into a primary action (or toggle) half and a secondary drop-down half, separated by a 1 px divider: WinUI's `SplitButton` and `ToggleSplitButton`. Made by `FluentUI.SplitButton` and `FluentUI.ToggleSplitButton`.

**Constructors**

None that is public or protected.

**Properties**

- `Node Divider { get; }`: The 1 px divider between the two halves.
- `Node PrimaryButton { get; }`: The primary action or toggle button half.
- `Node SecondaryButton { get; }`: The secondary drop-down button half.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## SplitButtonStyles

`static class SplitButtonStyles`

The looks of `FluentUI.SplitButton`, `FluentUI.ToggleSplitButton` and `FluentUI.DropDownButton`, from WinUI's `SplitButton_themeresources.xaml` and `ToggleSplitButton_themeresources.xaml`.

**Fields**

- `const float ChevronSize = 12f`: The drop-down chevron glyph's size, in logical pixels.
- `const float DividerWidth = 1f`: The width of the 1 px vertical divider between the primary and secondary buttons.
- `const float DropDownIconSize = 16f`: The leading icon's size in a `DropDownButton`, in logical pixels.
- `const float DropDownSpacing = 8f`: The gap between the icon, label and trailing chevron of a `DropDownButton`, in logical pixels.
- `const float SecondaryButtonWidth = 32f`: The secondary drop-down button's width, in logical pixels (`SplitButtonSecondaryButtonWidth`).

**Properties**

- `static Style Divider { get; }`: The 1 px divider between the two halves when unchecked: `ControlStrokeColorDefault`.
- `static Style DividerChecked { get; }`: The 1 px divider between the two halves when checked: `ControlStrokeColorOnAccentDefault`.
- `static Style PrimaryButton { get; }`: The primary button when unchecked: standard button colours, start corners rounded, no end border.
- `static Style PrimaryButtonChecked { get; }`: The primary button when checked on a toggle split button: accent button colours, start corners rounded, no end border.
- `static Style SecondaryButton { get; }`: The secondary drop-down button when unchecked: standard button colours, end corners rounded, no start border.
- `static Style SecondaryButtonChecked { get; }`: The secondary drop-down button when checked on a toggle split button: accent button colours, end corners rounded, no start border.


## SplitViewDisplayMode

`enum SplitViewDisplayMode : byte`

How a `Fluent.SplitViewNode` shows its pane alongside or over its content.

**Fields**

- `CompactInline = 3`: A compact strip of the pane stays beside the content when closed, and pushes the content aside as it opens.
- `CompactOverlay = 2`: A compact strip of the pane stays beside the content when closed, and the full pane overlays the content when open.
- `Inline = 1`: The pane is hidden when closed and pushes the content aside when open.
- `Overlay = 0`: The pane is hidden when closed and overlays the content when open.


## SplitViewNode

`sealed class SplitViewNode : Layout`

A Fluent 2 split view made by `FluentUI.SplitView`: a collapsible pane beside or over main content with inline, overlay, and compact modes (WinUI's `SplitView`).

**Constructors**

None that is public or protected.

**Properties**

- `Node ContentHost { get; }`: The host container around the content node, for styling and tests.
- `Node PaneHost { get; }`: The host container around the pane node, for styling and tests.
- `SplitViewDisplayMode DisplayMode { get; set; }`: How the pane interacts with the content area; tracked.
- `SplitViewPanePlacement PanePlacement { get; set; }`: Which edge holds the pane; tracked.
- `bool DimContentInOverlay { get; set; }`: Whether an open overlay pane dims the content area with a smoke scrim; tracked. Light-dismiss still closes when `false`.
- `bool IsPaneOpen { get; set; }`: Whether the pane is expanded; tracked. Assigning writes back through the callback.
- `float CompactPaneLength { get; set; }`: The pane's width when closed in a compact mode, in logical pixels; tracked.
- `float OpenPaneLength { get; set; }`: The pane's width when fully open, in logical pixels; tracked.
- `string? PaneAccessibleName { get; set; }`: What assistive technologies call the pane's navigation landmark ("Folders"); tracked. A window with several navigation landmarks (a split view's pane beside a navigation view's) names each, so that a screen reader's list of landmarks tells them apart.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)


## SplitViewPanePlacement

`enum SplitViewPanePlacement : byte`

Which edge of a `Fluent.SplitViewNode` the pane sits against, in flow-relative terms.

**Fields**

- `End = 1`: The end edge (right in left-to-right layout, left in right-to-left layout).
- `Start = 0`: The start edge (left in left-to-right layout, right in right-to-left layout).


## SplitViewStyles

`static class SplitViewStyles`

The Fluent 2 looks and default geometry of `Fluent.SplitViewNode`, matching WinUI's `SplitView_themeresources.xaml` and `Fluent.NavigationViewStyles`.

**Fields**

- `const float DefaultCompactPaneLength = 48f`: The default width of a collapsed compact pane, in logical pixels.
- `const float DefaultOpenPaneLength = 320f`: The default width of an open pane, in logical pixels (WinUI's `SplitViewOpenPaneThemeLength`).
- `static readonly ColorToken OverlayPaneBackground`: The floating overlay pane background fill: `SolidBackgroundFillColorBase`, Window in high contrast.
- `static readonly ColorToken OverlayPaneBorder`: The floating overlay pane border stroke: `SurfaceStrokeColorFlyout`.
- `static readonly ColorToken PaneBackground`: The inline and compact pane background fill: `LayerFillColorDefault`, Window in high contrast.
- `static readonly ColorToken PaneBorder`: The inline and compact pane divider stroke: `SurfaceStrokeColorDefault`.
- `static readonly ColorToken Scrim`: The overlay light-dismiss backdrop tint when dimming is enabled: `SmokeFillColorDefault`.
- `static readonly ColorToken TransparentScrim`: The transparent backdrop fill used for hit-testing light-dismiss when dimming is disabled.

**Properties**

- `static Style DimScrim { get; }`: The dimmed light-dismiss scrim style.
- `static Style InlinePane { get; }`: The pane style when docked inline or collapsed in a compact mode.
- `static Style OverlayPane { get; }`: The pane style when floating over content in `SplitViewDisplayMode.Overlay` or `SplitViewDisplayMode.CompactOverlay`.
- `static Style TransparentScrimStyle { get; }`: The undimmed hit-testable light-dismiss scrim style.


## TabTearOutEventArgs<T>

`sealed class TabTearOutEventArgs<T>`

Provides data when a tab is dragged outside a `Fluent.KeyedTabViewNode` strip to tear out into a window.

**Constructors**

None that is public or protected.

**Properties**

- `Point ScreenPosition { get; }`: The suggested top-left screen position for the torn-out window, accounting for the drag grab offset.
- `Point WindowPosition { get; }`: The release position relative to the source window's content, in logical pixels.
- `T Item { get; }`: The item whose tab was torn out.
- `TabViewItem Tab { get; }`: The tab descriptor generated for `TabTearOutEventArgs`.
- `WindowHost SourceWindow { get; }`: The window from which the tab was torn out.
- `bool Handled { get; set; }`: Whether the tear-out request was handled by the callback.


## TabViewItem

`sealed class TabViewItem`

One tab of `FluentUI.TabView`: its header, how to create its content, and whether it can be closed.

**Constructors**

None that is public or protected.

**Properties**

- `Action? OnClose { get; }`: Called when the user asks to close the tab (its close button, or `Control`+`F4` while it is selected); `null` for a tab without a close button.
- `Func<Node> Content { get; }`: Creates the content when the tab is selected; it is destroyed when another is.
- `string Header { get; }`: The header's text.


## TabViewNode

`sealed class TabViewNode : Layout`

The tabs made by `FluentUI.TabView`: the strip and the selected tab's content.

**Constructors**

None that is public or protected.

**Fields**

- `const float ScrollStep = 50f`: How far a scroll button scrolls (WinUI's `c_scrollAmount`).
- `const float StripTop = 8f`: The space above the tabs (`TabViewHeaderPadding`).
- `const float TabHeight = 32f`: The tabs' height (`TabViewItemMinHeight`).

**Properties**

- `(Node Back, Node Forward) ScrollButtons { get; }`: The scroll buttons, shown while the strip overflows.
- `ReadOnlySpan<RowLayout> Headers { get; }`: The tab headers, for tests and styling.
- `ScrollViewNode Strip { get; }`: The strip's scrolling container.
- `int Selected { get; }`: The selected index, clamped to the tabs; tracked.

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void PaintChildren(PaintContext context)`: (Inherited documentation.)
- `protected override void PaintContent(PaintContext context)`: (Inherited documentation.)


## TabViewStyles

`static class TabViewStyles`

The looks of `FluentUI.TabView` and of the keyed tabs (`FluentUI.TabView`), from WinUI's `TabView_themeresources.xaml`.

**Fields**

- `static readonly ColorToken Line`: `TabViewBorderBrush`: the strip's bottom line and the selected tab's border, `CardStrokeColorDefault`.
- `static readonly ColorToken SelectedBackground`: `TabViewItemHeaderBackgroundSelected`: `SolidBackgroundFillColorTertiary`; also the content's fill.
- `static readonly ColorToken SelectedForeground`: `TabViewItemHeaderForegroundSelected`: `TextFillColorPrimary`.
- `static readonly ColorToken Separator`: `TabViewItemSeparator`: `DividerStrokeColorDefault`.
- `static readonly StateTokens ButtonBackground`: `TabViewItemHeaderCloseButton*` and the scroll buttons: transparent, the subtle fills under the pointer and pressed.
- `static readonly StateTokens ButtonForeground`: The close and scroll buttons' glyphs.
- `static readonly StateTokens HeaderBackground`: `TabViewItemHeaderBackground*`: transparent, the Mica-alt layer fills under the pointer and pressed.
- `static readonly StateTokens HeaderForeground`: `TabViewItemHeaderForeground*`: secondary text, tertiary pressed.

**Properties**

- `static Style CloseButton { get; }`: A close button: 32 x 24, radius 4.
- `static Style Content { get; }`: The content area: the selected tab's fill.
- `static Style Header { get; }`: Every tab header: the top corners rounded 8 px, the focus visual.
- `static Style ScrollButton { get; }`: A scroll button.
- `static Style SelectedHeader { get; }`: The selected tab: the content's fill, the border on its top and sides; hover and press change nothing.
- `static Style UnselectedHeader { get; }`: An unselected tab.


## TagAppearance

`enum TagAppearance : byte`

The visual appearance of a `FluentUI.Tag` or `FluentUI.ToggleTag`.

**Fields**

- `Brand = 2`: An accent-filled tag with inverse foreground text.
- `Filled = 0`: A softly filled neutral tag with a subtle border.
- `Outline = 1`: A transparent tag with a subtle outline border.


## TagStyles

`static class TagStyles`

The Fluent 2 looks of `FluentUI.Tag`, `FluentUI.ToggleTag` and a tag's dismiss button.

**Fields**

- `const float DismissButtonSize = 18f`: The dismiss button's side length, in logical pixels.
- `const float DismissGlyphSize = 12f`: The dismiss glyph's side length, in logical pixels.
- `const float IconSize = 12f`: The leading icon's side length, in logical pixels.
- `const float MinHeight = 24f`: The tag's minimum height, in logical pixels.
- `static readonly StateTokens BrandBackground`: Brand tag backgrounds: the accent fill tokens.
- `static readonly StateTokens BrandBorder`: Brand tag borders: `ControlStrokeColorOnAccentDefault` in light and dark.
- `static readonly StateTokens BrandForeground`: Brand tag foregrounds for `TagAppearance.Brand`.
- `static readonly StateTokens DismissBackground`: Dismiss button backgrounds: subtle fills.
- `static readonly StateTokens DismissForeground`: Dismiss button glyph colours on neutral tags.
- `static readonly StateTokens FilledBackground`: Filled tag backgrounds: `ControlFillColorSecondary` at rest, `Default` on hover, `Tertiary` pressed.
- `static readonly StateTokens NeutralBorder`: Neutral tag borders: `ControlStrokeColorDefault` in light and dark.
- `static readonly StateTokens NeutralForeground`: Neutral tag foregrounds for `TagAppearance.Filled` and `TagAppearance.Outline`.
- `static readonly StateTokens OutlineBackground`: Outline tag backgrounds: transparent at rest, subtle fills on hover and pressed.

**Properties**

- `static Insets Padding { get; }`: The padding inside a tag: 8 horizontal, 3 vertical.
- `static Style Brand { get; }`: The brand tag style.
- `static Style Checked { get; }`: The checked `FluentUI.ToggleTag` style, matching `ButtonStyles.Accent`.
- `static Style DismissButton { get; }`: The subtle dismiss button style used on filled and outline tags.
- `static Style Filled { get; }`: The filled tag style.
- `static Style Outline { get; }`: The outline tag style.

**Methods**

- `static Style For(TagAppearance appearance)`: Returns the tag style for `appearance`.


## TeachingTipNode

`sealed class TeachingTipNode : Node`

A non-modal contextual callout or instructional tip: WinUI's `TeachingTip`, shown in an overlay popup either pointing at a `TeachingTipNode.Target` with an optional directional tail or anchored at the bottom centre of the host window. Made by `FluentUI.TeachingTip` or `FluentModifiers.TeachingTip`.

**Constructors**

None that is public or protected.

**Properties**

- `Node? Target { get; }`: The target node this teaching tip points at, or `null` when untargeted.
- `PopupNode Popup { get; }`: The popup node owned by this teaching tip.
- `TeachingTipPlacement Placement { get; }`: The requested placement relative to `TeachingTipNode.Target`.
- `TeachingTipTailVisibility TailVisibility { get; }`: The directional tail visibility mode.
- `bool IsLightDismissEnabled { get; }`: Whether pressing outside or pressing `Escape` automatically dismisses the teaching tip.
- `bool IsOpen { get; }`: Whether the teaching tip is currently open; reading it is tracked.
- `string? Subtitle { get; }`: The subtitle text, if any.
- `string? Title { get; }`: The title text, if any.

**Methods**

- `protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `static TeachingTipNode? Of(Node target)`: Returns the `Fluent.TeachingTipNode` attached to `target` via `FluentModifiers.TeachingTip`, if any.
- `void Close()`: Closes the teaching tip and notifies `onClosed` if it was open.
- `void Open()`: Opens the teaching tip.


## TeachingTipPlacement

`enum TeachingTipPlacement : byte`

Where a targeted `Fluent.TeachingTipNode` opens relative to its target.

**Fields**

- `Auto = 0`: Chooses a placement automatically (above the target by default, flipping if needed).
- `Bottom = 2`: Below the target, centred horizontally.
- `BottomEnd = 8`: Below the target, aligned with its end edge.
- `BottomStart = 7`: Below the target, aligned with its start edge.
- `End = 4`: On the end side of the target, centred vertically.
- `Start = 3`: On the start side of the target, centred vertically.
- `Top = 1`: Above the target, centred horizontally.
- `TopEnd = 6`: Above the target, aligned with its end edge.
- `TopStart = 5`: Above the target, aligned with its start edge.


## TeachingTipStyles

`static class TeachingTipStyles`

The looks, dimensions and tokens of `FluentUI.TeachingTip`, matching WinUI 3's `TeachingTip`.

**Fields**

- `const float CloseButtonSize = 32f`: The side length of the subtle header close button, in logical pixels.
- `const float ContentPadding = 16f`: The inner padding of the teaching tip body, in logical pixels.
- `const float IconSize = 20f`: The side length of the leading icon, in logical pixels.
- `const float MaxWidth = 336f`: The maximum width of a teaching tip card, in logical pixels.
- `const float MinWidth = 320f`: The minimum width of a teaching tip card, in logical pixels.
- `const float TailHeight = 8f`: The protrusion height of the directional tail, in logical pixels.
- `const float TailWidth = 14f`: The base width of the directional tail, in logical pixels.
- `const float UntargetedMargin = 16f`: The margin from the bottom edge of the host window when untargeted, in logical pixels.
- `static readonly ColorToken Background`: The teaching tip surface background (`FlyoutStyles.Background`).
- `static readonly ColorToken Border`: The teaching tip 1 px border (`FlyoutStyles.Border`).
- `static readonly ColorToken Foreground`: The teaching tip primary text (`FlyoutStyles.Foreground`).
- `static readonly ColorToken SubtitleForeground`: The subtitle text colour: `TextFillColorSecondary`, WindowText in high contrast.

**Properties**

- `static Style CloseButton { get; }`: The subtle close button style in the top-end corner (`ButtonStyles.Subtle`).
- `static Style Presenter { get; }`: The teaching tip card style: flyout fill, 1 px border, overlay corner radius (8) and flyout elevation.


## TeachingTipTailVisibility

`enum TeachingTipTailVisibility : byte`

Whether a targeted `Fluent.TeachingTipNode` displays a directional tail pointing towards its target.

**Fields**

- `Auto = 0`: Shown when targeted and collapsed when untargeted.
- `Collapsed = 2`: Always hidden.
- `Visible = 1`: Shown when targeted (ignored when untargeted).


## TextFieldStyles

`static class TextFieldStyles`

The Fluent text box style, from WinUI's `TextBox_themeresources.xaml` and `Common_themeresources_any.xaml`.

**Fields**

- `const float MinHeight = 32f`: The smallest height, in logical pixels: `TextControlThemeMinHeight`, 32 in every theme dictionary of WinUI's `generic.xaml` (lines 96, 2875, 4021).
- `const float MinWidth = 64f`: The smallest width, in logical pixels: `TextControlThemeMinWidth`, 64 (`generic.xaml` lines 97, 2876, 4022).
- `static readonly ColorToken DescriptionForeground`: The description's colour, `SystemControlDescriptionTextForegroundBrush`: `SystemControlPageTextBaseMediumBrush` (`SystemBaseMediumColor`, `#99000000` light, `#99FFFFFF` dark); WindowText in high contrast.
- `static readonly ColorToken HeaderForeground`: The header's colour, `TextControlHeaderForeground`: `SystemControlForegroundBaseHighBrush` (`SystemBaseHighColor`, `#FF000000` light, `#FFFFFFFF` dark) in WinUI's `generic.xaml`; ButtonText in high contrast (`SystemColorButtonTextColor`).
- `static readonly ColorToken HeaderForegroundDisabled`: The disabled header's colour, `TextControlHeaderForegroundDisabled`: `SystemControlDisabledBaseMediumLowBrush` (`SystemBaseMediumLowColor`, `#66000000` light, `#66FFFFFF` dark); GrayText in high contrast.

**Properties**

- `static Insets Padding { get; }`: The padding around the text.
- `static Style Default { get; }`: The standard text box.
- `static Style Description { get; }`: The description's style (`DescriptionPresenter`; WinUI's template has no disabled colour for it).
- `static Style Header { get; }`: The header's style (`HeaderContentPresenter`: normal weight, wrapping, the colours above).


## TickPlacement

`enum TickPlacement : byte`

Where a slider draws its tick marks.

**Fields**

- `After = 2`: Below a horizontal slider, at the end side of a vertical one.
- `Before = 1`: Above a horizontal slider, at the start side of a vertical one.
- `Inline = 0`: Over the track, in the track's own thickness (WinUI's default).
- `Outside = 3`: On both sides.


## TimePickerNode

`sealed class TimePickerNode : Layout, ISemanticBehaviour`

A segmented Hour | Minute (| AM/PM) time button with a clock glyph that opens a scrollable column flyout with Accept and Dismiss actions: WinUI's `TimePicker`. Made by `FluentUI.TimePicker` or `FluentUI.TimePicker`.

**Constructors**

None that is public or protected.

**Properties**

- `PopupNode Popup { get; }`: The time picker flyout popup.
- `TimeOnly Time { get; }`: The current time value; tracked.
- `bool IsOpen { get; }`: Whether the time picker flyout is open; tracked.
- `bool Use24HourClock { get; }`: Whether the picker uses 24-hour format (`00..23`) instead of 12-hour format with AM/PM.
- `int MinuteIncrement { get; }`: The step between selectable minute entries, clamped to `1..59`.
- `protected override SemanticRole SemanticRoleHint { get; }`: (Inherited documentation.)

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override bool PerformSemanticAction(in SemanticActionRequest request)`: (Inherited documentation.)
- `protected override void DescribeSemantics(SemanticsBuilder semantics)`: (Inherited documentation.)
- `protected override void OnUnmount()`: (Inherited documentation.)
- `void Close()`: Closes the time picker flyout without committing uncommitted edits.
- `void Open()`: Opens the time picker flyout.


## TimePickerStyles

`static class TimePickerStyles`

The Fluent 2 looks and geometry of `Fluent.TimePickerNode`.

**Fields**

- `const float IconSize = 16f`: The side length of the trailing clock icon, in logical pixels.
- `const float MinHeight = 32f`: The minimum height of the segmented time picker button, in logical pixels.
- `const float MinWidth12Hour = 210f`: The default minimum width of a 12-hour time picker button, in logical pixels.
- `const float MinWidth24Hour = 160f`: The default minimum width of a 24-hour time picker button, in logical pixels.


## TitleBarNode

`sealed class TitleBarNode : Layout`

A custom window title bar: WinUI's `TitleBar`. Made by `FluentUI.TitleBar`.

**Constructors**

None that is public or protected.

**Properties**

- `Node? BackButton { get; }`: The back button, if shown.
- `Node? Content { get; }`: The center header content, if any.
- `Node? Icon { get; }`: The icon placed in the 16 x 16 slot, if any.
- `Node? PaneToggleButton { get; }`: The pane toggle button, if shown.
- `Node? RightHeader { get; }`: The trailing header content before caption buttons, if any.
- `float DefaultHeight { get; }`: The title bar's default height (32, or 48 when `TitleBarNode.Content` or a subtitle is present).

**Methods**

- `protected override Size Arrange(LayoutChildren children, Constraints constraints)`: (Inherited documentation.)
- `protected override void OnMount()`: (Inherited documentation.)


## TitleBarStyles

`static class TitleBarStyles`

The looks of custom window title bars, from WinUI's `TitleBar_themeresources.xaml`.

**Fields**

- `const float CaptionButtonHeight = 32f`: The height of a compact title bar's window caption button, in logical pixels (tall bars fill `TitleBarStyles.ExtendedHeight`).
- `const float CaptionButtonWidth = 46f`: The width of each window caption button, in logical pixels.
- `const float CompactHeight = 32f`: The compact title bar height without center content or subtitle, in logical pixels.
- `const float ExtendedHeight = 48f`: The tall title bar height when center content or a subtitle is shown, in logical pixels.
- `static readonly ColorToken Background`: The title bar background: transparent so the window's material shows through.
- `static readonly ColorToken CloseCaptionHoverBackground`: Close caption button hover background (`#C42B1C`, Highlight in high contrast).
- `static readonly ColorToken CloseCaptionHoverForeground`: Close caption button hover and pressed foreground (white, HighlightText in high contrast).
- `static readonly ColorToken CloseCaptionPressedBackground`: Close caption button pressed background (`#B32719`, Highlight in high contrast).
- `static readonly ColorToken Foreground`: The title text: `TextFillColorPrimary`, WindowText in high contrast.
- `static readonly ColorToken SubtitleForeground`: The subtitle text: `TextFillColorSecondary`, WindowText in high contrast.
- `static readonly StateTokens ButtonBackground`: Header and caption button backgrounds: transparent, the subtle fills under the pointer and pressed; Highlight in high contrast.
- `static readonly StateTokens ButtonForeground`: Header and caption button foregrounds: primary, secondary pressed, disabled; ButtonText, HighlightText, HighlightText, GrayText in high contrast.

**Properties**

- `static Style CaptionButton { get; }`: Minimize and maximize/restore caption buttons: subtle fills and 83 ms transition.
- `static Style CloseCaptionButton { get; }`: The close caption button: WinUI red hover (`#C42B1C`) and pressed (`#B32719`) fills with white glyph.
- `static Style HeaderButton { get; }`: Back and pane-toggle buttons inside the title bar: subtle fills, radius 4, 83 ms transition, and keyboard focus visual.


## Toast

`static class Toast`

Transient messages over a window that go away by themselves: `Toast.Show("Saved")`.

**Fields**

- `const int DefaultDurationMilliseconds = 7000`: How long a toast stays, in milliseconds, by default. Source: Fluent 2's Toast guidance, "Timed dismissal" (seven seconds; Fluent UI's code defaults to 3000).
- `const int MaxShown = 4`: How many toasts are shown at once; the rest wait (Fluent 2's guidance: "Don't show more than four toasts in a toaster").

**Methods**

- `static void Show(Node node, string message, InfoBarSeverity severity = InfoBarSeverity.Informational, int durationMilliseconds = 7000, bool closable = false)`: Shows a toast in the window a node is in.
- `static void Show(string message, InfoBarSeverity severity = InfoBarSeverity.Informational, int durationMilliseconds = 7000, bool closable = false)`: Shows a toast in the window whose code is running (a click handler's).


## ToastStyles

`static class ToastStyles`

The looks of toasts. Fluent UI's toast is drawn with its web tokens; WinUI has none for a toast, so each is the WinUI token of the same role (the mapping is Fuju's own; `FluentTokens.md`, "Toast").

**Fields**

- `static readonly ColorToken Action`: The close button: the action slot's `colorBrandForeground1` as `AccentTextFillColorPrimary`, Hotlight in high contrast.
- `static readonly ColorToken Background`: The surface: `colorNeutralBackground1` (#FFFFFF, #292929) as `SolidBackgroundFillColorQuarternary` (#FFFFFF, #2C2C2C), Window in high contrast.
- `static readonly ColorToken Border`: The 1 px border: `colorTransparentStroke`, transparent except in high contrast, where it is the text colour.
- `static readonly ColorToken ErrorIcon`: The error icon: `colorStatusDangerForeground1` as `SystemFillColorCritical`, Highlight in high contrast.
- `static readonly ColorToken Foreground`: The message: `colorNeutralForeground1` as `TextFillColorPrimary`, WindowText in high contrast.
- `static readonly ColorToken InformationalIcon`: The informational icon: `colorNeutralForeground2` as `TextFillColorSecondary`, Highlight in high contrast.
- `static readonly ColorToken SuccessIcon`: The success icon: `colorStatusSuccessForeground1` as `SystemFillColorSuccess`, Highlight in high contrast.
- `static readonly ColorToken WarningIcon`: The warning icon: `colorStatusWarningForeground1` as `SystemFillColorCaution`, Highlight in high contrast.

**Methods**

- `static ColorToken Icon(InfoBarSeverity severity)`: The icon's colour for a severity.


## ToggleButtonStyles

`static class ToggleButtonStyles`

The looks of `FluentUI.ToggleButton`, after WinUI's `ToggleButton_themeresources.xaml`: unchecked (and indeterminate) as the standard button, checked as the accent button with its fill under the border (`OuterBorderEdge`). Only the background fades, over 83 ms. Paint properties only: the padding, radius and border width are set on the node.

**Properties**

- `static Style Checked { get; }`: Checked: `ToggleButtonBackgroundChecked` and the rest, the accent button's tokens.
- `static Style Unchecked { get; }`: Unchecked or indeterminate: `ToggleButtonBackground` and the rest, the standard button's tokens.


## ToggleSwitchStyles

`static class ToggleSwitchStyles`

The looks of `FluentUI.ToggleSwitch`, from WinUI's `ToggleSwitch_themeresources.xaml`: the track off and on and the knob off and on, each with its pointer-over, pressed and disabled layers. The off track's colours fade over 83 ms, as WinUI's colour animations do; the on track and the knobs switch at once.

**Fields**

- `const float MinWidth = 154f`: The switch's minimum width: `ToggleSwitchThemeMinWidth`.
- `const float TrackHeight = 20f`: The track's height.
- `const float TrackWidth = 40f`: The track's width.

**Properties**

- `static Style Area { get; }`: The area that is clicked and dragged: the label's colour (`ToggleSwitchContentForeground`), the focus visual.
- `static Style Header { get; }`: The header: `ToggleSwitchHeaderForeground`.
- `static Style KnobOff { get; }`: The knob while off: `ToggleSwitchKnobFillOff`.
- `static Style KnobOn { get; }`: The knob while on: `ToggleSwitchKnobFillOn`.
- `static Style TrackOff { get; }`: The track while off: `ToggleSwitchFillOff`, `ToggleSwitchStrokeOff`.
- `static Style TrackOn { get; }`: The track while on: `ToggleSwitchFillOn`, `ToggleSwitchStrokeOn`.


## ToggleSwitchTokens

`static class ToggleSwitchTokens`

The toggle switch's colour tokens.

**Fields**

- `static readonly ColorToken Content`: `ToggleSwitchContentForeground` and `ToggleSwitchHeaderForeground`.
- `static readonly ColorToken ContentDisabled`: `ToggleSwitchContentForegroundDisabled`.
- `static readonly StateTokens FillOff`: `ToggleSwitchFillOff*`.
- `static readonly StateTokens FillOn`: `ToggleSwitchFillOn*`.
- `static readonly StateTokens KnobOff`: `ToggleSwitchKnobFillOff*`.
- `static readonly StateTokens KnobOn`: `ToggleSwitchKnobFillOn*`.
- `static readonly StateTokens StrokeOff`: `ToggleSwitchStrokeOff*`.
- `static readonly StateTokens StrokeOn`: `ToggleSwitchStrokeOn*` (drawn 1 px; WinUI draws it 0 px except in high contrast, over a fill of the same colour).


## ToolTipStyles

`static class ToolTipStyles`

The looks of tooltips, from WinUI's `ToolTip_themeresources.xaml`.

**Fields**

- `const float SurfaceMargin = 16f`: The room around a tooltip for its shadow (depth 16: blur 9 and offset 4 by WinUI's recipe), with some to spare.
- `static readonly Backdrop Backdrop`: What shows behind a tooltip, each system's material for tooltips. Windows: acrylic (Source: `ToolTip_themeresources.xaml`, `ToolTipBackgroundBrush` = `AcrylicInAppFillColorDefaultBrush`). macOS: `NSVisualEffectMaterialToolTip`, "the material used as the background of tool tips" (Source: `NSVisualEffectView.h`, macOS 27.2 SDK), blended behind the window and always active. iOS: regular Liquid Glass (ours: UIKit names no material for tooltips; a tooltip floats over the content as its menus and popovers do, which adopt Liquid Glass). Linux: the compositor's blur.
- `static readonly ColorToken Border`: `ToolTipBorderBrush`: `SurfaceStrokeColorFlyout`, WindowText in high contrast.
- `static readonly ColorToken Foreground`: `ToolTipForegroundBrush`: `TextFillColorPrimary`, WindowText in high contrast.

**Properties**

- `static Style Presenter { get; }`: `DefaultToolTipStyle`: the in-app acrylic's fallback fill (`FlyoutStyles.Background`) inside a 1 px border, radius 4, padding 9, 6, 9, 8, 12 px text, at most 320 px wide, wrapping; depth 16.
