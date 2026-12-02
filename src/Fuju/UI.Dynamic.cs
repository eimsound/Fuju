namespace Fuju;

/// <summary>The factory for <see cref="DynamicNode"/>.</summary>
public static partial class UI
{
    /// <summary>
    /// A block of ordinary code (<c>if</c>/<c>else</c>, <c>switch</c>) that returns the subtree to show, run again
    /// whenever state it read changes. Each run destroys the previous subtree and creates the new one, even when
    /// the block takes the same branch, so focus, scroll position, input and animations inside it are lost; use it
    /// for coarse state such as the current page and <see cref="Show"/> for fine-grained conditions. Returning the
    /// same instance as the previous run keeps it; see <see cref="DynamicNode"/>.
    /// </summary>
    /// <param name="content">The tracked block. Returns the subtree to show, or <see langword="null"/> for nothing.</param>
    /// <example>
    /// <code>
    /// Dynamic(() => Page switch
    /// {
    ///     Page.Home     => new HomeView(),
    ///     Page.Settings => new SettingsView(),
    ///     _             => new NotFoundView(),
    /// })
    /// </code>
    /// </example>
    public static DynamicNode Dynamic(Func<Node?> content) => new(content);
}
