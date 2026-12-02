using Fuju.Linux.Wayland.Protocols;

namespace Fuju.Linux.Wayland;

/// <summary><c>xdg_activation_v1</c>, through which a window asks the compositor to activate it.</summary>
internal sealed unsafe partial class WaylandDisplay
{
    // The highest version of xdg_activation_v1 this code handles.
    private const uint ActivationVersion = 1;

    private uint _activationName;
    private uint _activationOffered;
    private nint _activation;

    /// <summary>
    /// The <c>xdg_activation_v1</c>, bound by the first activation, so that an application that never activates a window
    /// binds nothing; 0 where the compositor offers none.
    /// </summary>
    internal nint Activation
    {
        get
        {
            if (_activation == 0 && _activationName != 0 && !_disposed)
                Bind(_activationName, XdgActivationV1.Interface, _activationOffered, ActivationVersion, out _activation);
            return _activation;
        }
    }

    /// <summary>Whether the compositor offers <c>xdg_activation_v1</c>.</summary>
    internal bool OffersActivation => _activationName != 0;

    private void OnActivationGlobal(uint name, uint version)
    {
        _activationName = name;
        _activationOffered = version;
    }
}
