using Fuju.Theming;
using Fuju.Styling;
using Fuju.Controls;
using Fuju.Accessibility;

namespace Fuju.Fluent;

public sealed partial class ContentDialog : ISemanticBehaviour
{
    // A modal dialog named by its title. Its focus scope keeps the keyboard inside, as the modal flag tells assistive
    // technologies; the content behind it is not hidden from them.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        semantics.Role(SemanticRole.Dialog).Modal();
        if (Title is { } title)
            semantics.Name(title);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class ComboBoxNode<T, TKey>
{
    // A combo box: its value is the selected item's text, expanded while its list is open, and then controlling that
    // list; its options are list box options with SelectionItem (their rows are selectable).
    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ComboBox;

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics)
    {
        bool open = IsDropDownOpen;
        semantics.Value(SelectedText).Placeholder(PlaceholderText).Expanded(open).HasPopup(PopupKind.ListBox)
            .Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open && Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root);
    }

    /// <inheritdoc/>
    protected override bool PerformSemanticAction(in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.Expand:
                Open();
                return true;
            case SemanticAction.Collapse:
                Close();
                return true;
            default:
                return false;
        }
    }
}

public sealed partial class InfoBarNode
{
    // A status message: its title and message are its name and description; an error is an alert.
    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => Severity == InfoBarSeverity.Error ? SemanticRole.Alert : SemanticRole.Status;

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics)
    {
        semantics.Name(Title ?? Message);
        if (Title is not null)
            semantics.Description(Message);
    }
}

internal sealed partial class ToastStack
{
    internal sealed partial class Item : ISemanticBehaviour
    {
        // A toast: a status announced politely for information, assertively for the other severities (Fluent 2's Toast guidance).
        void ISemanticBehaviour.Describe(SemanticsBuilder semantics) =>
            semantics.Role(SemanticRole.Status).Name(Message).LiveRegion(IsAssertive ? Accessibility.LiveRegion.Assertive : Accessibility.LiveRegion.Polite, atomic: true);

        bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
    }
}

public sealed partial class KeyedTabViewNode<T, TKey>
{
    // The strip of keyed tabs: a tab list whose headers are tabs (selectable, as the fixed tabs are).
    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.TabList;
}
