using System.Numerics;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>A node's visual properties with every value and token resolved: what it paints.</summary>
internal struct ResolvedStyle
{
    public Color Background;
    public Stroke Border;
    public Insets BorderWidths; // Direction-relative; resolved when painting.

    // As set: physical, or start/end as they resolve left to right (RelativeRadii); read through RadiiFor.
    public CornerRadii RadiiAsSet;
    public bool RelativeRadii;
    public Color Foreground;
    public bool HasForeground;
    public float Opacity;
    public Point Translation;
    public float ScaleX;
    public float ScaleY;
    public float Rotation; // Degrees, clockwise.
    public AffineTransform Matrix;
    public Point Origin; // A fraction of the box.
    public ResolvedRing Ring;
    public bool HasRing;
    public Elevation Shadow;
    public bool InsideBorder;
    public BorderStyle? BorderStyle; // Null for a whole border.

    public static ResolvedStyle Initial => new() { Opacity = 1, ScaleX = 1, ScaleY = 1, Matrix = AffineTransform.Identity, Origin = new Point(0.5f, 0.5f) };

    public readonly bool HasTransform =>
        Translation.X != 0 || Translation.Y != 0 || ScaleX != 1 || ScaleY != 1 || Rotation != 0 || !Matrix.IsIdentity;

    /// <summary>
    /// Whether the transform is a translation with one scale that is not negative: drawn by moving and scaling what is
    /// painted, exactly as before turns existed.
    /// </summary>
    public readonly bool IsScaleTranslate => Rotation == 0 && Matrix.IsIdentity && ScaleX == ScaleY && ScaleX >= 0;

    /// <summary>
    /// The map from the node's coordinates to those it is placed in (before its position): about the origin
    /// <c>o</c> in a box of <paramref name="size"/>, <c>q ↦ o + t + R·S·(M·(q − o))</c> for the translation, turn, scale
    /// and matrix, as CSS orders its individual transforms before <c>transform</c>.
    /// </summary>
    /// <param name="size">The node's size.</param>
    /// <param name="keepZeroScale">
    /// Whether a scale of zero stays zero (what is shown and hit: nothing); otherwise it is a millionth, so that the map can
    /// be undone and drawn through.
    /// </param>
    public readonly AffineTransform MapIn(Size size, bool keepZeroScale)
    {
        float ox = Origin.X * size.Width, oy = Origin.Y * size.Height;
        float sx = keepZeroScale || ScaleX != 0 ? ScaleX : 1e-6f, sy = keepZeroScale || ScaleY != 0 ? ScaleY : 1e-6f;
        AffineTransform map = AffineTransform.CreateTranslation(-ox, -oy) * Matrix * AffineTransform.CreateScale(sx, sy);
        if (Rotation != 0)
            map *= AffineTransform.CreateRotationDegrees(Rotation);
        return map * AffineTransform.CreateTranslation(ox + Translation.X, oy + Translation.Y);
    }

    /// <summary>The physical corner radii in a direction: start/end radii mirror in right-to-left layout.</summary>
    public readonly CornerRadii RadiiFor(bool rightToLeft) => RelativeRadii && rightToLeft ? RadiiValue.Mirror(RadiiAsSet) : RadiiAsSet;
}

/// <summary>
/// The styling data of one node, allocated the first time a visual modifier touches it: its own properties, its
/// theme override, the resolution cache and the state of its transitions. Nodes that use no styling have none.
/// </summary>
/// <remarks>
/// <para>
/// <b>Resolution.</b> What a node paints is resolved from its own properties, then the layers of the states it is
/// in, in this order, each overriding the properties it sets: hover, pressed, focused, focus-visible, drag-over. A disabled
/// node (or one with a disabled ancestor) applies only its disabled layer on top of its own properties; the other
/// states do not apply to it. Tokens are resolved against the theme in effect at the node. The result is kept and
/// computed again only when one of its inputs changes: a property or layer (a version number), the state flags or
/// the theme. Painting an unchanged node reads the kept result; nothing is evaluated per frame.
/// </para>
/// <para>
/// <b>Transitions.</b> When a new result differs from the last in a property that has a transition, that property
/// animates from its current value to the new one; the others change at once. A change of theme alone never
/// animates: it is a different set of values, not a change of state.
/// </para>
/// </remarks>
internal sealed class NodeStyle : ISlottedAnimator
{
    private const int TrackCount = 18;
    private const byte Hovered = 1, PressedFlag = 2, FocusedFlag = 4, FocusVisibleFlag = 8, DisabledFlag = 16, DragOverFlag = 32;

    private readonly Node _node;
    private int _version;
    private int _resolvedVersion = -1;
    private byte _resolvedState;
    private Theme? _resolvedTheme;
    private Track[]? _tracks;
    private uint _animating;

    /// <summary>Whether a transition is running, for tests.</summary>
    internal bool IsAnimating => _animating != 0;

    /// <summary>Whether a translation or scale transition is currently running.</summary>
    internal bool HasActiveTransformAnimation => (_animating & ((1u << 7) | (1u << 8))) != 0;
    private int _slot = -1;
    private AnimationClock? _clock;
    private Theme? _deriveFrom;
    private Theme? _derived;
    private Action<Node>? _exitDone;
    private Resume? _resume;

    // What Node.SetErrorBorder keeps: whether the border shows an error, and the colour it goes back to.
    internal bool ShowsErrorBorder, HadBorderColor;
    internal StrokeValue RestingBorder;

    // What the node painted last, for retained paint: a stamp of Current, and what its subtree inherited.
    private int _changeStamp;
    private int _paintedStamp = -1;
    private Theme? _paintedTheme;
    private Color _paintedForeground;
    private bool _paintedHasForeground;
    private bool _paintedDisabled;
    private float _paintedScale = 1;

    public NodeStyle(Node node)
    {
        _node = node;
    }

    /// <summary>The node's own properties, written by its modifiers.</summary>
    public Style Local { get; } = new();

    /// <summary>What the node resolved to last; what it paints when nothing animates.</summary>
    public ResolvedStyle Target = ResolvedStyle.Initial;

    /// <summary>What the node paints: <see cref="Target"/>, or a step towards it while a transition runs.</summary>
    public ResolvedStyle Current = ResolvedStyle.Initial;

    /// <summary>
    /// A shared style chosen by a tracked function (<c>.Style(() =&gt; ...)</c>), applied under the node's own
    /// properties and replaced as a whole when the function picks another: how a control changes its look with its
    /// value (a checkbox checked or not), each look with its own state layers.
    /// </summary>
    public Style? Variant { get; private set; }

    /// <summary>A theme the subtree uses instead of the inherited one.</summary>
    public Theme? ThemeOverride;

    /// <summary>A variant the subtree uses, keeping the inherited theme's other choices.</summary>
    public ThemeVariant? ForcedVariant;

    /// <summary>Derives the subtree's theme from the inherited one.</summary>
    public Func<Theme, Theme>? DeriveTheme;

    /// <summary>The values the node enters from when it is added to a mounted tree, and how.</summary>
    public Style? Enter;

    public TransitionSpec EnterSpec;

    /// <summary>Per-property timings of the entrance that differ from <see cref="EnterSpec"/> (<c>.EnterTiming(...)</c>).</summary>
    public PropertyTimings? EnterTimings;

    /// <summary>The values the node exits to before it is removed, and how.</summary>
    public Style? Exit;

    public TransitionSpec ExitSpec;

    /// <summary>Per-property timings of the exit that differ from <see cref="ExitSpec"/> (<c>.ExitTiming(...)</c>).</summary>
    public PropertyTimings? ExitTimings;

    /// <summary>Set when the node was mounted into a tree already on screen; its first resolution enters.</summary>
    public bool PendingEnter;

    /// <summary>Whether the node is playing its exit and ignores further changes.</summary>
    public bool IsExiting { get; private set; }

    public bool HasThemeOverride => ThemeOverride is not null || ForcedVariant is not null || DeriveTheme is not null;

    int ISlottedAnimator.ClockSlot
    {
        get => _slot;
        set => _slot = value;
    }

    /// <summary>Replaces the variant style; its properties and layers take effect at the next paint.</summary>
    public void SetVariant(Style? variant)
    {
        if (ReferenceEquals(variant, Variant))
            return;
        Variant = variant;
        Touch();
    }

    /// <summary>Records that a property or layer changed, and marks the node as needing paint.</summary>
    public void Touch()
    {
        _version++;
        _node.InvalidateOwnPaint();
    }

    /// <summary>
    /// Called when the node paints or is about to be replayed: whether what it paints changed since it last
    /// painted, or what its subtree inherits did (then <paramref name="subtree"/> is set and every descendant must
    /// paint again). Records the values given as the ones painted.
    /// </summary>
    public bool TakePaintChange(Theme theme, Color foreground, bool hasForeground, bool disabled, float scale, out bool subtree)
    {
        subtree = !ReferenceEquals(theme, _paintedTheme) || hasForeground != _paintedHasForeground ||
                  (hasForeground && foreground != _paintedForeground) || disabled != _paintedDisabled || scale != _paintedScale;
        bool changed = subtree || _paintedStamp != _changeStamp;
        _paintedStamp = _changeStamp;
        _paintedTheme = theme;
        _paintedForeground = foreground;
        _paintedHasForeground = hasForeground;
        _paintedDisabled = disabled;
        _paintedScale = scale;
        return changed;
    }

    /// <summary>
    /// Whether painting the node now would find nothing changed (what <see cref="Prepare"/> and
    /// <see cref="TakePaintChange"/> would find, but a change of theme, which marks the subtree), with nothing animating:
    /// what a patched frame passes through without painting it.
    /// </summary>
    public bool IsSettled(bool disabled) =>
        _paintedStamp == _changeStamp && _paintedDisabled == disabled && _animating == 0 && !PendingEnter &&
        _resume is not { Pending: true } &&
        (IsExiting || (_resolvedVersion == _version && StateOf(_node.InteractionState, disabled) == _resolvedState));

    /// <summary>The theme of the node's subtree, given the one it inherits.</summary>
    public Theme ThemeFor(Theme inherited)
    {
        if (ThemeOverride is { } theme)
            return ForcedVariant is { } v ? theme.WithVariant(v) : theme;
        if (ForcedVariant is { } variant)
            inherited = inherited.WithVariant(variant);
        if (DeriveTheme is { } derive)
        {
            if (!ReferenceEquals(_deriveFrom, inherited) || _derived is null)
            {
                _derived = derive(inherited) ?? throw new InvalidOperationException("A theme derivation returned null.");
                _deriveFrom = inherited;
            }

            return _derived;
        }

        return inherited;
    }

    /// <summary>Resolves what the node paints, under a theme, if any input changed since the last time.</summary>
    /// <param name="theme">The theme in effect at the node, its own override already applied.</param>
    /// <param name="disabled">Whether the node or an ancestor is disabled.</param>
    public ref readonly ResolvedStyle Prepare(Theme theme, bool disabled)
    {
        if (IsExiting)
            return ref Current;

        Interaction? interaction = _node.InteractionState;
        byte state = StateOf(interaction, disabled);
        if (_resolvedVersion == _version && state == _resolvedState && ReferenceEquals(theme, _resolvedTheme) && !PendingEnter)
            return ref Current;

        _changeStamp++;
        bool themeOnly = _resolvedVersion == _version && state == _resolvedState && _resolvedVersion >= 0;
        bool first = _resolvedVersion < 0;
        ResolvedStyle target = Resolve(theme, interaction, state);
        _resolvedVersion = _version;
        _resolvedState = state;
        _resolvedTheme = theme;

        if (_resume is { Pending: true } resume)
        {
            // A cancelled exit: from where it is to the target, for what the exit animated. A node that takes the place
            // of an exiting one (first resolution) starts from that node's values; one whose own exit was cancelled
            // goes on from its current ones.
            resume.Pending = false;
            PendingEnter = false;
            if (first)
            {
                ResolvedStyle from = target;
                for (int i = 0; i < TrackCount; i++)
                {
                    if ((resume.Properties & PropertyOf(i)) != 0)
                        Write(ref from, i, Read(in resume.From, i));
                }

                Current = from;
                Target = from;
            }

            Retarget(target, theme, resume.Spec, resume.Properties);
            return ref Current;
        }

        if (PendingEnter)
        {
            PendingEnter = false;
            if (Enter is { } enter)
            {
                ResolvedStyle from = target;
                Apply(ref from, enter, theme);
                Current = from;
                Target = from;
                Retarget(target, theme, EnterSpec, enter.Set, EnterTimings);
                return ref Current;
            }
        }

        if (first || themeOnly || (Local.Transitions is null && Variant?.Transitions is null && !LayersTime(interaction) && !LayersTime(Variant)))
        {
            StopTracks();
            Target = target;
            Current = target;
            return ref Current;
        }

        Retarget(target, theme, default, StyleProperties.None);
        return ref Current;
    }

    /// <summary>What the node would paint now, without starting transitions; for tests and diagnostics.</summary>
    public ResolvedStyle Peek(Theme theme, bool disabled)
    {
        Interaction? interaction = _node.InteractionState;
        return Resolve(theme, interaction, StateOf(interaction, disabled));
    }

    /// <summary>Plays the exit and calls back when it has finished; returns false if there is no exit to play.</summary>
    public bool BeginExit(Theme theme, Action<Node> done)
    {
        if (Exit is not { } exit || _node.Host is not { } host || IsExiting)
            return false;
        _exitDone = done;
        ResolvedStyle target = _resolvedVersion >= 0 ? Target : Resolve(theme, _node.InteractionState, 0);
        if (_resolvedVersion < 0)
            Current = target;
        Apply(ref target, exit, theme);
        _clock = host.Clock;
        Retarget(target, theme, ExitSpec, exit.Set, ExitTimings);
        IsExiting = true;
        _changeStamp++;
        if (_animating == 0)
            FinishExit();
        else
            _node.InvalidateOwnPaint();
        return true;
    }

    /// <summary>
    /// Reverses the exit in progress from where it is: the node is no longer exiting, the exit's callback is
    /// dropped, and at the next resolution the properties the exit animated return from their current values to
    /// what the node resolves to, with the enter's timing if it has an enter and the exit's otherwise.
    /// </summary>
    /// <returns>Whether an exit was in progress.</returns>
    public bool CancelExit()
    {
        if (!IsExiting || Exit is not { } exit)
            return false;
        IsExiting = false;
        _exitDone = null;
        (_resume ??= new Resume()).Set(Current, exit.Set, Enter is not null ? EnterSpec : ExitSpec);
        Touch();
        return true;
    }

    /// <summary>
    /// Makes the node, about to be mounted in place of <paramref name="exiting"/> (a node of the same item or branch
    /// still playing its exit), start from that node's current values for the properties its exit animates, instead
    /// of from its enter values, and animate from there to what it resolves to: the exit is reversed in place.
    /// </summary>
    public void ContinueFrom(NodeStyle exiting)
    {
        if (!exiting.IsExiting || exiting.Exit is not { } exit)
            return;
        (_resume ??= new Resume()).Set(exiting.Current, exit.Set, Enter is not null ? EnterSpec : exiting.ExitSpec);
    }

    /// <summary>The node left the tree: stops its transitions and forgets what it resolved.</summary>
    public void OnUnmount()
    {
        StopTracks();
        _resolvedVersion = -1;
        _resolvedTheme = null;
        _deriveFrom = _derived = null;
        _paintedStamp = -1;
        _paintedTheme = null;
        IsExiting = false;
        _exitDone = null;
        PendingEnter = false;
        if (_resume is not null)
            _resume.Pending = false;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        Track[] tracks = _tracks!;
        uint animating = _animating;
        for (int i = 0; i < TrackCount; i++)
        {
            uint bit = 1u << i;
            if ((animating & bit) == 0)
                continue;
            ref Track track = ref tracks[i];
            if (!track.Advance(now, reduceMotion))
                animating &= ~bit;
            Write(ref Current, i, track.Value);
        }

        _animating = animating;
        _changeStamp++;
        _node.InvalidateOwnPaint();
        if (animating != 0)
            return true;
        if (IsExiting)
            FinishExit();
        return false;
    }

    private void FinishExit()
    {
        Action<Node>? done = _exitDone;
        _exitDone = null;
        done?.Invoke(_node);
    }

    // ---- Resolution ----

    private static byte StateOf(Interaction? interaction, bool disabled)
    {
        if (disabled)
            return DisabledFlag;
        if (interaction?.StateSource is { } source)
            interaction = source.InteractionState; // A part of a control shows the control's state.
        if (interaction is null)
            return 0;
        byte state = 0;
        if (interaction.IsHovered)
            state |= Hovered;
        if (interaction.IsPressed || interaction.IsKeyPressed)
            state |= PressedFlag;
        if (interaction.IsFocused)
            state |= FocusedFlag;
        if (interaction.IsFocusVisible)
            state |= FocusVisibleFlag;
        if (interaction.IsDragOver)
            state |= DragOverFlag;
        return state;
    }

    /// <summary>How many times any node has resolved its style; for tests that check nothing is resolved per frame.</summary>
    internal static long Resolutions;

    private ResolvedStyle Resolve(Theme theme, Interaction? interaction, byte state)
    {
        Resolutions++;
        ResolvedStyle r = ResolvedStyle.Initial;
        Style? variant = Variant;
        if (variant is not null)
            Apply(ref r, variant, theme);
        Apply(ref r, Local, theme);
        if (interaction is null && variant is null)
            return r;

        // The variant's layers come first, so that the node's own state styles override them.
        if ((state & DisabledFlag) != 0)
        {
            if (variant?.DisabledLayer is { } variantDisabled)
                Apply(ref r, variantDisabled, theme);
            if (interaction?.Disabled is { } disabled)
                Apply(ref r, disabled, theme);
            return r;
        }

        if ((state & Hovered) != 0)
            ApplyLayers(ref r, variant?.HoverLayer, interaction?.Hover, theme);
        if ((state & PressedFlag) != 0)
            ApplyLayers(ref r, variant?.PressedLayer, interaction?.Pressed, theme);
        if ((state & FocusedFlag) != 0)
            ApplyLayers(ref r, variant?.FocusedLayer, interaction?.Focused, theme);
        if ((state & FocusVisibleFlag) != 0)
            ApplyLayers(ref r, variant?.FocusVisibleLayer, interaction?.FocusVisible, theme);
        if ((state & DragOverFlag) != 0)
            ApplyLayers(ref r, variant?.DragOverLayer, interaction?.DragOver, theme);
        return r;
    }

    private static void ApplyLayers(ref ResolvedStyle r, Style? variant, Style? own, Theme theme)
    {
        if (variant is not null)
            Apply(ref r, variant, theme);
        if (own is not null)
            Apply(ref r, own, theme);
    }

    private static void Apply(ref ResolvedStyle r, Style style, Theme theme)
    {
        StyleProperties set = style.Set;
        if ((set & StyleProperties.Paint) == 0)
            return;
        if ((set & StyleProperties.Background) != 0)
            r.Background = style.BackgroundValue.Resolve(theme);
        if ((set & StyleProperties.BorderColor) != 0)
            r.Border = style.BorderValue.Resolve(theme);
        if ((set & StyleProperties.BorderWidths) != 0)
            r.BorderWidths = style.BorderWidthsValue;
        if ((set & StyleProperties.CornerRadii) != 0)
        {
            r.RadiiAsSet = style.RadiiValue.Resolve(theme);
            r.RelativeRadii = style.RadiiValue.Relative;
        }
        if ((set & StyleProperties.Foreground) != 0)
        {
            r.Foreground = style.ForegroundValue.Resolve(theme);
            r.HasForeground = true;
        }

        if ((set & StyleProperties.Opacity) != 0)
            r.Opacity = style.OpacityValue;
        if ((set & StyleProperties.Translation) != 0)
            r.Translation = style.TranslationValue;
        if ((set & StyleProperties.Scale) != 0)
        {
            r.ScaleX = style.ScaleXValue;
            r.ScaleY = style.ScaleYValue;
        }

        if ((set & StyleProperties.Rotation) != 0)
            r.Rotation = style.RotationValue;
        if ((set & StyleProperties.Matrix) != 0)
            r.Matrix = style.MatrixValue;
        if ((set & StyleProperties.TransformOrigin) != 0)
            r.Origin = style.OriginValue;
        if ((set & StyleProperties.Ring) != 0)
        {
            r.Ring = style.RingValue.Resolve(theme);
            r.HasRing = r.Ring.IsVisible;
        }

        if ((set & StyleProperties.Shadow) != 0)
            r.Shadow = style.ShadowValue.Resolve(theme);
        if ((set & StyleProperties.BackgroundSizing) != 0)
            r.InsideBorder = style.InsideBorder;
        if ((set & StyleProperties.BorderStyle) != 0)
            r.BorderStyle = style.BorderStyleValue.Resolve(theme);
    }

    // ---- Transitions ----

    /// <summary>
    /// Moves to a new target. Properties with a transition (from the node's transitions, or <paramref name="forced"/>
    /// for the properties in <paramref name="forcedProperties"/>, used by enter and exit) animate from their current
    /// value; the rest change at once.
    /// </summary>
    private void Retarget(in ResolvedStyle target, Theme theme, in TransitionSpec forced, StyleProperties forcedProperties, PropertyTimings? forcedTimings = null)
    {
        ResolvedStyle old = Target;
        Target = target;
        ResolvedStyle next = target;
        TransitionSpec[]? specs = Local.Transitions;
        bool reduce = _node.Host?.Clock.ReducesMotion ?? true;

        // Radii animate in the target's terms (physical or start/end); values in the other terms are converted with
        // the node's direction now, so a later change of direction mirrors the transition instead of restarting it.
        ResolvedStyle current = Current;
        if (_node.IsRightToLeft)
        {
            if (old.RelativeRadii != target.RelativeRadii)
                old.RadiiAsSet = RadiiValue.Mirror(old.RadiiAsSet);
            if (current.RelativeRadii != target.RelativeRadii)
                current.RadiiAsSet = RadiiValue.Mirror(current.RadiiAsSet);
        }

        for (int i = 0; i < TrackCount; i++)
        {
            StyleProperties property = PropertyOf(i);
            Vector4 to = Read(in target, i);
            bool changed = Read(in old, i) != to || ((_animating & (1u << i)) != 0 && _tracks![i].To != to);
            if (!changed)
            {
                if ((_animating & (1u << i)) != 0)
                    Write(ref next, i, _tracks![i].Value);
                continue;
            }

            bool hasSpec;
            TransitionSpec spec = default;
            PropertyTimings? timings = null;
            if ((forcedProperties & property) != 0)
            {
                spec = forced;
                timings = forcedTimings;
                hasSpec = true;
            }
            else
            {
                // A transition declared in a state's layer times the change into that state, as a XAML visual state's
                // storyboard does (the slider's dot: 250 ms into PointerOver, 167 ms back to Normal).
                hasSpec = FindInto(_node.InteractionState, Variant, _resolvedState, property, out spec) ||
                          Find(specs, property, out spec) || Find(Variant?.Transitions, property, out spec);
            }

            if (!hasSpec || reduce || _node.Host is null)
            {
                if (_tracks is not null)
                    _tracks[i].Stop();
                _animating &= ~(1u << i);
                continue;
            }

            _tracks ??= new Track[TrackCount];
            ref Track track = ref _tracks[i];
            Vector4 from = Read(in current, i);
            TimeSpan now = _node.Host!.Clock.Now;
            if (timings is null || !timings.TryStart(ref track, property, from, to, now, theme))
            {
                if (spec.IsSpring)
                    track.StartSpring(from, to, spec.ResolveSpring(theme));
                else
                    track.StartTween(from, to, spec.Resolve(theme));

                // Resolution happens while a frame paints, and that frame shows the starting value.
                track.StartAt(now);
            }

            _animating |= 1u << i;
            Write(ref next, i, from);
        }

        // Fading out a ring whose target removes it keeps the current ring's widths and margins until the tracks finish.
        if ((_animating & ((1u << 9) | (1u << 10))) != 0 && target.Ring.OuterWidth <= 0 && target.Ring.InnerWidth <= 0 && current.HasRing)
        {
            next.Ring = new ResolvedRing(next.Ring.Outer, current.Ring.OuterWidth, next.Ring.Inner, current.Ring.InnerWidth, current.Ring.Margin, current.Ring.MarginX);
            next.HasRing = next.Ring.IsVisible;
        }

        Current = next;
        if (_animating != 0 && _node.Host is { } host)
        {
            _clock = host.Clock;
            _clock.Add(this);
        }
        else if (_clock is not null)
        {
            _clock.Remove(this);
        }
    }

    private void StopTracks()
    {
        _animating = 0;
        _clock?.Remove(this);
        if (_tracks is not null)
        {
            for (int i = 0; i < TrackCount; i++)
                _tracks[i].Stop();
        }
    }

    /// <summary>Whether a state layer declares a transition, which times changes even where the node declares none.</summary>
    private static bool LayersTime(Interaction? i) => i is not null &&
        (i.Hover?.Transitions ?? i.Pressed?.Transitions ?? i.Focused?.Transitions ?? i.FocusVisible?.Transitions ?? i.Disabled?.Transitions ?? i.DragOver?.Transitions) is not null;

    private static bool LayersTime(Style? s) => s is not null &&
        (s.HoverLayer?.Transitions ?? s.PressedLayer?.Transitions ?? s.FocusedLayer?.Transitions ?? s.FocusVisibleLayer?.Transitions ?? s.DisabledLayer?.Transitions ?? s.DragOverLayer?.Transitions) is not null;

    /// <summary>
    /// The transition of a property declared in the layer of a state the change goes into: disabled alone (the other
    /// states do not apply to a disabled node), else the states the node is in by their precedence (drag-over,
    /// focus-visible, focused, pressed, hovered), the node's own layer before the variant's at each state, the first
    /// that times the property.
    /// </summary>
    private static bool FindInto(Interaction? interaction, Style? variant, byte state, StyleProperties property, out TransitionSpec spec)
    {
        spec = default;
        if (interaction is null && variant is null)
            return false;
        if ((state & DisabledFlag) != 0)
            return FindLayer(interaction?.Disabled, variant?.DisabledLayer, property, out spec);
        return ((state & DragOverFlag) != 0 && FindLayer(interaction?.DragOver, variant?.DragOverLayer, property, out spec)) ||
               ((state & FocusVisibleFlag) != 0 && FindLayer(interaction?.FocusVisible, variant?.FocusVisibleLayer, property, out spec)) ||
               ((state & FocusedFlag) != 0 && FindLayer(interaction?.Focused, variant?.FocusedLayer, property, out spec)) ||
               ((state & PressedFlag) != 0 && FindLayer(interaction?.Pressed, variant?.PressedLayer, property, out spec)) ||
               ((state & Hovered) != 0 && FindLayer(interaction?.Hover, variant?.HoverLayer, property, out spec));
    }

    private static bool FindLayer(Style? own, Style? variant, StyleProperties property, out TransitionSpec spec) =>
        Find(own?.Transitions, property, out spec) || Find(variant?.Transitions, property, out spec);

    private static bool Find(TransitionSpec[]? specs, StyleProperties property, out TransitionSpec spec)
    {
        if (specs is not null)
        {
            // Later declarations win.
            for (int i = specs.Length - 1; i >= 0; i--)
            {
                if ((specs[i].Properties & property) != 0)
                {
                    spec = specs[i];
                    return true;
                }
            }
        }

        spec = default;
        return false;
    }

    private static StyleProperties PropertyOf(int track) => track switch
    {
        0 => StyleProperties.Background,
        1 or 2 => StyleProperties.BorderColor,
        3 => StyleProperties.BorderWidths,
        4 => StyleProperties.CornerRadii,
        5 => StyleProperties.Foreground,
        6 => StyleProperties.Opacity,
        7 => StyleProperties.Translation,
        8 => StyleProperties.Scale,
        9 or 10 => StyleProperties.Ring,
        11 or 12 or 13 => StyleProperties.Shadow,
        14 => StyleProperties.Rotation,
        15 or 16 => StyleProperties.Matrix,
        _ => StyleProperties.TransformOrigin,
    };

    private static Vector4 Read(in ResolvedStyle r, int track) => track switch
    {
        0 => ColorVectors.ToPremultiplied(r.Background),
        1 => ColorVectors.ToPremultiplied(r.Border.Main),
        2 => ColorVectors.ToPremultiplied(r.Border.EdgeColor),
        3 => new Vector4(r.BorderWidths.Start, r.BorderWidths.Top, r.BorderWidths.End, r.BorderWidths.Bottom),
        4 => new Vector4(r.RadiiAsSet.TopLeft, r.RadiiAsSet.TopRight, r.RadiiAsSet.BottomRight, r.RadiiAsSet.BottomLeft),
        5 => ColorVectors.ToPremultiplied(r.Foreground),
        6 => new Vector4(r.Opacity, 0, 0, 0),
        7 => new Vector4(r.Translation.X, r.Translation.Y, 0, 0),
        8 => new Vector4(r.ScaleX, r.ScaleY, 0, 0),
        9 => ColorVectors.ToPremultiplied(r.Ring.Outer),
        10 => ColorVectors.ToPremultiplied(r.Ring.Inner),
        // The shadow: both of an elevation's shadows, their colours and their offsets and blurs.
        11 => ColorVectors.ToPremultiplied(r.Shadow.Ambient.Color),
        12 => ColorVectors.ToPremultiplied(r.Shadow.Directional.Color),
        13 => new Vector4(r.Shadow.Ambient.OffsetY, r.Shadow.Ambient.Blur, r.Shadow.Directional.OffsetY, r.Shadow.Directional.Blur),
        // The turn in degrees, so that it passes through every angle between; the matrix, number by number.
        14 => new Vector4(r.Rotation, 0, 0, 0),
        15 => new Vector4(r.Matrix.M11, r.Matrix.M12, r.Matrix.M21, r.Matrix.M22),
        16 => new Vector4(r.Matrix.OffsetX, r.Matrix.OffsetY, 0, 0),
        _ => new Vector4(r.Origin.X, r.Origin.Y, 0, 0),
    };

    private static void Write(ref ResolvedStyle r, int track, Vector4 v)
    {
        switch (track)
        {
            case 0:
                r.Background = ColorVectors.FromPremultiplied(v);
                break;
            case 1:
                r.Border = r.Border with { Main = ColorVectors.FromPremultiplied(v) };
                break;
            case 2:
                r.Border = r.Border with { EdgeColor = ColorVectors.FromPremultiplied(v) };
                break;
            case 3:
                r.BorderWidths = new Insets(v.X, v.Y, v.Z, v.W);
                break;
            case 4:
                r.RadiiAsSet = new CornerRadii(v.X, v.Y, v.Z, v.W);
                break;
            case 5:
                r.Foreground = ColorVectors.FromPremultiplied(v);
                break;
            case 6:
                r.Opacity = v.X;
                break;
            case 7:
                r.Translation = new Point(v.X, v.Y);
                break;
            case 8:
                r.ScaleX = v.X;
                r.ScaleY = v.Y;
                break;
            case 9:
                r.Ring = new ResolvedRing(ColorVectors.FromPremultiplied(v), r.Ring.OuterWidth, r.Ring.Inner, r.Ring.InnerWidth, r.Ring.Margin, r.Ring.MarginX);
                r.HasRing = r.Ring.IsVisible;
                break;
            case 10:
                r.Ring = new ResolvedRing(r.Ring.Outer, r.Ring.OuterWidth, ColorVectors.FromPremultiplied(v), r.Ring.InnerWidth, r.Ring.Margin, r.Ring.MarginX);
                r.HasRing = r.Ring.IsVisible;
                break;
            case 11:
                r.Shadow = new Elevation(r.Shadow.Ambient with { Color = ColorVectors.FromPremultiplied(v) }, r.Shadow.Directional);
                break;
            case 12:
                r.Shadow = new Elevation(r.Shadow.Ambient, r.Shadow.Directional with { Color = ColorVectors.FromPremultiplied(v) });
                break;
            case 13:
                r.Shadow = new Elevation(r.Shadow.Ambient with { OffsetY = v.X, Blur = MathF.Max(0, v.Y) },
                    r.Shadow.Directional with { OffsetY = v.Z, Blur = MathF.Max(0, v.W) });
                break;
            case 14:
                r.Rotation = v.X;
                break;
            case 15:
                r.Matrix = new AffineTransform(v.X, v.Y, v.Z, v.W, r.Matrix.OffsetX, r.Matrix.OffsetY);
                break;
            case 16:
                r.Matrix = new AffineTransform(r.Matrix.M11, r.Matrix.M12, r.Matrix.M21, r.Matrix.M22, v.X, v.Y);
                break;
            default:
                r.Origin = new Point(v.X, v.Y);
                break;
        }
    }

    /// <summary>A cancelled exit waiting for the next resolution; allocated only by the first one a node sees.</summary>
    private sealed class Resume
    {
        public bool Pending;
        public ResolvedStyle From;
        public StyleProperties Properties;
        public TransitionSpec Spec;

        public void Set(in ResolvedStyle from, StyleProperties properties, in TransitionSpec spec)
        {
            Pending = true;
            From = from;
            Properties = properties;
            Spec = spec;
        }
    }
}
