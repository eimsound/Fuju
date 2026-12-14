using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>
/// The user's permissions as a test scripts them: the test platform answers for every <see cref="SystemPermission"/>
/// by its <see cref="SystemPermission.Name"/>, so a component's source never reaches the system under test.
/// </summary>
/// <remarks>
/// With <see cref="TestOptions.AnswersPermissionsByName"/> off the platform answers for none, and components' sources
/// do. Otherwise a permission starts <see cref="PermissionStatus.NotDetermined"/>. <see cref="SetPermission"/> changes what the
/// system has, as the user would in the system's settings. A request for a permission that is granted or restricted
/// answers at once without asking, as the systems do; any other request asks the user: it is answered with what
/// <see cref="AnswerPermissionRequests"/> set for the permission, or, without that, it waits until the test answers
/// it (<see cref="AnswerPermissionRequest"/>), from any thread.
/// </remarks>
public sealed partial class TestPlatform : IPlatformPermissions
{
    private readonly Lock _permissionLock = new();
    private readonly Dictionary<string, PermissionStatus> _permissions = [];
    private readonly Dictionary<string, PermissionStatus> _permissionAnswers = [];
    private readonly List<HeldPermissionRequest> _heldPermissionRequests = [];
    private readonly List<SystemPermission> _watchedPermissions = [];

    /// <summary>The permissions whose question the user was shown, by name, in order.</summary>
    public List<string> PermissionRequests { get; } = [];

    /// <summary>The permissions whose page of the system's settings the application opened, by name, in order.</summary>
    public List<string> OpenedPermissionSettings { get; } = [];

    /// <summary>How many questions wait for the test to answer them (<see cref="AnswerPermissionRequest"/>).</summary>
    public int PendingPermissionRequests
    {
        get
        {
            lock (_permissionLock)
                return _heldPermissionRequests.Count;
        }
    }

    /// <summary>What the system has for a permission now.</summary>
    /// <param name="name">The permission's <see cref="SystemPermission.Name"/>.</param>
    public PermissionStatus GetPermission(string name)
    {
        lock (_permissionLock)
            return _permissions.GetValueOrDefault(name);
    }

    /// <summary>
    /// Sets what the system has for a permission, as the user would in the system's settings. Where the system
    /// announces the change, the permissions of that name that have been read are told at once; otherwise they read it
    /// when the application next becomes active. Raw: on the UI thread, and nothing else runs.
    /// </summary>
    /// <param name="name">The permission's <see cref="SystemPermission.Name"/>.</param>
    /// <param name="status">Its status from now on.</param>
    /// <param name="announced">Whether the system announces the change, as the web's Permissions API does.</param>
    public void SetPermission(string name, PermissionStatus status, bool announced = true)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_permissionLock)
            _permissions[name] = status;
        if (!announced)
            return;
        foreach (SystemPermission permission in _watchedPermissions.ToArray())
        {
            if (permission.Name == name)
                permission.Refresh();
        }
    }

    /// <summary>
    /// Sets what the user answers to every question for a permission from now on: each request is answered at once, and
    /// the permission's status becomes the answer.
    /// </summary>
    /// <param name="name">The permission's <see cref="SystemPermission.Name"/>.</param>
    /// <param name="answer">The status after the answer.</param>
    public void AnswerPermissionRequests(string name, PermissionStatus answer)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (_permissionLock)
            _permissionAnswers[name] = answer;
    }

    /// <summary>
    /// The user answers the oldest question for a permission that waits: its status becomes the answer, and the
    /// request completes on the UI thread with it, at the next <see cref="UITest.RunUntilIdle"/> (or as the UI thread
    /// runs, from another thread). May be called from any thread.
    /// </summary>
    /// <param name="name">The permission's <see cref="SystemPermission.Name"/>.</param>
    /// <param name="answer">The status after the answer.</param>
    /// <exception cref="InvalidOperationException">No question for the permission waits.</exception>
    public void AnswerPermissionRequest(string name, PermissionStatus answer)
    {
        TaskCompletionSource<PermissionStatus>? held = null;
        lock (_permissionLock)
        {
            for (int i = 0; i < _heldPermissionRequests.Count; i++)
            {
                if (_heldPermissionRequests[i].Name != name)
                    continue;
                held = _heldPermissionRequests[i].Answer;
                _heldPermissionRequests.RemoveAt(i);
                _permissions[name] = answer;
                break;
            }
        }

        if (held is null)
            throw new InvalidOperationException("No request for the permission '" + name + "' waits for an answer.");
        held.SetResult(answer);
    }

    /// <inheritdoc/>
    bool IPlatformPermissions.TryQuery(SystemPermission permission, out PermissionStatus status)
    {
        status = GetPermission(permission.Name);
        return _options.AnswersPermissionsByName;
    }

    /// <inheritdoc/>
    Task<PermissionStatus>? IPlatformPermissions.RequestAsync(SystemPermission permission, IPlatformWindow? window)
    {
        if (!_options.AnswersPermissionsByName)
            return null;
        string name = permission.Name;
        lock (_permissionLock)
        {
            PermissionStatus status = _permissions.GetValueOrDefault(name);
            if (status is PermissionStatus.Granted or PermissionStatus.Restricted)
                return Task.FromResult(status);
            PermissionRequests.Add(name);
            if (_permissionAnswers.TryGetValue(name, out PermissionStatus answer))
            {
                _permissions[name] = answer;
                return Task.FromResult(answer);
            }

            // Continuations run as the answer is given, so that the core posts it to the UI thread at once and
            // RunUntilIdle delivers it.
            var held = new TaskCompletionSource<PermissionStatus>();
            _heldPermissionRequests.Add(new HeldPermissionRequest(name, held));
            return held.Task;
        }
    }

    /// <inheritdoc/>
    void IPlatformPermissions.Watch(SystemPermission permission)
    {
        if (!_watchedPermissions.Contains(permission))
            _watchedPermissions.Add(permission);
    }

    /// <inheritdoc/>
    bool IPlatformPermissions.CanOpenSettings(SystemPermission permission) => _options.AnswersPermissionsByName;

    /// <inheritdoc/>
    Task<bool> IPlatformPermissions.OpenSettingsAsync(SystemPermission permission)
    {
        OpenedPermissionSettings.Add(permission.Name);
        return Task.FromResult(true);
    }

    private sealed class HeldPermissionRequest(string name, TaskCompletionSource<PermissionStatus> answer)
    {
        public string Name { get; } = name;

        public TaskCompletionSource<PermissionStatus> Answer { get; } = answer;
    }
}
