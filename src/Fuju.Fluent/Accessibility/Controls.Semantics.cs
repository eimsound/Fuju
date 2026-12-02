using Fuju.Theming;
using Fuju.Styling;
using Fuju.Controls;
using Fuju.Accessibility;

namespace Fuju.Fluent;

public sealed partial class SeparatorNode
{
    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.Splitter;

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics) => semantics.Orientation(FlowOrientation);
}

public sealed partial class ProgressBarNode
{
    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ProgressIndicator;

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics)
    {
        // WinUI prefixes the name with the status; here it is the description (AccessKit's adapters do not expose a state
        // description), which the application's own .AccessibleDescription replaces.
        if (_value is not null)
            semantics.Range(_value(), _minimum, _maximum).ReadOnly();
        semantics.Description(_status switch
        {
            ProgressStatus.Paused => ControlStrings.Current.ProgressPaused,
            ProgressStatus.Error => ControlStrings.Current.ProgressError,
            _ => _value is null ? ControlStrings.Current.ProgressBusy : null, // Source: ProgressBar and ProgressRing Resources.resw, *IndeterminateStatus.
        });
    }
}

public sealed partial class ProgressRingNode
{
    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ProgressIndicator;

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics)
    {
        if (_value is not null)
            semantics.Range(_value(), _minimum, _maximum).ReadOnly();
        else
            semantics.Description(ControlStrings.Current.ProgressBusy); // Source: ProgressRing Resources.resw, ProgressRingIndeterminateStatus.
    }
}
