// snippet: usings
using Fuju;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
// endsnippet: usings

namespace Testing.Tests;

[TestClass]
public sealed class SignInTests
{
    // snippet: mount
    [TestMethod]
    public void SigningInGreetsTheUser()
    {
        using var ui = UITest.Mount(() => new SignIn());

        ui.Type(ui.FindByTestId("user"), "Ada");
        ui.Click(ui.FindByText("Sign in"));

        Assert.AreEqual("Welcome, Ada", ui.FindByTestId<TextNode>("welcome").Content);
    }
    // endsnippet: mount

    // snippet: run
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
    // endsnippet: run

    [TestMethod]
    public void FindingNodes()
    {
        using var ui = UITest.Mount(() => new SignIn());

        // snippet: find
        Node button = ui.FindByTestId("sign-in");                           // by test identifier
        TextNode label = ui.FindByText("Sign in");                          // by exact text
        SignIn form = ui.Find<SignIn>();                                    // by type: the one node of it
        List<TextEditorNode> fields = ui.FindAll<TextEditorNode>();         // every node of a type
        Node? welcome = ui.TryFind(n => n.TestIdentifier == "welcome");     // null when absent
        Rect bounds = UITest.BoundsOf(button);                              // where it is, in window coordinates
        // endsnippet: find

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
        ui.Click(ui.Within("Message 25").FindByText("Delete"));

        Assert.HasCount(29, ui.Find<Mailbox>().Subjects);
        Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "Message 25"));
    }
    // endsnippet: within

    [TestMethod]
    public void AnAmbiguousFindNamesEveryMatch()
    {
        using var ui = UITest.Mount(() => new Mailbox());

        // snippet: ambiguous
        var error = Assert.ThrowsExactly<UITestException>(() => ui.FindByText("Delete"));
        StringAssert.StartsWith(error.Message, "30 nodes with the text \"Delete\" were found, not one:");
        StringAssert.Contains(error.Message, "TextNode \"Delete\" in RowLayout \"Message 1\"");
        // endsnippet: ambiguous
    }

    // snippet: colours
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
    // endsnippet: colours

    // snippet: type-ahead
    [TestMethod]
    public void TypingTheStartOfAColourChoosesIt()
    {
        using var ui = UITest.Mount(() => new ColourPicker());

        ui.Focus(ui.FindByTestId("colour"));
        ui.Type("gre");                  // key presses: the combo box searches by them, as on a keyboard

        Assert.AreEqual("Green", ui.Find<ColourPicker>().Colour);
    }
    // endsnippet: type-ahead

    // snippet: keyboard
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
    // endsnippet: keyboard

    // snippet: time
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
            Assert.IsTrue(ui.FindByTestId("due").IsVisible);
        }, new TestOptions { Time = time });
    }
    // endsnippet: time-run

    // snippet: animation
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
    }
    // endsnippet: async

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

    // snippet: capture
    [TestMethod]
    public void TheFormLooksAsBefore()
    {
        using var ui = UITest.Mount(() => new SignIn(), new Size(240, 140));
        ui.Type(ui.FindByTestId("user"), "Ada");

        ui.AssertMatchesReference("sign-in");          // References/sign-in.png next to this file
    }
    // endsnippet: capture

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
