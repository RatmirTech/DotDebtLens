namespace MultiImpl;

public sealed class SmsNotifier : INotifier
{
    public void Send(string message) => Console.WriteLine($"sms: {message}");
}
