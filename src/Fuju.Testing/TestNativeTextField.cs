using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>
/// A platform text field without a system control (<see cref="IPlatformNativeTextField"/>), created by a test window when
/// <see cref="TestOptions.NativeTextFields"/> is on: it records what the core sets on it and reports simulated typing,
/// selection, focus and composition to the core.
/// </summary>
public sealed class TestNativeTextField : IPlatformNativeTextField
{
    private readonly INativeTextFieldClient _client;
    private int _compositionStart = -1;
    private int _compositionLength;

    internal TestNativeTextField(INativeTextFieldClient client) => _client = client;

    /// <summary>The latest state pushed by Fuju via <see cref="Update"/>.</summary>
    public NativeTextFieldState State { get; private set; }

    /// <summary>The field's current text.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>The selection's fixed end, in UTF-16 code units.</summary>
    public int Anchor { get; private set; }

    /// <summary>The selection's moving end, where the caret is, in UTF-16 code units; equal to <see cref="Anchor"/> for a caret.</summary>
    public int Caret { get; private set; }

    /// <summary>Whether the native field currently holds focus.</summary>
    public bool IsFocused { get; private set; }

    /// <summary>How many times <see cref="Update"/> has been called.</summary>
    public int UpdateCount { get; private set; }

    /// <summary>How many times <see cref="SetText"/> has been called by Fuju.</summary>
    public int SetTextCount { get; private set; }

    /// <summary>How many times <see cref="SetSelection"/> has been called by Fuju.</summary>
    public int SetSelectionCount { get; private set; }

    /// <summary>How many times <see cref="SetFocused"/> has been called by Fuju.</summary>
    public int SetFocusedCount { get; private set; }

    /// <summary>Whether <see cref="Dispose"/> has been called.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Whether taking the focus away (<see cref="SetFocused"/> with <see langword="false"/>) commits a composition and
    /// reports its end within the call, as a control that commits on losing the focus does, rather than ending it
    /// without a report.
    /// </summary>
    public bool CommitsCompositionOnBlur { get; set; }

    /// <summary>
    /// Whether the core applied the last report the simulated typing, selection, focus or composition made, rather than
    /// giving it up (<see cref="INativeTextFieldClient"/>).
    /// </summary>
    public bool LastReportApplied { get; private set; }

    /// <inheritdoc/>
    public void Update(in NativeTextFieldState state)
    {
        State = state;
        UpdateCount++;
    }

    /// <inheritdoc/>
    /// <remarks>Ends the simulated input method's composition without reporting it, as a platform may.</remarks>
    public void SetText(ReadOnlySpan<char> text)
    {
        Text = text.IsEmpty ? string.Empty : new string(text);
        SetTextCount++;
        _compositionStart = -1;
        _compositionLength = 0;
    }

    /// <inheritdoc/>
    public void SetSelection(int anchor, int caret)
    {
        Anchor = anchor;
        Caret = caret;
        SetSelectionCount++;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Taking the focus ends the simulated input method's composition without reporting it, as a platform may, or, with
    /// <see cref="CommitsCompositionOnBlur"/>, reports the end within the call.
    /// </remarks>
    public void SetFocused(bool focused)
    {
        IsFocused = focused;
        SetFocusedCount++;
        if (!focused && IsComposing)
        {
            _compositionStart = -1;
            _compositionLength = 0;
            if (CommitsCompositionOnBlur)
                LastReportApplied = _client.OnCompositionChanged(false);
        }
    }

    /// <inheritdoc/>
    public void Dispose() => IsDisposed = true;

    /// <summary>Simulates the user replacing the current selection with <paramref name="text"/> and updating the caret.</summary>
    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int start = Math.Min(Anchor, Caret);
        int end = Math.Max(Anchor, Caret);
        ReplaceText(start, end - start, text);
    }

    /// <summary>Simulates the user replacing <paramref name="length"/> UTF-16 characters at <paramref name="start"/> with <paramref name="text"/>.</summary>
    public void ReplaceText(int start, int length, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int s = Math.Clamp(start, 0, Text.Length);
        int len = Math.Clamp(length, 0, Text.Length - s);
        Text = string.Concat(Text.AsSpan(0, s), text.AsSpan(), Text.AsSpan(s + len));
        int caret = s + text.Length;
        Anchor = caret;
        Caret = caret;
        LastReportApplied = _client.OnTextReplaced(s, len, text.AsSpan());
    }

    /// <summary>
    /// Simulates the user pasting the test clipboard's text: reported as a paste when the state asks for it
    /// (<see cref="NativeTextFieldState.ReportsPaste"/>), else pasted by the field itself.
    /// </summary>
    /// <param name="clipboard">The clipboard (<see cref="TestPlatform.TestClipboard"/>).</param>
    public void Paste(TestClipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        if (State.ReportsPaste)
            _client.OnPaste();
        else if (clipboard.Text is { Length: > 0 } text)
            Type(text);
    }

    /// <summary>Simulates the user selecting from <paramref name="anchor"/> to <paramref name="caret"/> in UTF-16 code units.</summary>
    public void Select(int anchor, int caret)
    {
        int a = Math.Clamp(anchor, 0, Text.Length);
        int c = Math.Clamp(caret, 0, Text.Length);
        Anchor = a;
        Caret = c;
        LastReportApplied = _client.OnSelectionChanged(a, c);
    }

    /// <summary>Whether the simulated input method is composing.</summary>
    public bool IsComposing => _compositionStart >= 0;

    /// <summary>Simulates the input method starting to compose at the selection, which its first <see cref="CompositionUpdate"/> replaces.</summary>
    /// <exception cref="InvalidOperationException">The input method is already composing.</exception>
    public void CompositionStart()
    {
        if (IsComposing)
            throw new InvalidOperationException("The input method is already composing.");
        _compositionStart = Math.Min(Anchor, Caret);
        _compositionLength = Math.Abs(Caret - Anchor);
        LastReportApplied = _client.OnCompositionChanged(true);
    }

    /// <summary>Simulates the input method changing what it composes: the composition becomes <paramref name="text"/>, with the caret after it.</summary>
    /// <exception cref="InvalidOperationException">The input method is not composing.</exception>
    public void CompositionUpdate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!IsComposing)
            throw new InvalidOperationException("The input method is not composing.");
        ReplaceText(_compositionStart, _compositionLength, text);
        _compositionLength = text.Length;
    }

    /// <summary>Simulates the input method committing what it composed, as it stands.</summary>
    /// <exception cref="InvalidOperationException">The input method is not composing.</exception>
    public void CompositionEnd()
    {
        if (!IsComposing)
            throw new InvalidOperationException("The input method is not composing.");
        _compositionStart = -1;
        _compositionLength = 0;
        LastReportApplied = _client.OnCompositionChanged(false);
    }

    /// <summary>Simulates the user focusing the native control.</summary>
    public void Focus()
    {
        IsFocused = true;
        LastReportApplied = _client.OnFocusChanged(true);
    }

    /// <summary>Simulates the user blurring the native control.</summary>
    public void Blur()
    {
        IsFocused = false;
        LastReportApplied = _client.OnFocusChanged(false);
    }
}
