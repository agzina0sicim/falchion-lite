namespace Falchion.App.Services;

public enum NotificationKind
{
    Info,
    Warning,
    Error
}

public interface INotificationService
{
    void ShowNotification(string title, string message, NotificationKind kind = NotificationKind.Info);
}

internal sealed class NullNotificationService : INotificationService
{
    public static readonly NullNotificationService Instance = new();

    public void ShowNotification(string title, string message, NotificationKind kind = NotificationKind.Info)
    {
    }
}
