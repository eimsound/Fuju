using Fuju.Graphics;
using Fuju.Linux.Wayland;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The platform's own window frame, on a compositor without xdg-decoration (headless weston, as GNOME's Mutter):
/// it is created, maps with the window, lays out its parts, renders the window title and updates it on SetTitle.
/// </summary>
[TestClass]
public sealed class ClientDecorationTests
{
    private static (LinuxPlatform Platform, IPlatformWindow Window, RecordingEvents Events) Open(DisplayServer server, WindowOptions options, LinuxPlatform? platform = null)
    {
        platform ??= new LinuxPlatform(null, LinuxBackend.Wayland, server.ConnectionName);
        RecordingEvents events = new();
        IPlatformWindow window = platform.CreateWindow(options, events);
        events.Window = window;
        return (platform, window, events);
    }

    private static (uint[] Pixels, int Width, int Height, int Margin, int Title) PaintFrame(
        ClientDecorations frame, ITextSystem? textSystem, int contentWidth = 400, int contentHeight = 300, int scale = 1)
    {
        int margin = frame.CurrentMargin * scale;
        int title = frame.TitleBarHeight * scale;
        int width = (contentWidth + 2 * frame.CurrentMargin) * scale;
        int height = (contentHeight + frame.TitleBarHeight + 2 * frame.CurrentMargin) * scale;
        uint[] pixels = new uint[width * height];
        frame.PaintInto(pixels, width, height, margin, title, scale, textSystem);
        return (pixels, width, height, margin, title);
    }

    private static int Luminance(uint argb)
    {
        int r = (int)((argb >> 16) & 0xFF);
        int g = (int)((argb >> 8) & 0xFF);
        int b = (int)(argb & 0xFF);
        return (r + g + b) / 3;
    }

    private static int CountNonColor(uint[] pixels, int stride, int x0, int y0, int x1, int y1, uint color)
    {
        int count = 0;
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
            {
                if (pixels[y * stride + x] != color)
                    count++;
            }
        }
        return count;
    }

    [TestMethod]
    public void AWindowOnACompositorWithoutServerDecorationsGetsTheClientFrame()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(weston);
        using (platform)
        {
            WaylandWindow wayland = (WaylandWindow)window;
            Assert.IsNotNull(wayland.Decorations, "weston offers no xdg-decoration, so the platform decorates");
            Assert.AreEqual(new Size(400, 300), window.Size, "the frame adds to the window, not to its content");
            Assert.AreEqual(ClientDecorations.TitleHeight, wayland.Decorations.TitleBarHeight);
            Assert.IsTrue(wayland.Owns(wayland.Decorations.Surface));
            Assert.IsFalse(wayland.IsContentSurface(wayland.Decorations.Surface));
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            window.Close();
            Assert.IsTrue(events.Closed);
        }
    }

    [TestMethod]
    public void AWindowOnSwayHasServerSideDecorations()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(sway);
        using (platform)
        {
            Assert.IsNull(((WaylandWindow)window).Decorations);
            window.Close();
        }
    }

    [TestMethod]
    public void TheFrameIsHitTestedIntoTitleButtonsEdgesAndCorners()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(weston);
        using (platform)
        {
            ClientDecorations frame = ((WaylandWindow)window).Decorations!;
            const int m = ClientDecorations.Margin;
            const int t = ClientDecorations.TitleHeight;
            const int w = 400 + 2 * m;
            const int h = 300 + t + 2 * m;
            Assert.AreEqual(ClientDecorations.Part.Title, frame.HitTest(new Point(m + 50, m + 10)));
            Assert.AreEqual(ClientDecorations.Part.Close, frame.HitTest(new Point(w - m - 10, m + 10)));
            Assert.AreEqual(ClientDecorations.Part.Maximize, frame.HitTest(new Point(w - m - ClientDecorations.ButtonWidth - 10, m + 10)));
            Assert.AreEqual(ClientDecorations.Part.Minimize, frame.HitTest(new Point(w - m - 2 * ClientDecorations.ButtonWidth - 10, m + 10)));
            Assert.AreEqual(ClientDecorations.Part.Top, frame.HitTest(new Point(w / 2, 2)));
            Assert.AreEqual(ClientDecorations.Part.Bottom, frame.HitTest(new Point(w / 2, h - 2)));
            Assert.AreEqual(ClientDecorations.Part.Left, frame.HitTest(new Point(2, h / 2)));
            Assert.AreEqual(ClientDecorations.Part.Right, frame.HitTest(new Point(w - 2, h / 2)));
            Assert.AreEqual(ClientDecorations.Part.TopLeft, frame.HitTest(new Point(2, 2)));
            Assert.AreEqual(ClientDecorations.Part.TopLeft, frame.HitTest(new Point(m + 4, 2)), "the corner reaches along the edge");
            Assert.AreEqual(ClientDecorations.Part.BottomRight, frame.HitTest(new Point(w - 2, h - 2)));
            Assert.AreEqual(ClientDecorations.Part.TopRight, frame.HitTest(new Point(w - 2, 2)));
            Assert.AreEqual(ClientDecorations.Part.BottomLeft, frame.HitTest(new Point(2, h - 2)));
            Assert.AreEqual(ClientDecorations.Part.None, frame.HitTest(new Point(w / 2, m + t + 100)), "the content is not the frame's");
            window.Close();
        }
    }

    [TestMethod]
    public void RenderingATitleDrawsNonBarPixelsInTheTitleRegionAndEmptyTitleLeavesItUniform()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(weston);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            ClientDecorations frame = ((WaylandWindow)window).Decorations!;
            Assert.AreEqual("Fuju test", frame.Title);
            var textSystem = new FixedAdvanceTextSystem();

            foreach (int scale in (int[])[1, 2])
            {
                (uint[] pixels, int width, _, int margin, int title) = PaintFrame(frame, textSystem, scale: scale);
                uint bar = pixels[margin * width + margin];
                uint hairline = pixels[(margin + title - 1) * width + margin];
                Assert.AreEqual(0xFFu, bar >> 24, $"opaque light bar {bar:X8}");
                Assert.AreEqual(0xFFu, hairline >> 24, $"opaque light hairline {hairline:X8}");
                Assert.AreNotEqual(bar, hairline, "hairline distinguishes from bar");
                int textLeft = margin + ClientDecorations.TitlePaddingLeft * scale;
                int buttonLeft = width - margin - 3 * ClientDecorations.ButtonWidth * scale;
                int textRight = buttonLeft - 8 * scale;

                int ink = CountNonColor(pixels, width, textLeft, margin, textRight, margin + title - 1, bar);
                Assert.IsGreaterThan(0, ink, $"title text should produce non-bar ink pixels at scale {scale}");
                Assert.AreEqual(0, CountNonColor(pixels, width, margin, margin, textLeft, margin + title - 1, bar), "left padding stays uniform bar");
                Assert.AreEqual(0, CountNonColor(pixels, width, textRight, margin, buttonLeft, margin + title - 1, bar), "gap before buttons stays uniform bar");
                Assert.AreEqual(0, CountNonColor(pixels, width, margin, margin + title - 1, width - margin, margin + title, hairline), "hairline stays intact");
            }

            frame.Title = "";
            (uint[] emptyPixels, int emptyWidth, _, int emptyMargin, int emptyTitle) = PaintFrame(frame, textSystem);
            uint emptyBar = emptyPixels[emptyMargin * emptyWidth + emptyMargin];
            int emptyButtonLeft = emptyWidth - emptyMargin - 3 * ClientDecorations.ButtonWidth;
            Assert.AreEqual(0, CountNonColor(emptyPixels, emptyWidth, emptyMargin, emptyMargin, emptyButtonLeft, emptyMargin + emptyTitle - 1, emptyBar),
                "empty title leaves the entire title span uniform bar");
            window.Close();
        }
    }

    [TestMethod]
    public void AVeryLongTitleDoesNotLeakIntoButtonsOrHairline()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(weston, new WindowOptions("", new Size(400, 300)));
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            ClientDecorations frame = ((WaylandWindow)window).Decorations!;
            var textSystem = new FixedAdvanceTextSystem();
            (uint[] emptyPixels, int width, _, int margin, int title) = PaintFrame(frame, textSystem);
            uint bar = emptyPixels[margin * width + margin];

            frame.Title = new string('W', 200);
            (uint[] longPixels, _, _, _, _) = PaintFrame(frame, textSystem);
            int textLeft = margin + ClientDecorations.TitlePaddingLeft;
            int buttonLeft = width - margin - 3 * ClientDecorations.ButtonWidth;
            int textRight = buttonLeft - 8;

            Assert.IsGreaterThan(0, CountNonColor(longPixels, width, textLeft, margin, textRight, margin + title - 1, bar));
            for (int y = margin; y < margin + title; y++)
            {
                for (int x = margin; x < textLeft; x++)
                    Assert.AreEqual(emptyPixels[y * width + x], longPixels[y * width + x], $"left padding leaked at {x},{y}");
                for (int x = textRight; x < width - margin; x++)
                    Assert.AreEqual(emptyPixels[y * width + x], longPixels[y * width + x], $"gap or button area leaked at {x},{y}");
            }
            for (int x = margin; x < width - margin; x++)
                Assert.AreEqual(emptyPixels[(margin + title - 1) * width + x], longPixels[(margin + title - 1) * width + x], $"hairline leaked at {x}");

            // Surrogate pair near truncation boundary at a narrow width.
            frame.Title = "";
            (uint[] narrowEmpty, int narrowW, _, int narrowM, int narrowT) = PaintFrame(frame, textSystem, contentWidth: 175);
            frame.Title = new string('A', 3) + "\U0001F600" + new string('B', 200);
            (uint[] narrowLong, _, _, _, _) = PaintFrame(frame, textSystem, contentWidth: 175);
            int narrowTextRight = narrowW - narrowM - 3 * ClientDecorations.ButtonWidth - 8;
            for (int y = narrowM; y < narrowM + narrowT; y++)
            {
                for (int x = narrowTextRight; x < narrowW - narrowM; x++)
                    Assert.AreEqual(narrowEmpty[y * narrowW + x], narrowLong[y * narrowW + x], $"narrow button area leaked at {x},{y}");
            }

            // Ultra-narrow window where textRight <= textLeft draws no title at all.
            frame.Title = "";
            (uint[] tinyEmpty, int tinyW, int tinyH, _, _) = PaintFrame(frame, textSystem, contentWidth: 140);
            frame.Title = new string('W', 50);
            (uint[] tinyLong, _, _, _, _) = PaintFrame(frame, textSystem, contentWidth: 140);
            for (int i = 0; i < tinyW * tinyH; i++)
                Assert.AreEqual(tinyEmpty[i], tinyLong[i], "no title pixels when available width is non-positive");

            window.Close();
        }
    }

    [TestMethod]
    public void SetTitleUpdatesDecorationsTitleAndRenderedPixelsOnWeston()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(weston, new WindowOptions("Initial", new Size(400, 300)));
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            ClientDecorations frame = ((WaylandWindow)window).Decorations!;
            Assert.AreEqual("Initial", frame.Title);
            var textSystem = new FixedAdvanceTextSystem();
            (uint[] beforePixels, int width, _, int margin, int title) = PaintFrame(frame, textSystem);

            window.SetTitle("Updated Window Title");
            Assert.AreEqual("Updated Window Title", frame.Title);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            (uint[] afterPixels, _, _, _, _) = PaintFrame(frame, textSystem);

            int textLeft = margin + ClientDecorations.TitlePaddingLeft;
            int textRight = width - margin - 3 * ClientDecorations.ButtonWidth - 8;
            int changed = 0;
            for (int y = margin; y < margin + title - 1; y++)
            {
                for (int x = textLeft; x < textRight; x++)
                {
                    if (beforePixels[y * width + x] != afterPixels[y * width + x])
                        changed++;
                }
            }
            Assert.IsGreaterThan(0, changed, "SetTitle should update rendered title pixels");

            window.SetTitle("");
            Assert.AreEqual("", frame.Title);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            (uint[] clearedPixels, _, _, _, _) = PaintFrame(frame, textSystem);
            uint clearedBar = clearedPixels[margin * width + margin];
            Assert.AreEqual(0, CountNonColor(clearedPixels, width, textLeft, margin, textRight, margin + title - 1, clearedBar),
                "clearing the title restores uniform bar colour");

            window.Close();
        }
    }

    [TestMethod]
    public void DarkAndLightAppearanceFlipTitleInkLuminanceAndCustomTitleBarDrawsNoTitle()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(weston, new WindowOptions("Theme Title", new Size(400, 300)));
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            ClientDecorations frame = ((WaylandWindow)window).Decorations!;
            var textSystem = new FixedAdvanceTextSystem();
            int textLeft = ClientDecorations.Margin + ClientDecorations.TitlePaddingLeft;
            int textRight = (400 + ClientDecorations.Margin) - 3 * ClientDecorations.ButtonWidth - 8;

            window.SetAppearance(false);
            Assert.IsFalse(frame.Dark);
            (uint[] lightPixels, int width, _, int margin, int title) = PaintFrame(frame, textSystem);
            uint lightBar = lightPixels[margin * width + margin];
            int lightBarLuma = Luminance(lightBar);
            int lightMinLuma = int.MaxValue;
            for (int y = margin; y < margin + title - 1; y++)
            {
                for (int x = textLeft; x < textRight; x++)
                {
                    uint p = lightPixels[y * width + x];
                    if (p == lightBar)
                        continue;
                    int luma = Luminance(p);
                    Assert.IsLessThan(lightBarLuma, luma, "light title ink should be darker than light bar");
                    lightMinLuma = Math.Min(lightMinLuma, luma);
                }
            }
            Assert.IsLessThanOrEqualTo(lightBarLuma - 80, lightMinLuma, "light title should contain dark ink pixels");

            window.SetAppearance(true);
            Assert.IsTrue(frame.Dark);
            (uint[] darkPixels, _, _, _, _) = PaintFrame(frame, textSystem);
            uint darkBar = darkPixels[margin * width + margin];
            int darkBarLuma = Luminance(darkBar);
            Assert.IsLessThan(lightBarLuma, darkBarLuma, "dark title bar should be darker than light title bar");
            int darkMaxLuma = int.MinValue;
            for (int y = margin; y < margin + title - 1; y++)
            {
                for (int x = textLeft; x < textRight; x++)
                {
                    uint p = darkPixels[y * width + x];
                    if (p == darkBar)
                        continue;
                    int luma = Luminance(p);
                    Assert.IsGreaterThan(darkBarLuma, luma, "dark title ink should be brighter than dark bar");
                    darkMaxLuma = Math.Max(darkMaxLuma, luma);
                }
            }
            Assert.IsGreaterThanOrEqualTo(darkBarLuma + 80, darkMaxLuma, "dark title should contain light ink pixels");
            window.Close();

            (_, IPlatformWindow customWindow, RecordingEvents customEvents) = Open(weston,
                new WindowOptions("Custom Frame", new Size(400, 300)) { TitleBar = TitleBarStyle.Custom }, platform);
            WaylandWindowTests.DrawAndSettle(platform, customWindow, customEvents);
            ClientDecorations customFrame = ((WaylandWindow)customWindow).Decorations!;
            Assert.AreEqual(0, customFrame.TitleBarHeight);
            (uint[] customPixels, _, _, _, _) = PaintFrame(customFrame, textSystem);
            for (int i = 0; i < customPixels.Length; i++)
                Assert.AreEqual(0u, customPixels[i], "custom title bar draws no title pixels");

            customWindow.SetTitle("Custom Renamed");
            Assert.AreEqual("Custom Renamed", customFrame.Title);
            customWindow.Close();
        }
    }

    [TestMethod]
    public void ColorGlyphTitleCompositesPremultipliedRgbaToArgbAndClips()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(weston, new WindowOptions("X", new Size(162, 300)));
        using (platform)
        {
            ClientDecorations frame = ((WaylandWindow)window).Decorations!;
            frame.SetStates(maximized: false, fullscreen: false, tiled: false, activated: true);
            var colorText = new ColorTestTextSystem();
            (uint[] pixels, int width, _, int margin, _) = PaintFrame(frame, colorText, contentWidth: 162);
            uint bar = pixels[margin * width + margin];

            int textLeft = margin + ClientDecorations.TitlePaddingLeft; // 20
            int textRight = width - margin - 3 * ClientDecorations.ButtonWidth - 8; // 24
            Assert.AreEqual(4, textRight - textLeft);

            // Ascent=10, Descent=1 => baselineOffset = (31 - 11)/2 + 10 = 20; originY = margin + 20 = 28; Top = -1 => row 27.
            int row = margin + 19;
            float invA = (255 - 128) / 255f;
            uint r = Math.Min(255u, (uint)(((bar >> 16) & 0xFF) * invA + 0.5f));
            uint g = Math.Min(255u, (uint)(((bar >> 8) & 0xFF) * invA + 0.5f));
            uint b = Math.Min(255u, (uint)(128 + (bar & 0xFF) * invA + 0.5f));
            uint expectedHalfBlue = 0xFF000000u | (r << 16) | (g << 8) | b;
            Assert.AreEqual(0xFFFF0000u, pixels[row * width + textLeft], "opaque red");
            Assert.AreEqual(0xFF00FF00u, pixels[row * width + textLeft + 1], "opaque green");
            Assert.AreEqual(0xFF0000FFu, pixels[row * width + textLeft + 2], "opaque blue");
            Assert.AreEqual(expectedHalfBlue, pixels[row * width + textLeft + 3], "50% premultiplied blue over bar");
            Assert.AreEqual(bar, pixels[row * width + textRight], "pixels past textRight are clipped");
            window.Close();
        }
    }

    [TestMethod]
    public void SetStatesUpdatesMarginsVisibilityTitleSanitizationAndHoverState()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(weston, new WindowOptions("Initial", new Size(400, 300)));
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            ClientDecorations frame = ((WaylandWindow)window).Decorations!;
            int m = ClientDecorations.Margin;
            int t = ClientDecorations.TitleHeight;

            Assert.AreEqual(m, frame.CurrentMargin);
            Assert.AreEqual(t, frame.TitleBarHeight);
            Assert.IsTrue(frame.Visible);
            Assert.AreEqual(ClientDecorations.Part.Top, frame.HitTest(new Point(200, 2)));

            frame.SetStates(maximized: true, fullscreen: false, tiled: false, activated: true);
            Assert.AreEqual(0, frame.CurrentMargin);
            Assert.AreEqual(t, frame.TitleBarHeight);
            Assert.IsTrue(frame.Visible);
            Assert.AreEqual(ClientDecorations.Part.Title, frame.HitTest(new Point(50, 10)));
            Assert.AreEqual(ClientDecorations.Part.None, frame.HitTest(new Point(50, t + 10)));

            frame.SetStates(maximized: false, fullscreen: false, tiled: true, activated: false);
            Assert.AreEqual(0, frame.CurrentMargin);
            Assert.IsTrue(frame.Visible);

            frame.SetStates(maximized: false, fullscreen: true, tiled: false, activated: true);
            Assert.IsFalse(frame.Visible);
            Assert.AreEqual(0, frame.CurrentMargin);
            Assert.AreEqual(0, frame.TitleBarHeight);

            // Inactive frame renders muted bar compared to active frame.
            frame.SetStates(maximized: false, fullscreen: false, tiled: false, activated: true);
            var textSystem = new FixedAdvanceTextSystem();
            (uint[] activePixels, int width, _, _, _) = PaintFrame(frame, textSystem);
            frame.SetStates(maximized: false, fullscreen: false, tiled: false, activated: false);
            (uint[] inactivePixels, _, _, _, _) = PaintFrame(frame, textSystem);
            Assert.AreNotEqual(activePixels[m * width + m], inactivePixels[m * width + m]);
            frame.SetStates(maximized: false, fullscreen: false, tiled: false, activated: true);

            // Title control characters (\r\n, \t) sanitize to spaces identically to literal spaces.
            frame.Title = "A\r\n\tB";
            (uint[] sanitizedPixels, _, _, _, _) = PaintFrame(frame, textSystem);
            frame.Title = "A  B";
            (uint[] plainPixels, _, _, _, _) = PaintFrame(frame, textSystem);
            CollectionAssert.AreEqual(plainPixels, sanitizedPixels);

            // Pointer hover over buttons updates Hovered + button fill, and Leave resets Hovered.
            int closeX = 400 + m - ClientDecorations.ButtonWidth / 2;
            int minX = 400 + m - 2 * ClientDecorations.ButtonWidth - ClientDecorations.ButtonWidth / 2;
            Assert.AreEqual(ClientDecorations.Part.None, frame.Hovered);
            frame.Pointer(new Point(closeX, m + 10), button: 0, pressed: false, serial: 0, seat: null!, toplevel: 0);
            Assert.AreEqual(ClientDecorations.Part.Close, frame.Hovered);
            (uint[] closeHoverPixels, _, _, _, _) = PaintFrame(frame, textSystem);
            Assert.AreEqual(0xFFC42B1Cu, closeHoverPixels[(m + 4) * width + closeX]);

            frame.Pointer(new Point(minX, m + 10), button: 0, pressed: false, serial: 0, seat: null!, toplevel: 0);
            Assert.AreEqual(ClientDecorations.Part.Minimize, frame.Hovered);

            Assert.AreEqual(CursorShape.ResizeUpDown, frame.Pointer(new Point(200, 2), button: 0, pressed: false, serial: 0, seat: null!, toplevel: 0));
            Assert.AreEqual(ClientDecorations.Part.Top, frame.Hovered);

            frame.Leave();
            Assert.AreEqual(ClientDecorations.Part.None, frame.Hovered);

            window.Close();
        }
    }

    private sealed class FixedAdvanceTextSystem : ITextSystem
    {
        public FontId ResolveFont(in FontDescriptor descriptor) => new(1);

        public FontMetrics GetFontMetrics(FontId font, float size) => new(10f, 2f, 0f, 1f, 1f, 3f, 1f);

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
        {
            float x = 0f;
            for (int i = run.Start; i < run.Start + run.Length; i++)
            {
                char ch = text[i];
                if (char.IsHighSurrogate(ch) && i + 1 < run.Start + run.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    output.Add(new ShapedGlyph { Font = run.Font, Glyph = 2, X = x, Y = 0f, Cluster = i });
                    i++;
                }
                else
                {
                    output.Add(new ShapedGlyph { Font = run.Font, Glyph = ch, X = x, Y = 0f, Cluster = i });
                }

                x += 6f;
            }

            output.EndRun(x);
        }

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX)
        {
            if (glyph == ' ')
                return default;
            int w = Math.Max(1, (int)(5 * scale));
            int h = Math.Max(1, (int)(8 * scale));
            byte[] coverage = new byte[w * h];
            Array.Fill(coverage, (byte)255);
            return new GlyphBitmap(w, h, 0, -h, coverage);
        }
    }

    private sealed class ColorTestTextSystem : ITextSystem
    {
        public FontId ResolveFont(in FontDescriptor descriptor) => default;

        public FontMetrics GetFontMetrics(FontId font, float size) => new(10f, 1f, 0f, 1f, 1f, 3f, 1f);

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
        {
            output.Add(new ShapedGlyph { Font = run.Font, Glyph = 1, X = 0f, Y = 0f, Cluster = run.Start });
            output.EndRun(4f);
        }

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX) => GlyphBitmap.ColorGlyph;

        public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, Color foreground) =>
            new(6, 1, 0, -1,
            [
                255, 0, 0, 255,
                0, 255, 0, 255,
                0, 0, 255, 255,
                0, 0, 128, 128,
                255, 255, 0, 255,
                0, 255, 255, 255,
            ]);
    }
}
