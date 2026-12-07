using System.Diagnostics.CodeAnalysis;
using Fuju.Platform;

namespace Fuju;

public abstract partial class App
{
    private const string OpenFilesSwitch = "Fuju.OpenFiles.IsSupported";

    /// <summary>
    /// Whether the application opens files the system hands it: the feature switch <c>Fuju.OpenFiles.IsSupported</c>,
    /// which the build sets to whether the project declares a <c>FujuDocumentType</c>; true where it is not set (test
    /// projects). With it off, Native AOT removes the delivery and the platforms' code for it.
    /// </summary>
    [FeatureSwitchDefinition(OpenFilesSwitch)]
    internal static bool OpensFiles => !AppContext.TryGetSwitch(OpenFilesSwitch, out bool on) || on;

    /// <summary>
    /// Called on the UI thread when the system asks the application to open files or folders: those it was started with
    /// (a double-click in the file manager, "Open with", <c>open</c> on macOS, a document opened in the application on
    /// iOS or Android), once, right after <see cref="OnStarted"/>; and those it is given while it runs (a file dropped
    /// on its Dock icon or opened again in it on macOS, iOS and Android). The default does nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Code here runs in the main window's scope, as <see cref="OnStarted"/> does. If the application had no window open
    /// (on macOS after its last window closed), the main window is opened again first, as <see cref="ShowMainWindow"/>
    /// does, after <see cref="OnWindowReopened"/>. The items are read through their own methods, as a picker's are; on
    /// iOS and Android they are grants with no <see cref="StorageItem.LocalPath"/>.
    /// </para>
    /// <para>
    /// The system offers the application only for the kinds of file its project declares with <c>FujuDocumentType</c>
    /// items, and an application that declares none is never called. On Windows and Linux every launch is a new process,
    /// which gets its files from its command line. On a platform without windows of its own
    /// (<see cref="IPlatform.HasWindows"/> is <see langword="false"/>) it is never called.
    /// </para>
    /// </remarks>
    /// <param name="items">The files and folders, never empty.</param>
    protected virtual void OnOpenFiles(StorageItem[] items)
    {
    }

    internal sealed partial class Session
    {
        private IPlatformOpenRequests? _openRequests; // Set while the platform's open requests come to the application.

        /// <summary>The application has started: the platform's open requests, those it held included, come to it from now on.</summary>
        private void ObserveOpenRequests()
        {
            if (!OpensFiles || platform is not IPlatformOpenRequests requests)
                return;
            _openRequests = requests;
            requests.ObserveOpenRequests(OpenFiles);
        }

        private void StopObservingOpenRequests()
        {
            _openRequests?.ObserveOpenRequests(null);
            _openRequests = null;
        }

        /// <summary>The system asks the application to open files: in the main window's scope, opened again first if none is open.</summary>
        private void OpenFiles(StorageItem[] items)
        {
            if (_stopping || items.Length == 0)
                return;
            if (_windows.Count == 0)
                ShowMainWindow();
            if (_windows.Count == 0)
                return; // OnWindowReopened closed it again.

            WindowHost host = _windows[0];
            Scope.Activation activation = host.RootScope.Enter();
            WindowHost? outer = WindowHost.EnterHandling(host);
            try
            {
                app.OnOpenFiles(items);
            }
            finally
            {
                WindowHost.ExitHandling(outer);
                Scope.Exit(activation);
            }
        }
    }
}
