# Testing

`Fuju.Testing` is the library for testing a Fuju application. It mounts a component, a window or the whole
application on a platform that opens no operating system window, drives it as a user would, checks what the window
shows with expectations, controls time and asynchronous work, and captures what is drawn as pixels. Tests run anywhere `dotnet test` runs, with any test
framework, and inside a Native AOT executable. This page assumes you have created an application from the
template, as in [Getting started](getting-started.md), and know [components and state](state.md).

## The test project

`dotnet new fuju` creates a test project beside the application. This is its project file, whole:

<!-- snippet: src/Fuju.Templates/content/fuju/MyApp.Tests/MyApp.Tests.csproj -->
```xml
<Project Sdk="MSTest.Sdk">

  <!--
    The application's tests. Fuju.Testing mounts components and windows without opening one, so they run anywhere:
    dotnet test, or inside a Native AOT test executable (dotnet publish -c Release, then run it).
  -->

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <PublishAot>true</PublishAot>
    <InvariantGlobalization>true</InvariantGlobalization>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="../MyApp/MyApp.csproj" />
    <PackageReference Include="Fuju.Testing" Version="0.0.0-fujuversion" />
  </ItemGroup>

</Project>
```
<!-- endsnippet -->

- It uses MSTest (`MSTest.Sdk`). `Fuju.Testing` depends on no test framework: it reports a failed expectation by
  throwing a `UITestException`, which every framework counts as a failed test.
- `MyApp` stands for your application's name, and `0.0.0-fujuversion` for the version of Fuju the template was
  installed with; `dotnet new` replaces both.
- The `Fuju.Testing` package marks the project as a test project and turns on the counting of pending background
  work that `RunUntilIdle` waits for (the runtime switch `Fuju.Background.TrackPending`). The application itself
  does not carry that code.
- `PublishAot` lets the tests run as a Native AOT executable, the form the application ships in; see
  [Running the tests as a Native AOT executable](#running-the-tests-as-a-native-aot-executable).
- `dotnet new fuju-mobile` and `dotnet new fuju-web` create a test project like it, whose tests run on the
  development machine on the same test platform. The mobile one references the application's plain `net11.0` target
  (`SetTargetFramework`); the web one has no `PublishAot` and sets `FujuNativeRequired` to `false`, since the
  application it tests is built for the browser.

## A test: mount, act, expect

Every test has the same shape: mount what is tested, act on it as a user would, and say what the window should then
show. The examples on this page test this component and application:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignIn.cs#component -->
```csharp
public sealed partial class SignIn : Component
{
    [State] public partial string User { get; set; } = "";
    [State] public partial bool IsSignedIn { get; set; }

    protected override Node Build() =>
        Column(
            TextField(() => User, v => User = v).AccessibleName("User name").TestId("user"),
            Button("Sign in", () => IsSignedIn = User.Length > 0).TestId("sign-in"),
            Show(() => IsSignedIn,
                () => Text(() => $"Welcome, {User}").TestId("welcome")
                    .Exit(s => s.Opacity(0)))
        ).Padding(16).Gap(8);
}

public sealed class SignInApp : App
{
    protected override Window MainWindow() => Window("Sign in", new Size(320, 200), () => new SignIn());
}
```
<!-- endsnippet -->

and use these namespaces: `Fuju` for nodes, components and keys (`Key`, `NamedKey`, `KeyModifiers`), `Fuju.Testing`
for `UITest`, `Fuju.Accessibility` for the roles a test finds controls by, `Fuju.Platform` for the system appearance
a test sets, `Fuju.Graphics` and `Fuju.Theming` for colours and themes. The template's test file has `Fuju` and
`Fuju.Testing`; this page's tests use all six:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#usings -->
```csharp
using Fuju;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
```
<!-- endsnippet -->

The test:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#mount -->
```csharp
[TestMethod]
public void SigningInGreetsTheUser()
{
    using var ui = UITest.Mount(() => new SignIn());

    ui.Type("user", "Ada");
    ui.Click("sign-in");

    ui.Expect("welcome").HasText("Welcome, Ada");
}
```
<!-- endsnippet -->

- **Mount.** `UITest.Mount` opens a window on a component and returns a `UITest`, the handle every other call goes
  through. `Mount(() => new SignIn())` opens a window of the default size; `Mount(content, new Size(w, h))` chooses
  the size, and `Mount(window)` takes a `Window` as an application's `MainWindow` returns it. Each takes
  `TestOptions` as a last argument ([below](#options)).
- **Act.** `Type("user", "Ada")` and `Click("sign-in")` name a node by its test identifier, the `.TestId(...)` the
  component gives it, and act on it as a user would ([Acting](#acting)). Each action runs the window until it is
  idle before it returns.
- **Expect.** `ui.Expect("welcome")` is what the test expects of the node with that identifier, and `HasText` checks
  one thing about it ([Expectations](#expectations)). A failed expectation throws a `UITestException`, which every
  test framework counts as a failed test.
- Dispose the `UITest` (`using var`): that closes the window and tears the tree down. Tests that use `UITest` run one
  at a time, even when the test framework runs tests in parallel, because the framework has one UI thread per
  process; mounting waits until the previous test has been disposed.
- The theme settings a test changes (`AppTheme`) are restored when it is disposed.

`UITest.Run` runs a whole application instead: its `MainWindow` opens through `App.Run`, the script drives it, and
when the script returns, the application closes as when a user quits:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#run -->
```csharp
[TestMethod]
public void TheApplicationOpensOnTheSignInForm()
{
    UITest.Run(new SignInApp(), ui =>
    {
        Assert.AreEqual(new Size(320, 200), ui.Size);
        ui.Type("user", "Ada");
        ui.Click("sign-in");
        Assert.IsTrue(ui.Find<SignIn>().IsSignedIn);
    });
}
```
<!-- endsnippet -->

Under `Run`, what the application does at startup and shutdown happens, an asynchronous error reaches its
`OnUnhandledException` (whose default rethrows, which fails the test), and the check that state is used only on the
UI thread is active in Debug builds ([threads](state.md#threads)). Under `Mount` there is no application: an
asynchronous error is rethrown from the call that ran it (a `Click`, `RunUntilIdle`). The thread check is active under
`Mount` too: the test's thread, which opened the window, is the UI thread until the test is disposed, so state touched
from another thread throws there as it would in the application. Like the application's, the check exists only in
Debug builds; the Native AOT test executable is a Release build and does not check.

## Expectations

`ui.Expect(testId)` returns an `Expectation`, whose members each check one thing about the node when they are called
and return the expectation, so several chain. This form has a control of each common kind:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignIn.cs#preferences -->
```csharp
// Where the application keeps what the user saved: outside the window, so a test reads it from here.
public sealed class PreferenceStore
{
    public string Email { get; set; } = "";
    public bool Newsletter { get; set; }
    public string Language { get; set; } = "English";
    public double FontSize { get; set; } = 14;
}

public sealed partial class Preferences(PreferenceStore store) : Component
{
    [State] public partial string Email { get; set; } = store.Email;
    [State] public partial bool Newsletter { get; set; } = store.Newsletter;
    [State] public partial string? Language { get; set; } = store.Language;
    [State] public partial double FontSize { get; set; } = store.FontSize;
    [State] public partial int Theme { get; set; }
    [State] public partial bool IsSaved { get; set; }

    private bool IsEmailValid => Email.Contains('@');

    protected override Node Build() =>
        Column(
            TextField(() => Email, v => Email = v).Header("Email").TestId("email")
                .Validation(() => Email.Length == 0 || IsEmailValid ? Validation.None : Validation.Error("Enter an email address")),
            ToggleSwitch("Newsletter", () => Newsletter, v => Newsletter = v).TestId("newsletter"),
            ComboBox(() => Language, v => Language = v, ["English", "French", "German"])
                .AccessibleName("Language").TestId("language"),
            NumberBox(() => FontSize, v => FontSize = v, minimum: 8, maximum: 32)
                .AccessibleName("Font size").TestId("font-size"),
            RadioButtons(() => Theme, v => Theme = v, "System", "Light", "Dark").AccessibleName("Theme").TestId("theme"),
            AccentButton("Save", Save).Enabled(() => IsEmailValid).TestId("save"),
            Show(() => IsSaved, () => Text("Saved"))
        ).Padding(16).Gap(8);

    private void Save()
    {
        store.Email = Email;
        store.Newsletter = Newsletter;
        store.Language = Language ?? "";
        store.FontSize = FontSize;
        IsSaved = true;
    }
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#expect -->
```csharp
[TestMethod]
public void TheFormSaysWhatItAccepts()
{
    using var ui = UITest.Mount(() => new Preferences(new PreferenceStore()), new Size(360, 640));

    ui.Expect("save").IsVisible().IsDisabled();
    ui.ExpectText("Saved").IsAbsent();
    ui.Expect("newsletter").IsUnchecked().HasName("Newsletter");
    ui.Expect("language").HasValue("English").IsCollapsed();
    ui.Expect("font-size").HasValue(14);
    ui.Expect("theme").HasSelected("System");

    ui.Type("email", "ada");
    ui.Expect("email").IsFocused().IsInvalid();
    ui.Expect("save").IsDisabled();

    ui.Type("email", "@example.com");
    ui.Expect("email").IsValid().HasText("ada@example.com");
    ui.Expect("save").IsEnabled();
}
```
<!-- endsnippet -->

| Member | Passes when |
|---|---|
| `Exists()`, `IsAbsent()` | A node has the test identifier, or none has. A node leaving with an exit animation is still there |
| `IsVisible()`, `IsHidden()` | The node and every node around it is visible and it has a size; or it or a node around it is not visible, or it has no size |
| `IsEnabled()`, `IsDisabled()` | The node and every node around it is enabled, or one of them is disabled |
| `IsFocused()`, `IsNotFocused()` | The node or a node inside it has keyboard focus, or neither has; for the exact node, compare `ui.FocusedNode` |
| `HasText(text)`, `ContainsText(text)` | The text a user reads in the node is, or contains, the text: a text node's content, a text field's text, else the text nodes inside it joined by a space |
| `HasValue(text)` | The control's value is the text: a text field's text, a combo box's chosen item, a date or time picker's date or time as it shows it |
| `HasValue(number, tolerance)` | The control's number is the number, give or take the tolerance: a slider's, a number box's, a progress bar's |
| `IsChecked()`, `IsUnchecked()`, `IsIndeterminate()` | A check box, switch, toggle button or radio button is on, off, or (a three-state check box) neither |
| `HasSelected(option)` | The one item chosen in the control is the one named so: a radio group's button, a segmented control's segment, a tab view's or selector bar's tab, a list's item |
| `IsSelected()`, `IsNotSelected()` | The item (a tab, a list item, a tree item, an option) is selected, or not |
| `IsExpanded()`, `IsCollapsed()` | An expander, a tree item or a combo box is expanded, or collapsed |
| `IsInvalid()`, `IsValid()` | The control marks its value invalid (`.Validation(Validation.Error(...))`), or does not |
| `HasName(name)` | A screen reader says this name for the node: its own, or its label's |
| `HasAnnotation(kind, text, note)`, `HasNoAnnotation(kind)` | The text an editor exposes has an annotation of the kind on exactly the text (a spelling error, a search match, a diagnostic with its note), or none of the kind, in its exposed lines |
| `HasBackground(...)`, `HasForeground(...)`, `HasBorder(...)` | The colour the node paints with is a theme token's colour, or a colour ([Colours](#colours)) |

`ui.Expect(node)` expects the same of a node found another way (`ui.Expect(ui.FindByLabel("Email"))`).

`ui.ExpectText(text)` is the expectation of the one text node whose content is exactly the text, found again each time
a member is called: it says that a text is or is not shown, for text that needs no identifier of its own
(`ui.ExpectText("Saved").IsVisible()`, `ui.ExpectText("No results").IsAbsent()`). Inside one item or container,
`ui.Within("message:25").ExpectText("Draft").IsVisible()`.

**Where the values come from.** Presence, visibility, focus, text and colours are read from the node. What a control
is set to (on or off, chosen, expanded, its value or number, invalid, its name) is read from the window's semantic
tree, as a screen reader reads it. So one member works for every control that describes itself to assistive
technology, built in or the application's own ([Accessibility](accessibility.md)), whatever nodes it is made of: a
switch's test identifier is on the switch, and `IsChecked` reads it, without the test knowing which node holds the
state. Those members need the semantic tree, which an application has unless it sets `FujuAccessibility` to `false`;
without it they fail and say so. A member that asks a control something it does not say (`IsChecked` of a button)
fails and says what the control is.

**Nothing waits.** An expectation checks once and does not retry. It does not need to: every action has run the
window until it is idle when it returns, and time moves only when the test moves it ([Time](#time)), so what the
expectation reads is settled; a test that leaves something to happen later moves time or runs the window to it
first. An expectation also runs the window until idle before it reads, so state the test wrote directly
(`form.IsSignedIn = false`) is shown when it checks. `AdvanceTime` and every action run until idle too, so a test
calls `RunUntilIdle()` itself only after it writes state directly or another thread posts work, and then reads a node
without `Expect`.

**An expectation is not a snapshot.** Made from a test identifier or a text, it finds its node each time a member is
called, so one kept in a variable follows the window: `var saved = ui.ExpectText("Saved"); saved.IsAbsent();
ui.Click("save"); saved.IsVisible();`.

A failure says what was expected and what is there, where the node is, and the window as assistive technology sees
it, with each element's role, name, value, state and test identifier:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#expect-fails -->
```csharp
var error = Assert.ThrowsExactly<UITestException>(() => ui.Expect("welcome").HasText("Welcome, Grace"));
StringAssert.StartsWith(error.Message, """
    Expected "welcome" to have the text "Welcome, Grace", but it has "Welcome, Ada".
    Where: TextNode "welcome"
    """);
```
<!-- endsnippet -->

```text
Expected "welcome" to have the text "Welcome, Grace", but it has "Welcome, Ada".
Where: TextNode "welcome"
The window as assistive technology sees it:
  Window "Test"
    TextInput "User name" value "Ada"  [test id "user"]
    Button "Sign in"  [test id "sign-in"]
    Label value "Welcome, Ada"  [test id "welcome"]
```

### What to read instead

An expectation reads what a user sees and what assistive technology is told, and checks it: it returns no value.
Read something else when the question is something else:

- **What the application did beyond the window**: what it saved, sent or stored. Read it from the object that holds
  it, as the last lines of the example in [Acting](#acting) read the `PreferenceStore`.
- **A component's own state that the window does not show**, or that only a whole application can reach:
  `ui.Find<SignIn>().IsSignedIn`, as the [`Run` example](#a-test-mount-act-expect) does.
- **A count**: `Assert.HasCount(3, ui.FindAllByRole(SemanticRole.CheckBox))`, or the component's own list.
- **A node in mid-change**: `node.IsExiting` while it leaves ([Animation](#animation)), a value half way through a
  transition.
- **A value to compute with**, such as the count a text shows before the test changes it: read the node,
  `ui.FindByTestId<TextNode>("count").Content`.
- **Layout and pixels**: `UITest.BoundsOf(node)` for where it is, and [captures](#capture-and-reference-images) for
  what is drawn.

## Finding nodes

An action or an expectation names its node by test identifier. When a test needs the node itself, find it, most
stable way first:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#find -->
```csharp
Node button = ui.FindByTestId("sign-in");                           // by test identifier
Node field = ui.FindByLabel("User name");                           // by the name a screen reader says
Node same = ui.FindByRole(SemanticRole.Button, "Sign in");          // by role and name
TextNode label = ui.FindByText("Sign in");                          // by exact text
SignIn form = ui.Find<SignIn>();                                    // by type: the one node of it
List<TextEditorNode> fields = ui.FindAll<TextEditorNode>();         // every node of a type
Node? welcome = ui.TryFind(n => n.TestIdentifier == "welcome");     // null when absent
Rect bounds = UITest.BoundsOf(button);                              // where it is, in window coordinates
```
<!-- endsnippet -->

- **By test identifier**, set with `.TestId("...")` ([conventions below](#test-identifiers)). It is not shown,
  changes neither layout nor painting, and changes with neither translations nor restructuring.
- **By what a screen reader calls it**: `FindByLabel(label)` finds the one control named so, by its own name
  (`CheckBox("Agree", ...)`, `.AccessibleName("Volume")`, a text field's `.Header`) or its label's
  (`.LabelledBy(label)`); `FindByRole(role, name)` the one element with a role and, if given, a name;
  `FindAllByRole(role)` every one. They read the semantic tree, so they find a control whatever nodes it is made of,
  and return its node. `FindAllAccessible(role)` returns the elements themselves.
- **By text**: `FindByText` matches a text node's whole content, `FindAllContainingText` finds every text node
  containing a string. Text changes with translations; prefer it only for text that is the point of the test.
- **By type and condition**: `Find<T>()`, `Find<T>(predicate)`, `Find(predicate)` and `FindAll`, in tree order
  (parents before children).
- The node finds (`FindByTestId`, `FindByText`, `Find`, `FindAll`) search the window's tree, then its overlays (a
  dialog, toasts), then its open popups (menus, drop-downs, tooltips).
- The `Find…` forms expect exactly one node and fail otherwise; `TryFind` returns `null` for none. When more than
  one node matches, the message lists each with the identified containers around it. `FindByTestId<T>` fails too
  when the identifier is on a node of another type as well, rather than pick the one of type `T`: a card's
  identifier given again to something inside it is a clash to fix, not to step around.
- `BoundsOf` and `CenterOf` give a node's rectangle and centre in window coordinates, as of the last layout.

A failure says what was looked for, and, for more than one match, where each is:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#find-fails -->
```csharp
var error = Assert.ThrowsExactly<UITestException>(() => ui.FindByTestId("welcome"));
Assert.AreEqual("No node with the test identifier \"welcome\" was found.", error.Message);
```
<!-- endsnippet -->

In a list of messages, each a card with a "Delete" button, the window has many "Delete"s and each card one:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignIn.cs#mailbox -->
```csharp
// A long list of messages, each a card with the same buttons: "Delete" is not unique in the window, only in a card.
public sealed partial class Mailbox : Component
{
    public StateList<int> Messages { get; } = [.. Enumerable.Range(1, 30)];

    protected override Node Build() =>
        ScrollView(
            Column(
                For(() => Messages, id => id, id =>
                    Row(Text($"Message {id}").Grow(), Button("Delete", () => Messages.Remove(id)))
                        .Gap(8).Padding(8).TestId($"message:{id}"))
            ).Gap(4)
        ).Height(200);
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#ambiguous -->
```csharp
var error = Assert.ThrowsExactly<UITestException>(() => ui.FindByText("Delete"));
StringAssert.StartsWith(error.Message, "30 nodes with the text \"Delete\" were found, not one:");
StringAssert.Contains(error.Message, "TextNode \"Delete\" in RowLayout \"message:1\"");
```
<!-- endsnippet -->

`Within(node)` and `Within("test-id")` search one container's subtree only, with the same finding methods and
`Expect`, so a node is named by what is unique in its part of the window. Queries nest:
`ui.Within("page").Within("card")`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#within -->
```csharp
[TestMethod]
public void DeletingTheTwentyFifthMessage()
{
    using var ui = UITest.Mount(() => new Mailbox());

    // Out of view below the fold: the click scrolls it in first, as a person would.
    ui.Click(ui.Within("message:25").FindByRole(SemanticRole.Button, "Delete"));

    ui.Expect("message:25").IsAbsent();
    ui.Expect("message:26").IsVisible();
    Assert.HasCount(29, ui.Find<Mailbox>().Messages);
}
```
<!-- endsnippet -->

## Test identifiers

A test identifier names a node for tests and, as its automation identifier, for the system's UI automation tools
([Accessibility](accessibility.md#test-identifiers-are-automation-identifiers)). Tests find any node by it; the
system's tools see it on a node that is an accessibility element (a control, a text, a named group), and not on a
plain layout container. Give one to each node a test acts on or checks, and keep these rules:

- **One node in the window.** An identifier is on one node only: `ui.Audit()` fails when it is on two,
  `FindByTestId` and every call that takes an identifier fail when more than one node has it, and the system's UI
  automation tools assume it. Never give the same identifier to a node repeated in each item of a list.
- **Each item of a set has its own, `area:item`**: `message:25`, `nav:settings`, with the item's stable key (an id, a
  slug) after the colon. The parts of an item (each card's "Delete" button, its title) have none; they are found
  within the item by role, label or text, which are unique there:
  `ui.Within("message:25").FindByRole(SemanticRole.Button, "Delete")`, `ui.Within("message:25").FindByText("Delete")`.
- **Stable words, not shown text.** `sign-in`, not `Sign in`: lower case, words joined by hyphens, which neither a
  translation nor a change of wording touches.
- **On the control, not on its parts.** `.TestId` goes on the node a control's factory returns (`ToggleSwitch(...)`,
  `NumberBox(...)`). A control that is no accessibility element itself (a number box, an auto-suggest box, an
  expander, a settings expander, a tab view, a split button) passes it to the element that stands for it, unless it
  is given a name or a role and so becomes an element itself, which then carries the identifier. Either way tests and
  automation tools find the control by it, and expectations read the control's state through it.

## Acting

The `UITest` methods act as a user would and then run the window until it is idle, so the test sees the result at
once. These say what the test wants and do what a user does to get it, nothing when it is so already, and fail when
the control is not so afterwards:

| Method | What it does |
|---|---|
| `Fill(control, text)` | Makes a text field hold exactly the text: clicks it, selects everything, types the text |
| `Check(control)`, `Uncheck(control)` | Turns a check box, switch, toggle button or (`Check` only) radio button on, or off, with clicks |
| `Select(control, option)` | Chooses the item of that name: opens a combo box and clicks the item in its list; clicks the radio button, segment, tab or list item |
| `SetValue(control, number)` | Sets a slider's or number box's number as assistive technology does; the control applies its range and step |
| `Expand(control)`, `Collapse(control)` | Expands or collapses an expander, a tree item or a combo box |

Each takes a node or a test identifier:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#intent -->
```csharp
[TestMethod]
public void SavingKeepsWhatTheUserChose()
{
    var store = new PreferenceStore();
    using var ui = UITest.Mount(() => new Preferences(store), new Size(360, 640));

    ui.Fill("email", "ada@example.com");
    ui.Check("newsletter");
    ui.Select("language", "French");
    ui.SetValue("font-size", 18);
    ui.Select("theme", "Dark");
    ui.Click("save");

    ui.Expect("newsletter").IsChecked();
    ui.Expect("language").HasValue("French");
    ui.Expect("theme").HasSelected("Dark");
    ui.ExpectText("Saved").IsVisible();
    Assert.AreEqual("ada@example.com", store.Email);   // what the application did beyond the window
    Assert.IsTrue(store.Newsletter);
    Assert.AreEqual("French", store.Language);
    Assert.AreEqual(18, store.FontSize);
}
```
<!-- endsnippet -->

These act as a hand or a keyboard does; each that takes a node also takes a test identifier in its place
(`ui.Drag("card", "bin")`, `ui.Scroll("log", 0, 120)`):

| Method | What it does |
|---|---|
| `Click(node)`, `DoubleClick(node)`, `RightClick(node)` | Moves the pointer to the node's centre and clicks there |
| `Hover(node)`, `Unhover()` | Moves the pointer over the node, or out of the window |
| `Drag(from, to)` | Presses on a node, moves in steps to a point or another node, releases |
| `Scroll(node, dx, dy)` | Scrolls over a node by a delta in logical pixels |
| `Type(node, text)` | Clicks the node, then types the text into it, after what it holds |
| `Type(text)` | Types as a keyboard does: a key press for each character, which arrives as text where nothing handled the press |
| `Commit(text)` | Delivers the whole text at once, as an input method commits it, without key presses |
| `Press(key, modifiers)` | Presses and releases a key; returns whether something handled it |
| `PressShortcut(key)` | Presses a key with the shortcut modifier, `Ctrl` unless `TestOptions.PrimaryModifier` says `Meta` (`Cmd`) |
| `Tab()`, `Tab(backward: true)` | Moves focus |
| `Focus(node)`, `Focus("id")` | Gives a node focus directly, as a program does |

A click goes where a user's would. A node out of view inside a scrolling container is scrolled into view first, as a
person scrolls to it (every container around it, innermost first, as `Scroller.BringIntoView` does; a glide is run to
its end). The click fails with a message, instead of reaching a node no user could reach, when the node is hidden,
has no size, lies outside the window even scrolled into view, or is covered by another node at its centre. Hovering,
the other clicks, dragging from a node, scrolling over one and `Type(node, text)` reach their node the same way.

Because `Type` presses a key for each character, it drives whatever searches by typed characters (type-ahead in a
list, tree, menu or combo box) as well as text fields:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignIn.cs#picker -->
```csharp
public sealed partial class ColourPicker : Component
{
    [State] public partial string Colour { get; set; } = "Red";

    protected override Node Build() =>
        ComboBox(() => Colour, v => Colour = v, ["Red", "Green", "Blue", "Grey"])
            .AccessibleName("Colour").TestId("colour");
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#type-ahead -->
```csharp
[TestMethod]
public void TypingTheStartOfAColourChoosesIt()
{
    using var ui = UITest.Mount(() => new ColourPicker());

    ui.Focus("colour");
    ui.Type("gre");                  // key presses: the combo box searches by them, as on a keyboard

    ui.Expect("colour").HasValue("Green");
}
```
<!-- endsnippet -->

Keyboard tests read naturally:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#keyboard -->
```csharp
[TestMethod]
public void TheFormWorksFromTheKeyboard()
{
    using var ui = UITest.Mount(() => new SignIn());

    ui.Focus("user");
    ui.Type("Ada");
    ui.Tab();                        // focus moves to the button
    ui.Press(Key.Space);             // and Space clicks it

    ui.Expect("welcome").HasText("Welcome, Ada");
    ui.Expect("sign-in").IsFocused();
}
```
<!-- endsnippet -->

Keys are `Key` values (namespace `Fuju`): `Key.Enter`, `Key.Tab`, `Key.Space`, `Key.Escape`, `Key.FromCodePoint('a')`,
and every other named key through `NamedKey`, which converts to a `Key`: `ui.Press(NamedKey.ArrowRight)`,
`NamedKey.Home`, `NamedKey.PageDown`. A `char` converts too: `ui.Press('a')`. Raw events
(one pointer move, a key down without its key up, an input method composition) are methods of `ui.Window`, the
`TestWindow`; they deliver one event and run nothing.

Drag and drop and file pickers have their own methods (`DragAndDrop`, `DropFiles` and `DropText`, which take nodes or
test identifiers, `AnswerFilePicker`, `CancelFilePicker`, and the in-memory `TestFile` and `TestFolder`; see
[Desktop integration](desktop-integration.md)), and so does what a screen reader sees (`Accessibility`, `FindAccessible`, `PerformAccessibilityAction`, and `HasAssistiveTechnology` to attach one; see [Accessibility](accessibility.md)). A URI the
application opens with `UriLauncher` starts nothing: `ui.Platform.OpenedUris` lists them in order.

## Audit

`ui.Audit()` checks the window as it is for what every window should hold, and fails naming each node that does not:
a test identifier is on one node only, and every control a user operates (a button, a link, a check box, a switch, a
radio button, a slider, a text field, a combo box, a tab, a menu item) has a name a screen reader can say, its own or
its label's. A placeholder is not a name: a text field whose only label is its placeholder fails, and needs a
`.Header(...)`, an `.AccessibleName(...)` or a label. Two landmarks of one kind (two navigation panes) need
different names, and so do the custom actions of one element, or a screen reader cannot tell them apart. An error,
warning or remark on an editor's text needs a note that says what it is. Call it once on each screen of the application, in each state worth checking (a dialog open, a page
filled in): one line guards the screen against a later change that drops a name or repeats an identifier.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#audit -->
```csharp
[TestMethod]
public void EveryScreenPassesItsAudit()
{
    using (var ui = UITest.Mount(() => new SignIn()))
    {
        ui.Audit();
        ui.Type("user", "Ada");
        ui.Click("sign-in");
        ui.Audit();                                     // the screen after signing in, with the greeting
    }

    using (var ui = UITest.Mount(() => new Preferences(new PreferenceStore()), new Size(360, 640)))
        ui.Audit();
}
```
<!-- endsnippet -->

The message lists every failure, each with where its node is (its bounds, and the named or identified nodes around
it), so that two controls of a kind can be told apart:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#audit-fails -->
```csharp
using var ui = UITest.Mount(() => Column(
    TextField(),                                    // no header, no accessible name
    Button("Delete", () => { }).TestId("delete"),
    Button("Delete all", () => { }).TestId("delete")));

var error = Assert.ThrowsExactly<UITestException>(ui.Audit);
StringAssert.StartsWith(error.Message, "The window fails its audit in 2 places:");
StringAssert.Contains(error.Message, "The test identifier \"delete\" is on 2 nodes:");
StringAssert.Contains(error.Message, "TextInput, the node TextEditorNode has no name a screen reader can say");
```
<!-- endsnippet -->

## Time

Time in a test moves only when the test moves it. Frames carry a timestamp that `AdvanceTime` moves, frame by frame
(16 ms each by default), and `ui.Time` is a clock, a `ManualTimeProvider`, that moves with them. Code that waits
takes a `TimeProvider`, and the test gives it the test's clock. A component that takes its clock in its constructor is
mounted with the form of `Mount` that hands the clock to the content, `UITest.Mount(time => ...)`; `time` is `ui.Time`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignIn.cs#clock -->
```csharp
// The clock comes in through the constructor: the system's in the application, the test's clock in a test.
public sealed partial class Reminder(TimeProvider clock) : Component
{
    [State] public partial bool IsDue { get; set; }

    protected override Node Build() =>
        Column(
            Button("Remind me in 5 s", async ct =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), clock, ct);
                IsDue = true;
            }),
            Text("Time is up").Visible(() => IsDue).TestId("due")
        );
}

// The application hands its clock down; its entry point passes TimeProvider.System.
public sealed class ReminderApp(TimeProvider clock) : App
{
    protected override Window MainWindow() => Window("Reminder", new Size(320, 200), () => new Reminder(clock));
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#time -->
```csharp
[TestMethod]
public void TheReminderFiresAfterFiveSeconds()
{
    using var ui = UITest.Mount(time => new Reminder(time)); // time is ui.Time

    ui.Click(ui.FindByText("Remind me in 5 s"));
    ui.AdvanceTime(TimeSpan.FromSeconds(4));
    ui.Expect("due").IsHidden();

    ui.AdvanceTime(TimeSpan.FromSeconds(1));
    ui.Expect("due").IsVisible();
}
```
<!-- endsnippet -->

Code made before the test, such as an application given to `Run` with its clock, takes a `ManualTimeProvider` that
the test creates first and also passes as `TestOptions.Time`, which `ui.Time` then is:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#time-run -->
```csharp
[TestMethod]
public void TheApplicationsReminderFires()
{
    var time = new ManualTimeProvider();
    UITest.Run(new ReminderApp(time), ui =>
    {
        ui.Click(ui.FindByText("Remind me in 5 s"));
        ui.AdvanceTime(TimeSpan.FromSeconds(5)); // moves ui.Time, which is time
        ui.Expect("due").IsVisible();
    }, new TestOptions { Time = time });
}
```
<!-- endsnippet -->

Timers of a `ManualTimeProvider` fire inside `Advance`, on the test's thread, in order of their due times.

## Animation

Animations and transitions stand still until time moves, so a test can look at any moment of one. `RunAnimations`
moves time until none runs and returns how long that took:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#animation -->
```csharp
[TestMethod]
public void TheGreetingFadesOutWhenItGoes()
{
    using var ui = UITest.Mount(() => new SignIn());
    ui.Type("user", "Ada");
    ui.Click("sign-in");
    Node welcome = ui.FindByTestId("welcome");

    ui.Find<SignIn>().IsSignedIn = false;           // state written directly: run the window before reading a node
    ui.RunUntilIdle();
    Assert.IsTrue(welcome.IsExiting, "time stands still: the exit waits for the test");

    TimeSpan took = ui.RunAnimations();
    ui.Expect("welcome").IsAbsent();
    Assert.AreEqual(TimeSpan.FromMilliseconds(176), took); // 167 ms, in frames of 16 ms
}
```
<!-- endsnippet -->

`RunAnimations` fails if animations still run after a limit (60 seconds by default), as an endless one would. It
runs exits to their end too: a node leaving with an `.Exit(...)` style, a list item, a closing content dialog (gone
from the window's overlays once it returns). Waits that are not animations, such as a toast's time on screen or a
caret's blink, do not keep it going; move time over them with `AdvanceTime`. To check a value half way,
`AdvanceTime` to that moment and capture.

## Colours

`HasBackground`, `HasForeground` and `HasBorder` check a look without comparing pixels. They read
`Node.ResolvedColors`, what a node paints with: its background, border and foreground (the colour of text and icons,
its own or inherited), every theme token resolved in the theme in effect at it and the state styles of the states it
is in applied. Given a token, they resolve it in the theme of the window or popup the node is in:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#colours -->
```csharp
[TestMethod]
public void TheButtonTakesItsHoverColour()
{
    using var ui = UITest.Mount(() => new SignIn());
    ui.Expect("sign-in").HasBackground(FluentColors.ControlFillColorDefault);

    ui.Hover("sign-in");
    ui.RunAnimations();
    ui.Expect("sign-in").HasBackground(FluentColors.ControlFillColorSecondary);
    ui.Expect(ui.FindByText("Sign in")).HasForeground(FluentColors.TextFillColorPrimary);
}
```
<!-- endsnippet -->

The values are those the node settles on: during a transition what is painted is on its way to them, so let
animations run first. A subtree with a theme of its own (`.Theme(...)`) is checked with a colour
(`HasBackground(Color)`), since the token is resolved in the window's theme.

## Asynchronous work

Continuations after `await`, `Background.Run` results and inbox deliveries are posted to the UI thread, which in a
test is the test's own thread. They run only when the test runs them, so a test sees the same order on every run:

- `RunUntilIdle()` runs posted work and delivers frames until there is neither. It waits for `Background.Run`
  work started on the UI thread, including work finishing after unmount. Every action above ends with it.
  It does not move time, and it does not wait for
  threads of your own, timers of a `ManualTimeProvider` you have not advanced, or a task that nothing completes.
- `RunUntil(() => condition)` runs as `RunUntilIdle` does until a condition holds, waiting for work that other
  threads post:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#async -->
```csharp
[TestMethod]
public void DataFromAnotherThreadArrives()
{
    using var ui = UITest.Mount(() => new SignIn());
    SignIn form = ui.Find<SignIn>();
    var names = new Inbox<string>(name => form.User = name);

    new Thread(() => names.Send("Grace")).Start();

    ui.RunUntil(() => form.User == "Grace"); // RunUntilIdle would not wait for this thread
    ui.Expect("user").HasText("Grace");
}
```
<!-- endsnippet -->

- `Await(task)` runs the window until a task completes and returns its result or throws its exception.
- Both fail after `TestOptions.Timeout` (10 seconds by default), which only a broken test reaches.

A fake service whose methods return the task of a `TaskCompletionSource` lets the test decide when a call ends and
how; [Asynchronous work](async.md#testing-asynchronous-code) shows that for handlers, commands and resources.

## Appearance, theme, direction and scale

The environment of the window is a set of properties of `UITest`. Setting one notifies the window, as the system
would, and runs until idle:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#environment -->
```csharp
[TestMethod]
public void TheFormFollowsTheSystemAndTheWindow()
{
    using var ui = UITest.Mount(() => new SignIn(), new Size(320, 200));

    ui.Appearance = new SystemAppearance(IsDark: true);
    Assert.IsTrue(ui.Theme.IsDark);
    ui.SetThemeMode(ThemeMode.Light);            // the application overrides the system
    Assert.IsFalse(ui.Theme.IsDark);

    float left = UITest.BoundsOf(ui.FindByTestId("sign-in")).X;
    ui.Direction = LayoutDirection.RightToLeft;
    Assert.IsGreaterThan(left, UITest.BoundsOf(ui.FindByTestId("sign-in")).X);

    ui.Scale = 2;
    Assert.AreEqual(640, ui.Capture().Width);   // device pixels
}
```
<!-- endsnippet -->

| Property or method | What it changes |
|---|---|
| `Appearance` | The system appearance: dark, high contrast, reduced motion, accent colour |
| `SetThemeMode(mode)` | The application's choice of light, dark or the system's (`AppTheme.Mode`) |
| `Direction` | The window's layout direction, left to right or right to left |
| `Size` | The window's content size, as when the user resizes it |
| `Scale` | Device pixels per logical pixel, as when the window moves to another display |
| `WindowFocused` | Whether the window has keyboard focus |
| `MaterialSupport` | How much of a system material the platform draws behind popups ([Windows, popups and materials](windows.md)) |

### Options

`TestOptions`, passed to `Mount` or `Run`, set up the platform before the window opens:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#options -->
```csharp
[TestMethod]
public void AsOnAMacInTheDark()
{
    var options = new TestOptions
    {
        Scale = 2,
        Appearance = new SystemAppearance(IsDark: true),
        PrimaryModifier = KeyModifiers.Meta,          // shortcuts use Cmd
    };
    using var ui = UITest.Mount(() => new SignIn(), options);

    Assert.IsTrue(ui.Theme.IsDark);
    Assert.AreEqual(2, ui.Scale);
}
```
<!-- endsnippet -->

`PrimaryModifier` also decides which editing keys text boxes follow: `Control` for Windows' (which Linux, Android and
the web elsewhere share), `Meta` for Apple's. With `InterpretsKeys = true` as well, a key in a text box goes through
AppKit's standard key bindings, as on macOS, where `Home` and `End` scroll; without it, `Meta` tests as on iOS with a
hardware keyboard.

They also choose the frame interval, the timeout, the text system, the image decoder, the renderer that draws
captures, or whether frames go into `RecordingPaintSink` (`PaintsIntoSink`, read via `UITest.Sink`) with simulated `TestNativeTextField` controls (`NativeTextFields`). `RecordingPaintSink` checks what the core promises a sink: a node painted again only because something inside it
changed (`ContentChanged` is false) must send its own commands as before, or the frame throws.

## Capture and reference images

`Capture()` draws the window's last frame and returns it as an `Image`: premultiplied RGBA at the window's pixel size,
whose pixels a test can read:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#pixels -->
```csharp
Image image = ui.Capture();                    // premultiplied RGBA, at the window's pixel size
Rect button = UITest.BoundsOf(ui.FindByTestId("sign-in"));
Pixel inside = image[(int)button.X + 4, (int)button.Y + 4];
Pixel outside = image[(int)button.X - 4, (int)button.Y + 4];
Assert.AreNotEqual(outside, inside);
```
<!-- endsnippet -->

`AssertMatchesReference` compares a capture with a reference image kept with the tests:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#capture -->
```csharp
ui.AssertMatchesReference(reference);          // "sign-in" alone is References/sign-in.png next to this file
```
<!-- endsnippet -->

- The reference is `References/<name>.png` beside the test's source file (or a path ending in `.png`, relative to
  that directory). The source file's path is the one the compiler recorded, so the tests must run on a machine that
  has the sources at that place.
- When the reference does not exist yet, the capture is written as the reference and the test fails, so that a
  person looks at the image before committing it.
- When the capture differs by more than the tolerance (1 per channel by default, the bound between Fuju's
  renderers) in more pixels than allowed (none by default), the test fails and writes the capture and an image of
  the differences to the directory named by `FUJU_TEST_OUTPUT`, or to `fuju-reference-failures` in the temporary
  directory.
- To accept a change, run the tests with `FUJU_UPDATE_REFERENCES=1`: every compared capture is written as the
  reference, and nothing fails. Review the changed images before committing them.

```sh
FUJU_UPDATE_REFERENCES=1 dotnet test
```

A reference holds a whole look still: any change in how Fuju draws fails it, whether or not the component still does
what it should. Check what a component does with expectations, the sink, or a capture's pixels where it draws, and keep
a reference for a look that is meant not to change.

A reference is portable, the same on every machine, only when it is drawn by the software renderer and laid out
with the test text system, which are the defaults. The software renderer is a port of Fuju's GPU shaders to the CPU
that gives the same bytes everywhere. The test text system, `TestTextSystem`, has fixed metrics and no fonts: every
character other than a space is a filled box half as wide as the font size, so a capture shows text as blocks and does not depend on the fonts
installed. A capture with a system's real text system (`TestOptions.TextSystem`) or through a GPU renderer is exact
for that system but differs on another, so keep such references per system.

### Video and shared surfaces

A test window draws video textures and external textures as a GPU window does, so a component that shows a camera's
or a decoder's frames tests its pixels and its steady frames without a GPU:

- **Video textures.** `AppWindow.CreateVideoTexture` works in a test window, in NV12 or YUY2. Each
  `VideoTexture.Update` is converted to RGB as the GPU renderers convert it, and
  `TestRenderer.VideoTextureUpdateCount` counts the frames.
- **Shared surfaces.** A `SoftwareSurface` is pixels in native memory that the window imports as an external texture
  (`ExternalTextureKind.SoftwarePixels`), as a GPU surface is shared. The window reads them where they are whenever it
  is captured, so write the next picture and call `NotifyUpdated`, or `Replace` the texture with another surface of a
  pool. Neither allocates, so a camera's steady frames can be checked with `Allocations.AssertNone`. Dispose a
  surface only after the texture that reads it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SurfaceTests.cs#surface -->
```csharp
[TestMethod]
public void TheFrameIsShownAndAFrameFromThePoolAllocatesNothing()
{
    var shown = new Signal<ExternalTexture?>(null);
    using var ui = UITest.Mount(() => Canvas(c =>
    {
        if (shown.Value is { } frame)
            c.DrawExternalTexture(frame, new Rect(0, 0, 64, 48));
    }).Width(64).Height(48).TestId("preview"));

    using var first = new SoftwareSurface(64, 48);       // BGRA, premultiplied
    using var second = new SoftwareSurface(64, 48);
    first.Fill(200, 40, 10, 255);
    second.Fill(10, 40, 200, 255);
    ExternalTexture texture = AppWindow.Of(ui.Root).CreateExternalTexture(first.Descriptor);
    shown.Value = texture;
    ui.RunUntilIdle();
    Assert.AreEqual(new Pixel(200, 40, 10, 255), ui.Capture()[10, 10]);

    // Each frame the next surface of the pool is shown: nothing is allocated.
    SoftwareSurface[] pool = [first, second];
    Allocations.AssertNone(8, i =>
    {
        texture.Replace(pool[i % 2].Descriptor);
        ui.RunUntilIdle();
    });
}
```
<!-- endsnippet -->

### Capturing on the GPU

`TestOptions.CreateRenderer` chooses the renderer that draws captures. Pass a platform's offscreen renderer to
capture what that GPU renderer draws:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#renderer -->
```csharp
static TestOptions CaptureWith(Func<IRenderer> offscreenRenderer) => new()
{
    CreateRenderer = offscreenRenderer,        // MetalRenderer.CreateOffscreen on macOS, say
};
```
<!-- endsnippet -->

The factories are `MetalRenderer.CreateOffscreen` (in `Fuju.Apple`), `D3D11Renderer.CreateOffscreen` (in
`Fuju.Windows`) and `WgpuRenderer.CreateOffscreen` (in `Fuju.Linux`); the platform's text systems are
`CoreTextSystem`, `DirectWriteTextSystem` and `LinuxTextSystem`. A test project that uses them references the
platform package, and runs only on that system and on a machine with that GPU. The example above is not run on a GPU by this
guide's tests, which pass the software renderer to it.

## Allocations

A frame that only changes values (an animation, a level, a scroll position) can allocate nothing, so that it leaves
no garbage for the collector to pause on. `Allocations.AssertNone` checks that for code the test gives as a step,
here the frames of a level meter the application draws:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignIn.cs#meter -->
```csharp
// A level the application draws itself, changing on every frame while it records.
public sealed partial class LevelMeter : Component
{
    [State] public partial float Level { get; set; }

    protected override Node Build() =>
        Canvas(c => c.FillRect(new Rect(0, 0, c.Size.Width * Level, c.Size.Height), c.Foreground))
            .Height(8).AlignSelf(Align.Stretch).AccessibleName("Level");
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#allocations -->
```csharp
[TestMethod]
public void TheMeterDrawsEveryLevelWithoutAllocating()
{
    using var ui = UITest.Mount(() => new LevelMeter());
    LevelMeter meter = ui.Find<LevelMeter>();

    Allocations.AssertNone(60, i =>
    {
        meter.Level = i / 60f;
        ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
    }, "frames of a changing level");
}
```
<!-- endsnippet -->

- **Every step runs twice.** The steps run once with 0 to `steps - 1` to warm up, then again to be measured, so the
  measured calls follow paths already taken: buffers have grown and caches are filled. A step that alternates between
  states (`i % 2`) covers each in the warm-up. A test that counts what its step does counts it twice.
- **A failure names the steps that allocated**, and what the warm-up allocated: `frames of a changing level allocated
  48 bytes in 2 of 60 steps (step 3: 24, step 40: 24); the warm-up allocated 1840`.
- **Why not `GC.GetAllocatedBytesForCurrentThread` around a loop.** A garbage collection that runs meanwhile, a
  background one in particular, can make that counter report up to a few kilobytes nothing allocated; whether one runs
  depends on what earlier tests left behind and on time, so such a test fails now and then. `Allocations` measures in
  a region no garbage collection runs in, and waits for one in progress before it starts.
- **What the runtime allocates to make a call is not the step's.** Under Native AOT the runtime keeps the targets of
  interface calls in a table the whole process shares, which can lose one at any time, by calls on other threads
  too; finding it again allocates 32 bytes. `Allocations` recognises these objects by their type and gives them apart
  (`RuntimeBytes`). Everything else counts, an object of the same size too.
- **A bound rather than nothing:** `Allocations.Measure` returns the bytes of each step and of the warm-up.
- **The test's thread only.** Work a step hands to another thread is not counted.
- **Run them as a Native AOT executable too** (below): the form that ships is compiled differently, and can allocate
  where the JIT does not.

## Running the tests as a Native AOT executable

An application ships compiled ahead of time, where trimming removes code and reflection is not available, so a test
that passes under `dotnet test` (the JIT) can fail in the shipped form. The template's test project can be
published as a Native AOT executable that runs the same tests:

```sh
dotnet publish MyApp.Tests -c Release
MyApp.Tests/bin/Release/net11.0/osx-arm64/publish/MyApp.Tests
```

The project is published for the system you run the command on; the folder is named after it (`osx-arm64` on a Mac,
`win-x64` on Windows, where the executable is `MyApp.Tests.exe`, `linux-x64` or `linux-arm64` on Linux).

The executable runs every test and exits with a non-zero code if one fails. Run it from your source tree, on the
machine that built it: reference images are found through the paths of the test sources. A Release build has no
thread check ([threads](state.md#threads)), so tests that assert it belong to the Debug run.

An AI assistant that writes tests with you follows the skill [`docs/skills/fuju-testing`](../skills/fuju-testing/SKILL.md):
copy the folder into your project's skills directory (`.claude/skills/fuju-testing` for Claude Code) and it loads
when such work comes up.

Next: [Publishing and size](publishing.md).
