using System.Runtime.InteropServices;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Typography;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Tests.Typography;

/// <summary>
/// Justified text in the system font against DirectWrite's own justification (<c>DWRITE_TEXT_ALIGNMENT_JUSTIFIED</c>):
/// a Chinese and Japanese line without spaces, laid out by an <c>IDWriteTextLayout</c> as a justified line of the same
/// width, which the core spaces out to the end edge. Positions come from <c>HitTestTextPosition</c>, so this runs in
/// session 0.
/// </summary>
[TestClass]
public sealed unsafe class JustifyLayoutTests
{
    private const float Size = 15;
    private const float Width = 300;
    private const int SetTextAlignment = 3; // IDWriteTextFormat::SetTextAlignment
    private const int HitTestTextPosition = 65; // IDWriteTextLayout::HitTestTextPosition
    private const int Justified = 3; // DWRITE_TEXT_ALIGNMENT_JUSTIFIED

    [StructLayout(LayoutKind.Sequential)]
    private struct HitTestMetrics
    {
        public uint TextPosition, Length;
        public float Left, Top, Width, Height;
        public uint BidiLevel;
        public int IsText, IsTrimmed;
    }

    [TestMethod]
    public void ChineseAndJapaneseAsDirectWriteAndTheCoreJustifyThem()
    {
        // DirectWrite documents only that justified lines are filled; record what it does with a line without spaces.
        const string paragraph = "日本語の文章は文字と文字の間を少しずつ広げて行の端まで揃えます。中文也是这样每个字之间的距离稍微加大使每一行两端对齐。";
        using var text = new DirectWriteTextSystem();
        TextLayout layout = Lay(text, paragraph);
        ParagraphLayout p = layout.Paragraph(0);
        ref readonly LayoutLine line = ref p.LineAt(0);
        string content = paragraph[line.Start..line.End];
        (float[] x, bool wrapped) = Positions(text, content + paragraph[line.End..], content.Length);
        float ours = layout.LineLeft(p, line) + p.CaretX(0, line.Start + content.Length);
        Assert.AreEqual(Width, ours, 0.5f, "the core spaces the first line out to the end edge");
        Console.WriteLine("DirectWrite, a justified CJK line: ends at " + x[content.Length] + " of " + Width + ", wrapped where the core did: " + wrapped);
    }

    private static TextLayout Lay(DirectWriteTextSystem text, string paragraph)
    {
        var source = new StringTextSource();
        source.SetText(paragraph);
        var layout = new TextLayout(source);
        layout.Layout(text, new TextLayoutParams
        {
            DefaultFont = text.ResolveFont(default),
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
        return layout;
    }

    /// <summary>
    /// The x of the leading edge of each of the first <paramref name="count"/> characters of a justified DirectWrite
    /// layout of <paramref name="str"/>, the trailing edge of the last of them after those, and whether the character
    /// after them starts a later line.
    /// </summary>
    private static (float[] X, bool Wrapped) Positions(DirectWriteTextSystem text, string str, int count)
    {
        DWriteFactory* factory;
        Guid iid = Iids.IDWriteFactory8;
        Com.Check(DWrite.DWriteCreateFactory(DW.DWRITE_FACTORY_TYPE_SHARED, &iid, (void**)&factory), "DWriteCreateFactory");
        IDWriteTextFormat* format;
        IDWriteTextLayout* created;
        fixed (char* family = text.SystemFamilyName)
        fixed (char* locale = "en-us")
        fixed (char* p = str)
        {
            Com.Check(factory->CreateTextFormat(family, null, 400, 0, 5, Size, locale, &format), "CreateTextFormat");
            Com.Check(((delegate* unmanaged[Stdcall]<void*, int, int>)Com.Slot(format, SetTextAlignment))(format, Justified), "SetTextAlignment");
            Com.Check(factory->CreateTextLayout(p, (uint)str.Length, format, Width, 1000, &created), "CreateTextLayout");
        }

        IDWriteTextLayout* layout = created; // Hit captures it; a local whose address was taken cannot be captured.

        (float X, float Top) Hit(int position, bool trailing)
        {
            float x, y;
            HitTestMetrics metrics;
            Com.Check(((delegate* unmanaged[Stdcall]<void*, uint, int, float*, float*, HitTestMetrics*, int>)Com.Slot(layout, HitTestTextPosition))(layout, (uint)position, trailing ? 1 : 0, &x, &y, &metrics),
                "HitTestTextPosition");
            return (x, metrics.Top);
        }

        var result = new float[count + 1];
        for (int i = 0; i < count; i++)
            result[i] = Hit(i, false).X;
        result[count] = Hit(count - 1, true).X;
        bool wrapped = count + 1 < str.Length && Hit(count + 1, false).Top > 0;
        Com.Release(layout);
        Com.Release(format);
        Com.Release(factory);
        return (result, wrapped);
    }
}
