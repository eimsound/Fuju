# Testing

`Fuju.Testing` is the library for testing a Fuju application. It mounts a component, a window or the whole
application on a platform that opens no operating system window, drives it as a user would, controls time and
asynchronous work, and captures what is drawn as pixels. Tests run anywhere `dotnet test` runs, with any test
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

The examples on this page test this component and application:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignIn.cs#component -->
```csharp
public sealed partial class SignIn : Component
{
    [State] public partial string User { get; set; } = "";
    [State] public partial bool IsSignedIn { get; set; }

    protected override Node Build() =>
        Column(
            TextField(() => User, v => User = v).TestId("user"),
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
for `UITest`, `Fuju.Platform` for the system appearance a test sets, `Fuju.Graphics` and `Fuju.Theming` for colours
and themes in pixel checks. The template's test file has the first three; this page's tests use all five:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#usings -->
```csharp
using Fuju;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
```
<!-- endsnippet -->

## Mounting

`UITest.Mount` opens a window on a component and returns a `UITest`, the handle every other call goes through:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#mount -->
```csharp
[TestMethod]
public void SigningInGreetsTheUser()
{
    using var ui = UITest.Mount(() => new SignIn());

    ui.Type(ui.FindByTestId("user"), "Ada");
    ui.Click(ui.FindByText("Sign in"));

    Assert.AreEqual("Welcome, Ada", ui.FindByTestId<TextNode>("welcome").Content);
}
```
<!-- endsnippet -->

- `Mount(() => new SignIn())` opens a window of the default size; `Mount(content, new Size(w, h))` chooses the size,
  and `Mount(window)` takes a `Window` as an application's `MainWindow` returns it. Each takes `TestOptions` as a last
  argument ([below](#options)).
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
        ui.Type(ui.FindByTestId("user"), "Ada");
        ui.Click(ui.FindByTestId("sign-in"));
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

## Finding nodes

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#find -->
```csharp
Node button = ui.FindByTestId("sign-in");                           // by test identifier
TextNode label = ui.FindByText("Sign in");                          // by exact text
SignIn form = ui.Find<SignIn>();                                    // by type: the one node of it
List<TextEditorNode> fields = ui.FindAll<TextEditorNode>();         // every node of a type
Node? welcome = ui.TryFind(n => n.TestIdentifier == "welcome");     // null when absent
Rect bounds = UITest.BoundsOf(button);                              // where it is, in window coordinates
```
<!-- endsnippet -->

- A test identifier is set with the `.TestId("...")` modifier. It is not shown, changes neither layout nor
  painting, and is the most stable way to find a node: text changes with translations, structure with refactoring.
- `FindByText` matches a text node's whole content. `FindAllContainingText` finds every text node containing a
  string.
- `Find<T>()`, `Find<T>(predicate)`, `Find(predicate)` and `FindAll` search by type and condition, in tree order
  (parents before children). They search the window's tree, then its overlays (a dialog, toasts), then its open
  popups (menus, drop-downs, tooltips).
- The `Find…` forms expect exactly one node and fail otherwise; `TryFind` returns `null` for none. When more than
  one node matches, the message lists each with the identified containers around it. `FindByTestId<T>` fails too
  when the identifier is on a node of another type as well, rather than pick the one of type `T`: a card's
  identifier given again to something inside it is a clash to fix, not to step around.
- `Within(node)` and `Within("test-id")` search one container's subtree only, with the same `Find…` methods, so a
  node is named by what is unique in its part of the window. Queries nest: `ui.Within("page").Within("card")`.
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
    public StateList<string> Subjects { get; } = [.. Enumerable.Range(1, 30).Select(i => "Message " + i)];

    protected override Node Build() =>
        ScrollView(
            Column(
                For(() => Subjects, s => s, subject =>
                    Row(Text(subject).Grow(), Button("Delete", () => Subjects.Remove(subject)))
                        .Gap(8).Padding(8).TestId(subject))
            ).Gap(4)
        ).Height(200);
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#ambiguous -->
```csharp
var error = Assert.ThrowsExactly<UITestException>(() => ui.FindByText("Delete"));
StringAssert.StartsWith(error.Message, "30 nodes with the text \"Delete\" were found, not one:");
StringAssert.Contains(error.Message, "TextNode \"Delete\" in RowLayout \"Message 1\"");
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#within -->
```csharp
[TestMethod]
public void DeletingTheTwentyFifthMessage()
{
    using var ui = UITest.Mount(() => new Mailbox());

    // Out of view below the fold: the click scrolls it in first, as a person would.
    ui.Click(ui.Within("Message 25").FindByText("Delete"));

    Assert.HasCount(29, ui.Find<Mailbox>().Subjects);
    Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "Message 25"));
}
```
<!-- endsnippet -->

## Input by intent

The `UITest` methods act as a user would and then run the window until it is idle, so the test sees the result at
once:

| Method | What it does |
|---|---|
| `Click(node)`, `DoubleClick(node)`, `RightClick(node)` | Moves the pointer to the node's centre and clicks there |
| `Hover(node)`, `Unhover()` | Moves the pointer over the node, or out of the window |
| `Drag(from, to)` | Presses on a node, moves in steps to a point or another node, releases |
| `Scroll(node, dx, dy)` | Scrolls over a node by a delta in logical pixels |
| `Type(node, text)` | Clicks the node, then types the text into it |
| `Type(text)` | Types as a keyboard does: a key press for each character, which arrives as text where nothing handled the press |
| `Commit(text)` | Delivers the whole text at once, as an input method commits it, without key presses |
| `Press(key, modifiers)` | Presses and releases a key; returns whether something handled it |
| `PressShortcut(key)` | Presses a key with the shortcut modifier, `Ctrl` unless `TestOptions.PrimaryModifier` says `Meta` (`Cmd`) |
| `Tab()`, `Tab(backward: true)` | Moves focus |
| `Focus(node)` | Gives a node focus directly, as a program does |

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
        ComboBox(() => Colour, v => Colour = v, ["Red", "Green", "Blue", "Grey"]).TestId("colour");
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#type-ahead -->
```csharp
[TestMethod]
public void TypingTheStartOfAColourChoosesIt()
{
    using var ui = UITest.Mount(() => new ColourPicker());

    ui.Focus(ui.FindByTestId("colour"));
    ui.Type("gre");                  // key presses: the combo box searches by them, as on a keyboard

    Assert.AreEqual("Green", ui.Find<ColourPicker>().Colour);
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

    ui.Focus(ui.FindByTestId("user"));
    ui.Type("Ada");
    ui.Tab();                        // focus moves to the button
    ui.Press(Key.Space);             // and Space clicks it

    Assert.IsTrue(ui.Find<SignIn>().IsSignedIn);
    Assert.AreSame(ui.FindByTestId("sign-in"), ui.FocusedNode);
}
```
<!-- endsnippet -->

Keys are `Key` values (namespace `Fuju`): `Key.Enter`, `Key.Tab`, `Key.Space`, `Key.Escape`, `Key.FromCodePoint('a')`,
and every other named key through `NamedKey`, which converts to a `Key`: `ui.Press(NamedKey.ArrowRight)`,
`NamedKey.Home`, `NamedKey.PageDown`. A `char` converts too: `ui.Press('a')`. Raw events
(one pointer move, a key down without its key up, an input method composition) are methods of `ui.Window`, the
`TestWindow`; they deliver one event and run nothing.

Drag and drop and file pickers have their own methods (`DragAndDrop`, `DropFiles`, `DropText`, `AnswerFilePicker`,
`CancelFilePicker`, and the in-memory `TestFile` and `TestFolder`; see [Desktop integration](desktop-integration.md)), and so does what a screen reader sees
(`Accessibility`, `FindAccessible`, `PerformAccessibilityAction`; see [Accessibility](accessibility.md)). A URI the
application opens with `UriLauncher` starts nothing: `ui.Platform.OpenedUris` lists them in order.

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
    Assert.IsFalse(ui.FindByTestId("due").IsVisible);

    ui.AdvanceTime(TimeSpan.FromSeconds(1));
    Assert.IsTrue(ui.FindByTestId("due").IsVisible);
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
        Assert.IsTrue(ui.FindByTestId("due").IsVisible);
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
    ui.Type(ui.FindByTestId("user"), "Ada");
    ui.Click(ui.FindByText("Sign in"));
    Node welcome = ui.FindByTestId("welcome");

    ui.Find<SignIn>().IsSignedIn = false;
    ui.RunUntilIdle();
    Assert.IsTrue(welcome.IsExiting, "time stands still: the exit waits for the test");

    TimeSpan took = ui.RunAnimations();
    Assert.IsNull(ui.TryFind(n => n == welcome));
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

`Node.ResolvedColors` is what a node paints with: its background, border and foreground (the colour of text and
icons, its own or inherited), every theme token resolved in the theme in effect at it and the state styles of the
states it is in applied. A test checks a look with it without comparing pixels:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Testing/SignInTests.cs#colours -->
```csharp
[TestMethod]
public void TheButtonTakesItsHoverColour()
{
    using var ui = UITest.Mount(() => new SignIn());
    Node button = ui.FindByTestId("sign-in");
    Assert.AreEqual(ui.Theme.Get(FluentColors.ControlFillColorDefault), button.ResolvedColors.Background);

    ui.Hover(button);
    ui.RunAnimations();
    Assert.AreEqual(ui.Theme.Get(FluentColors.ControlFillColorSecondary), button.ResolvedColors.Background);
    Assert.AreEqual(ui.Theme.Get(FluentColors.TextFillColorPrimary), ui.FindByText("Sign in").ResolvedColors.Foreground);
}
```
<!-- endsnippet -->

The values are those the node settles on: during a transition what is painted is on its way to them, so let
animations run first.

## Asynchronous work

Continuations after `await`, `Background.Run` results and inbox deliveries are posted to the UI thread, which in a
test is the test's own thread. They run only when the test runs them, so a test sees the same order on every run:

- `RunUntilIdle()` runs posted work and delivers frames until there is neither, and waits for `Background.Run`
  work that the component awaits. Every action above ends with it. It does not move time, and it does not wait for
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
[TestMethod]
public void TheFormLooksAsBefore()
{
    using var ui = UITest.Mount(() => new SignIn(), new Size(240, 140));
    ui.Type(ui.FindByTestId("user"), "Ada");

    ui.AssertMatchesReference("sign-in");          // References/sign-in.png next to this file
}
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

A reference is portable, the same on every machine, only when it is drawn by the software renderer and laid out
with the test text system, which are the defaults. The software renderer is a port of Fuju's GPU shaders to the CPU
that gives the same bytes everywhere. The test text system, `TestTextSystem`, has fixed metrics and no fonts: every
character other than a space is a filled box half as wide as the font size, so a capture shows text as blocks and does not depend on the fonts
installed. A capture with a system's real text system (`TestOptions.TextSystem`) or through a GPU renderer is exact
for that system but differs on another, so keep such references per system.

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

## Running the tests as a Native AOT executable

An application ships compiled ahead of time, where trimming removes code and reflection is not available, so a test
that passes under `dotnet test` (the JIT) can fail in the shipped form. The template's test project can be
published as a Native AOT executable that runs the same tests:

```sh
dotnet publish MyApp.Tests -c Release
MyApp.Tests/bin/Release/net11.0/osx-arm64/publish/MyApp.Tests
```

The project is published for the system you run the command on; the folder is named after it (`osx-arm64` on a Mac,
`win-x64` on Windows, where the executable is `MyApp.Tests.exe`, `linux-x64` or `linux-arm64` on Linux). These
two commands are what the delivery checks in `tools/delivery/` run on macOS, Windows and Linux.

The executable runs every test and exits with a non-zero code if one fails. Run it from your source tree, on the
machine that built it: reference images are found through the paths of the test sources. A Release build has no
thread check ([threads](state.md#threads)), so tests that assert it belong to the Debug run.

Next: [Publishing and size](publishing.md).
