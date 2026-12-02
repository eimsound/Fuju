using Fuju.Accessibility;

namespace Fuju;

// The built-in behaviours' semantics: what each tells assistive technologies, and how their requests take the same
// path as the pointer and the keyboard. Each describer reads the behaviour's state through its tracked function, so
// a change of the state describes the node again.

public sealed partial class CheckableBehaviour : ISemanticBehaviour
{
    // A check box by default; the toggle button and the toggle switch set their own roles. Clicking toggles, as a
    // click on the node does (the click handler is Toggle).
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        if (semantics.CurrentRole is SemanticRole.None or SemanticRole.Button && semantics.Node.SemanticsDataOrNull?.Role is null or SemanticRole.None)
            semantics.Role(SemanticRole.CheckBox);
        semantics.Toggled(State).Actions(SemanticActions.Click);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false; // Click goes to the node's click handler, Toggle.
}

public sealed partial class SelectableBehaviour : ISemanticBehaviour
{
    // A radio button by default (tabs set their role): AccessKit and the platforms expose a radio button's state as
    // checked or not, and an item's (a tab's) as selected.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        SemanticRole role = semantics.Node.SemanticsDataOrNull?.Role ?? SemanticRole.None;
        if (role == SemanticRole.None)
            role = SemanticRole.RadioButton;
        semantics.Role(role);
        bool selected = IsSelected;
        if (role is SemanticRole.RadioButton or SemanticRole.MenuItemRadio)
            semantics.Toggled(selected);
        else
            semantics.Selected(selected);
        semantics.Actions(SemanticActions.Click);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false; // Click goes to Select.
}

public sealed partial class RangeBehaviour : ISemanticBehaviour
{
    // A slider: its value, range and steps; read-only while disabled. SetValue clamps without snapping, Increment and
    // Decrement step as the arrow keys do.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        if (semantics.CurrentRole == SemanticRole.None)
            semantics.Role(SemanticRole.Slider);
        semantics.Range(Value, Minimum, Maximum, SmallChange, LargeChange).Orientation(Orientation);
        if (semantics.Node.IsEffectivelyEnabled)
            semantics.Actions(SemanticActions.SetValue | SemanticActions.Increment | SemanticActions.Decrement);
        else
            semantics.ReadOnly();
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.Increment:
                Step(forward: true);
                return true;
            case SemanticAction.Decrement:
                Step(forward: false);
                return true;
            case SemanticAction.SetValue when double.IsFinite(request.Number):
                SetValue(request.Number);
                return true;
            default:
                return false;
        }
    }
}

public sealed partial class RepeatBehaviour : ISemanticBehaviour
{
    // A button whose click, from an assistive technology, happens once: Invoke, not the repeating press.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        if (semantics.CurrentRole == SemanticRole.None)
            semantics.Role(SemanticRole.Button);
        semantics.Actions(SemanticActions.Click);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        if (request.Action != SemanticAction.Click)
            return false;
        Invoke();
        return true;
    }
}
