using Android.Content;
using Android.Content.PM;

namespace Fuju.Android;

/// <summary>
/// Android's runtime permissions: what the application holds, and the questions it asks through its activities, one
/// at a time for the whole process.
/// </summary>
/// <remarks>
/// <para>
/// <b>Asking.</b> An activity shows one permission question at a time, and answers a second asked meanwhile with empty
/// results; so every question of the process (a <see cref="SystemPermission"/>'s, the notifications' own) waits in
/// one queue and is asked through the activity in front when its turn comes, with one request code. The answer arrives
/// in <see cref="FujuActivity.OnRequestPermissionsResult"/>. Empty results mean the question was dismissed (the
/// activity was recreated, another question was in the way): nothing was answered. An activity destroyed while it asks
/// answers nothing either, and the next question goes to the activity in front then.
/// </para>
/// <para>
/// <b>The status.</b> A permission the system grants is granted. One it does not is not determined until the
/// application has asked for it and the user has answered, and denied from then on: Android does not say whether it
/// asked, so the application remembers each name it has had an answer for (in its own preferences, which go with the
/// application's data). After a first refusal the system shows the question once more; after the second it answers at
/// once without asking, until the user changes the permission in the system's settings.
/// </para>
/// </remarks>
internal static class AndroidPermissions
{
    /// <summary>The request code of every permission question, in the 16 bits an activity's request codes have.</summary>
    internal const int RequestCode = 0x4650;

    private sealed class Question(string[] names, Func<FujuActivity?> activity)
    {
        public string[] Names { get; } = names;

        public Func<FujuActivity?> Activity { get; } = activity;

        public TaskCompletionSource<bool> Answered { get; } = new(); // Completed on the main thread, continuations inline.
    }

    private static readonly Queue<Question> s_waiting = new();
    private static Question? s_asking;
    private static FujuActivity? s_askingActivity;
    private static ISharedPreferences? s_answered;

    /// <summary>
    /// Asks for <paramref name="names"/> through the activity in front when the question's turn comes; completes on the
    /// main thread with whether the user answered (<see langword="false"/> where the question was dismissed or no
    /// activity could ask). Main thread.
    /// </summary>
    /// <param name="names">The permissions, asked together.</param>
    /// <param name="activity">The activity to ask through when the turn comes, or null where there is none.</param>
    internal static Task<bool> Ask(string[] names, Func<FujuActivity?> activity)
    {
        var question = new Question(names, activity);
        s_waiting.Enqueue(question);
        if (s_asking is null)
            AskNext();
        return question.Answered.Task;
    }

    /// <summary>Whether any of the permissions is granted; otherwise whether the user has answered for one.</summary>
    internal static PermissionStatus Query(Context context, IReadOnlyList<string> names)
    {
        bool answered = false;
        for (int i = 0; i < names.Count; i++)
        {
            if (context.CheckSelfPermission(names[i]) == Permission.Granted)
                return PermissionStatus.Granted;
            answered |= Answered(context).GetBoolean(names[i], false);
        }

        return answered ? PermissionStatus.Denied : PermissionStatus.NotDetermined;
    }

    /// <summary>The answer to a question, from <see cref="FujuActivity.OnRequestPermissionsResult"/>.</summary>
    internal static void OnResult(FujuActivity activity, int requestCode, string[] permissions, Permission[] results)
    {
        if (requestCode != RequestCode || s_asking is not { } question || !ReferenceEquals(activity, s_askingActivity))
            return;
        s_asking = null;
        s_askingActivity = null;
        bool answered = results.Length > 0;
        if (answered)
        {
            using ISharedPreferencesEditor editor = Answered(activity).Edit()!;
            foreach (string name in permissions)
                editor.PutBoolean(name, true);
            editor.Apply();
        }

        question.Answered.TrySetResult(answered);
        AskNext();
    }

    /// <summary>An activity is going: a question it shows is answered as dismissed, and the next goes to another.</summary>
    internal static void OnDestroyed(FujuActivity activity)
    {
        if (!ReferenceEquals(activity, s_askingActivity) || s_asking is not { } question)
            return;
        s_asking = null;
        s_askingActivity = null;
        question.Answered.TrySetResult(false);
        AskNext();
    }

    private static void AskNext()
    {
        while (s_waiting.TryDequeue(out Question? question))
        {
            FujuActivity? activity = question.Activity();
            if (activity is null || activity.IsFinishing || activity.IsDestroyed)
            {
                question.Answered.TrySetResult(false);
                continue;
            }

            s_asking = question;
            s_askingActivity = activity;
            activity.RequestPermissions(question.Names, RequestCode);
            return;
        }
    }

    private static ISharedPreferences Answered(Context context)
    {
        if (s_answered is not null)
            return s_answered;
        Context application = context.ApplicationContext ?? context;
        return s_answered = application.GetSharedPreferences(application.PackageName + "_permissions", FileCreationMode.Private)!;
    }
}
