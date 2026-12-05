using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>A fake platform native text field (<see cref="IPlatformNativeTextField"/>) for testing Seam C without an OS control.</summary>
public sealed class TestNativeTextField : IPlatformNativeTextField
{
    private readonly INativeTextFieldClient _client;

    internal TestNativeTextField(INativeTextFieldClient client) => _client = client;

    /// <summary>The latest state pushed by Fuju via <see cref="Update"/>.</summary>
    public NativeTextFieldState State { get; private set; }

    /// <summary>The field's current text.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>The current selection as <c>(Anchor, Caret)</c> in UTF-16 code units.</summary>
    public (int Anchor, int Caret) Selection { get; private set; }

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

    /// <inheritdoc/>
    public void Update(in NativeTextFieldState state)
    {
        State = state;
        UpdateCount++;
    }

    /// <inheritdoc/>
    public void SetText(ReadOnlySpan<char> text)
    {
        Text = text.IsEmpty ? string.Empty : new string(text);
        SetTextCount++;
    }

    /// <inheritdoc/>
    public void SetSelection(int anchor, int caret)
    {
        Selection = (anchor, caret);
        SetSelectionCount++;
    }

    /// <inheritdoc/>
    public void SetFocused(bool focused)
    {
        IsFocused = focused;
        SetFocusedCount++;
    }

    /// <inheritdoc/>
    public void Dispose() => IsDisposed = true;

    /// <summary>Simulates the user replacing the current selection with <paramref name="text"/> and updating the caret.</summary>
    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int start = Math.Min(Selection.Anchor, Selection.Caret);
        int end = Math.Max(Selection.Anchor, Selection.Caret);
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
        Selection = (caret, caret);
        _client.OnTextReplaced(s, len, text.AsSpan());
    }

    /// <summary>Simulates the user selecting from <paramref name="anchor"/> to <paramref name="caret"/> in UTF-16 code units.</summary>
    public void Select(int anchor, int caret)
    {
        int a = Math.Clamp(anchor, 0, Text.Length);
        int c = Math.Clamp(caret, 0, Text.Length);
        Selection = (a, c);
        _client.OnSelectionChanged(a, c);
    }

    /// <summary>Simulates the user focusing the native control.</summary>
    public void Focus()
    {
        IsFocused = true;
        _client.OnFocusChanged(true);
    }

    /// <summary>Simulates the user blurring the native control.</summary>
    public void Blur()
    {
        IsFocused = false;
        _client.OnFocusChanged(false);
    }
}
