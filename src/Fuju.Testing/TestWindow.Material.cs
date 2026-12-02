using Fuju.Platform;

namespace Fuju.Testing;

public sealed partial class TestPlatform
{
    private MaterialSupport _materialSupport;

    /// <summary>
    /// How much of a system material every window draws (<see cref="IPlatformWindow.GetMaterialSupport"/>, whatever the
    /// material); setting it tells every open window, as a change of the system's transparency setting does.
    /// </summary>
    public MaterialSupport MaterialSupport
    {
        get => _materialSupport;
        set
        {
            if (value == _materialSupport)
                return;
            _materialSupport = value;
            foreach (TestWindow window in Windows.ToArray())
            {
                if (!window.IsClosed)
                    window.Events.OnMaterialSupportChanged();
            }
        }
    }
}

/// <summary>System materials, recorded as a platform would apply them.</summary>
public partial class TestWindow
{
    /// <summary>The material request the core sent last (default before any): what the platform would show behind the surface now.</summary>
    public MaterialRequest Material { get; private set; }

    /// <summary>How many material requests the core sent.</summary>
    public int MaterialRequests { get; private set; }

    /// <inheritdoc/>
    public MaterialSupport GetMaterialSupport(in Backdrop backdrop) => backdrop.IsSolid || backdrop.IsTransparent ? MaterialSupport.None : Platform?.MaterialSupport ?? MaterialSupport.None;

    /// <inheritdoc/>
    public void SetMaterial(in MaterialRequest request)
    {
        Material = request;
        MaterialRequests++;
    }

    /// <summary>
    /// Whether the core last said the window's theme is dark (<see cref="IPlatformWindow.SetAppearance"/>): the appearance
    /// a platform would draw the window's frame and material in. <see langword="null"/> before the core said.
    /// </summary>
    public bool? IsDarkAppearance { get; private set; }

    /// <summary>How many times the core told the window its appearance.</summary>
    public int AppearanceRequests { get; private set; }

    /// <inheritdoc/>
    public void SetAppearance(bool isDark)
    {
        IsDarkAppearance = isDark;
        AppearanceRequests++;
    }
}
