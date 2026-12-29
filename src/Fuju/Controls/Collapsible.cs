using System.Numerics;
using Fuju.Animation;
using Fuju.Theming;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// Content that slides out from behind what is above it when it expands and back when it collapses, moving what is
    /// below it along: the part an expander, a sidebar group or a form's advanced options shows and hides under a header
    /// of its own.
    /// </summary>
    /// <param name="isExpanded">Whether the content is shown; tracked.</param>
    /// <param name="content">Creates the content, the first time it is expanded; it is kept while collapsed.</param>
    /// <param name="expandMotion">How it expands; <see cref="ThemeMotion.Enter"/> if not given.</param>
    /// <param name="collapseMotion">How it collapses; <see cref="ThemeMotion.Exit"/> if not given.</param>
    /// <remarks>
    /// <para>
    /// The content keeps its full height and is clipped to the part that shows. Collapsed, it is out of the layout, takes
    /// no focus and is not exposed to assistive technologies, and it keeps its state. A change on the way turns back from
    /// where the content is. It is at its end at once while the system asks for reduced motion, and when it is expanded
    /// before it is shown.
    /// </para>
    /// <para>
    /// It draws nothing and takes no input itself. Accessibility: the header that toggles it says whether it is expanded,
    /// with <c>.Semantics(s =&gt; s.Expanded(...))</c>.
    /// </para>
    /// </remarks>
    public static CollapsibleNode Collapsible(Func<bool> isExpanded, Func<Node> content, MotionToken expandMotion = default, MotionToken collapseMotion = default)
    {
        ArgumentNullException.ThrowIfNull(isExpanded);
        ArgumentNullException.ThrowIfNull(content);
        return new CollapsibleNode(isExpanded, content, expandMotion, collapseMotion);
    }
}

/// <summary>Content that slides in and out by its height; see <see cref="UI.Collapsible"/>.</summary>
public sealed class CollapsibleNode : Layout, IAnimator
{
    private readonly Func<Node> _create;
    private readonly MotionToken _expandMotion;
    private readonly MotionToken _collapseMotion;
    private readonly Scope? _owner;
    private Track _slide; // x: 0 shown, -1 hidden above the top edge (as a fraction of the content's height).
    private AnimationClock? _clock;

    internal CollapsibleNode(Func<bool> isExpanded, Func<Node> create, MotionToken expandMotion, MotionToken collapseMotion)
    {
        _create = create;
        _expandMotion = expandMotion.IsDefined ? expandMotion : ThemeMotion.Enter;
        _collapseMotion = collapseMotion.IsDefined ? collapseMotion : ThemeMotion.Exit;
        _owner = Scope.Current;
        ClipsContent = true;
        IsVisible = false;
        _slide.Value = new Vector4(-1, 0, 0, 0);
        Binding<bool>.Start(this, isExpanded, static (n, v) => ((CollapsibleNode)n).OnExpanded(v));
    }

    /// <summary>Whether the content is expanded, or on its way there.</summary>
    public bool IsExpanded { get; private set; }

    /// <summary>How far the content is shown now, from -1 (hidden) to 0, for tests.</summary>
    internal float Slide => _slide.Value.X;

    private void OnExpanded(bool expanded)
    {
        if (expanded == IsExpanded)
            return;
        if (expanded && Children.Length == 0)
        {
            // A scope of its own: what the content reads while it is built is not tracked by the condition.
            var scope = new Scope(_owner ?? Host?.RootScope, this);
            AddChild(scope.Run(_create) ?? throw new InvalidOperationException("The collapsible content was null."));
        }

        IsExpanded = expanded;
        if (expanded)
            IsVisible = true;
        AnimationClock? clock = WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion ? host.Clock : null;
        Vector4 target = new(expanded ? 0 : -1, 0, 0, 0);
        if (clock is null)
        {
            _slide.Stop();
            _slide.Value = target;
            IsVisible = expanded;
            InvalidateLayout();
            return;
        }

        _slide.StartTween(_slide.Value, target, EffectiveTheme.Get(expanded ? _expandMotion : _collapseMotion));
        _clock = clock;
        clock.Add(this);
        InvalidateLayout();
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool running = _slide.Advance(now, reduceMotion);
        if (!running && !IsExpanded)
            IsVisible = false; // Out of the layout once it has slid away.
        InvalidateLayout();
        return running;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild child = children[0];
        Size size = child.Measure(new Constraints(constraints.MinWidth, constraints.MaxWidth, 0, float.PositiveInfinity));
        float open = Math.Clamp(1f + _slide.Value.X, 0f, 1f);
        child.Place(0, (open - 1f) * size.Height);
        return constraints.Constrain(new Size(size.Width, size.Height * open));
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        _slide.Stop();
        _slide.Value = new Vector4(IsExpanded ? 0 : -1, 0, 0, 0);
        IsVisible = IsExpanded;
        base.OnUnmount();
    }
}
