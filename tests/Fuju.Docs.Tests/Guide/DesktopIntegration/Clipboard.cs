using Fuju;
using Fuju.Input;
using Fuju.Platform;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: clipboard
public sealed partial class Swatch : Component
{
    private static readonly KeyChord Copy = new('c', KeyModifiers.Primary);

    [State] public partial string Hex { get; set; } = "#0F6CBD";

    protected override Node Build() =>
        Text(() => Hex).Padding(8).Focusable().TestId("swatch")
            .OnKeyDown(e =>
            {
                if (e.Window.Clipboard is { } clipboard && e.Matches(Copy))
                {
                    _ = clipboard.SetTextAsync(Hex);
                    e.Handled = true;
                }
            })
            .OnPaste(e => _ = PasteAsync(e.Clipboard));

    private async Task PasteAsync(IClipboard clipboard)
    {
        if (await clipboard.GetTextAsync() is { } text)
            Hex = text;
    }
}
// endsnippet: clipboard

// snippet: paste-into-text
public sealed partial class MessageBox : Component
{
    [State] public partial string Draft { get; set; } = "";

    [State] public partial int Pictures { get; set; }

    protected override Node Build() =>
        Column(
            TextArea(() => Draft, v => Draft = v).TestId("draft").OnPaste(async e =>
            {
                e.Handled = true; // Before the first await: the text box then leaves the paste to this handler.
                if (await e.Clipboard.GetImageAsync() is not null)
                    Pictures++;
                else
                    e.Continue(); // No picture after all: the text box pastes the text.
            }, PasteKinds.Image),
            Text(() => $"{Pictures} pictures").TestId("pictures")
        ).Gap(8);
}
// endsnippet: paste-into-text

// snippet: paste-formatted
public sealed partial class NotePad : Component
{
    [State] public partial string Pasted { get; set; } = "";

    protected override Node Build() =>
        Text(() => Pasted).Padding(8).Focusable().TestId("pad").OnPaste(e => _ = PasteAsync(e.Clipboard));

    private async Task PasteAsync(IClipboard clipboard)
    {
        // The richest format there is: another application's formatting, else its text.
        if (await clipboard.GetFormatAsync("text/html") is { } html)
            Pasted = "HTML: " + html;
        else if (await clipboard.GetTextAsync() is { } text)
            Pasted = text;
    }
}
// endsnippet: paste-formatted

// snippet: clipboard-image
public sealed partial class PicturePad : Component
{
    [State] public partial byte[]? Png { get; set; }

    protected override Node Build() =>
        Text(() => Png is null ? "Paste an image" : $"{Png.Length} bytes").Padding(8).Focusable().TestId("picture-pad")
            .OnPaste(e => _ = PasteAsync(e.Clipboard), PasteKinds.Image);

    private async Task PasteAsync(IClipboard clipboard)
    {
        Png = await clipboard.GetImageAsync(); // PNG bytes: ImageSource.FromBytes(Png) shows them.
        if (Png is not null)
            _ = clipboard.SetImageAsync(Png); // And copying them puts the image back.
    }
}
// endsnippet: clipboard-image

// snippet: clipboard-files
public sealed partial class FileShelf : Component
{
    private static readonly KeyChord Copy = new('c', KeyModifiers.Primary);

    [State] public partial StorageItem[] Files { get; set; } = [];

    protected override Node Build() =>
        Text(() => Files is [] ? "Paste files" : string.Join(", ", Files.Select(file => file.Name)))
            .Padding(8).Focusable().TestId("shelf")
            .OnKeyDown(e =>
            {
                if (e.Window.Clipboard is { SupportsFiles: true } clipboard && e.Matches(Copy))
                {
                    _ = clipboard.SetFilesAsync(Files);
                    e.Handled = true;
                }
            })
            .OnPaste(e => _ = PasteAsync(e.Clipboard), PasteKinds.Files);

    private async Task PasteAsync(IClipboard clipboard)
    {
        if (await clipboard.GetFilesAsync() is { } files)
            Files = files; // FileItem.OpenReadAsync reads one, as after a drop or a file picker.
    }
}
// endsnippet: clipboard-files
