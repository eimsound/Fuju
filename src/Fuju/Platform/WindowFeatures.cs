namespace Fuju.Platform;

/// <summary>
/// The window features a platform window applies when <see cref="WindowOptions.ApplyFeatures"/> asks: one member per
/// feature, called only for the features the options set. A platform implements it on its window class and keeps each
/// feature's code reachable only from its member, so that an application that never sets a feature does not carry it.
/// The defaults do nothing: a platform without a feature ignores it.
/// </summary>
/// <remarks>
/// The members are called while the window is being created, before it is shown. What must wait until the window is
/// shown (a state, a remembered placement) the platform records and applies when it shows the window.
/// </remarks>
public interface IWindowFeatureTarget
{
    /// <summary>The application draws the title bar; see <see cref="TitleBarStyle.Custom"/>.</summary>
    void UseCustomTitleBar()
    {
    }

    /// <summary>
    /// The window has a backdrop other than <see cref="Backdrop.Solid"/>: transparent, or a material stated for some
    /// system, of which the platform reads its own system's part.
    /// </summary>
    void UseBackdrop(in Backdrop backdrop)
    {
    }

    /// <summary>The window has size limits; zero in a direction for no limit.</summary>
    void UseSizeLimits(Size minimum, Size maximum)
    {
    }

    /// <summary>The window opens at a position (see <see cref="WindowOptions.Position"/>) instead of centred.</summary>
    void UsePosition(Point position)
    {
    }

    /// <summary>The window stays above windows that are not.</summary>
    void UseAlwaysOnTop()
    {
    }

    /// <summary>The window's placement is remembered under a key; see <see cref="WindowOptions.PlacementKey"/>.</summary>
    void UsePlacementKey(string key)
    {
    }

    /// <summary>The window opens in a state other than <see cref="WindowState.Normal"/>.</summary>
    void UseState(WindowState state)
    {
    }

    /// <summary>
    /// The system's own window buttons move by an offset from where the system puts them; see
    /// <see cref="WindowOptions.WindowButtonsOffset"/>.
    /// </summary>
    void UseWindowButtonsOffset(Point offset)
    {
    }

    /// <summary>
    /// The window opens hidden (see <see cref="WindowOptions.Hidden"/>): the platform creates it without showing it, and
    /// shows it, with the state and placement it would have opened with, when <see cref="IPlatformWindow.SetVisible"/>
    /// or <see cref="IPlatformWindow.Activate"/> first asks.
    /// </summary>
    void UseHidden()
    {
    }
}

/// <summary>A window feature that <see cref="WindowOptions"/> asks a platform for; see <see cref="WindowOptions.ApplyFeatures"/>.</summary>
public abstract class WindowFeature
{
    internal const int Orders = 9;

    private protected WindowFeature(WindowFeature? next, int order)
    {
        Next = next;
        Order = order;
    }

    internal WindowFeature? Next { get; }

    internal int Order { get; }

    internal abstract void Apply(in WindowOptions options, IWindowFeatureTarget target);

    internal virtual void AttachExtension(WindowHost host, in WindowOptions options)
    {
    }

    /// <summary>Whether a feature of the same kind comes before this one in the list that starts at <paramref name="first"/>.</summary>
    internal bool IsRepeatedBefore(WindowFeature? first)
    {
        for (WindowFeature? feature = first; feature is not null && feature != this; feature = feature.Next)
        {
            if (feature.Order == Order)
                return true;
        }

        return false;
    }

    internal sealed class CustomTitleBar(WindowFeature? next) : WindowFeature(next, 0)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target) => target.UseCustomTitleBar();
    }

    internal sealed class Backdrop(WindowFeature? next) : WindowFeature(next, 1)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target)
        {
            if (!options.Backdrop.IsSolid)
                target.UseBackdrop(options.Backdrop);
        }

        internal override void AttachExtension(WindowHost host, in WindowOptions options)
        {
            if (!options.Backdrop.IsSolid)
                host.AttachBackdrop(options.Backdrop);
        }
    }

    internal sealed class SizeLimits(WindowFeature? next) : WindowFeature(next, 2)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target) => target.UseSizeLimits(options.MinSize, options.MaxSize);
    }

    internal sealed class InitialPosition(WindowFeature? next) : WindowFeature(next, 3)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target)
        {
            if (options.Position is { } position)
                target.UsePosition(position);
        }
    }

    internal sealed class AlwaysOnTop(WindowFeature? next) : WindowFeature(next, 4)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target)
        {
            if (options.AlwaysOnTop)
                target.UseAlwaysOnTop();
        }
    }

    internal sealed class Placement(WindowFeature? next) : WindowFeature(next, 5)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target)
        {
            if (options.PlacementKey is { } key)
                target.UsePlacementKey(key);
        }
    }

    internal sealed class InitialState(WindowFeature? next) : WindowFeature(next, 6)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target)
        {
            if (options.State != WindowState.Normal)
                target.UseState(options.State);
        }
    }

    internal sealed class WindowButtonsOffset(WindowFeature? next) : WindowFeature(next, 7)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target)
        {
            if (options.WindowButtonsOffset != default)
                target.UseWindowButtonsOffset(options.WindowButtonsOffset);
        }
    }

    internal sealed class InitialHidden(WindowFeature? next) : WindowFeature(next, 8)
    {
        internal override void Apply(in WindowOptions options, IWindowFeatureTarget target)
        {
            if (options.Hidden)
                target.UseHidden();
        }

        internal override void AttachExtension(WindowHost host, in WindowOptions options)
        {
            if (options.Hidden)
                App.OnWindowVisibilityChanged(host, visible: false);
        }
    }
}
