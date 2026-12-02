namespace Fuju;

/// <summary>Closing a window as a conversation: <see cref="Window.CanClose"/> and <see cref="Window.CanCloseAsync"/>.</summary>
/// <remarks>
/// A window without either keeps none of this: the host calls the abstract <see cref="CloseQuestion"/>, which only the
/// two properties' setters create, and the task-returning paths are reached only from them and from code that closes
/// a window or quits.
/// </remarks>
public sealed partial class WindowHost
{
    private static Task<bool>? s_yes;

    /// <summary>A completed task whose result is <see langword="true"/>.</summary>
    internal static Task<bool> Yes => s_yes ??= Task.FromResult(true);

    /// <summary>
    /// Asks the window's <see cref="Window.CanClose"/> or <see cref="Window.CanCloseAsync"/> whether it may close, without
    /// closing it: <see langword="true"/> at once for a window without either, or that is closed already.
    /// </summary>
    internal Task<bool> AskToClose() => _closed || _description.Closing is not { } question ? Yes : question.Ask(this);

    /// <summary>Asks whether the window may close and closes it if so; see <see cref="AppWindow.Close"/>.</summary>
    internal Task<bool> RequestClose()
    {
        if (_closed)
            return Yes;
        Task<bool> answer = AskToClose();
        if (answer.IsCompletedSuccessfully)
        {
            if (answer.Result)
                Close();
            return answer;
        }

        CloseWhenAgreed(this, answer);
        return answer;
    }

    /// <summary>
    /// Closes the window on the UI thread once <paramref name="answer"/> is yes. Through the dispatcher's own context,
    /// not an <c>await</c>, so that it runs whatever context the asking code had and whatever scope has gone since.
    /// </summary>
    private static void CloseWhenAgreed(WindowHost host, Task<bool> answer) =>
        UIDispatcher.WhenDone(answer, null, PendingClose.Callback, new PendingClose(host, answer));

    private sealed class PendingClose(WindowHost host, Task<bool> answer)
    {
        // Here rather than on the host, whose static constructor would keep it in every application.
        public static readonly SendOrPostCallback Callback = static state => ((PendingClose)state!).Answered();

        public void Answered()
        {
            if (answer.IsCompletedSuccessfully)
            {
                if (answer.Result && !host.IsClosed)
                    host.Close();
            }
            else if (answer.IsFaulted)
            {
                AsyncErrors.Report(answer.Exception!.InnerExceptions.Count == 1 ? answer.Exception.InnerExceptions[0] : answer.Exception);
            }

            // Cancelled: the window's scope went (it closed some other way) or the question was cancelled; it stays as it is.
        }
    }

    /// <summary>What is asked before a window closes; see <see cref="Window.CanClose"/>.</summary>
    internal abstract class CloseQuestion
    {
        /// <summary>The user or the system asked to close the window: closes it if the answer is yes, now or later.</summary>
        public abstract void OnCloseRequested(WindowHost host);

        /// <summary>Asks; the result says whether the window may close. Does not close it.</summary>
        public abstract Task<bool> Ask(WindowHost host);

        /// <summary>
        /// A window asking this opened: quitting through the system now asks too. An instance member, so that it (and the
        /// quit route and task code it reaches) is kept only where a question is created.
        /// </summary>
        public void Opened(WindowHost host) => App.OnCloseQuestionOpened(host);
    }

    /// <summary><see cref="Window.CanClose"/>.</summary>
    internal sealed class SyncCloseQuestion(Func<bool> question) : CloseQuestion
    {
        public Func<bool> Question => question;

        public override void OnCloseRequested(WindowHost host)
        {
            if (AskNow(host))
                host.Close();
        }

        public override Task<bool> Ask(WindowHost host) => AskNow(host) ? Yes : Task.FromResult(false);

        private bool AskNow(WindowHost host)
        {
            Scope.Activation activation = host.RootScope.Enter();
            WindowHost? outer = EnterHandling(host);
            try
            {
                return question();
            }
            finally
            {
                ExitHandling(outer);
                Scope.Exit(activation);
            }
        }
    }

    /// <summary><see cref="Window.CanCloseAsync"/>.</summary>
    internal sealed class AsyncCloseQuestion(Func<Task<bool>> question) : CloseQuestion
    {
        private WindowHost? _askingFor;
        private Task<bool>? _asking;

        public Func<Task<bool>> Question => question;

        public override void OnCloseRequested(WindowHost host)
        {
            Task<bool> answer = Ask(host);
            if (answer.IsCompleted)
            {
                if (answer.IsCompletedSuccessfully && answer.Result)
                    host.Close();
                else if (answer.IsFaulted)
                    AsyncErrors.Report(answer.Exception!.InnerExceptions.Count == 1 ? answer.Exception.InnerExceptions[0] : answer.Exception);
                return;
            }

            CloseWhenAgreed(host, answer);
        }

        public override Task<bool> Ask(WindowHost host)
        {
            if (_asking is { IsCompleted: false } asking && _askingFor == host)
                return asking; // Asked again while the question is up: the same answer.

            // In the window's scope, so that the question's dialog belongs to the window and its awaits resume there.
            Scope.Activation activation = host.RootScope.Enter();
            WindowHost? outer = EnterHandling(host);
            Task<bool> answer;
            try
            {
                answer = question() ?? throw new InvalidOperationException("CanCloseAsync returned null.");
            }
            finally
            {
                ExitHandling(outer);
                Scope.Exit(activation);
            }

            _askingFor = host;
            _asking = answer;
            return answer;
        }
    }
}
