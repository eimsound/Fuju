using Fuju.Input;

namespace Fuju;

public static partial class TextModifiers
{
    /// <summary>
    /// Calls a handler after an edit, selection change or input method composition update. The editor's selection
    /// and the document's undo history are current. Placement follows layout, separately, through
    /// <see cref="TextEditorNode.CaretBoundsInWindow"/>.
    /// </summary>
    /// <param name="node">The editor.</param>
    /// <param name="handler">Receives the editor once per change.</param>
    public static TextEditorNode OnEditStateChanged(this TextEditorNode node, Action<TextEditorNode> handler)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(handler);
        node.Editor.EditCompleted += () => handler(node);
        return node;
    }
}

public sealed partial class TextEditorNode
{
    private CaretTracker? _caretTracker;

    /// <summary>
    /// The caret after layout, in logical pixels of the window's content. Reading it is tracked, so a popup's
    /// <see cref="PopupOptions.AnchorRect"/> can follow the caret as the editor or its ancestors scroll.
    /// </summary>
    public Rect CaretBoundsInWindow
    {
        get
        {
            // React to movement, but use the placement already made in this frame when
            // the popup asks for its anchor between layout and paint.
            _ = (_caretTracker ??= new CaretTracker(this)).Bounds.Value;
            return CurrentCaretBounds();
        }
    }

    private Rect CurrentCaretBounds()
    {
        if (!IsMounted || Size.Height <= 0)
            return default;
        return _nativeField is null ? _caret.BoundsInWindow : MapTo(null, settled: false).MapBounds(((ITextInputTarget)this).CaretBounds);
    }

    // Subscribe only editors whose caret position has been read. Moving an ancestor can move the
    // caret without a new arrangement of the editor itself.
    private sealed class CaretTracker
    {
        private readonly TextEditorNode _node;
        private Carets? _owner;

        public CaretTracker(TextEditorNode node)
        {
            _node = node;
            if (node.IsMounted)
                Attach(node.Host);
        }

        public Signal<Rect> Bounds { get; } = new(default);

        public void Attach(WindowHost? host)
        {
            if (host is null || _owner is not null)
                return;
            _owner = host.GetOrCreateExtension(Carets.Slot, static () => new Carets());
            _owner.Items.Add(this);
            Update();
        }

        public void Detach()
        {
            _owner?.Items.Remove(this);
            _owner = null;
            Bounds.Value = default;
        }

        public void Update() => Bounds.Value = _node.CurrentCaretBounds();

        private sealed class Carets : WindowExtension
        {
            public static readonly WindowExtensionSlot<Carets> Slot = new();
            public readonly List<CaretTracker> Items = [];

            // A paint-only style change (such as an ancestor's translation) can take
            // effect as the scene is painted, after the last layout pass.
            public override void OnAfterPaint()
            {
                for (int i = 0; i < Items.Count; i++)
                    Items[i].Update();
            }
        }
    }
}
