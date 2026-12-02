using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Typography.Interop;

/// <summary>The Core Text functions that only colour glyphs use.</summary>
internal static unsafe partial class CoreText
{
    /// <summary><c>CTFontCopyTable</c>: the font's table with this tag as a <c>CFData</c> (owned), or null.</summary>
    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCopyTable(void* font, uint tag, uint options);
}
