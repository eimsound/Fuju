using System.Diagnostics;
using Fuju.Apple.Imaging;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Imaging;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// A menu's system material on a real window: the panel has an <c>NSVisualEffectView</c> with the menu material behind
/// the content's shape, and on screen that region shows a blur of what is behind it (it is not the solid fallback colour
/// and it changes when what is behind changes). The material's exact pixels are the system's, so nothing more is compared.
/// </summary>
[TestClass]
public sealed class MaterialWindowTests
{
    private static readonly nint SelFrame = ObjC.Sel("frame"u8);
    private static readonly nint SelContentView = ObjC.Sel("contentView"u8);
    private static readonly nint SelSuperview = ObjC.Sel("superview"u8);
    private static readonly nint SelStyle = ObjC.Sel("style"u8);
    private static readonly nint SelCornerRadius = ObjC.Sel("cornerRadius"u8);
    private static readonly nint SelIsKindOfClass = ObjC.Sel("isKindOfClass:"u8);
    private static readonly nint SelIsHidden = ObjC.Sel("isHidden"u8);
    private static readonly nint SelAlphaValue = ObjC.Sel("alphaValue"u8);
    private static readonly nint SelScreens = ObjC.Sel("screens"u8);
    private static readonly nint SelObjectAtIndex = ObjC.Sel("objectAtIndex:"u8);
    private static readonly nint SelSharedWorkspace = ObjC.Sel("sharedWorkspace"u8);
    private static readonly nint SelIsAccessibilityElement = ObjC.Sel("isAccessibilityElement"u8);
    private static readonly nint SelHitTest = ObjC.Sel("hitTest:"u8);
    private static readonly nint SelReduceTransparency = ObjC.Sel("accessibilityDisplayShouldReduceTransparency"u8);

    private static void Run(ApplePlatform platform, Action onReady)
    {
        MainThread.Invoke(() =>
        {
            IDisposable? watchdog = null;
            try
            {
                platform.Run(() =>
                {
                    watchdog = RunLoopTimer.After(15, platform.Quit);
                    onReady();
                });
            }
            finally
            {
                watchdog?.Dispose();
            }
        }, TimeSpan.FromSeconds(40));
    }

    private static readonly Color[] s_stripeColors =
        [Color.Rgb(230, 20, 20), Color.Rgb(0, 0, 0), Color.Rgb(20, 120, 255), Color.Rgb(255, 255, 255), Color.Rgb(20, 200, 60)];

    /// <summary>Horizontal stripes of strong colours.</summary>
    private static Node[] Stripes()
    {
        var rows = new Node[16];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = Spacer().Height(14).Width(320).Background(s_stripeColors[i % s_stripeColors.Length]);
        return rows;
    }

    /// <summary>Moves every stripe on by one colour.</summary>
    private static void Shift(Node[] rows)
    {
        for (int i = 0; i < rows.Length; i++)
            rows[i].BackgroundColor = s_stripeColors[(i + 1) % s_stripeColors.Length];
    }

    /// <summary>Captures a rectangle of the screen, in points from the top-left of the main screen, as RGBA rows.</summary>
    private static DecodedImage Capture(CGRect rect)
    {
        string file = Path.Combine(Path.GetTempPath(), "fuju-material-" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".png");
        string region = string.Join(",", ((int)rect.Origin.X).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ((int)rect.Origin.Y).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ((int)rect.Size.Width).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ((int)rect.Size.Height).ToString(System.Globalization.CultureInfo.InvariantCulture));
        using (Process process = Process.Start(new ProcessStartInfo("/usr/sbin/screencapture", ["-x", "-R" + region, file]) { UseShellExecute = false })!)
            process.WaitForExit();
        try
        {
            byte[] data = File.ReadAllBytes(file);
            return new ImageIODecoder().Decode(data, default, CancellationToken.None);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void AMenuHasTheMenuMaterialBehindItsContentAndItBlursWhatIsBehind()
    {
        AppKit.EnsureLoaded();
        nint workspace = Msg.Id(ObjC.Class("NSWorkspace"u8), SelSharedWorkspace);
        if (Msg.Bool(workspace, SelReduceTransparency) != 0)
            Assert.Inconclusive("Reduce transparency is on: popups show their solid fallback colour.");

        ApplePlatform platform = new();
        string? failure = null;
        bool done = false;
        Node[] stripes = Stripes();
        DecodedImage? first = null, second = null;
        Run(platform, () =>
        {
            WindowHost host = WindowHost.Open(platform, new Window("Material", new Size(320, 300), () => Column(
                Button("Menu").MenuFlyout(MenuFlyoutItem("Cut", () => { }), MenuFlyoutItem("Copy", () => { }), MenuFlyoutItem("Paste", () => { }),
                    MenuFlyoutSeparator(), MenuFlyoutItem("Select all", () => { })),
                Column(stripes))) { AlwaysOnTop = true });
            RunLoopTimer.After(0.3, () =>
            {
                ((IWindowEvents)host).OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Tab, Key.Tab, KeyModifiers.None));
                ((IWindowEvents)host).OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Enter, Key.Enter, KeyModifiers.None));

                RunLoopTimer.After(0.8, () =>
                {
                    CGRect column = default;
                    try
                    {
                        WindowHost menu = host.OpenPopupHosts[0];
                        var panel = (MacWindow)menu.Window;
                        MaterialRequest sent = menu.SentMaterial;
                        nint view = panel.MaterialView;
                        if (sent.Backdrop != FlyoutStyles.MenuBackdrop)
                            failure = "the menu's backdrop was not asked for";
                        else if (view == 0)
                            failure = "no effect view";
                        else
                        {
                            nint container = Msg.Id(panel.NativeWindow, SelContentView);
                            if (Msg.Id(view, SelSuperview) != container || Msg.Id(panel.NativeView, SelSuperview) != container)
                                failure = "the effect view and the Metal view are not siblings in the content view";
                            if (Msg.Bool(view, SelIsKindOfClass, ObjC.Class("NSGlassEffectView"u8)) == 0)
                                failure ??= "not Liquid Glass, which AppKit's menus adopt";
                            if (Msg.Int(view, SelStyle) != 0)
                                failure ??= "not NSGlassEffectViewStyleRegular";
                            if (Math.Abs(Msg.Double(view, SelCornerRadius) - 7) > 0.01)
                                failure ??= "not the content's corner radius inside its border";
                            if (Msg.Bool(view, SelIsHidden) != 0 || Msg.Double(view, SelAlphaValue) < 0.99)
                                failure ??= "hidden or faded";
                            if (Msg.Bool(view, SelIsAccessibilityElement) != 0 || Msg.Bool(container, SelIsAccessibilityElement) != 0)
                                failure ??= "the material's views are accessibility elements";
                            CGRect frame = Msg.Rect(view, SelFrame);
                            CGPoint middle = new(frame.Origin.X + frame.Size.Width / 2, frame.Origin.Y + frame.Size.Height / 2);
                            if (Msg.Id(container, SelHitTest, middle) != panel.NativeView)
                                failure ??= "a point of the content does not hit the content's view";
                            double height = menu.Window.Size.Height;
                            if (Math.Abs(frame.Origin.X - sent.Bounds.X) > 0.01 || Math.Abs(frame.Size.Width - sent.Bounds.Width) > 0.01 ||
                                Math.Abs(height - (frame.Origin.Y + frame.Size.Height) - sent.Bounds.Y) > 0.01)
                                failure ??= "the effect view is not at the requested shape";

                            // A thin column at the content's start edge, inside the corners and clear of the items' text.
                            CGRect panelFrame = Msg.Rect(panel.NativeWindow, SelFrame);
                            nint screens = Msg.Id(ObjC.Class("NSScreen"u8), SelScreens);
                            double top = Msg.Rect(Msg.Id(screens, SelObjectAtIndex, (nuint)0), SelFrame).Size.Height;
                            double left = panelFrame.Origin.X + sent.Bounds.X + 1;
                            double topY = top - (panelFrame.Origin.Y + panelFrame.Size.Height) + sent.Bounds.Y + 10;
                            column = new CGRect(left, topY, 2, sent.Bounds.Height - 20);
                            first = Capture(column);

                            // Repeated shape and opacity updates on the platform panel.
                            for (int i = 0; i < 200; i++)
                                panel.SetMaterial(sent with { Bounds = sent.Bounds with { Y = sent.Bounds.Y + (i & 1) }, Opacity = 0.5f + (i & 1) * 0.5f });
                            panel.SetMaterial(sent);
                        }
                    }
                    catch (Exception e)
                    {
                        failure = e.ToString();
                    }

                    Shift(stripes); // What is behind the menu changes.
                    RunLoopTimer.After(0.5, () =>
                    {
                        try
                        {
                            if (failure is null)
                                second = Capture(column);
                            done = true;
                        }
                        catch (Exception e)
                        {
                            failure ??= e.ToString();
                        }

                        host.Close();
                    });
                });
            });
        });
        Assert.IsNull(failure, failure);
        Assert.IsTrue(done);

        // Along the column the stripes behind show through blurred: not one flat colour, as the fallback would be.
        (float min, float max, float[] values) = Luminance(first!);
        Assert.IsGreaterThan(8f, max - min, "the material shows what is behind it (luminance " + min + ".." + max + ")");
        (_, _, float[] after) = Luminance(second!);
        float difference = 0;
        for (int i = 0; i < Math.Min(values.Length, after.Length); i++)
            difference = Math.Max(difference, Math.Abs(values[i] - after[i]));
        Assert.IsGreaterThan(8f, difference, "and changes with it");
    }

    /// <summary>The luminance down the first pixel column of an image.</summary>
    private static (float Min, float Max, float[] Values) Luminance(DecodedImage image)
    {
        byte[] p = image.Frames[0].Pixels;
        var values = new float[image.Height];
        float min = float.MaxValue, max = float.MinValue;
        for (int y = 0; y < image.Height; y++)
        {
            int o = y * image.Width * 4;
            float l = 0.2126f * p[o] + 0.7152f * p[o + 1] + 0.0722f * p[o + 2];
            values[y] = l;
            min = Math.Min(min, l);
            max = Math.Max(max, l);
        }

        return (min, max, values);
    }
}
