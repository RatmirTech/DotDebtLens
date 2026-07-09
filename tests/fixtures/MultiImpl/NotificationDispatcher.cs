namespace MultiImpl;

public sealed class NotificationDispatcher(IEnumerable<INotifier> notifiers)
{
    public void Broadcast(string message)
    {
        foreach (var notifier in notifiers)
        {
            notifier.Send(message);
        }
    }
}
