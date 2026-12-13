namespace Fuju;

/// <summary>Hiding a window, showing it again and bringing it to the front; see <see cref="AppWindow.IsVisible"/>.</summary>
/// <remarks>
/// A hidden window is open: its tree, state and asynchronous work go on, its frames wait until it shows, and the
/// application does not end while it is open. Its popups close when it hides (a light-dismissed one as if the user had
/// dismissed it), and none opens until it shows again; the windows it declares are windows of their own and stay as
/// they are.
/// </remarks>
public sealed partial class WindowHost
{
    private bool _hidden;

    /// <summary>Whether the window is hidden.</summary>
    internal bool IsHidden => _hidden;

    /// <summary>The window opens hidden (<see cref="Window.Hidden"/>): set before it is created.</summary>
    private void OpenHidden(bool hidden) => _hidden = hidden;

    /// <summary>Hides the window or shows it again; see <see cref="AppWindow.IsVisible"/>.</summary>
    internal void SetVisible(bool visible)
    {
        if (_closed || _hidden != visible)
            return;
        _hidden = !visible;
        if (!visible)
            _extensions?.HidePopups();
        _window?.SetVisible(visible);
        App.OnWindowVisibilityChanged(this, visible);
        UpdateOnScreen();
        if (visible)
            RequestFrame(); // Frames that waited while it was hidden.
    }

    /// <summary>Brings the window to the front, showing and restoring it first; see <see cref="AppWindow.Activate"/>.</summary>
    internal void Activate()
    {
        if (_closed)
            return;
        bool wasHidden = _hidden;
        _hidden = false;
        _window?.Activate();
        if (wasHidden)
        {
            App.OnWindowVisibilityChanged(this, true);
            UpdateOnScreen();
            RequestFrame();
        }

        if (_minimized && _window is { State: not WindowState.Minimized })
            OnMinimizedChanged(WindowState.Normal); // Restored; the platform reports the state as well.
    }

    /// <summary>What the user's request to close the window does instead; see <see cref="Window.HidesOnClose"/>.</summary>
    /// <remarks>Abstract, and created only by that property, so that an application that never hides keeps none of it.</remarks>
    internal abstract class CloseHiding
    {
        /// <summary>The user asked to close the window.</summary>
        public abstract void Hide(WindowHost host);
    }

    /// <summary><see cref="Window.HidesOnClose"/>.</summary>
    internal sealed class HideOnClose : CloseHiding
    {
        public override void Hide(WindowHost host) => host.AppWindow.Hide();
    }
}
