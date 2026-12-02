using Fuju.Input;

namespace Fuju;

/// <summary>
/// What a selectable node is, for accessibility and tests: whether it is selected and how to select it. Attached by
/// <c>.Selectable(...)</c>, kept in the node's interaction data (<c>Interaction.Semantics</c>).
/// </summary>
/// <remarks>Accessibility: the SelectionItem pattern (<c>IsSelected</c>; the <c>Select</c> action is <see cref="Select"/>).</remarks>
public sealed partial class SelectableBehaviour
{
    private readonly Func<bool> _isSelected;
    private readonly Action _select;

    internal SelectableBehaviour(Func<bool> isSelected, Action select)
    {
        _isSelected = isSelected;
        _select = select;
    }

    /// <summary>Whether the node is selected. Reading it is tracked.</summary>
    public bool IsSelected => _isSelected();

    /// <summary>Selects the node, as a click does; selecting a selected node does nothing.</summary>
    public void Select()
    {
        if (!CheckableBehaviour.Untracked(_isSelected))
            _select();
    }
}

public static partial class Modifiers
{
    /// <summary>
    /// Makes the node an item that a click selects and never deselects, as a radio button or a tab: a primary press
    /// released over it, or <c>Space</c> released while it has focus, calls <paramref name="select"/> unless the node
    /// is selected already. The node becomes focusable. Ignored while the node or an ancestor is disabled.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="isSelected">Whether the node is selected now; controls built on the behaviour track it.</param>
    /// <param name="select">Selects it, usually by writing the state it was read from.</param>
    /// <param name="enterSelects">Whether <c>Enter</c> also selects it: not for a radio button (WinUI ignores it), yes for a tab.</param>
    public static T Selectable<T>(this T node, Func<bool> isSelected, Action select, bool enterSelects = false)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(isSelected);
        ArgumentNullException.ThrowIfNull(select);
        var behaviour = new SelectableBehaviour(isSelected, select);
        Interaction interaction = node.Interaction;
        interaction.Click = behaviour.Select;
        interaction.EnterClicks = enterSelects;
        interaction.Semantics = behaviour;
        return node;
    }
}
