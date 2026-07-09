namespace MultiImpl;

public sealed class EmailNotifier : INotifier
{
    public void Send(string message) => Console.WriteLine($"email: {message}");
}
