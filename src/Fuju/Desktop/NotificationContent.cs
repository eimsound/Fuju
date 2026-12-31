using Fuju.Imaging;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// What a <see cref="SystemNotification"/> shows and does: a title, a text, a picture, buttons, and the actions that run
/// when the user answers it. Described once; each system shows it in its own form.
/// </summary>
/// <remarks>
/// <para>
/// A system that shows no picture (<see cref="SystemNotification.SupportsImages"/>), or fewer buttons than there are
/// (<see cref="SystemNotification.MaximumButtons"/>), shows the notification without them and reports no error: the first
/// buttons are the ones shown. So a notification says what matters in its title and text, and whatever a button does can
/// be reached in the application as well.
/// </para>
/// </remarks>
public sealed class NotificationContent
{
    private readonly NotificationButton[] _buttons = [];

    /// <summary>Describes a notification.</summary>
    /// <param name="title">The title, a line the system shows in bold or larger.</param>
    public NotificationContent(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title;
    }

    /// <summary>The title.</summary>
    public string Title { get; }

    /// <summary>The text below the title; <see langword="null"/> (the default) or empty for none.</summary>
    public string? Body { get; init; }

    /// <summary>
    /// A picture that belongs to what the notification says (a preview, a photo, a cover), beside or below its text;
    /// <see langword="null"/> (the default) for none. The application's own icon is there already, from the system.
    /// </summary>
    /// <remarks>
    /// Read and decoded off the UI thread; the notification is shown once that is done. Only the first frame of an animated
    /// image is shown. An image that cannot be read or decoded is left out.
    /// </remarks>
    public ImageSource? Image
    {
        get;
        init
        {
            field = value;
            ImageLoader = value is null ? null : new Loader(value);
        }
    }

    /// <summary>
    /// What the picture shows, for assistive technologies; <see langword="null"/> (the default) for a picture that adds
    /// nothing to the text. Windows and Android read it.
    /// </summary>
    public string? ImageDescription { get; init; }

    /// <summary>The buttons, the most important first; none by default.</summary>
    /// <remarks>See <see cref="SystemNotification.MaximumButtons"/> for how many of them each system shows.</remarks>
    public NotificationButton[] Buttons
    {
        get => _buttons;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            for (int i = 0; i < value.Length; i++)
                ArgumentNullException.ThrowIfNull(value[i], nameof(value));
            _buttons = value;
        }
    }

    /// <summary>
    /// What runs when the user activates (clicks) the notification itself, on the UI thread in the scope of the code that
    /// showed it; <see langword="null"/> (the default) for nothing.
    /// </summary>
    public Action? Activated { get; init; }

    /// <summary>
    /// What runs when the notification is not shown, with the reason; <see langword="null"/> (the default) for nothing.
    /// See the remarks of <see cref="SystemNotification"/> for when each system refuses.
    /// </summary>
    public Action<string>? NotShown { get; init; }

    /// <summary>Loads <see cref="Image"/>. Abstract, so that an application whose notifications have no picture keeps none of its code.</summary>
    internal NotificationImageLoader? ImageLoader { get; private init; }

    private sealed class Loader(ImageSource source) : NotificationImageLoader
    {
        internal override async Task<object?> Load(IPlatform platform, IPlatformNotifications notifications)
        {
            PixelSize box = notifications.NotificationImagePixelSize;
            try
            {
                return await Task.Run(async () =>
                {
                    // The best variant there is: the box is in the pixels of no particular display.
                    FittedImage fitted = await FittedImage.Decode(source, box, scale: 4, platform, exact: true).ConfigureAwait(false);
                    return notifications.PrepareNotificationImage(fitted.Image);
                }).ConfigureAwait(true);
            }
            catch (Exception)
            {
                return null; // The notification is shown without it.
            }
        }
    }
}

/// <summary>Reads a notification's picture into the platform's form, off the UI thread.</summary>
internal abstract class NotificationImageLoader
{
    /// <summary>The picture as <see cref="IPlatformNotifications.PrepareNotificationImage"/> made it; null if it could not be read.</summary>
    internal abstract Task<object?> Load(IPlatform platform, IPlatformNotifications notifications);
}

/// <summary>A button of a <see cref="SystemNotification"/>.</summary>
public sealed class NotificationButton
{
    /// <summary>Describes a button.</summary>
    /// <param name="text">The button's text; a word or two, since systems cut longer ones.</param>
    /// <param name="invoked">
    /// What runs when the user presses the button, on the UI thread in the scope of the code that showed the notification;
    /// <see langword="null"/> for a button that only dismisses the notification.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty.</exception>
    public NotificationButton(string text, Action? invoked = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Text = text;
        Invoked = invoked;
    }

    /// <summary>The button's text.</summary>
    public string Text { get; }

    /// <summary>What runs when the user presses the button; <see langword="null"/> for nothing.</summary>
    public Action? Invoked { get; }

    /// <summary>
    /// Whether the system brings the application to the front for the button, as it does for a click on the notification;
    /// <see langword="false"/> by default: the action runs where the application is, in the background if it is there.
    /// </summary>
    /// <remarks>
    /// Set it for a button whose action shows something. macOS, iOS and Android bring the application forward by
    /// themselves then, and a phone lets an application come forward in no other way. On Windows and Linux a click brings
    /// nothing forward by itself: there, as for the notification's own <see cref="NotificationContent.Activated"/>, the
    /// action activates the window it wants (<see cref="AppWindow.Activate"/>), which the system lets it do.
    /// </remarks>
    public bool OpensApplication { get; init; }
}
