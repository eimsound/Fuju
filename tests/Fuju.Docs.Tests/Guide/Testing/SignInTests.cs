// snippet: usings
using Fuju;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
// endsnippet: usings
using static Fuju.UI;

namespace Testing.Tests;

[TestClass]
public sealed class SignInTests
{
    // snippet: mount
    [TestMethod]
    public void SigningInGreetsTheUser()
    {
        using var ui = UITest.Mount(() => new SignIn());

        ui.Type("user", "Ada");
        ui.Click("sign-in");

        ui.Expect("welcome").HasText("Welcome, Ada");
    }
    // endsnippet: mount

    // snippet: run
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
    // endsnippet: run

    // snippet: expect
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
    // endsnippet: expect

    [TestMethod]
    public void AFailedExpectationSaysWhatIsThere()
    {
        using var ui = UITest.Mount(() => new SignIn());
        ui.Type("user", "Ada");
        ui.Click("sign-in");

        // snippet: expect-fails
        var error = Assert.ThrowsExactly<UITestException>(() => ui.Expect("welcome").HasText("Welcome, Grace"));
        StringAssert.StartsWith(error.Message, """
            Expected "welcome" to have the text "Welcome, Grace", but it has "Welcome, Ada".
            Where: TextNode "welcome"
            """);
        // endsnippet: expect-fails
    }

    // snippet: intent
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
    // endsnippet: intent

    // snippet: audit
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
    // endsnippet: audit

    [TestMethod]
    public void AnAuditNamesWhatFails()
    {
        // snippet: audit-fails
        using var ui = UITest.Mount(() => Column(
            TextField(),                                    // no header, no accessible name
            Button("Delete", () => { }).TestId("delete"),
            Button("Delete all", () => { }).TestId("delete")));

        var error = Assert.ThrowsExactly<UITestException>(ui.Audit);
        StringAssert.StartsWith(error.Message, "The window fails its audit in 2 places:");
        StringAssert.Contains(error.Message, "The test identifier \"delete\" is on 2 nodes:");
        StringAssert.Contains(error.Message, "TextInput, the node TextEditorNode has no name a screen reader can say");
        // endsnippet: audit-fails
    }

    [TestMethod]
    public void FindingNodes()
    {
        using var ui = UITest.Mount(() => new SignIn());

        // snippet: find
        Node button = ui.FindByTestId("sign-in");                           // by test identifier
        Node field = ui.FindByLabel("User name");                           // by the name a screen reader says
        Node same = ui.FindByRole(SemanticRole.Button, "Sign in");          // by role and name
        TextNode label = ui.FindByText("Sign in");                          // by exact text
        SignIn form = ui.Find<SignIn>();                                    // by type: the one node of it
        List<TextEditorNode> fields = ui.FindAll<TextEditorNode>();         // every node of a type
        Node? welcome = ui.TryFind(n => n.TestIdentifier == "welcome");     // null when absent
        Rect bounds = UITest.BoundsOf(button);                              // where it is, in window coordinates
        // endsnippet: find

        Assert.AreSame(ui.FindByTestId("user"), field);
        Assert.AreSame(button, same);
        Assert.AreEqual(label.Parent, button);
        Assert.IsFalse(form.IsSignedIn);
        Assert.HasCount(1, fields);
        Assert.IsNull(welcome);
        Assert.IsGreaterThan(0, bounds.Width);
    }

    [TestMethod]
    public void FindingFailsWithAMessage()
    {
        using var ui = UITest.Mount(() => new SignIn());

        // snippet: find-fails
        var error = Assert.ThrowsExactly<UITestException>(() => ui.FindByTestId("welcome"));
        Assert.AreEqual("No node with the test identifier \"welcome\" was found.", error.Message);
        // endsnippet: find-fails
    }

    // snippet: within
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
    // endsnippet: within

    [TestMethod]
    public void AnAmbiguousFindNamesEveryMatch()
    {
        using var ui = UITest.Mount(() => new Mailbox());

        // snippet: ambiguous
        var error = Assert.ThrowsExactly<UITestException>(() => ui.FindByText("Delete"));
        StringAssert.StartsWith(error.Message, "30 nodes with the text \"Delete\" were found, not one:");
        StringAssert.Contains(error.Message, "TextNode \"Delete\" in RowLayout \"message:1\"");
        // endsnippet: ambiguous
    }

    // snippet: colours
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
    // endsnippet: colours

    // snippet: type-ahead
    [TestMethod]
    public void TypingTheStartOfAColourChoosesIt()
    {
        using var ui = UITest.Mount(() => new ColourPicker());

        ui.Focus("colour");
        ui.Type("gre");                  // key presses: the combo box searches by them, as on a keyboard

        ui.Expect("colour").HasValue("Green");
    }
    // endsnippet: type-ahead

    // snippet: keyboard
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
    // endsnippet: keyboard

    // snippet: time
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
    // endsnippet: time

    // snippet: time-run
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
    // endsnippet: time-run

    // snippet: animation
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
    // endsnippet: animation

    // snippet: async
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
    // endsnippet: async

    // snippet: allocations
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
    // endsnippet: allocations

    // snippet: environment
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
    // endsnippet: environment

    // snippet: options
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
    // endsnippet: options

    [TestMethod]
    public void AMissingReferenceIsWrittenAndFailsAndThenMatches()
    {
        using var ui = UITest.Mount(() => new SignIn(), new Size(240, 140));
        ui.Type("user", "Ada");
        string directory = Path.Combine(Path.GetTempPath(), "fuju-docs-" + Guid.NewGuid().ToString("N"));
        string reference = Path.Combine(directory, "sign-in.png");
        try
        {
            Assert.ThrowsExactly<UITestException>(() => ui.AssertMatchesReference(reference));
            Assert.IsTrue(File.Exists(reference), "the capture is written as the reference");

            // snippet: capture
            ui.AssertMatchesReference(reference);          // "sign-in" alone is References/sign-in.png next to this file
            // endsnippet: capture
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void ACaptureIsAnImage()
    {
        using var ui = UITest.Mount(() => new SignIn(), new Size(240, 140));

        // snippet: pixels
        Image image = ui.Capture();                    // premultiplied RGBA, at the window's pixel size
        Rect button = UITest.BoundsOf(ui.FindByTestId("sign-in"));
        Pixel inside = image[(int)button.X + 4, (int)button.Y + 4];
        Pixel outside = image[(int)button.X - 4, (int)button.Y + 4];
        Assert.AreNotEqual(outside, inside);
        // endsnippet: pixels
    }

    [TestMethod]
    public void CapturingWithAnotherRenderer()
    {
        // snippet: renderer
        static TestOptions CaptureWith(Func<IRenderer> offscreenRenderer) => new()
        {
            CreateRenderer = offscreenRenderer,        // MetalRenderer.CreateOffscreen on macOS, say
        };
        // endsnippet: renderer

        // The software renderer stands in for a GPU one here, so that this runs on every machine.
        using var ui = UITest.Mount(() => new SignIn(), new Size(240, 140), CaptureWith(() => new SoftwareRenderer()));
        Assert.IsInstanceOfType<SoftwareRenderer>(ui.Renderer.CaptureRenderer);
    }
}
