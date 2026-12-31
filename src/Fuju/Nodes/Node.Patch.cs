using Fuju.Graphics;

namespace Fuju;

// Finding what a patched frame paints again (see ScenePaintTarget.Patch.cs).
public abstract partial class Node
{
    /// <summary>The node's paint record, for a paint target that puts it back after a patch it gave up.</summary>
    internal ref PaintRecord PaintRecordRef => ref _paint;

    /// <summary>The theme the node inherited when it was last entered (beside <see cref="PaintRecord.Entry"/>).</summary>
    internal Theming.Theme? EntryTheme { get; set; }

    /// <summary>The node's paint marks (<see cref="NeedsPaint"/>), as bits to save and put back.</summary>
    internal int PaintFlags
    {
        get => (int)(_flags & (NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty));
        set => _flags = (_flags & ~(NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty)) |
            ((NodeFlags)value & (NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty));
    }

    /// <summary>
    /// Follows the paint marks down from this node, which its parent's range (version <paramref name="parentVersion"/>,
    /// starting at operation <paramref name="parentStart"/> of the last scene) holds: the topmost marked nodes become the
    /// target's candidates, the nodes above them are passed through. False if the frame cannot be patched.
    /// </summary>
    /// <param name="context">The paint target collecting.</param>
    /// <param name="parentVersion">The version of the parent's range (for a root, of the last frame).</param>
    /// <param name="parentStart">Where the parent's range starts in the last scene.</param>
    /// <param name="changed">The last frame in which the entry of any ancestor changed.</param>
    internal bool CollectPatch(ScenePaintTarget context, ulong parentVersion, int parentStart, uint changed)
    {
        if ((_flags & (NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty)) == 0)
            return true;
        ref PaintRecord record = ref _paint;

        // Painted detached (for a drag image) since its parent last painted it: its record is no longer from this window's scene.
        if (record.Version >= ScenePaintTarget.DetachedVersions)
            return context.RefusePatch("painted detached since");

        // Not painted by the parent's last paint (a child it skips, or one never painted): its next paint, which a full frame
        // would run, skips it as well, since it is no different.
        if (record.Version == 0 || record.ParentVersion != parentVersion)
            return true;

        // Hidden since, which its parent would have to paint around; or entered under ancestors whose own entry changed
        // since, so that its entry may not be where it is now.
        if ((_flags & NodeFlags.Hidden) != 0)
            return context.RefusePatch("hidden since");
        if (record.EntryFrame == 0 || changed > record.EntryFrame)
            return context.RefusePatch("entered under an ancestor that changed since");

        int start = parentStart + record.Start;
        if ((_flags & NodeFlags.PaintDirty) != 0 || record.Dropped || !IsPaintSettled(record))
        {
            // Laid out again since it painted: its size, content or children's places changed, and so, almost always, the
            // shape of what it paints. The attempt would be paid for and given up.
            return (_flags & NodeFlags.LaidOut) != 0 ? context.RefusePatch("laid out since it painted") : context.AddPatchCandidate(this, start, record);
        }

        context.AddPassedThrough(this, start, changed);
        uint inner = Math.Max(changed, record.ChangedAt);
        for (int i = 0; i < _childCount; i++)
        {
            if (!_children![i].CollectPatch(context, record.Version, start, inner))
                return false;
        }

        return true;
    }

    /// <summary>Whether the node was laid out again, or its children moved, since it last painted.</summary>
    internal bool LaidOutSincePaint => (_flags & NodeFlags.LaidOut) != 0;

    /// <summary>Marks the node as holding a change, without marking its ancestors: for a patch that paints it again.</summary>
    internal void MarkSubtreeForPatch() => _flags |= NodeFlags.SubtreePaintDirty;

    /// <summary>Whether the node's style, if it has one, would find nothing changed if the node painted now.</summary>
    private bool IsPaintSettled(in PaintRecord record) =>
        _extras?.Style is not { } style ||
        style.IsSettled(record.Entry.DisabledDepth > 0 || (_flags & NodeFlags.Disabled) != 0);
}
