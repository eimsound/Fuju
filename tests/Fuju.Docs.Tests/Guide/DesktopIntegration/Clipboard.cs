using Fuju;
using Fuju.Input;
using Fuju.Platform;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: clipboard
public sealed partial class Swatch : Component
{
    private static readonly KeyChord Copy = new('c', KeyModifiers.Primary);
    private static readonly KeyChord Paste = new('v', KeyModifiers.Primary);

    [State] public partial string Hex { get; set; } = "#0F6CBD";

    protected override Node Build() =>
        Text(() => Hex).Padding(8).Focusable().TestId("swatch")
            .OnKeyDown(e =>
            {
                if (e.Window.Clipboard is not { } clipboard)
                    return;
                if (e.Matches(Copy))
                {
                    _ = clipboard.SetTextAsync(Hex);
                    e.Handled = true;
                }
                else if (e.Matches(Paste))
                {
                    _ = PasteAsync(clipboard);
                    e.Handled = true;
                }
            });

    private async Task PasteAsync(IClipboard clipboard)
    {
        if (await clipboard.GetTextAsync() is { } text)
            Hex = text;
    }
}
// endsnippet: clipboard

// snippet: paste-formatted
public sealed partial class NotePad : Component
{
    private static readonly KeyChord Paste = new('v', KeyModifiers.Primary);

    [State] public partial string Pasted { get; set; } = "";

    protected override Node Build() =>
        Text(() => Pasted).Padding(8).Focusable().TestId("pad")
            .OnKeyDown(e =>
            {
                if (e.Window.Clipboard is { } clipboard && e.Matches(Paste))
                {
                    _ = PasteAsync(clipboard);
                    e.Handled = true;
                }
            });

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
    private static readonly KeyChord Paste = new('v', KeyModifiers.Primary);

    [State] public partial byte[]? Png { get; set; }

    protected override Node Build() =>
        Text(() => Png is null ? "Paste an image" : $"{Png.Length} bytes").Padding(8).Focusable().TestId("picture-pad")
            .OnKeyDown(e =>
            {
                if (e.Window.Clipboard is { } clipboard && e.Matches(Paste))
                {
                    _ = PasteAsync(clipboard);
                    e.Handled = true;
                }
            });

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
    private static readonly KeyChord Paste = new('v', KeyModifiers.Primary);

    [State] public partial StorageItem[] Files { get; set; } = [];

    protected override Node Build() =>
        Text(() => Files is [] ? "Paste files" : string.Join(", ", Files.Select(file => file.Name)))
            .Padding(8).Focusable().TestId("shelf")
            .OnKeyDown(e =>
            {
                if (e.Window.Clipboard is not { SupportsFiles: true } clipboard)
                    return;
                if (e.Matches(Copy))
                {
                    _ = clipboard.SetFilesAsync(Files);
                    e.Handled = true;
                }
                else if (e.Matches(Paste))
                {
                    _ = PasteAsync(clipboard);
                    e.Handled = true;
                }
            });

    private async Task PasteAsync(IClipboard clipboard)
    {
        if (await clipboard.GetFilesAsync() is { } files)
            Files = files; // FileItem.OpenReadAsync reads one, as after a drop or a file picker.
    }
}
// endsnippet: clipboard-files
