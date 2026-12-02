using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// A window's input method context, through IMM32: the composition and result strings the window reads while
/// handling <c>WM_IME_COMPOSITION</c>, where the candidate window goes, and whether the window has an input
/// method at all.
/// </summary>
/// <remarks>
/// <para>
/// Windows 11's input methods (Microsoft Pinyin, the Japanese and Korean IMEs) are Text Services Framework
/// services; for a window that does not speak TSF, TSF's IMM32 compatibility layer delivers them through these
/// IMM32 messages and functions. Each call gets the window's context (<c>ImmGetContext</c>) and releases it.
/// </para>
/// <para>
/// The members are virtual so that the tests can script a composition without an input method: they replace
/// the strings the window would read and record the calls it makes, and send the window the same
/// <c>WM_IME_*</c> messages an input method would.
/// </para>
/// </remarks>
internal unsafe class InputMethodContext
{
    /// <summary>Reads <c>GCS_COMPSTR</c> or <c>GCS_RESULTSTR</c> into <paramref name="buffer"/>, growing it as needed.</summary>
    /// <returns>The length in UTF-16 code units; zero if there is none.</returns>
    internal virtual int ReadString(nint window, uint index, ref char[] buffer)
    {
        nint context = Imm32.ImmGetContext(window);
        if (context == 0)
            return 0;
        try
        {
            int bytes = Imm32.ImmGetCompositionStringW(context, index, null, 0);
            if (bytes <= 0)
                return 0;
            int length = bytes / sizeof(char);
            if (buffer.Length < length)
                buffer = new char[Math.Max(length, buffer.Length * 2)];
            fixed (char* destination = buffer)
                bytes = Imm32.ImmGetCompositionStringW(context, index, destination, (uint)(buffer.Length * sizeof(char)));
            return bytes <= 0 ? 0 : Math.Min(bytes / sizeof(char), length);
        }
        finally
        {
            Imm32.ImmReleaseContext(window, context);
        }
    }

    /// <summary>Reads <c>GCS_COMPATTR</c>, one attribute byte per UTF-16 code unit of the composition.</summary>
    /// <returns>The number of attributes; zero if there are none.</returns>
    internal virtual int ReadAttributes(nint window, ref byte[] buffer)
    {
        nint context = Imm32.ImmGetContext(window);
        if (context == 0)
            return 0;
        try
        {
            int bytes = Imm32.ImmGetCompositionStringW(context, Imm32.GCS_COMPATTR, null, 0);
            if (bytes <= 0)
                return 0;
            if (buffer.Length < bytes)
                buffer = new byte[Math.Max(bytes, buffer.Length * 2)];
            fixed (byte* destination = buffer)
                bytes = Imm32.ImmGetCompositionStringW(context, Imm32.GCS_COMPATTR, destination, (uint)buffer.Length);
            return Math.Max(0, bytes);
        }
        finally
        {
            Imm32.ImmReleaseContext(window, context);
        }
    }

    /// <summary>
    /// Reads <c>GCS_COMPCLAUSE</c>: the clause boundaries, as offsets into the composition in UTF-16 code units, the first 0
    /// and the last its length (one more offset than clauses).
    /// </summary>
    /// <returns>The number of offsets; zero if there are none.</returns>
    internal virtual int ReadClauses(nint window, ref uint[] buffer)
    {
        nint context = Imm32.ImmGetContext(window);
        if (context == 0)
            return 0;
        try
        {
            int bytes = Imm32.ImmGetCompositionStringW(context, Imm32.GCS_COMPCLAUSE, null, 0);
            if (bytes <= 0)
                return 0;
            int count = bytes / sizeof(uint);
            if (buffer.Length < count)
                buffer = new uint[Math.Max(count, buffer.Length * 2)];
            fixed (uint* destination = buffer)
                bytes = Imm32.ImmGetCompositionStringW(context, Imm32.GCS_COMPCLAUSE, destination, (uint)(buffer.Length * sizeof(uint)));
            return bytes <= 0 ? 0 : Math.Min(bytes / sizeof(uint), count);
        }
        finally
        {
            Imm32.ImmReleaseContext(window, context);
        }
    }

    /// <summary>Reads <c>GCS_CURSORPOS</c>: the caret in the composition, in UTF-16 code units; -1 if unknown.</summary>
    internal virtual int ReadCursor(nint window)
    {
        nint context = Imm32.ImmGetContext(window);
        if (context == 0)
            return -1;
        try
        {
            int cursor = Imm32.ImmGetCompositionStringW(context, Imm32.GCS_CURSORPOS, null, 0);
            return cursor < 0 ? -1 : cursor & 0xFFFF;
        }
        finally
        {
            Imm32.ImmReleaseContext(window, context);
        }
    }

    /// <summary>
    /// Gives the window the system's default input context (<paramref name="enabled"/>) or none, which turns the
    /// input method off for it: keys then arrive as plain key messages and no composition starts.
    /// </summary>
    internal virtual void SetEnabled(nint window, bool enabled) =>
        Imm32.ImmAssociateContextEx(window, 0, enabled ? Imm32.IACE_DEFAULT : 0);

    /// <summary>Asks the input method to drop the composition in progress (<c>NI_COMPOSITIONSTR</c>, <c>CPS_CANCEL</c>).</summary>
    internal virtual void Cancel(nint window)
    {
        nint context = Imm32.ImmGetContext(window);
        if (context == 0)
            return;
        Imm32.ImmNotifyIME(context, Imm32.NI_COMPOSITIONSTR, Imm32.CPS_CANCEL, 0);
        Imm32.ImmReleaseContext(window, context);
    }

    /// <summary>
    /// Places the composition window's origin at the caret and keeps the candidate window off the caret
    /// (below it, or above where there is no room), in client device pixels.
    /// </summary>
    internal virtual void Place(nint window, RECT caret)
    {
        nint context = Imm32.ImmGetContext(window);
        if (context == 0)
            return;
        COMPOSITIONFORM composition = new()
        {
            Style = Imm32.CFS_POINT,
            CurrentPos = new POINT { X = caret.Left, Y = caret.Top },
        };
        Imm32.ImmSetCompositionWindow(context, &composition);
        CANDIDATEFORM candidate = new()
        {
            Index = 0,
            Style = Imm32.CFS_EXCLUDE,
            CurrentPos = new POINT { X = caret.Left, Y = caret.Bottom },
            Area = caret,
        };
        Imm32.ImmSetCandidateWindow(context, &candidate);
        Imm32.ImmReleaseContext(window, context);
    }
}
