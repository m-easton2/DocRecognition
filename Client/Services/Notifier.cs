namespace StratusDocRecognition.Client.Services;

public enum NotificationKind { Success, Info, Warning, Error }

/// <summary>
/// Lets any screen show a notification without knowing about the TelerikNotification component, which the main layout
/// hosts and wires up to <see cref="Shown"/>.
/// </summary>
public class Notifier
{
    public event Action<string, NotificationKind>? Shown;

    public void Show(string text, NotificationKind kind = NotificationKind.Info) => Shown?.Invoke(text, kind);
    public void Success(string text) => Show(text, NotificationKind.Success);
    public void Warning(string text) => Show(text, NotificationKind.Warning);
    public void Error(string text) => Show(text, NotificationKind.Error);
}
