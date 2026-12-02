using System.Runtime.InteropServices;
using System.Text;
using Fuju.Linux.Typography;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// Justified text in the desktop font against Pango's justification (<c>pango_layout_set_justify</c>, which GTK uses for
/// <c>GTK_JUSTIFY_FILL</c>), loaded at run time from the system's libpangocairo: each of the core's lines, laid out by
/// Pango as a justified line of the same width in the same face, starts its words where the core puts them and ends at
/// the end edge; the last line is not stretched. Pango positions come from <c>pango_layout_index_to_pos</c>.
/// </summary>
[TestClass]
public sealed unsafe class JustifyLayoutTests
{
    private const float Size = 15;
    private const float Width = 300;
    private const int PangoScale = 1024;

    [StructLayout(LayoutKind.Sequential)]
    private struct PangoRectangle
    {
        public int X, Y, Width, Height;
    }

    [TestMethod]
    public void WordsStartWherePangoJustifiesThem()
    {
        if (!NativeLibrary.TryLoad("libpangocairo-1.0.so.0", out nint pangoCairo) || !NativeLibrary.TryLoad("libpango-1.0.so.0", out nint pango) ||
            !NativeLibrary.TryLoad("libcairo.so.2", out nint cairo))
        {
            Assert.Inconclusive("Pango is not installed.");
            return;
        }

        const string paragraph = "Justified text fills each line from the start edge to the end edge by widening the spaces between its words, while the last line of the paragraph keeps its natural spacing.";
        using var text = new LinuxTextSystem();
        FontId font = text.ResolveFont(default);
        var source = new StringTextSource();
        source.SetText(paragraph);
        var layout = new TextLayout(source);
        layout.Layout(text, new TextLayoutParams
        {
            DefaultFont = font,
            DefaultSize = Size,
            Lines = new LineOptions
            {
                MaxWidth = Width,
                Wrapping = TextWrapping.Wrap,
                Breaker = UnicodeTextBreaker.Instance,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
                Justifier = ParagraphLayout.Justifier,
            },
        });
        layout.AlignWidth = Width;
        layout.Alignment = TextAlignment.Justify;
        ParagraphLayout p = layout.Paragraph(0);
        Assert.IsGreaterThan(2, p.LineCount);

        var reference = new Pango(pangoCairo, pango, cairo, text.FamilyOf(font));
        try
        {
            for (int l = 0; l < p.LineCount; l++)
            {
                ref readonly LayoutLine line = ref p.LineAt(l);
                bool last = l == p.LineCount - 1;
                string content = paragraph[line.Start..line.End].TrimEnd();
                string probe = last ? content : content + " " + new string('W', 60);
                (float[] x, bool wrapped) = reference.Positions(probe, content.Length);
                Assert.IsTrue(last || wrapped, "Pango broke the line where the core did");
                float left = layout.LineLeft(p, line);
                for (int k = 0; k <= content.Length; k++)
                {
                    if (k > 0 && k < content.Length && content[k - 1] != ' ')
                        continue;
                    // Loosely: cairo's default font options hint the metrics, so Pango puts glyphs on whole pixels.
                    Assert.AreEqual(x[k], left + p.CaretX(l, line.Start + k), 3f, $"line {l}, \"{content}\", at {k}");
                }

                float end = left + p.CaretX(l, line.Start + content.Length);
                if (last)
                    Assert.IsLessThan(Width - 20, end, "the last line is not stretched");
                else
                    Assert.AreEqual(Width, end, 0.5f, $"line {l} ends at the end edge");
            }
        }
        finally
        {
            reference.Dispose();
        }
    }

    /// <summary>A Pango layout on a cairo image surface, in one family at <see cref="Size"/> px, justified to <see cref="Width"/>.</summary>
    private sealed class Pango : IDisposable
    {
        private readonly nint _surface, _cairo, _layout, _description;
        private readonly delegate* unmanaged<nint, byte*, int, void> _setText;
        private readonly delegate* unmanaged<nint, int, PangoRectangle*, void> _indexToPos;
        private readonly delegate* unmanaged<nint, void> _unref;
        private readonly delegate* unmanaged<nint, void> _freeDescription;
        private readonly delegate* unmanaged<nint, void> _destroy;
        private readonly delegate* unmanaged<nint, void> _surfaceDestroy;

        public Pango(nint pangoCairo, nint pango, nint cairo, string family)
        {
            var surfaceCreate = (delegate* unmanaged<int, int, int, nint>)NativeLibrary.GetExport(cairo, "cairo_image_surface_create");
            var create = (delegate* unmanaged<nint, nint>)NativeLibrary.GetExport(cairo, "cairo_create");
            _destroy = (delegate* unmanaged<nint, void>)NativeLibrary.GetExport(cairo, "cairo_destroy");
            _surfaceDestroy = (delegate* unmanaged<nint, void>)NativeLibrary.GetExport(cairo, "cairo_surface_destroy");
            var createLayout = (delegate* unmanaged<nint, nint>)NativeLibrary.GetExport(pangoCairo, "pango_cairo_create_layout");
            var fromString = (delegate* unmanaged<byte*, nint>)NativeLibrary.GetExport(pango, "pango_font_description_from_string");
            var setDescription = (delegate* unmanaged<nint, nint, void>)NativeLibrary.GetExport(pango, "pango_layout_set_font_description");
            var setWidth = (delegate* unmanaged<nint, int, void>)NativeLibrary.GetExport(pango, "pango_layout_set_width");
            var setJustify = (delegate* unmanaged<nint, int, void>)NativeLibrary.GetExport(pango, "pango_layout_set_justify");
            _setText = (delegate* unmanaged<nint, byte*, int, void>)NativeLibrary.GetExport(pango, "pango_layout_set_text");
            _indexToPos = (delegate* unmanaged<nint, int, PangoRectangle*, void>)NativeLibrary.GetExport(pango, "pango_layout_index_to_pos");
            _unref = (delegate* unmanaged<nint, void>)NativeLibrary.GetExport(NativeLibrary.Load("libgobject-2.0.so.0"), "g_object_unref");
            _freeDescription = (delegate* unmanaged<nint, void>)NativeLibrary.GetExport(pango, "pango_font_description_free");

            _surface = surfaceCreate(0, 1, 1); // CAIRO_FORMAT_ARGB32
            _cairo = create(_surface);
            _layout = createLayout(_cairo);
            byte[] name = Encoding.UTF8.GetBytes(family + " " + Size.ToString(System.Globalization.CultureInfo.InvariantCulture) + "px\0");
            fixed (byte* n = name)
                _description = fromString(n);
            setDescription(_layout, _description);
            setWidth(_layout, (int)(Width * PangoScale));
            setJustify(_layout, 1);
        }

        /// <summary>
        /// The leading x of each of the first <paramref name="count"/> characters of <paramref name="str"/> (all of
        /// them on the first line), the trailing x of the last of them, and whether the character after them starts a later line.
        /// </summary>
        public (float[] X, bool Wrapped) Positions(string str, int count)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(str);
            fixed (byte* s = utf8)
                _setText(_layout, s, utf8.Length);
            var x = new float[count + 1];
            PangoRectangle rect;
            for (int i = 0; i < count; i++)
            {
                _indexToPos(_layout, Encoding.UTF8.GetByteCount(str.AsSpan(0, i)), &rect);
                x[i] = rect.X / (float)PangoScale;
            }

            _indexToPos(_layout, Encoding.UTF8.GetByteCount(str.AsSpan(0, count - 1)), &rect);
            x[count] = (rect.X + rect.Width) / (float)PangoScale;
            bool wrapped = false;
            if (count + 1 < str.Length)
            {
                _indexToPos(_layout, Encoding.UTF8.GetByteCount(str.AsSpan(0, count + 1)), &rect);
                wrapped = rect.Y > 0;
            }

            return (x, wrapped);
        }

        public void Dispose()
        {
            _freeDescription(_description);
            _unref(_layout);
            _destroy(_cairo);
            _surfaceDestroy(_surface);
        }
    }
}
