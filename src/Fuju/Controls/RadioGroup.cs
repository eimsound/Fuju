namespace Fuju;

/// <summary>
/// Choices that behave as one group of radio buttons wherever they are placed: one <c>Tab</c> stop, the arrows moving focus and
/// selection among them, disabled ones skipped. A design's radio buttons join one (<see cref="Add{T}"/>), in any
/// container:
/// </summary>
/// <example>
/// <code>
/// var size = new RadioGroup();
/// Row(
///     size.Add(Stack(Text("Small")).Selectable(() =&gt; Size == 0, () =&gt; Size = 0), () =&gt; Size == 0, () =&gt; Size = 0),
///     size.Add(Stack(Text("Large")).Selectable(() =&gt; Size == 1, () =&gt; Size = 1), () =&gt; Size == 1, () =&gt; Size = 1, isEnabled: () =&gt; !Locked))
/// </code>
/// </example>
/// <remarks>
/// <para>
/// As in WinUI's <c>RadioButtons</c>: <c>Tab</c> enters the group at the selected button, or at the first enabled
/// one when none is selected, and leaves it from any button; the arrows move to the previous or next enabled button
/// in the order they have in the tree, without wrapping, and select it as they go (with <c>Control</c> held they
/// only move focus). Down and the end-side arrow (right in left-to-right layout, left in right-to-left) go forward,
/// up and the start-side arrow back.
/// </para>
/// <para>
/// A button disabled through <c>isEnabled</c>, or with <c>.Enabled(...)</c> on it or around it, is greyed, cannot be
/// clicked or focused, and is skipped by <c>Tab</c> and the arrows.
/// </para>
/// <para>
/// Buttons may come and go (a <c>For</c> over the choices, a <c>Show</c>): one leaves the group with the part of the
/// interface that made it, and one that is hidden or not in a window is ignored.
/// </para>
/// <para>
/// It is a <see cref="FocusGroup"/> that <see cref="FocusGroup.SelectsOnMove"/>; use one of those for items that are not
/// radio buttons.
/// </para>
/// </remarks>
public sealed class RadioGroup
{
    private readonly FocusGroup _group;

    /// <summary>Creates an empty group.</summary>
    public RadioGroup()
        : this(null)
    {
    }

    private RadioGroup(Orientation? orientation) =>
        _group = new FocusGroup { Orientation = orientation, SelectsOnMove = true, HomeAndEnd = false };

    /// <summary>
    /// Creates a group laid out as one column, as WinUI's <c>RadioButtons</c> is: only up and down move between its choices,
    /// and left and right are left to the page.
    /// </summary>
    public static RadioGroup Vertical() => new(Orientation.Vertical);

    /// <summary>
    /// Adds a choice to the group: <paramref name="member"/>, which shows it and selects it when clicked, gets the group's
    /// keyboard behaviour (one <c>Tab</c> stop, the arrows moving focus and selection). A design's radio button is made this
    /// way; Fluent's is <c>group.RadioButton(label, isSelected, select)</c>.
    /// </summary>
    /// <param name="member">The node that shows the choice.</param>
    /// <param name="isSelected">Whether it is selected; tracked.</param>
    /// <param name="select">Selects it.</param>
    /// <param name="isEnabled">Whether it can be chosen; tracked. <see langword="null"/> for always.</param>
    /// <returns><paramref name="member"/>.</returns>
    public T Add<T>(T member, Func<bool> isSelected, Action select, Func<bool>? isEnabled = null)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(isSelected);
        ArgumentNullException.ThrowIfNull(select);
        if (isEnabled is not null)
            member.Enabled(isEnabled);
        return _group.Add(member, isSelected, select);
    }
}
