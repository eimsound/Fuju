using System.Runtime.InteropServices;
using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

// The tokens of an InlineDocument in the box: each occurrence has a node of its own while the box is mounted, laid out
// in the text as one U+FFFC of the node's size and placed over the chunks. A box over plain text has no view and never
// reaches the code below InlineTokenView.
public sealed partial class TextEditorNode
{
    /// <summary>A drag from a token extends by character, always including the initial token.</summary>
    private const int TokenGranularity = 4;

    private InlineTokenView? _inlineView;

    /// <summary>The nodes of the tokens, in document order, for tests.</summary>
    internal ReadOnlySpan<Node> InlineNodes => _inlineView is { } view ? view.Layer.Children : default;

    /// <summary>Installs the renderer before mounting the editor.</summary>
    internal void InitializeInlineView(Func<InlineTokenContext, Node> render)
    {
        ArgumentNullException.ThrowIfNull(render);
        _inlineView = new InlineTokens(this, _editor.Owner.Inlines!, render);
        FollowDocument(false); // Until it is mounted: a document outlives boxes that never are.
    }

    /// <summary>The token under a window position, or -1.</summary>
    /// <param name="window">The position, in window coordinates.</param>
    /// <param name="acts">Whether something in the token takes the press itself, such as a button.</param>
    private int TokenAt(Point window, out bool acts)
    {
        acts = false;
        return _inlineView is { } view ? view.TokenAt(window, out acts) : -1;
    }

    /// <summary>Whether focus has just returned from a child of this editor.</summary>
    private bool FocusCameFromInside => _inlineView is not null && Host?.Input.LastFocused is { } last && last != this && IsAncestorOrSelf(last);

    /// <summary>
    /// Scrolls the text until a token is in view, shaping only what comes into view, and places its node there at once, so
    /// that the scrolling containers around the box reveal it where it will be.
    /// </summary>
    private void RevealToken(InlineTokenNode token)
    {
        if (_textSystem is null)
            return;
        TextLayout layout = _editor.Layout;
        int index = token.Occurrence.Index;
        double y = _scrollY;
        Rect box = default;

        // Lines shaped on the way may be taller than estimated and push the token on: until it stays (see MeasureField).
        for (int round = 0; round < 4; round++)
        {
            layout.SetViewRange(y, y + _contentSize.Height);
            _editor.EnsureLayout();
            if (!layout.TryGetObjectRect(index, out box, y))
                return;
            double next = Math.Clamp(y + RevealDistance(box.Y, box.Height, _contentSize.Height), 0, MaxScrollY);
            if (Math.Abs(next - y) < 0.01)
                break;
            box = box.Offset(0, (float)(y - next));
            y = next;
        }

        _revealCaret = false;
        _view.StopGlide();
        ScrollTo(_scrollX + RevealDistance(box.X - _scrollX, box.Width, _contentSize.Width), y);
        token.SetPosition(new Point(box.X - _scrollX, box.Y));
    }

    /// <summary>Scrolls just enough to reveal the box, aligning its start if it cannot fit.</summary>
    private static float RevealDistance(float start, float length, float view) =>
        start < 0 || length > view ? start : Math.Max(0, start + length - view);

    /// <summary>Only editors over an inline document need the concrete node host.</summary>
    internal abstract class InlineTokenView : Observable
    {
        /// <summary>Holds the tokens' nodes in document order, which is the order <c>Tab</c> visits them in.</summary>
        public abstract Node Layer { get; }

        /// <summary>Tracks whether the editor accepts changes.</summary>
        public abstract bool CanEdit { get; }

        public abstract void Mount();

        public abstract void Unmount();

        /// <summary>Reconciles the nodes with the current occurrences after an edit.</summary>
        public abstract void Update();

        /// <summary>The box became read-only or editable, or a composition started or ended.</summary>
        public abstract void UpdateCanEdit();

        /// <summary>Measures every token's node, before the text is laid out.</summary>
        public abstract void Measure(LayoutPass pass, float maxWidth);

        /// <summary>Places the nodes in view and takes the others out of sight, once the text is laid out and scrolled.</summary>
        public abstract void Arrange(LayoutPass pass, Size viewport);

        /// <summary>Tints the nodes in the visible selection.</summary>
        public abstract void ShowSelection(int start, int end);

        /// <summary>Paints the selection's highlight around the tokens, which are tinted instead.</summary>
        public abstract void PaintHighlight(PaintContext context, Color color, int start, int end, int firstParagraph, int lastParagraph, double originY);

        public abstract int TokenAt(Point window, out bool acts);

        public abstract void Reveal(Node descendant);

        public abstract bool TryRemove(InlineOccurrence occurrence);

        public abstract void Copy(IClipboard clipboard);

        public abstract void Paste(IClipboard clipboard);

        public int PasteGeneration { get; set; }
    }

    private sealed partial class InlineTokens : InlineTokenView
    {
        private readonly TextEditorNode _owner;
        private readonly InlineDocument _document;
        private readonly Func<InlineTokenContext, Node> _render;
        private readonly LayerNode _layer = new();
        private readonly List<InlineTokenNode> _nodes = [];
        private bool _canEdit;
        private bool _mounted;
        private bool _updating;
        private bool _updateAgain;
        private int _focusLostAt = -1; // Where an edit took the token with the focus out, until the nodes follow.

        public InlineTokens(TextEditorNode owner, InlineDocument document, Func<InlineTokenContext, Node> render)
        {
            _owner = owner;
            _document = document;
            _render = render;
            _canEdit = !owner.IsReadOnly;
            owner._viewport.Insert(owner._viewport.IndexOfChild(owner._caret), _layer);
            owner._editor.Layout.SetSource(new Source(this));
            owner._editor.RangeReplaced = OnRangeReplaced;
        }

        public override Node Layer => _layer;

        public override bool CanEdit => Get(ref _canEdit);

        public override void UpdateCanEdit() => Set(ref _canEdit, !_owner._editor.IsReadOnly && !_owner._editor.IsComposing);

        // ---- Nodes ----

        public override void Mount()
        {
            _mounted = true;
            UpdateCanEdit();
            Update();
        }

        public override void Unmount()
        {
            _mounted = false;
            _focusLostAt = -1;
            foreach (InlineTokenNode node in _nodes)
                Release(node);
            _nodes.Clear();
            _layer.ReplaceChildren([]);
        }

        public override void Update()
        {
            if (!_mounted)
                return;
            _updateAgain = true;
            if (_updating)
                return; // What a node's creation or removal ran changed the text again: taken in below.
            _updating = true;
            try
            {
                while (_updateAgain && _mounted)
                {
                    _updateAgain = false;
                    UpdateNodes();
                }
            }
            finally
            {
                _updating = false;
            }
        }

        private void UpdateNodes()
        {
            // An edit replaces one range, so the nodes before it and after it stay; those between are matched by identity
            // (exchanging two characters moves an occurrence).
            IReadOnlyList<InlineOccurrence> occurrences = _document.Occurrences;
            int count = occurrences.Count;
            int common = Math.Min(_nodes.Count, count);
            int before = 0;
            while (before < common && _nodes[before].Occurrence == occurrences[before])
                before++;
            int after = 0;
            while (after < common - before && _nodes[^(after + 1)].Occurrence == occurrences[count - 1 - after])
                after++;
            int removed = _nodes.Count - before - after;
            int added = count - before - after;
            if (removed > 0 || added > 0)
                ReplaceNodes(occurrences, before, removed, added);
            _focusLostAt = -1;
        }

        /// <summary>
        /// A single notification can cover several edits. Move the position of a deleted, focused token
        /// with each edit, just as the caret would move.
        /// </summary>
        private void OnRangeReplaced(int start, int removed, int inserted)
        {
            if (_focusLostAt < 0)
            {
                if (FocusedToken() is { Occurrence.Index: < 0 })
                    _focusLostAt = start + inserted;
            }
            else if (_focusLostAt > start)
            {
                _focusLostAt = _focusLostAt >= start + removed ? _focusLostAt + inserted - removed : start + inserted;
            }
        }

        private InlineTokenNode? FocusedToken()
        {
            for (Node? node = _owner.Host?.Input.Focused; node is not null && node != _owner; node = node.Parent)
            {
                if (node is InlineTokenNode token && token.Editor == _owner)
                    return token;
            }

            return null;
        }

        private void ReplaceNodes(IReadOnlyList<InlineOccurrence> occurrences, int at, int removed, int added)
        {
            Dictionary<InlineOccurrence, InlineTokenNode>? old = null;
            if (removed > 0 && added > 0)
            {
                old = new Dictionary<InlineOccurrence, InlineTokenNode>(removed);
                for (int i = at; i < at + removed; i++)
                    old.Add(_nodes[i].Occurrence, _nodes[i]);
            }

            var wanted = new InlineOccurrence[added]; // The application's code runs below and may change the list.
            for (int i = 0; i < added; i++)
                wanted[i] = occurrences[at + i];
            var fresh = new InlineTokenNode[added];
            // The renderer belongs to the application. If it throws or takes the editor out
            // of the tree, release just the nodes created here, before they have a parent.
            int built = 0;
            try
            {
                for (; built < added && _mounted; built++)
                    fresh[built] = old is not null && old.Remove(wanted[built], out InlineTokenNode? kept) ? kept : Create(wanted[built]);
            }
            finally
            {
                if (!_mounted || built != added)
                {
                    for (int i = 0; i < built; i++)
                    {
                        if (fresh[i].Parent is null)
                            Release(fresh[i]);
                    }
                }
            }

            if (!_mounted)
                return;

            List<InlineTokenNode> gone = _nodes.GetRange(at, removed);
            if (old is not null)
                gone.RemoveAll(node => !old.ContainsKey(node.Occurrence));
            _nodes.RemoveRange(at, removed);
            _nodes.InsertRange(at, fresh);

            // Focus inside a token that goes returns to the box, with the caret where the token was.
            bool focusLost = FocusedToken() is { } focused && gone.Contains(focused);
            foreach (InlineTokenNode node in gone)
                Release(node);

            _layer.ReplaceChildren(ReadOnlySpan<Node>.CastUp(CollectionsMarshal.AsSpan(_nodes)));
            _owner.InvalidateSemantics(); // A token replaced by another leaves the text as it was, but not what is read of it.
            if (focusLost && _focusLostAt >= 0 && _owner.IsFocused)
                _owner._editor.PlaceCaretAfterEdit(_focusLostAt);
        }

        private InlineTokenNode Create(InlineOccurrence occurrence)
        {
            var scope = new Scope(_owner._ownerScope ?? _owner.Host?.RootScope, _owner);
            var context = new InlineTokenContext(this, occurrence);
            Scope.Activation activation = scope.Enter();
            try
            {
                Node content = _render(context) ?? throw new InvalidOperationException("The function that shows an inline token returned no node.");
                return new InlineTokenNode(_owner, occurrence, context, scope, content);
            }
            catch
            {
                context.Unbind();
                scope.Dispose();
                throw;
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        private void Release(InlineTokenNode node)
        {
            node.Context.Unbind();
            node.ContentScope.Dispose();
            if (node.Parent == _layer)
                _layer.Detach(node);
        }

        public override bool TryRemove(InlineOccurrence occurrence) =>
            _owner.IsEffectivelyEnabled && _owner._editor.TryRemove(occurrence);

        // ---- Layout ----

        public override void Measure(LayoutPass pass, float maxWidth)
        {
            var constraints = new Constraints(0, maxWidth, 0, float.PositiveInfinity);
            foreach (InlineTokenNode node in _nodes)
            {
                Size size = node.Measure(pass, constraints);
                TextLine line = node.FirstLine; // The token's text sits on the baseline of the text around it.
                float baseline = line.IsNone ? size.Height : line.Baseline;
                if (size == node.MeasuredSize && baseline.Equals(node.MeasuredBaseline))
                    continue;
                node.MeasuredSize = size;
                node.MeasuredBaseline = baseline;
                int paragraph = _owner._editor.Document.ParagraphOf(node.Occurrence.Index);
                _owner._editor.Layout.InvalidateParagraph(paragraph);
                _owner.InvalidateChunks(paragraph / ChunkSize, paragraph / ChunkSize);
            }
        }

        public override void Arrange(LayoutPass pass, Size viewport)
        {
            _layer.Measure(pass, new Constraints(0, viewport.Width, 0, viewport.Height));
            _layer.SetPosition(default);
            TextLayout layout = _owner._editor.Layout;
            if (_nodes.Count == 0 || layout.ParagraphCount == 0)
                return;

            // Only the paragraphs in view are asked for: a lazily shaped text shapes no others for its tokens.
            double scrollY = _owner._scrollY;
            int first = layout.ParagraphStart(layout.ParagraphAtY(scrollY));
            int last = layout.ParagraphAtY(scrollY + viewport.Height);
            int end = last + 1 < layout.ParagraphCount ? layout.ParagraphStart(last + 1) : int.MaxValue;
            Span<Rect> line = stackalloc Rect[1];
            foreach (InlineTokenNode node in _nodes)
            {
                int index = node.Occurrence.Index;
                if (index < first || index >= end || !layout.TryGetObjectRect(index, out Rect box, scrollY))
                {
                    node.IsCut = true;
                    node.SetPosition(new Point(0, index < first ? -node.Size.Height : viewport.Height));
                    continue;
                }

                node.SetPosition(new Point(box.X - _owner._scrollX, box.Y));
                node.IsCut = false;
                node.LineBox = layout.GetRangeRects(index, index + 1, line, scrollY) > 0 ? line[0].Offset(-box.X, -box.Y) : new Rect(0, 0, box.Width, box.Height);
                node.IsSelected = index >= _owner._paintedSelectionStart && index < _owner._paintedSelectionEnd;
            }
        }

        // ---- Selection ----

        public override void ShowSelection(int start, int end)
        {
            foreach (InlineTokenNode node in _nodes)
            {
                int index = node.Occurrence.Index;
                node.IsSelected = index >= start && index < end;
            }
        }

        public override void PaintHighlight(PaintContext context, Color color, int start, int end, int firstParagraph, int lastParagraph, double originY)
        {
            TextLayout layout = _owner._editor.Layout;
            int at = Math.Max(start, layout.ParagraphStart(firstParagraph));
            if (lastParagraph < layout.ParagraphCount)
                end = Math.Min(end, layout.ParagraphStart(lastParagraph));
            IReadOnlyList<InlineOccurrence> occurrences = _document.Occurrences;
            for (int i = _document.FirstOccurrence(at); at < end; i++)
            {
                int stop = i < occurrences.Count ? Math.Min(end, occurrences[i].Index) : end;
                if (stop > at)
                    layout.PaintHighlight(context, default, color, at, stop, layout.ParagraphOf(at), layout.ParagraphOf(stop) + 1, originY);
                at = stop + 1;
            }
        }

        // ---- Input ----

        public override int TokenAt(Point window, out bool acts)
        {
            acts = false;
            for (Node? node = _owner.Host?.HitTest(window); node is not null && node != _owner; node = node.Parent)
            {
                if (node is InlineTokenNode token && token.Editor == _owner)
                    return token.Occurrence.Index;
                acts |= (node.InteractionState?.Click is not null || WindowInput.IsFocusable(node)) && node.IsEffectivelyEnabled;
            }

            acts = false;
            return -1;
        }

        public override void Reveal(Node descendant)
        {
            for (Node? node = descendant; node is not null && node != _owner; node = node.Parent)
            {
                if (node is InlineTokenNode token && token.Editor == _owner)
                {
                    _owner.RevealToken(token);
                    return;
                }
            }
        }

        /// <summary>The document's characters, each token laid out as a box of its node's size.</summary>
        private sealed class Source(InlineTokens view) : TextSource
        {
            private readonly ParagraphBuffer _text = view._owner._editor.Owner.Buffer;
            private StyleSpan[] _styles = new StyleSpan[4];

            public override int ParagraphCount => _text.ParagraphCount;

            public override int ParagraphStart(int paragraph) => _text.ParagraphStart(paragraph);

            public override int ParagraphOf(int index) => _text.ParagraphOf(index);

            public override int SeparatorLength(int paragraph) => _text.SeparatorLength(paragraph);

            public override ReadOnlySpan<char> ParagraphText(int paragraph) => _text.ParagraphText(paragraph);

            protected internal override bool IsInlineObject(int index) => view._document.IsTokenAt(index);

            public override ReadOnlySpan<StyleSpan> ParagraphStyles(int paragraph)
            {
                IReadOnlyList<InlineOccurrence> occurrences = view._document.Occurrences;
                int start = _text.ParagraphStart(paragraph);
                int end = start + _text.ParagraphLength(paragraph);
                int count = 0;
                for (int i = view._document.FirstOccurrence(start); i < occurrences.Count && occurrences[i].Index is int index && index < end; i++)
                {
                    if (count == _styles.Length)
                        Array.Resize(ref _styles, count * 2);
                    InlineTokenNode? node = NodeOf(occurrences, i);
                    Size size = node?.MeasuredSize ?? default;
                    _styles[count++] = StyleSpan.InlineObject(index - start, view._owner._font, view._owner._size,
                        float.IsFinite(size.Width) ? size.Width : 0, float.IsFinite(size.Height) ? size.Height : 0, baseline: node?.MeasuredBaseline ?? 0);
                }

                return new ReadOnlySpan<StyleSpan>(_styles, 0, count);
            }

            /// <summary>
            /// Between an edit and the node update, unchanged nodes keep either their start or their end
            /// index. New occurrences take no room until the next measure invalidates their paragraphs.
            /// </summary>
            private InlineTokenNode? NodeOf(IReadOnlyList<InlineOccurrence> occurrences, int i)
            {
                List<InlineTokenNode> nodes = view._nodes;
                if (i < nodes.Count && nodes[i].Occurrence == occurrences[i])
                    return nodes[i];
                int fromEnd = i + nodes.Count - occurrences.Count;
                return (uint)fromEnd < (uint)nodes.Count && nodes[fromEnd].Occurrence == occurrences[i] ? nodes[fromEnd] : null;
            }
        }

        /// <summary>Holds the nodes the editor measures and places over the text.</summary>
        private sealed class LayerNode : Node
        {
            /// <inheritdoc/>
            protected internal override bool HitsContent(float x, float y) => false;

            /// <inheritdoc/>
            protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
                new(constraints.MaxWidth, constraints.MaxHeight);
        }
    }
}

/// <summary>
/// Hosts one occurrence and tints it when selected. Off-screen nodes stay in the tab order.
/// </summary>
internal sealed class InlineTokenNode : InlineHolderNode
{
    private bool _selected;
    private Rect _lineBox;

    public InlineTokenNode(TextEditorNode editor, InlineOccurrence occurrence, InlineTokenContext context, Scope scope, Node content)
        : base(content)
    {
        Editor = editor;
        Occurrence = occurrence;
        Context = context;
        ContentScope = scope;
        IsCut = true; // Until it is placed.

        // Over the token the pointer is on an object, not in text.
        NodeInput input = NodeInput.Of(this);
        input.HasCursor = true;
        input.Cursor = CursorShape.Arrow;
    }

    /// <summary>The text box showing the token.</summary>
    public TextEditorNode Editor { get; }

    /// <summary>The occurrence shown, whose index follows the text.</summary>
    public InlineOccurrence Occurrence { get; }

    public InlineTokenContext Context { get; }

    /// <summary>The scope the token's node was made in.</summary>
    public Scope ContentScope { get; }

    /// <summary>The size last used for layout, or NaN before the first measure.</summary>
    public Size MeasuredSize { get; set; } = new(float.NaN, float.NaN);

    public float MeasuredBaseline { get; set; }

    /// <summary>The selection highlight for the token in local coordinates, as tall as its line.</summary>
    public Rect LineBox
    {
        get => _lineBox;
        set
        {
            if (value == _lineBox)
                return;
            _lineBox = value;
            if (_selected)
                InvalidateOwnPaint();
        }
    }

    /// <summary>Whether the selection takes the token in, and shows.</summary>
    public bool IsSelected
    {
        get => _selected;
        set
        {
            if (value == _selected)
                return;
            _selected = value;
            InvalidateOwnPaint();
        }
    }

    /// <summary>
    /// Pressing a button inside a token leaves the selection, focus and keyboard with the editor.
    /// A nested text field needs its own input focus.
    /// </summary>
    public static bool KeepsFocus(Node pressed)
    {
        if (pressed is ITextInputTarget)
            return false;
        for (Node? node = pressed.Parent; node is not null; node = node.Parent)
        {
            if (node is InlineTokenNode token)
                return token.Editor.IsFocused;
        }

        return false;
    }

    /// <inheritdoc/>
    protected internal override bool HitsContent(float x, float y) => !IsCut;

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        base.PaintChildren(context);
        if (_selected && !IsCut)
        {
            Color background = Host!.PaintEnvironment.Theme.Get(ThemeColors.SelectionBackground);
            context.FillRect(_lineBox, SelectableText.ObjectTint(background));
        }
    }
}
