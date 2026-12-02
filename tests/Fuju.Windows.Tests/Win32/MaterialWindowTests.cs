using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;
using static Fuju.Windows.Tests.Support.NativeWindows;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// A menu's acrylic on a real window: the popup has the host backdrop enabled and a composition visual at the content's
/// shape, and on screen that region shows a blur of what is behind it (it is not the solid fallback colour, and it
/// changes when what is behind changes). The material's exact pixels are the system's, so nothing more is compared.
/// </summary>
[TestClass]
public sealed unsafe partial class MaterialWindowTests
{
    [LibraryImport("user32")]
    private static partial nint GetDC(nint window);

    [LibraryImport("user32")]
    private static partial int ReleaseDC(nint window, nint dc);

    [LibraryImport("gdi32")]
    private static partial nint CreateCompatibleDC(nint dc);

    [LibraryImport("gdi32")]
    private static partial nint CreateDIBSection(nint dc, BITMAPINFOHEADER* info, uint usage, void** bits, nint section, uint offset);

    [LibraryImport("gdi32")]
    private static partial nint SelectObject(nint dc, nint obj);

    [LibraryImport("gdi32")]
    private static partial int BitBlt(nint dc, int x, int y, int width, int height, nint source, int sx, int sy, uint rop);

    [LibraryImport("gdi32")]
    private static partial int DeleteObject(nint obj);

    [LibraryImport("gdi32")]
    private static partial int DeleteDC(nint dc);

    [LibraryImport("dwmapi")]
    private static partial int DwmGetWindowAttribute(nint window, uint attribute, void* value, uint size);

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
        public uint Masks0, Masks1, Masks2; // Room for the colour table a BITMAPINFO may have.
    }

    private static readonly Color[] s_stripeColors =
        [Color.Rgb(230, 20, 20), Color.Rgb(0, 0, 0), Color.Rgb(20, 120, 255), Color.Rgb(255, 255, 255), Color.Rgb(20, 200, 60)];

    private static Node[] Stripes()
    {
        var rows = new Node[16];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = Spacer().Height(14).Width(320).Background(s_stripeColors[i % s_stripeColors.Length]);
        return rows;
    }

    private static void Shift(Node[] rows)
    {
        for (int i = 0; i < rows.Length; i++)
            rows[i].BackgroundColor = s_stripeColors[(i + 1) % s_stripeColors.Length];
    }

    /// <summary>Copies a rectangle of the screen, in device pixels, as BGRA rows (what the desktop shows, composed).</summary>
    private static byte[] Capture(int x, int y, int width, int height)
    {
        nint screen = GetDC(0);
        nint memory = CreateCompatibleDC(screen);
        BITMAPINFOHEADER info = new() { Size = 40, Width = width, Height = -height, Planes = 1, BitCount = 32 };
        void* bits = null;
        nint bitmap = CreateDIBSection(memory, &info, 0, &bits, 0, 0);
        nint old = SelectObject(memory, bitmap);
        BitBlt(memory, 0, 0, width, height, screen, x, y, 0x00CC0020 | 0x40000000); // SRCCOPY | CAPTUREBLT
        byte[] pixels = new byte[width * height * 4];
        new ReadOnlySpan<byte>(bits, pixels.Length).CopyTo(pixels);
        for (int i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;
        SelectObject(memory, old);
        DeleteObject(bitmap);
        DeleteDC(memory);
        ReleaseDC(0, screen);
        return pixels;
    }

    private static float[] Luminance(byte[] bgra, int width, int height, int column)
    {
        var values = new float[height];
        for (int y = 0; y < height; y++)
        {
            int o = (y * width + column) * 4;
            values[y] = 0.0722f * bgra[o] + 0.7152f * bgra[o + 1] + 0.2126f * bgra[o + 2];
        }

        return values;
    }

    [TestMethod]
    public void AMenuHasAcrylicBehindItsContentAndItBlursWhatIsBehind()
    {
        InteractiveSession.Require();
        if (!Win32Window.TransparencyEffectsOn())
            Assert.Inconclusive("Transparency effects are off (or the battery saver is on): popups show their solid fallback colour.");
        string? failure = null;
        bool done = false;
        byte[]? first = null, second = null;
        int captureWidth = 0, captureHeight = 0, column = 0;
        RECT region = default;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Timer? open = null, check = null, again = null;
            Loop.Run(platform, () =>
            {
                Node[] stripes = Stripes();
                WindowHost host = WindowHost.Open(platform, new Window("Material", new Size(320, 300), () => Column(
                    Button("Menu").MenuFlyout(MenuFlyoutItem("Cut", () => { }), MenuFlyoutItem("Copy", () => { }), MenuFlyoutItem("Paste", () => { }),
                        MenuFlyoutSeparator(), MenuFlyoutItem("Select all", () => { })),
                    Column(stripes))) { AlwaysOnTop = true });
                var events = (IWindowEvents)host;
                open = Loop.After(platform, 300, () =>
                {
                    events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Tab, Key.Tab, KeyModifiers.None));
                    events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Enter, Key.Enter, KeyModifiers.None));
                    check = Loop.After(platform, 800, () =>
                    {
                        try
                        {
                            WindowHost menuHost = host.OpenPopupHosts[0];
                            var menu = (Win32Window)menuHost.Window;
                            MaterialRequest sent = menuHost.SentMaterial;
                            int hostBackdrop = 0;
                            DwmGetWindowAttribute(menu.NativeWindow, 17, &hostBackdrop, sizeof(int)); // DWMWA_USE_HOSTBACKDROPBRUSH
                            if (sent.Backdrop != FlyoutStyles.MenuBackdrop)
                                failure = "the menu's backdrop was not asked for";
                            else if (!menu.MaterialShown || menu.AppliedMaterial != sent)
                                failure = "the material visual does not show the request";
                            else
                            {
                                RECT surface;
                                GetWindowRect(menu.NativeWindow, &surface);
                                float s = menu.Scale;
                                int left = surface.Left + (int)MathF.Ceiling(sent.Bounds.X * s);
                                int top = surface.Top + (int)MathF.Ceiling((sent.Bounds.Y + 10) * s);
                                captureWidth = 3;
                                captureHeight = (int)((sent.Bounds.Height - 20) * s);
                                column = 1;
                                region = new RECT { Left = left, Top = top, Right = left + captureWidth, Bottom = top + captureHeight };
                                first = Capture(left, top, captureWidth, captureHeight);
                            }
                        }
                        catch (Exception e)
                        {
                            failure = e.ToString();
                        }

                        Shift(stripes); // What is behind the menu changes.
                        again = Loop.After(platform, 500, () =>
                        {
                            try
                            {
                                if (failure is null)
                                    second = Capture(region.Left, region.Top, captureWidth, captureHeight);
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
            open?.Dispose();
            check?.Dispose();
            again?.Dispose();
        });
        Assert.IsNull(failure, failure);
        Assert.IsTrue(done);

        float[] before = Luminance(first!, captureWidth, captureHeight, column);
        float[] after = Luminance(second!, captureWidth, captureHeight, column);
        float min = before.Min(), max = before.Max(), difference = 0;
        for (int i = 0; i < before.Length; i++)
            difference = Math.Max(difference, Math.Abs(before[i] - after[i]));
        Assert.IsGreaterThan(8f, max - min, "the material shows what is behind it (luminance " + min + ".." + max + ")");
        Assert.IsGreaterThan(8f, difference, "and changes with it");
    }
}
