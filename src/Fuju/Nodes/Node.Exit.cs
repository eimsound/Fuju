namespace Fuju;

public partial class Node
{
    /// <summary>
    /// Reverses the node's exit animation from where it is, keeping the node where it is in its parent: it is no
    /// longer exiting (input and focus reach it again), the callback given to <see cref="TryBeginExit"/> is never
    /// called, and what the exit animated returns to the node's resolved values. For a node returned again while it
    /// exits, whose bindings are still alive.
    /// </summary>
    /// <returns>Whether the node was exiting.</returns>
    internal bool CancelExit()
    {
        if ((_flags & NodeFlags.Exiting) == 0 || _extras?.Style is not { } style || !style.CancelExit())
            return false;
        _flags &= ~NodeFlags.Exiting;
        return true;
    }

    /// <summary>
    /// Makes this node, not yet mounted, take over from <paramref name="exiting"/>, a node of the same <c>For</c> item
    /// or <c>Show</c> branch that is still playing its exit and is about to be removed: this node starts from the
    /// exiting node's current values for what its exit animates, so the exit appears reversed in place rather than
    /// cut short by a fresh enter.
    /// </summary>
    internal void ContinueFrom(Node exiting)
    {
        if (exiting.IsExiting && exiting._extras?.Style is { } from)
            StyleData.ContinueFrom(from);
    }

    /// <summary>
    /// Called by <c>Dynamic</c> when the run that returned this node ends: if the block itself created the node, its
    /// bindings were disposed with that run.
    /// </summary>
    internal void EndBlockRun()
    {
        if ((_flags & NodeFlags.CreatedInBlock) != 0)
            _flags |= NodeFlags.BlockRunEnded;
    }

    /// <summary>Whether the node was created by a <c>Dynamic</c> block's run that has ended, so its bindings are dead.</summary>
    internal bool OutlivedItsBlockRun => (_flags & NodeFlags.BlockRunEnded) != 0;
}
