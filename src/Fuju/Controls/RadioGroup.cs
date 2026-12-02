using Fuju.Input;
using Fuju.Platform;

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
/// in the order the group created them, without wrapping, and select it as they go (with <c>Control</c> held they
/// only move focus). Down and the end-side arrow (right in left-to-right layout, left in right-to-left) go forward,
/// up and the start-side arrow back.
/// </para>
/// <para>
/// A button disabled through <c>isEnabled</c> is greyed, cannot be clicked or focused, and is skipped by <c>Tab</c>
/// and the arrows. Disabling a button with <c>.Enabled(...)</c> also greys it, but the group cannot see that
/// condition, so the <c>Tab</c> stop does not move off it; use <c>isEnabled</c>.
/// </para>
/// <para>
/// The group holds its buttons for its own lifetime: create it where its buttons are created (in a component's
/// <c>Build</c>, or a field of the component), not in a longer-lived object, so that buttons rebuilt by a
/// <c>Show</c> or <c>Dynamic</c> do not accumulate in a group that outlives them. Buttons that are not in a window
/// are ignored.
/// </para>
/// </remarks>
public sealed class RadioGroup
{
    private Member[] _members = [];
    private int _memberCount;
    private readonly Signal<bool> _focusInside = new(false);
    private readonly Signal<int> _count = new(0);
    private readonly bool _verticalOnly;

    /// <summary>Creates an empty group.</summary>
    public RadioGroup()
    {
    }

    private RadioGroup(bool verticalOnly) => _verticalOnly = verticalOnly;

    /// <summary>
    /// Creates a group laid out as one column, as WinUI's <c>RadioButtons</c> is: only up and down move between its choices,
    /// and left and right are left to the page.
    /// </summary>
    public static RadioGroup Vertical() => new(verticalOnly: true);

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
        Node row = member;
        var entry = new Member(row, isSelected, select, isEnabled, _memberCount);
        if (_memberCount == _members.Length)
            Array.Resize(ref _members, Math.Max(4, _memberCount * 2));
        _members[_memberCount++] = entry;
        _count.Value = _memberCount;
        if (isEnabled is not null)
            row.Enabled(isEnabled);
        row.TabStop(() => !_focusInside.Value && IsEntry(entry));
        row.OnFocusChanged(focused => _focusInside.Value = focused || IsFocusInside());
        NodeInput.AddBehaviorKeyDown(row, e => OnKey(entry, e));
        return member;
    }

    /// <summary>Whether <c>Tab</c> enters the group at this member: tracked through the members' conditions.</summary>
    private bool IsEntry(Member member)
    {
        _ = _count.Value; // a button added later can take the stop
        Member? selected = null, firstEnabled = null;
        for (int i = 0; i < _memberCount; i++)
        {
            Member m = _members[i];
            bool enabled = m.IsEnabled();
            if (enabled && firstEnabled is null)
                firstEnabled = m;
            if (enabled && selected is null && m.IsSelected())
                selected = m;
        }

        return member == (selected ?? firstEnabled);
    }

    private bool IsFocusInside()
    {
        for (int i = 0; i < _memberCount; i++)
        {
            Member m = _members[i];
            if (m.Row.IsMounted && m.Row.IsFocused)
                return true;
        }

        return false;
    }

    private void OnKey(Member member, KeyEventArgs e)
    {
        if (e.Target != member.Row || (e.Modifiers & (KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        bool rtl = member.Row.ResolvedDirection == LayoutDirection.RightToLeft;
        int step = e.Key.Named switch
        {
            NamedKey.ArrowDown => 1,
            NamedKey.ArrowUp => -1,
            NamedKey.ArrowRight when !_verticalOnly => rtl ? -1 : 1,
            NamedKey.ArrowLeft when !_verticalOnly => rtl ? 1 : -1,
            _ => 0,
        };
        int at = member.Index;
        if (step == 0)
            return;
        e.Handled = true;
        for (int i = at + step; i >= 0 && i < _memberCount; i += step)
        {
            Member next = _members[i];
            if (next.Row.IsMounted && next.Row.Focus())
            {
                if ((e.Modifiers & KeyModifiers.Control) == 0)
                    next.Select();
                return;
            }
        }
    }

    private sealed class Member(Node row, Func<bool> isSelected, Action select, Func<bool>? isEnabled, int index)
    {
        public Node Row { get; } = row;

        public int Index { get; } = index;

        public bool IsSelected() => isSelected();

        public bool IsEnabled() => isEnabled?.Invoke() ?? true;

        public void Select() => select();
    }
}
