using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Testing;

/// <summary>How a <see cref="UITest"/> or <see cref="TestPlatform"/> sets up its platform and windows.</summary>
public sealed class TestOptions
{
    /// <summary>Device pixels per logical pixel of the windows; 1 by default.</summary>
    public float Scale { get; init; } = 1;

    /// <summary>
    /// The text system; by default a new <see cref="TestTextSystem"/>, whose metrics are the same everywhere. Pass a
    /// platform's (<c>new CoreTextSystem()</c>, <c>new DirectWriteTextSystem()</c>) to lay out and draw real text;
    /// it stays the caller's to dispose.
    /// </summary>
    public ITextSystem? TextSystem { get; init; }

    /// <summary>
    /// Creates the renderer that draws captures, once per window; by default a <see cref="SoftwareRenderer"/>,
    /// which works on any machine. Pass a platform's offscreen renderer (<c>MetalRenderer.CreateOffscreen</c>,
    /// <c>D3D11Renderer.CreateOffscreen</c>) to capture what that GPU renderer draws.
    /// </summary>
    public Func<IRenderer>? CreateRenderer { get; init; }

    /// <summary>The largest texture size of the default software renderer; 8192 by default.</summary>
    public int MaxTextureSize { get; init; } = 8192;

    /// <summary>Whether the test platform's windows paint into a <see cref="RecordingPaintSink"/> instead of a <see cref="TestRenderer"/>; <see langword="false"/> by default.</summary>
    public bool PaintsIntoSink { get; init; }

    /// <summary>
    /// Whether sink-backed windows and popups provide <see cref="TestNativeTextField"/> instances through
    /// <see cref="IPlatformNativeTextFields"/>; <see langword="false"/> by default.
    /// </summary>
    public bool NativeTextFields { get; init; }

    /// <summary>The system appearance the platform reports at start (light by default); see <see cref="UITest.Appearance"/>.</summary>
    public SystemAppearance Appearance { get; init; }

    /// <summary>
    /// The image decoder the platform offers (<see cref="Platform.IPlatform.ImageDecoder"/>): none by default, so images
    /// load only through decoders the code under test brings. Pass a platform's to decode real files.
    /// </summary>
    public Fuju.Imaging.IImageDecoder? ImageDecoder { get; init; }

    /// <summary>
    /// How much of a system material the platform's windows draw behind popups (<see cref="IPlatformWindow.GetMaterialSupport"/>):
    /// <see cref="MaterialSupport.None"/> by default, so popups paint their solid fallback colour; see <see cref="UITest.MaterialSupport"/>.
    /// </summary>
    public MaterialSupport MaterialSupport { get; init; }

    /// <summary>
    /// Whether drags start with the system's own gesture, as iOS's long press starts them, instead of when a press moves
    /// past the drag threshold (<see cref="Platform.IPlatformDragDrop.EnableDragGesture"/>); <see langword="false"/> by
    /// default. <see cref="TestWindow.RecogniseDragGesture"/> plays the gesture.
    /// </summary>
    public bool DragGesture { get; init; }

    /// <summary>
    /// The modifier of standard shortcuts, which also decides the text editing conventions
    /// (<see cref="Editing.TextEditingConvention"/>): <c>Ctrl</c> by default, for Windows' (which Linux, Android and the
    /// web elsewhere share); <c>Meta</c> for Apple's. With <see cref="InterpretsKeys"/> as well, the windows behave as on
    /// macOS; without it, as on iOS with a hardware keyboard or in a browser on an Apple system.
    /// </summary>
    public KeyModifiers PrimaryModifier { get; init; } = KeyModifiers.Control;

    /// <summary>
    /// Whether the windows interpret key presses themselves, as macOS's do (<see cref="IPlatformWindow.InterpretKey"/>):
    /// a press that a text editing node interprets (<see cref="Input.KeyEventArgs.InterpretEditingKey"/>) becomes the
    /// commands of AppKit's standard key bindings, sent through <see cref="IWindowEvents.OnTextCommand"/>, so that
    /// <c>Home</c> and <c>End</c> scroll and <c>Ctrl</c>+<c>T</c> transposes. <see langword="false"/> by default: the core's
    /// tables decide. Set it with <see cref="PrimaryModifier"/> <c>Meta</c> to test as on macOS.
    /// </summary>
    public bool InterpretsKeys { get; init; }

    /// <summary>
    /// Whether the platform's windows have buttons (<see cref="Platform.IPlatform.HasWindowButtons"/>):
    /// <see langword="true"/> by default, as on a desktop system; <see langword="false"/> to test as on Android and iOS.
    /// </summary>
    public bool HasWindowButtons { get; init; } = true;

    /// <summary>
    /// Whether the application may have more than its main window (<see cref="Platform.IPlatform.SupportsMultipleWindows"/>):
    /// <see langword="true"/> by default, as on a desktop system; <see langword="false"/> to test as on an iPhone or an
    /// Android phone.
    /// </summary>
    public bool SupportsMultipleWindows { get; init; } = true;

    /// <summary>
    /// The time between display refreshes: between the frames <see cref="UITest.AdvanceTime"/> delivers and the step of
    /// <see cref="TestWindow.Frame()"/>. 16 ms by default, about 60 Hz and a whole number of milliseconds, so that
    /// animation values at each frame come out exact.
    /// </summary>
    public TimeSpan FrameInterval { get; init; } = TimeSpan.FromMilliseconds(16); // Ours: see the summary.

    /// <summary>
    /// The clock that <see cref="UITest.Time"/> returns and the test moves with the frames: create it first when code made
    /// before the test exists takes a <see cref="TimeProvider"/> (an application's constructor, say), and give it to both:
    /// <c>var time = new ManualTimeProvider(); UITest.Run(new ClockApp(time), ..., new TestOptions { Time = time })</c>.
    /// A new clock by default. <see cref="UITest.Mount(Func{ManualTimeProvider, Node}, TestOptions?)"/> does this for a
    /// mounted component.
    /// </summary>
    public ManualTimeProvider? Time { get; init; }

    /// <summary>
    /// How long <see cref="UITest.RunUntilIdle"/> and <see cref="UITest.RunUntil"/> wait for work on other threads
    /// before they fail; 10 seconds by default. Only a broken test reaches it.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10); // Ours: a test's patience, not a design value.

    /// <summary>
    /// The application's settings the platform starts with, as stored text by key (see <see cref="TestPlatform.Settings"/>);
    /// none by default.
    /// </summary>
    public Dictionary<string, string>? Settings { get; init; }

    /// <summary>
    /// The platform's own sources for the permissions Fuju knows (<see cref="SystemPermission.Camera"/> and the
    /// others), by name: <c>"camera"</c>, <c>"microphone"</c>, <c>"location"</c>, <c>"notifications"</c>. When set, the
    /// platform is a system without a channel that answers by name, as macOS, iOS and Linux are: a component's
    /// <see cref="SystemPermission.Source"/> answers, then the source given here for the kind, and with neither the
    /// permission is granted. For a test of a source, or of what follows one; <see langword="null"/> by default: the
    /// test platform answers for every permission by its name.
    /// </summary>
    public Dictionary<string, PermissionSource>? PermissionSources { get; init; }
}
