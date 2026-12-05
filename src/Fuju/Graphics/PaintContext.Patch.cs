using Fuju.Styling;

namespace Fuju.Graphics;

// Patched frames: a frame whose changes are confined to a few nodes is made by painting those nodes again and writing what
// they paint over their ranges in the last scene, in place, instead of building a new scene from every range.
//
// A full frame costs in proportion to the scene: every clean range is copied (replayed), and the copy is ordered, sorted,
// batched and hashed again. A patched frame costs in proportion to what changed:
//
// 1. Collect. The nodes marked as needing paint are found by following the marks down from the roots (Node.CollectPatch):
//    the topmost marked nodes are the candidates; the nodes above them, whose own paint did not change, are passed through
//    without painting.
// 2. Paint. Each candidate is painted again, into a scratch scene, from what it was entered with when its parent last painted
//    it (NoteEntry): the transform, its position, the clip around it, what it inherits and the open layers. Its children
//    replay from the last scene, as in a full frame; the records it writes are the ones a full frame would write.
// 3. Compare. Each new range must have the shape of the old one (Scene.Patch): the same operations, primitives of the same
//    kinds at the same draw orders and in the same layer, the same textures, the same clip structure, and a summary (what the
//    range places in its parent's draw-order space) equal to the old one. Then everything outside the range, and its place in
//    the sorted arrays and batches, is what a full frame would make of it.
// 4. Write. Every primitive of the range is written over its old self, in the record and in the sorted copy the renderer
//    reads; clips and summaries inside the range likewise. What changed is reported as damage (DamageTracker.ComputePatched).
//
// If anything does not hold (a candidate's entry may be out of date, a range's shape changed, the candidates hold a large part
// of the scene), nothing in the last scene is touched: every record the attempt wrote is put back, the nodes' marks are
// restored, and the frame is painted in full.
//
// The entry of a node is good for as long as nothing it was entered with changed: a node keeps the frame it was last entered
// in and the frame in which its entry last differed from the time before (ChangedAt). Its entry is stale if any ancestor's
// entry changed after it was taken (an ancestor that moved or was clipped differently since replays its range there, with the
// node inside it, but the node was not entered again). An ancestor that painted again entered its children again, so their
// entries are its.
public sealed partial class PaintContext
{
    /// <summary>A candidate's share of the scene's operations above which a full frame is painted instead (one in this many).</summary>
    private const int PatchShare = 3;

    /// <summary>How many times a candidate whose summary changed is given up for its parent, whose summary may not.</summary>
    private const int MaxEscalations = 4;

    /// <summary>
    /// The share of the scene's operations, one in this many, above which a candidate is not given up for its parent: painting a
    /// large container again to find its summary changed too would cost more than the full frame it then falls back to.
    /// </summary>
    private const int EscalationShare = 8;

    /// <summary>A node the patch paints again: its range in the scene, and the range it painted in the scratch scene.</summary>
    private struct Candidate
    {
        public Node Node;
        public int Start;
        public int From;
        public int Count;
        public uint EntryClip;
        public int Undo;

        // Painted, found still out of sight with what it places moved, and put back: left marked for a full frame.
        public bool Deferred;
    }

    /// <summary>A record and the paint marks of a node as they were before the patch entered it, to put back if it fails.</summary>
    private struct UndoEntry
    {
        public Node Node;
        public PaintRecord Record;
        public Theming.Theme? Theme;
        public int Flags;
    }

    // The frame number entries are noted with (zero: never), one per frame painted or patched.
    private uint _stamp = 1;

    // A number for the state nodes are entered with (transform, clip, layers, the frame of the range being painted), fresh
    // whenever any of it changes and given back by Node.PaintTree, which leaves the state exactly as it found it: siblings
    // entered one after another see the same number. With the environment's version, it says when the fingerprint of all
    // but a node's position, computed for the first of them, holds for the next (NoteEntry).
    private ulong _epoch;
    private ulong _epochs;
    private ulong _keyEpoch = ulong.MaxValue;
    private int _keyEnvironment;
    private ulong _contextKey;

    /// <summary>The number of the state nodes are entered with now; see <see cref="RestoreEpoch"/>.</summary>
    internal ulong Epoch => _epoch;

    /// <summary>Gives back the number of a state that <see cref="Node.PaintTree"/> has just restored exactly.</summary>
    internal void RestoreEpoch(ulong epoch)
    {
        if (SceneRendering.IsSupported && _sink is null)
            _epoch = epoch;
    }

    private void StateChanged() => _epoch = ++_epochs;

    private Candidate[] _candidates = new Candidate[8];
    private int _candidateCount;
    private int _candidateOps;
    private Node[] _through = new Node[16];
    private int[] _throughFlags = new int[16];
    private int[] _throughStart = new int[16];
    private uint[] _throughChanged = new uint[16];
    private int _throughCount;
    private UndoEntry[] _undo = new UndoEntry[16];
    private int _undoCount;
    private bool _patching;

    /// <summary>
    /// What nodes inherit while they paint (the window's <see cref="PaintEnvironment"/>), which entries note and a patch puts
    /// back; none for a context that paints on its own (a drag image), which then notes no entries.
    /// </summary>
    internal PaintEnvironment? Environment { get; set; }

    /// <summary>
    /// The theme in effect at the node being painted: the window's theme with every <c>.Theme(...)</c> above the node
    /// applied. A context that paints on its own (a drag image) has the application's light theme.
    /// </summary>
    public Theming.Theme Theme => Environment?.Theme ?? Theming.AppTheme.Light;

    /// <summary>
    /// The colour text and icons take at the node being painted when they set none: the foreground a node above set, else
    /// <see cref="Theming.ThemeColors.Foreground"/>.
    /// </summary>
    public Color Foreground => Environment is { HasForeground: true } environment ? environment.Foreground : Theme.Get(Theming.ThemeColors.Foreground);

    /// <summary>Whether the node being painted is disabled, itself or through an ancestor.</summary>
    public bool IsDisabled => Environment is { DisabledDepth: > 0 };

    /// <summary>
    /// Whether translucent surfaces in the window being painted fall back to solid fills: follows
    /// <see cref="Theming.AppTheme.ReducesTransparency"/> and the system's setting.
    /// </summary>
    public bool ReducesTransparency => Environment?.ReducesTransparency ?? _reducesTransparency;

    internal void SetReducesTransparency(bool value) => _reducesTransparency = value;

    /// <summary>The number of nodes the last patched frame painted again in place.</summary>
    internal int PatchedNodes { get; private set; }

    /// <summary>Why the last frame that could have been patched was not, for tests and diagnostics; null if it was.</summary>
    internal string? PatchRefusal { get; private set; }

    /// <summary>Gives up a patch, saying why; false, for the caller to return.</summary>
    internal bool RefusePatch(string reason)
    {
        PatchRefusal = reason;
        return false;
    }

    /// <summary>
    /// Notes what a node is entered with, before its position is applied: what a patched frame paints it again from. Called by
    /// <see cref="Node.PaintTree"/> before anything else touches the record.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal void NoteEntry(Node node, ref PaintRecord record, Point position)
    {
        if (!SceneRendering.IsSupported || _sink is not null)
            return;

        // Most nodes are entered as they were the time before, one after another under one parent: the fingerprint of all
        // but the position, computed for the first, holds, and theirs, beside what replaying reads, says nothing changed.
        // Only the frame is written.
        PaintEnvironment? environment = Environment;
        if (environment is not null && !_patching && _epoch == _keyEpoch && environment.Version == _keyEnvironment &&
            record.EntryFrame != 0 && record.EntryKey == unchecked(_contextKey + (PaintEntry.Pair(position.X, position.Y) * PaintEntry.PositionFactor)))
        {
            record.EntryFrame = _stamp;
            return;
        }

        NoteChangedEntry(node, ref record, position);
    }

    /// <summary>What <see cref="NoteEntry"/> does when the entry may have changed, or while a patch is painted.</summary>
    private void NoteChangedEntry(Node node, ref PaintRecord record, Point position)
    {
        PaintEnvironment? environment = Environment;
        if (environment is null)
            return;
        if (_patching)
        {
            if (_undoCount == _undo.Length)
                Array.Resize(ref _undo, _undo.Length * 2);
            _undo[_undoCount++] = new UndoEntry { Node = node, Record = record, Theme = node.EntryTheme, Flags = node.PaintFlags };
        }

        if (_epoch != _keyEpoch || environment.Version != _keyEnvironment)
        {
            _contextKey = CurrentEntry(environment).ContextKey(environment.Theme.Id);
            _keyEpoch = _epoch;
            _keyEnvironment = environment.Version;
        }

        ulong key = unchecked(_contextKey + (PaintEntry.Pair(position.X, position.Y) * PaintEntry.PositionFactor));
        if (record.EntryFrame == 0 || record.EntryKey != key)
        {
            record.Entry = CurrentEntry(environment);
            node.EntryTheme = environment.Theme;
            record.EntryKey = key;
            record.ChangedAt = _stamp;
        }

        record.EntryFrame = _stamp;
    }

    /// <summary>What a node is entered with now, but its position.</summary>
    private PaintEntry CurrentEntry(PaintEnvironment environment)
    {
        ref readonly Frame parent = ref _frames[_frameDepth - 1];
        var entry = new PaintEntry
        {
            X = _x,
            Y = _y,
            K = _k,
            Ix = _ix,
            Fx = _fx,
            Iy = _iy,
            Fy = _fy,
            Clip = _clip.Bounds,
            ParentIx = parent.NewIx,
            ParentIy = parent.NewIy,
            Foreground = environment.Foreground,
        };
        entry.SetFlags(_subpixel, environment.HasForeground, environment.ReducesTransparency, _layerDepth + _transformDepth, environment.DisabledDepth);
        return entry;
    }

    /// <summary>
    /// Adds a node to paint again in place, with its range at <paramref name="start"/> in the last scene; false if it cannot be.
    /// </summary>
    internal bool AddPatchCandidate(Node node, int start, in PaintRecord record)
    {
        if (record.Entry.LayerDepth != 0)
            return RefusePatch("inside a layer"); // What it paints is composited or faded with what is around it, or transformed.
        if (_candidateCount == _candidates.Length)
            Array.Resize(ref _candidates, _candidates.Length * 2);
        _candidates[_candidateCount++] = new Candidate { Node = node, Start = start };
        _candidateOps += record.Count;
        return true;
    }

    /// <summary>
    /// Adds a node whose own paint did not change and above a candidate: its marks are cleared as a full frame would. Its range
    /// starts at <paramref name="start"/>; its ancestors' entries last changed in <paramref name="changed"/>.
    /// </summary>
    internal void AddPassedThrough(Node node, int start, uint changed)
    {
        if (_throughCount == _through.Length)
        {
            Array.Resize(ref _through, _through.Length * 2);
            Array.Resize(ref _throughFlags, _through.Length);
            Array.Resize(ref _throughStart, _through.Length);
            Array.Resize(ref _throughChanged, _through.Length);
        }

        _throughStart[_throughCount] = start;
        _throughChanged[_throughCount] = changed;
        _through[_throughCount++] = node;
    }

    /// <summary>
    /// Makes the next frame by patching <paramref name="scene"/>, the last one painted, in place (see above), with what changed
    /// reported to <paramref name="damage"/>. False if it cannot: then nothing was changed, and the caller paints a full frame.
    /// </summary>
    /// <param name="root">The window's root.</param>
    /// <param name="layers">The window's overlays, if any.</param>
    /// <param name="scene">The last scene this context painted, finished.</param>
    /// <param name="scratch">A scene to paint the candidates into.</param>
    /// <param name="scale">The scale, which must be the last frame's.</param>
    /// <param name="damage">Where the rectangles that changed go.</param>
    internal bool TryPatch(Node root, WindowLayers? layers, Scene scene, Scene scratch, float scale, PatchDamage damage)
    {
        if (!SceneRendering.IsSupported || _sink is not null)
            return false;
        if (Environment is null || !ReferenceEquals(scene, _lastScene) || scale != _lastScale || Surface != _lastSurface ||
            Environment.ReducesTransparency != _lastReducesTransparency || _lastFrameVersion == 0)
            return RefusePatch("not the last scene, scale or surface");
        if (scene.HasTransforms)
            return RefusePatch("a shown transform"); // Its clip entries lie outside the ranges a patch writes.

        PatchRefusal = null;
        _candidateCount = _throughCount = _candidateOps = 0;
        bool collected = root.CollectPatch(this, _lastFrameVersion, 0, 0);
        if (collected && layers is not null)
        {
            foreach (Node overlay in layers.RootsSpan)
            {
                if (!overlay.CollectPatch(this, _lastFrameVersion, 0, 0))
                {
                    collected = false;
                    break;
                }
            }
        }

        if (!collected || (long)_candidateOps * PatchShare > scene.OpCount)
        {
            if (collected)
                RefusePatch("too large a share of the scene");
            ForgetCandidates();
            return false;
        }

        Scale = scale;
        _stamp++;
        damage.Clear();
        PaintedNodes = ReplayedNodes = ReplayedOps = DroppedNodes = PatchedNodes = 0;
        for (int i = 0; i < _throughCount; i++)
        {
            _throughFlags[i] = _through[i].PaintFlags;
            _through[i].PaintFlags = 0;
        }

        scratch.Clear();
        _scene = scratch;
        _previous = scene;
        _surfaceChanged = false;
        _undoCount = 0;
        _patching = true;
        // The scene patched is the one drawn after this frame and the one the next frame replays from: the last two scenes,
        // whose sprites keep their slots in the atlases.
        _atlas!.BeginFrame(scene, scene);
        _images?.BeginFrame(scene, scene);
        bool patched = false;
        try
        {
            for (int escalations = 0; ; escalations++)
            {
                int failed = -1;
                _patchTransform = false;
                patched = PaintCandidates(scratch) && (!_patchTransform || RefusePatch("a shown transform")) && Patch(scene, scratch, damage, out failed);
                if (patched || failed < 0 || escalations == MaxEscalations || !ReferenceEquals(PatchRefusal, Scene.AnotherSummary) ||
                    !Escalate(failed, scene))
                {
                    break;
                }

                // Again, with the parent painted in the candidate's place.
                UndoFrom(0);
                scratch.Clear();
                PaintedNodes = ReplayedNodes = ReplayedOps = DroppedNodes = 0;
            }
        }
        finally
        {
            _patching = false;
            _scene = null!;
            _previous = null;
            if (!patched)
                Undo();
            else
                Deferred();
            ForgetCandidates();
        }

        return patched;
    }

    /// <summary>Paints every candidate into the scratch scene, from its entry; false if one's range came out otherwise than its old one.</summary>
    private bool PaintCandidates(Scene scratch)
    {
        for (int c = 0; c < _candidateCount; c++)
        {
            ref Candidate candidate = ref _candidates[c];
            Node node = candidate.Node;
            ref PaintRecord record = ref node.PaintRecordRef;

            ref readonly PaintEntry e = ref record.Entry;
            _x = e.X;
            _y = e.Y;
            _k = e.K;
            _ix = e.Ix;
            _fx = e.Fx;
            _iy = e.Iy;
            _fy = e.Fy;
            _subpixel = e.Subpixel;
            _clipDepth = 0;
            _layerDepth = 0;
            _transform = DrawTransform.Identity; // Entries under a shown transform are refused (AddPatchCandidate).
            _transformDepth = 0;
            _incomplete = 0;
            if (e.Clip == Unbounded)
            {
                _clip = new ClipState { Bounds = Unbounded, Index = 0 };
            }
            else
            {
                // Pushed as a clip of its own, outside the range: the scratch scene's clips stay one per clip record.
                var clip = new ClipRect { Bounds = e.Clip };
                _clip = new ClipState { Bounds = e.Clip, Index = scratch.PushClip(clip, clip) };
            }

            Environment!.Restore(new PaintEnvironment.Saved(node.EntryTheme!, e.Foreground, e.HasForeground, e.DisabledDepth, e.ReducesTransparency));

            // The parent's frame, as it was when it painted the node: where its range is in the last scene, and its origin.
            int from = scratch.OpCount;
            _frames[0] = new Frame
            {
                OldStart = candidate.Start - record.Start,
                OldVersion = record.ParentVersion,
                OldIx = e.ParentIx,
                OldIy = e.ParentIy,
                NewStart = from - record.Start,
                NewVersion = record.ParentVersion,
                NewIx = e.ParentIx,
                NewIy = e.ParentIy,
            };
            _frameDepth = 1;
            StateChanged();

            candidate.From = from;
            candidate.EntryClip = _clip.Index;
            candidate.Undo = _undoCount;
            node.PaintTree(this);
            candidate.Count = scratch.OpCount - from;
            candidate.Deferred = false;
            if (_undoCount <= candidate.Undo || !ReferenceEquals(_undo[candidate.Undo].Node, node))
                return RefusePatch("a range of another length or place");
            PaintRecord before = _undo[candidate.Undo].Record;
            if (before.Dropped && record.Dropped && candidate.Count == 0 && before.DroppedBox != record.DroppedBox)
            {
                // Out of sight before and still (an animation scrolled away), but what it places moved: the bounds of the ranges
                // around it, which only a full frame reads, would change. Nothing of it is seen either way. It is put back as it
                // was and stays marked, for the next full frame to paint with the ranges around it.
                UndoFrom(candidate.Undo);
                candidate.Deferred = true;
                continue;
            }

            if (!SameRange(before, record, candidate.Count))
                return RefusePatch("a range of another length or place");
        }

        scratch.ResolveForPatch();
        return true;
    }

    /// <summary>
    /// Whether a node's new record places its range as the old one did: where it was, as long, dropped or not, and with the
    /// same flags that the records around it sum up.
    /// </summary>
    private static bool SameRange(in PaintRecord before, in PaintRecord after, int count)
    {
        if (before.Dropped != after.Dropped || before.Start != after.Start || before.Position != after.Position ||
            before.Incomplete != after.Incomplete || before.HasClips != after.HasClips)
        {
            return false;
        }

        if (before.Dropped)
            return count == 0 && before.DroppedBox == after.DroppedBox;
        return before.Count == after.Count && count == after.Count && before.RelIx == after.RelIx && before.RelIy == after.RelIy &&
            before.Fx == after.Fx && before.Fy == after.Fy && before.Clip == after.Clip;
    }

    /// <summary>
    /// Checks every candidate's new range against its old one, then, if all fit, writes them over the old ones. If one does not,
    /// <paramref name="failed"/> says which.
    /// </summary>
    private bool Patch(Scene scene, Scene scratch, PatchDamage damage, out int failed)
    {
        failed = -1;
        for (int c = 0; c < _candidateCount; c++)
        {
            ref readonly Candidate candidate = ref _candidates[c];
            if (!scene.Patch(candidate.Start, scratch, candidate.From, candidate.Count, candidate.EntryClip, null))
            {
                failed = c;
                return RefusePatch(scene.PatchRefusal ?? "a range of another shape");
            }
        }

        for (int c = 0; c < _candidateCount; c++)
        {
            ref readonly Candidate candidate = ref _candidates[c];
            scene.Patch(candidate.Start, scratch, candidate.From, candidate.Count, candidate.EntryClip, damage);
        }

        return true;
    }

    /// <summary>
    /// Puts a candidate whose range kept its shape but whose summary changed (it moved inside its parent, or grew or shrank
    /// there) back for its parent, which it was passed through: what the parent places around it may cover the change (a
    /// background under a moving indicator), so that the parent's summary, which is all its own parent saw, is the same.
    /// Candidates inside the parent go with it. False if the parent cannot be painted again in place.
    /// </summary>
    private bool Escalate(int index, Scene scene)
    {
        Node? parent = _candidates[index].Node.Parent;
        int t = Array.IndexOf(_through, parent, 0, _throughCount);
        if (parent is null || t < 0 || parent.LaidOutSincePaint)
            return false;
        ref readonly PaintRecord record = ref parent.PaintRecordRef;
        if (record.Dropped || record.Entry.LayerDepth != 0 || record.EntryFrame == 0 || _throughChanged[t] > record.EntryFrame)
            return false;

        _candidates[index] = new Candidate { Node = parent, Start = _throughStart[t] };
        int kept = 0;
        long ops = 0;
        for (int c = 0; c < _candidateCount; c++)
        {
            Node node = _candidates[c].Node;
            if (c != index && parent.IsAncestorOrSelf(node))
                continue;
            ops += node.PaintRecordRef.Count;
            _candidates[kept++] = _candidates[c];
        }

        Array.Clear(_candidates, kept, _candidateCount - kept);
        _candidateCount = kept;
        _candidateOps = (int)Math.Min(int.MaxValue, ops);
        if (ops * EscalationShare > scene.OpCount)
            return RefusePatch("too large a share of the scene");

        // Its own paint did not change: marked as holding a change, it paints, its changed children paint, the rest replays.
        // The nodes passed through inside it hold changes too, which their painting must reach: their marks come back.
        parent.MarkSubtreeForPatch();
        for (int i = 0; i < _throughCount; i++)
        {
            if (_through[i] != parent && parent.IsAncestorOrSelf(_through[i]))
                _through[i].PaintFlags |= _throughFlags[i];
        }

        return true;
    }

    /// <summary>Puts back every record the attempt wrote and the paint marks it cleared.</summary>
    private void Undo()
    {
        UndoFrom(0);
        for (int i = 0; i < _throughCount; i++)
            _through[i].PaintFlags |= _throughFlags[i];
    }

    /// <summary>Puts back the records written since the undo log held <paramref name="count"/> entries, and forgets them.</summary>
    private void UndoFrom(int count)
    {
        for (int i = _undoCount - 1; i >= count; i--)
        {
            ref UndoEntry entry = ref _undo[i];
            entry.Node.PaintRecordRef = entry.Record;
            entry.Node.EntryTheme = entry.Theme;
            entry.Node.PaintFlags |= entry.Flags;
            entry = default;
        }

        _undoCount = count;
    }

    /// <summary>
    /// Marks again the candidates the patch left for a full frame, and their ancestors (whose marks it cleared), and counts the
    /// nodes it wrote.
    /// </summary>
    private void Deferred()
    {
        int patched = 0;
        for (int c = 0; c < _candidateCount; c++)
        {
            ref readonly Candidate candidate = ref _candidates[c];
            if (candidate.Deferred)
                candidate.Node.MarkPaintDirty();
            else
                patched++;
        }

        PatchedNodes = patched;
    }

    /// <summary>Lets go of the nodes the last attempt held.</summary>
    private void ForgetCandidates()
    {
        Array.Clear(_candidates, 0, _candidateCount);
        Array.Clear(_through, 0, _throughCount);
        Array.Clear(_undo, 0, _undoCount);
        _undoCount = 0;
    }
}
