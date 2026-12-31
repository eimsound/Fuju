---
name: fuju-testing
description: Testing a Fuju application with Fuju.Testing. Use when writing, fixing or reviewing UI tests of a Fuju application or component (mounting it, acting by test identifier or intent, checking the window with Expect, auditing a screen, controlling time and asynchronous work, checking that frames allocate nothing), or when adding test identifiers to a Fuju UI.
---

# Testing a Fuju application

`Fuju.Testing` mounts a component, a window or a whole application on a test platform that opens no window, drives
it as a user would, and checks what it shows. Tests run under `dotnet test` with any test framework (the template uses
MSTest) and inside a Native AOT executable. A failure throws `UITestException`, which every framework counts as a
failed test. The full description is the guide page
[Testing](https://github.com/eimsound/Fuju/blob/main/docs/guide/testing.md); this skill is the way to write tests
with it.

Every test has one shape: **mount, act by test identifier or intent, expect.** Write each test in that shape unless a
branch below says otherwise.

## 1. The shape

The examples test this component:

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuTesting/Tasks.cs#component -->
```csharp
/// <summary>A to-do list: a field and a button add a task; each task is a row with a check box and a delete button.</summary>
public sealed partial class Tasks : Component
{
    private int _nextId = 1;

    [State] public partial string Draft { get; set; } = "";
    public StateList<TaskItem> Items { get; } = [];

    protected override Node Build() =>
        Column(
            Row(
                TextField(() => Draft, v => Draft = v).Header("New task").Grow().TestId("new-task"),
                AccentButton("Add", Add).Enabled(() => Draft.Trim().Length > 0).TestId("add")
            ).Gap(8).AlignItems(Align.End),
            Text(() => $"{Remaining} left").TestId("remaining"),
            Column(
                For(() => Items, t => t.Id, task =>
                    Row(
                        CheckBox(task.Title, () => task.Done, v => task.Done = v).Grow(),
                        Button("Delete", () => Items.Remove(task))
                    ).Gap(8).TestId($"task:{task.Id}"))        // one identifier per item: area:key
            ).Gap(4)
        ).Padding(16).Gap(8);

    private int Remaining => Items.Count(t => !t.Done);

    private void Add()
    {
        Items.Add(new TaskItem(_nextId++, Draft.Trim()));
        Draft = "";
    }
}

public sealed partial class TaskItem(int id, string title) : Observable
{
    public int Id { get; } = id;
    public string Title { get; } = title;
    [State] public partial bool Done { get; set; }
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuTesting/FujuTestingSkillTests.cs#shape -->
```csharp
[TestMethod]
public void AddingATaskListsItAndCountsIt()
{
    using var ui = UITest.Mount(() => new Tasks());     // mount

    ui.Fill("new-task", "Buy milk");                    // act, by test identifier and intent
    ui.Click("add");

    ui.Expect("task:1").ContainsText("Buy milk");        // expect
    ui.Expect("remaining").HasText("1 left");
    ui.Expect("new-task").HasText("");
    ui.Expect("add").IsDisabled();
}
```
<!-- endsnippet -->

- `UITest.Mount(() => new Component())` for a component, `Mount(content, new Size(w, h))` for a size,
  `UITest.Run(new MainApp(), ui => { ... })` for the whole application (startup, shutdown, `OnUnhandledException`).
  Always `using var ui`.
- The usings: `Fuju`, `Fuju.Testing`, and `Fuju.Accessibility` when the test names a `SemanticRole`.

## 2. Test identifiers

A test names nodes by `.TestId("...")`. Add identifiers to the application's UI where a test needs them:

- **On one node in the window**: `ui.Audit()` fails on a repeated one, `FindByTestId` and every call taking an
  identifier fail on it, and system UI automation tools assume it. Never repeat an identifier in each item of a list.
- **Each item of a set has its own, `area:item`** (`task:1`, `nav:settings`), with the item's stable key after the
  colon. A part inside an item (each row's "Delete") gets none; find it within the item by role, label or text
  (section 3).
- **Stable words**: `sign-in`, lower case with hyphens; never shown or translated text.
- **On the control**: the node a control factory returns (`ToggleSwitch(...).TestId("wifi")`), never a node inside
  it. A control that is no accessibility element itself (number box, auto-suggest box, expander, settings expander,
  tab view, split button) passes its identifier to the element that stands for it, or carries it on its own element
  once named; expectations work either way.

## 3. Act

| The test wants | Call |
|---|---|
| A text field to hold a text | `ui.Fill("id", text)` (replaces); `ui.Type("id", text)` adds to what is there |
| A click, a double click, a right click, a hover | `ui.Click("id")`, `DoubleClick`, `RightClick`, `Hover` |
| A check box, switch or toggle on or off; a radio button on | `ui.Check("id")`, `ui.Uncheck("id")` |
| An item chosen in a combo box, radio group, segmented control, tab view, selector bar or list | `ui.Select("id", "Item name")` |
| A slider's or number box's number | `ui.SetValue("id", 18)` |
| An expander, tree item or combo box open or closed | `ui.Expand("id")`, `ui.Collapse("id")` |
| Keyboard | `ui.Focus("id")`, `ui.Type(text)`, `ui.Press(Key.Enter)`, `ui.PressShortcut('s')`, `ui.Tab()` |
| A drag, a scroll | `ui.Drag("from", "to")` (or a point in the window), `ui.Scroll("id", dx, dy)` |
| Drag and drop: within the window, from another application | `ui.DragAndDrop("source", "target")`; `ui.DropFiles("target", "/a.txt")`, `ui.DropText("target", text)` |
| A finger: a tap, a double tap, a press and hold, a swipe, a pinch | `ui.Tap("id")`, `DoubleTap`, `LongPress`, `ui.Swipe("id", dx, dy)`, `ui.Pinch("id", scale)` (and `rotation:`, radians clockwise); raw touches with their own ids are `ui.Window.TouchDown(point, id)`, `TouchMove`, `TouchUp`, `TouchCancel` |

The intent calls (`Fill`, `Check`, `Uncheck`, `Select`, `SetValue`, `Expand`, `Collapse`) do nothing when the control
is so already and fail when it is not so afterwards. Each call takes a node where it takes an identifier. A node
without its own identifier is found in this order: within its item or container (`ui.Within("task:1")`), by what a
screen reader calls it (`FindByLabel("Buy milk")`, `FindByRole(SemanticRole.Button, "Delete")`), by text
(`FindByText("Delete")`), by type or predicate (`Find<T>()`, `Find(n => ...)`):

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuTesting/FujuTestingSkillTests.cs#item -->
```csharp
[TestMethod]
public void CompletingAndDeletingATask()
{
    using var ui = UITest.Mount(() => new Tasks());
    ui.Fill("new-task", "Buy milk");
    ui.Click("add");
    ui.Fill("new-task", "Call Ada");
    ui.Click("add");

    NodeQuery milk = ui.Within("task:1");                    // a part of an item: found inside the item
    ui.Check(milk.FindByRole(SemanticRole.CheckBox));
    ui.Expect(milk.FindByRole(SemanticRole.CheckBox)).IsChecked();
    ui.Expect("remaining").HasText("1 left");

    ui.Click(milk.FindByRole(SemanticRole.Button, "Delete"));
    ui.Expect("task:1").IsAbsent();
    ui.ExpectText("Buy milk").IsAbsent();
    ui.Expect("task:2").IsVisible();
}
```
<!-- endsnippet -->

## 4. Expect

`ui.Expect("id")` (or `ui.Expect(node)`) and one member per question; members chain. `ui.ExpectText("Saved")` is the
expectation of the one text node showing exactly that text: the way to say a text is or is not shown
(`ui.ExpectText("No results").IsAbsent()`, `ui.Within("task:1").ExpectText("Buy milk").IsVisible()`). An expectation
checks and returns no value.

| The question | Member |
|---|---|
| Is it there? | `Exists()`, `IsAbsent()` |
| Is it shown? | `IsVisible()`; `IsHidden()` (not visible, or no size) |
| Can the user operate it? | `IsEnabled()`, `IsDisabled()` |
| Has it keyboard focus (it or a part of it)? | `IsFocused()`, `IsNotFocused()`; the exact node: `Assert.AreSame(node, ui.FocusedNode)` |
| What does it say? | `HasText(text)` exactly, `ContainsText(text)`; a container's text is all the text inside it joined by spaces |
| What is a field, combo box or date picker set to? | `HasValue("text")` |
| What number is a slider, number box or progress bar at? | `HasValue(18)`, `HasValue(0.5, tolerance: 0.01)` |
| Is a check box, switch, toggle or radio button on? | `IsChecked()`, `IsUnchecked()`, `IsIndeterminate()` |
| Which item of a radio group, segmented control, tab view, selector bar or list is chosen? | `HasSelected("Item name")` (a combo box: `HasValue`) |
| Is this tab, list item or tree item selected? | `IsSelected()`, `IsNotSelected()` |
| Is it open? | `IsExpanded()`, `IsCollapsed()` |
| Does it report an invalid value? | `IsInvalid()`, `IsValid()` |
| What does a screen reader call it? | `HasName(name)` |
| What did a checker or a search mark in an editor's text? | `HasAnnotation(TextAnnotationKind.SpellingError, "teh")`, `HasAnnotation(TextAnnotationKind.Error, "foo", "No such name")`, `HasNoAnnotation(kind)` |
| Which colour does it paint? | `HasBackground(token)`, `HasForeground(token)`, `HasBorder(token)` (or a `Color`) |

What a control is set to is read from the semantic tree, as a screen reader reads it, so it works for every control
that describes itself, the application's own included, and needs accessibility on (the default; `FujuAccessibility`
false makes those members fail and say so). A failure message says what was expected, what is there, where the node
is, and lists the window as assistive technology sees it: read it before changing the test.

An interface that reads `AppWindow.HasAssistiveTechnology` is tested with `ui.HasAssistiveTechnology = true`; reading the
semantic tree does not set it.

## 5. When not to use Expect

| The question | Read |
|---|---|
| What the application did beyond the window: saved, sent, stored | The object that holds it (a store, a fake service) |
| A component's or model's own state the window does not show, or under `UITest.Run` | `ui.Find<Tasks>().Items`, `ui.Find<Counter>().Count` |
| How many of something | `Assert.HasCount(n, ui.FindAllByRole(SemanticRole.CheckBox))` or the model's list |
| A node in mid-change | `node.IsExiting`; `ui.AdvanceTime(...)` to a moment of a transition |
| A value to compute with (the count shown before an action) | `ui.FindByTestId<TextNode>("count").Content` |
| Where something is | `UITest.BoundsOf(node)` |
| What is drawn | `ui.Capture()` and its pixels, or `ui.AssertMatchesReference("name")` |

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuTesting/FujuTestingSkillTests.cs#state -->
```csharp
[TestMethod]
public void TheModelHoldsWhatTheUserDid()
{
    using var ui = UITest.Mount(() => new Tasks());
    ui.Fill("new-task", "Buy milk");
    ui.Click("add");
    ui.Check(ui.FindByLabel("Buy milk"));

    // The window shows the task; whether the model is right is the model's question.
    TaskItem item = ui.Find<Tasks>().Items.Single();
    Assert.IsTrue(item.Done);
}
```
<!-- endsnippet -->

## 6. Audit each screen

`ui.Audit()` fails when a test identifier is on two nodes or an operable control has no name a screen reader can
say. Call it once per screen, in each state worth checking (empty, filled, a dialog open):

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuTesting/FujuTestingSkillTests.cs#audit -->
```csharp
[TestMethod]
public void TheListPassesItsAudit()
{
    using var ui = UITest.Mount(() => new Tasks());
    ui.Audit();                                         // empty
    ui.Fill("new-task", "Buy milk");
    ui.Click("add");
    ui.Fill("new-task", "Call Ada");
    ui.Click("add");
    ui.Audit();                                         // with items: still one identifier per node, every control named
}
```
<!-- endsnippet -->

When it fails on a name, fix the application (`.Header(...)` on a field, `.AccessibleName(...)`, `.LabelledBy(...)`),
not the test. A placeholder is not a name.

## 7. Time and asynchronous work

- Time moves only when the test moves it: `ui.AdvanceTime(span)`; code that waits takes a `TimeProvider`, and the
  test passes `ui.Time` ([Time](https://github.com/eimsound/Fuju/blob/main/docs/guide/testing.md#time)).
- Animations stand still until moved: `ui.RunAnimations()` runs them, exits included, to their end
  ([Animation](https://github.com/eimsound/Fuju/blob/main/docs/guide/testing.md#animation)).
- Every action and `AdvanceTime` run the window until idle first; `ui.RunUntilIdle()` is needed only after the test
  writes state directly or another thread posts work, before it reads a node itself (an `Expect` runs it on its own).
- Work posted from a thread of the test's own: `ui.RunUntil(() => condition)`; a task: `ui.Await(task)`
  ([Asynchronous work](https://github.com/eimsound/Fuju/blob/main/docs/guide/testing.md#asynchronous-work)).
- A fake service returns the task of a `TaskCompletionSource`, so the test decides when and how a call ends.

## 8. Allocations

A test that a frame, an event or a call allocates nothing gives it as a step to `Allocations.AssertNone(steps, i => ...)`
([Allocations](https://github.com/eimsound/Fuju/blob/main/docs/guide/testing.md#allocations)); a bound rather than
zero takes `Allocations.Measure` and its `Bytes`.

- The steps run twice, with the same indices: warm-up, then measured. Do not warm up by hand before them, and count a
  step's effects twice.
- A step that moves between states covers each with its index (`i % 2`), so the warm-up has been through every one.
- Never read `GC.GetAllocatedBytesForCurrentThread` around the code: a garbage collection during it makes the test
  fail now and then by a few kilobytes nothing allocated. Never switch background collection off to hide that.

## 9. Common mistakes

- **`RunUntilIdle()` after an action or before `Expect`.** Both already ran the window; the call adds nothing.
- **Retrying or waiting for an expectation** (loops, `Thread.Sleep`, polling). Nothing changes until the test acts or
  moves time; if an expectation fails, the window is in that state. Move time or run the work, then expect once.
- **Finding a node, casting it and reading a property** (`((TextNode)ui.FindByTestId("x")).Content`,
  `FindAccessible(...).Toggled`) and passing it to `Assert`. Use the `Expect` member for the question.
- **An identifier on a part of a control** (the text inside a button, the field inside a number box) or the same one
  on every item of a list. Put it on the control, `area:item` on items.
- **Finding by shown text across the window** where an identifier would do: the test breaks with a translation or a
  second match. Text, role and label are for parts within an item, and for text that is the point of the test.
- **One identifier repeated in each item** and `Within` to tell them apart: give each item its own (`task:1`).
- **`HasText` on a container** expecting one text: it joins every text inside. Use `ContainsText` or expect the text's
  own node.
- **Testing what the framework does** (that a button clicks, that a theme resolves). Test what the application does
  with it.

## Done when

Every test is mount, act, expect; every node a test names has an identifier by the rules of section 2; every screen
has one `Audit` call; no test sleeps, polls or calls `RunUntilIdle` after an action; and `dotnet test` passes.
