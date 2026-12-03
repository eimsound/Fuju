using Android.App;
using Android.Content;

namespace Fuju.Android;

/// <summary>An activity's answer to <see cref="FujuActivity.StartForResult"/>: its result code and the intent it returned.</summary>
internal readonly struct ActivityAnswer(Result code, Intent? data)
{
    public Result Code { get; } = code;

    public Intent? Data { get; } = data;
}

public abstract partial class FujuActivity
{
    private readonly Dictionary<int, TaskCompletionSource<ActivityAnswer>> _pendingResults = [];
    private int _lastRequestCode;

    /// <summary>
    /// Starts an activity for its result, such as the system's document picker. Cancelling the token finishes the
    /// activity, as if the user had backed out of it, and answers <see cref="Result.Canceled"/>.
    /// </summary>
    /// <exception cref="ActivityNotFoundException">No activity handles the intent.</exception>
    internal Task<ActivityAnswer> StartForResult(Intent intent, CancellationToken cancellationToken)
    {
        // Request codes are 16 bits, which some of the system's paths assume.
        int requestCode = _lastRequestCode = (_lastRequestCode % 0xFFFF) + 1;
        var answer = new TaskCompletionSource<ActivityAnswer>(TaskCreationOptions.RunContinuationsAsynchronously);
        StartActivityForResult(intent, requestCode);
        _pendingResults[requestCode] = answer;
        if (cancellationToken.CanBeCanceled)
        {
            // Registered after the start, so that a token already cancelled finishes the activity just started.
            CancellationTokenRegistration registration = cancellationToken.Register(() => RunOnUiThread(() => Finish(requestCode)));
            _ = answer.Task.ContinueWith(_ => registration.Dispose(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        return answer.Task;
    }

    private void Finish(int requestCode)
    {
        if (!_pendingResults.Remove(requestCode, out TaskCompletionSource<ActivityAnswer>? answer))
            return;
        FinishActivity(requestCode);
        answer.TrySetResult(new ActivityAnswer(Result.Canceled, null));
    }

    /// <inheritdoc/>
    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (_pendingResults.Remove(requestCode, out TaskCompletionSource<ActivityAnswer>? answer))
        {
            answer.TrySetResult(new ActivityAnswer(resultCode, data));
            return;
        }

        base.OnActivityResult(requestCode, resultCode, data);
    }

    /// <summary>Answers every activity still started for a result as cancelled: this activity is going.</summary>
    private void CancelPendingResults()
    {
        foreach (TaskCompletionSource<ActivityAnswer> answer in _pendingResults.Values)
            answer.TrySetResult(new ActivityAnswer(Result.Canceled, null));
        _pendingResults.Clear();
    }
}
