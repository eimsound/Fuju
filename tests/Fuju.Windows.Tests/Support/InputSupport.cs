using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Support;

/// <summary>Records every input callback of a window, as text where order across kinds matters.</summary>
internal sealed class InputRecorder : IWindowEvents
{
    public readonly List<KeyEvent> Keys = [];
    public readonly List<string> Text = [];
    public readonly List<ScrollEvent> Scrolls = [];
    public readonly List<PointerEvent> Pointers = [];
    public readonly List<PinchEvent> Pinches = [];

    /// <summary>Everything in order: keys, text and composition callbacks, the input method's edits, focus changes.</summary>
    public readonly List<string> Log = [];

    public int CloseRequests;
    public Func<KeyEvent, bool>? Handle;

    public void OnFrame(TimeSpan timestamp)
    {
    }

    public void OnResize(Size size, float scale)
    {
    }

    public void OnPointer(in PointerEvent pointerEvent) => Pointers.Add(pointerEvent);

    public void OnPinch(in PinchEvent pinchEvent) => Pinches.Add(pinchEvent);

    public void OnCloseRequested() => CloseRequests++;

    public void OnClosed()
    {
    }

    public bool OnKey(in KeyEvent keyEvent)
    {
        Keys.Add(keyEvent);
        Log.Add((keyEvent.Kind == KeyEventKind.Down ? "down " : "up ") + keyEvent.Code);
        return Handle?.Invoke(keyEvent) ?? false;
    }

    public void OnTextInput(ReadOnlySpan<char> text)
    {
        Text.Add("text " + text.ToString());
        Log.Add("text " + text.ToString());
    }

    public void OnCompositionStart()
    {
        Text.Add("start");
        Log.Add("start");
    }

    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
    {
        string entry = "update " + text.ToString() + " " + selectionStart + "+" + selectionLength;
        Text.Add(entry);
        Log.Add(entry);
    }

    public void OnCompositionEnd()
    {
        Text.Add("end");
        Log.Add("end");
    }

    /// <summary>The focused element's text, as <see cref="ReadText"/> gives it to the input method.</summary>
    public string Document = "";

    public string ReadText(int start, int length)
    {
        start = Math.Clamp(start, 0, Document.Length);
        return Document.Substring(start, Math.Clamp(length, 0, Document.Length - start));
    }

    public void OnTextReplace(int start, int length, ReadOnlySpan<char> text) => Log.Add("replace " + start + "+" + length + " " + text.ToString());

    public void OnTextSelect(int anchor, int caret) => Log.Add("select " + anchor + " " + caret);

    public void OnScroll(in ScrollEvent scrollEvent) => Scrolls.Add(scrollEvent);

    public void OnFocusChanged(bool focused) => Log.Add(focused ? "focus" : "blur");
}

/// <summary>
/// An input method context without an input method: the window reads the strings set here, and the calls it
/// makes are recorded. The tests send the window the <c>WM_IME_*</c> messages an input method would send.
/// </summary>
internal sealed class ScriptedInputMethod : InputMethodContext
{
    public string Composition = "";
    public string Result = "";
    public byte[] Attributes = [];
    public uint[] Clauses = [];
    public int CursorPosition = -1;
    public readonly List<bool> Enabled = [];
    public readonly List<RECT> Placements = [];
    public int Cancels;

    internal override int ReadString(nint window, uint index, ref char[] buffer)
    {
        string text = index == Imm32.GCS_RESULTSTR ? Result : Composition;
        if (buffer.Length < text.Length)
            buffer = new char[text.Length];
        text.CopyTo(0, buffer, 0, text.Length);
        return text.Length;
    }

    internal override int ReadAttributes(nint window, ref byte[] buffer)
    {
        if (buffer.Length < Attributes.Length)
            buffer = new byte[Attributes.Length];
        Attributes.CopyTo(buffer, 0);
        return Attributes.Length;
    }

    internal override int ReadClauses(nint window, ref uint[] buffer)
    {
        if (buffer.Length < Clauses.Length)
            buffer = new uint[Clauses.Length];
        Clauses.CopyTo(buffer, 0);
        return Clauses.Length;
    }

    internal override int ReadCursor(nint window) => CursorPosition;

    internal override void SetEnabled(nint window, bool enabled) => Enabled.Add(enabled);

    internal override void Cancel(nint window) => Cancels++;

    internal override void Place(nint window, RECT caret) => Placements.Add(caret);
}
