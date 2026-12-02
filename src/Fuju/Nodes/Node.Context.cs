namespace Fuju;

public abstract partial class Node
{
    /// <summary>The values this node provides to its subtree, newest first; see <see cref="ContextKey{T}"/>.</summary>
    internal Provision? Provisions => _extras?.Provisions;

    internal void AddProvision(Provision provision)
    {
        NodeExtras extras = Extras;
        provision.Next = extras.Provisions;
        extras.Provisions = provision;
    }
}
