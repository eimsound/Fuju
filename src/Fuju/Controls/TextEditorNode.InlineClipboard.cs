using Fuju.Editing;
using Fuju.Platform;

namespace Fuju;

public sealed partial class TextEditorNode
{
    private sealed partial class InlineTokens
    {
        public override void Copy(IClipboard clipboard) =>
            _ = _document.CopyAsync(clipboard, _owner._editor.SelectionStart, _owner._editor.SelectionEnd);

        public override void Paste(IClipboard clipboard)
        {
            if (!_owner.IsComposing)
                _ = PasteAsync(clipboard);
        }

        private async ValueTask PasteAsync(IClipboard clipboard)
        {
            int generation = ++PasteGeneration;
            int version = _document.Store.CurrentVersion;
            (string? text, InlineFragment? fragment) = await _document.ReadPasteAsync(clipboard);
            if (text is not { Length: > 0 } || !_mounted || generation != PasteGeneration || version != _document.Store.CurrentVersion
                || Scope.Current is { IsDisposed: true } || !_owner.IsEffectivelyEnabled || _owner.IsReadOnly || _owner.IsComposing)
                return;
            TextEditor editor = _owner._editor;
            if (fragment is null)
                editor.Insert(text, EditKind.Other);
            else
                editor.TryReplace(editor.SelectionStart, editor.SelectionEnd, fragment, paste: true);
        }
    }
}
