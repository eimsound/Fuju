using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary><c>COMPOSITIONFORM</c>: where an input method's composition window goes, in client coordinates.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct COMPOSITIONFORM
{
    public uint Style;
    public POINT CurrentPos;
    public RECT Area;
}

/// <summary><c>CANDIDATEFORM</c>: where an input method's candidate window goes, in client coordinates.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CANDIDATEFORM
{
    public uint Index;
    public uint Style;
    public POINT CurrentPos;
    public RECT Area;
}

/// <summary><c>IMECHARPOSITION</c>: the answer to <c>IMR_QUERYCHARPOSITION</c>, in screen coordinates.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct IMECHARPOSITION
{
    public uint Size;
    public uint CharPos;
    public POINT Point;
    public uint LineHeight;
    public RECT Document;
}

/// <summary>
/// <c>RECONVERTSTRING</c>: the answer to <c>IMR_RECONVERTSTRING</c> and <c>IMR_DOCUMENTFEED</c>, and the range an input
/// method confirms with <c>IMR_CONFIRMRECONVERTSTRING</c>. The string follows the structure in the same buffer,
/// <see cref="StrOffset"/> bytes from its start; the composition and target offsets are in bytes from the string's start,
/// the lengths in UTF-16 code units.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RECONVERTSTRING
{
    public uint Size;
    public uint Version;
    public uint StrLen;
    public uint StrOffset;
    public uint CompStrLen;
    public uint CompStrOffset;
    public uint TargetStrLen;
    public uint TargetStrOffset;
}

/// <summary>The IMM32 functions and constants used by this assembly (<c>imm.h</c>, <c>winuser.h</c>).</summary>
internal static unsafe partial class Imm32
{
    internal const uint WM_IME_STARTCOMPOSITION = 0x010D;
    internal const uint WM_IME_ENDCOMPOSITION = 0x010E;
    internal const uint WM_IME_COMPOSITION = 0x010F;
    internal const uint WM_IME_SETCONTEXT = 0x0281;
    internal const uint WM_IME_NOTIFY = 0x0282;
    internal const uint WM_IME_CHAR = 0x0286;
    internal const uint WM_IME_REQUEST = 0x0288;

    internal const uint GCS_COMPATTR = 0x0010;
    internal const uint GCS_COMPCLAUSE = 0x0020;
    internal const uint GCS_COMPSTR = 0x0008;
    internal const uint GCS_CURSORPOS = 0x0080;
    internal const uint GCS_RESULTSTR = 0x0800;
    internal const byte ATTR_TARGET_CONVERTED = 0x01;
    internal const byte ATTR_TARGET_NOTCONVERTED = 0x03;

    internal const uint ISC_SHOWUICOMPOSITIONWINDOW = 0x80000000;
    internal const uint IACE_DEFAULT = 0x0010;
    internal const uint CFS_POINT = 0x0002;
    internal const uint CFS_CANDIDATEPOS = 0x0040;
    internal const uint CFS_EXCLUDE = 0x0080;
    internal const uint NI_COMPOSITIONSTR = 0x0015;
    internal const uint CPS_CANCEL = 0x0004;
    internal const nint IMR_RECONVERTSTRING = 0x0004;
    internal const nint IMR_CONFIRMRECONVERTSTRING = 0x0005;
    internal const nint IMR_QUERYCHARPOSITION = 0x0006;
    internal const nint IMR_DOCUMENTFEED = 0x0007;

    [LibraryImport(Libraries.Imm32)]
    internal static partial nint ImmGetContext(nint window);

    [LibraryImport(Libraries.Imm32)]
    internal static partial int ImmReleaseContext(nint window, nint context);

    [LibraryImport(Libraries.Imm32)]
    internal static partial int ImmAssociateContextEx(nint window, nint context, uint flags);

    /// <summary>Returns the size in bytes of the requested string or attributes, or the cursor position for <c>GCS_CURSORPOS</c>; negative on error.</summary>
    [LibraryImport(Libraries.Imm32)]
    internal static partial int ImmGetCompositionStringW(nint context, uint index, void* buffer, uint bufferLength);

    [LibraryImport(Libraries.Imm32)]
    internal static partial int ImmSetCompositionWindow(nint context, COMPOSITIONFORM* form);

    [LibraryImport(Libraries.Imm32)]
    internal static partial int ImmSetCandidateWindow(nint context, CANDIDATEFORM* form);

    [LibraryImport(Libraries.Imm32)]
    internal static partial int ImmNotifyIME(nint context, uint action, uint index, uint value);
}
