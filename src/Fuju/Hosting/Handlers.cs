namespace Fuju;

/// <summary>
/// Runs an application's handler for a node the way every handler the framework invokes is run: in the scope the node's
/// behaviour was attached in (the build, <c>Show</c> branch or <c>For</c> item that wrote <c>.Clickable(...)</c>,
/// <c>.OnKeyDown(...)</c>, <c>.Shortcut(...)</c>), with tracking suspended, and with the node's window as the window
/// being handled.
/// </summary>
/// <remarks>
/// <para>
/// So a click, a key press, a shortcut, an accessibility action and a menu item behave alike: an <c>await</c> resumes in
/// that scope and stops when it is disposed, a <see cref="Resource{T}"/> or computation created in the handler belongs
/// to it, and <see cref="AppWindow.Current"/>, <c>Dialog.Show</c>, <c>Toast.Show</c> and <c>FilePicker</c> find the window.
/// A scope that has been disposed is not entered; the handler then runs with only the window set.
/// </para>
/// <para>
/// The scope is the one current when the node's interaction state was created, which is when the first behaviour or
/// state style was attached to it: in practice the build that created the node. A node without one (a handler kept with
/// its accessibility data) takes the nearest ancestor's, or the scope of the component that contains it.
/// </para>
/// </remarks>
internal static class Handlers
{
    /// <summary>Runs <paramref name="handler"/> for <paramref name="node"/>.</summary>
    /// <remarks>Not inlined: one copy of the entering and leaving serves every call site (about 1.3 KB in a small application).</remarks>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static void Invoke(Node node, Action handler)
    {
        Entered entered = Enter(node);
        try
        {
            handler();
        }
        finally
        {
            Exit(entered);
        }
    }

    /// <summary>Runs <paramref name="handler"/> for <paramref name="node"/> with an argument.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static void Invoke<T>(Node node, Action<T> handler, T argument)
    {
        Entered entered = Enter(node);
        try
        {
            handler(argument);
        }
        finally
        {
            Exit(entered);
        }
    }

    /// <summary>Enters the node's handler scope and window; undo with <see cref="Exit"/> in a <c>finally</c>.</summary>
    internal static Entered Enter(Node node)
    {
        WindowHost? outer = WindowHost.EnterHandling(node.Host);
        if (ScopeOf(node) is { } scope)
            return new Entered(outer, scope.Enter(), true);
        return new Entered(outer, default, false);
    }

    /// <summary>
    /// The scope a node's handlers run in: its own interaction state's, else (for a handler kept elsewhere, such as an
    /// accessibility action) the nearest ancestor's, or that of the component that contains it.
    /// </summary>
    private static Scope? ScopeOf(Node node)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n.InteractionState?.HandlerScope is { IsDisposed: false } scope)
                return scope;
            if (n is Component { ContentScope: { IsDisposed: false } content })
                return content;
        }

        return null;
    }

    internal static void Exit(in Entered entered)
    {
        if (entered.HasScope)
            Scope.Exit(entered.Activation);
        WindowHost.ExitHandling(entered.Outer);
    }

    internal readonly struct Entered(WindowHost? outer, Scope.Activation activation, bool hasScope)
    {
        public readonly WindowHost? Outer = outer;
        public readonly Scope.Activation Activation = activation;
        public readonly bool HasScope = hasScope;
    }
}
