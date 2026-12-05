namespace Fuju.Accessibility;

/// <summary>
/// Carries out assistive technologies' requests through the code paths pointer and keyboard input take: the behaviour
/// the application attached first, then the node's type, then its built-in behaviour, then the application's custom
/// actions, then the framework's own routing.
/// </summary>
internal static class SemanticActionRouter
{
    public static bool Perform(SemanticRecord record, in SemanticActionRequest request)
    {
        if (record.Node is not { } node)
            return record.Parent is { } owner && record.Kind == SemanticRecordKind.TextRun && Perform(owner, request);
        if (!node.IsMounted)
            return false;

        // Runs as a click on the node would (in its handler scope, with its window as the one handled); see Handlers.
        Handlers.Entered entered = Handlers.Enter(node);
        try
        {
            return Perform(node, record, request);
        }
        finally
        {
            Handlers.Exit(entered);
        }
    }

    private static bool Perform(Node node, SemanticRecord record, in SemanticActionRequest request)
    {
        // A disabled control does nothing, as with the pointer; focus and scrolling still work on what may take them.
        bool enabled = node.IsEffectivelyEnabled;
        if (enabled || request.Action is SemanticAction.ScrollIntoView or SemanticAction.ScrollToPoint)
        {
            if (enabled && node.SemanticsDataOrNull?.Behaviour is { } own && own.Perform(node, request))
                return true;
            if (node.PerformSemanticAction(request))
                return true;
            if (enabled && node.InteractionState is { } interaction)
            {
                if (interaction.Semantics is ISemanticBehaviour behaviour && behaviour.Perform(node, request))
                    return true;
                if (interaction.AttachedSemantics is { } attached)
                {
                    foreach (ISemanticBehaviour contribution in attached)
                    {
                        if (contribution.Perform(node, request))
                            return true;
                    }
                }
            }
        }

        switch (request.Action)
        {
            case SemanticAction.CustomAction:
                if (enabled && node.SemanticsDataOrNull?.CustomActions is { } actions && (uint)request.CustomAction < (uint)actions.Length)
                {
                    actions[request.CustomAction]();
                    return true;
                }

                return false;

            case SemanticAction.Click:
                // The click a released press would deliver: the node's own handler, only while it is enabled.
                if (enabled && node.InteractionState?.Click is { } click)
                {
                    click();
                    return true;
                }

                return false;

            case SemanticAction.Expand or SemanticAction.Collapse:
                // An element that expands when clicked (an expander's header, a combo box): click it if that changes the state.
                bool expanded = record.Properties.Expanded == SemanticProperties.True;
                if (enabled && record.Properties.Expanded != SemanticProperties.Unset && expanded != (request.Action == SemanticAction.Expand) &&
                    node.InteractionState?.Click is { } toggle)
                {
                    toggle();
                    return true;
                }

                return false;

            case SemanticAction.Focus:
                return node.Focus();

            case SemanticAction.Blur:
                if (node.IsFocused && node.Host is { } host)
                {
                    host.Input.ClearFocus();
                    return true;
                }

                return false;

            case SemanticAction.ScrollIntoView:
                Scroller.BringIntoView(node);
                return true;

            case SemanticAction.ScrollUp or SemanticAction.ScrollDown or SemanticAction.ScrollLeft or SemanticAction.ScrollRight:
                if (node is not Scroller scroller)
                    return false;
                Size viewport = scroller.ViewportSizeUntracked;
                float dx = request.Action == SemanticAction.ScrollLeft ? -viewport.Width : request.Action == SemanticAction.ScrollRight ? viewport.Width : 0;
                float dy = request.Action == SemanticAction.ScrollUp ? -viewport.Height : request.Action == SemanticAction.ScrollDown ? viewport.Height : 0;
                scroller.ScrollBy(dx * Scroller.PageFraction, dy * Scroller.PageFraction);
                return true;

            case SemanticAction.SetScrollOffset:
                if (node is not Scroller target)
                    return false;
                target.ScrollTo(request.Point);
                return true;

            default:
                return false;
        }
    }
}
