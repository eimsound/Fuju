using Fuju.Accessibility;

namespace Fuju.Fluent;

// These controls describe themselves and act for themselves (DescribeSemantics, PerformSemanticAction). Each is also its
// own SemanticBehaviour, which does nothing more, so that a behaviour attached to it later (a tooltip's, a flyout's)
// does not take the control's place.

public sealed partial class ComboBoxNode<T, TKey> : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class InfoBarNode : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class KeyedTabViewNode<T, TKey> : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class CalendarDatePickerNode : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class DatePickerNode : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public sealed partial class TimePickerNode : ISemanticBehaviour
{
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}
