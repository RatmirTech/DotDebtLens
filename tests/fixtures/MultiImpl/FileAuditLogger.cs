namespace MultiImpl;

public sealed class FileAuditLogger : IAuditLogger
{
    public void Log(string message) => Console.WriteLine($"audit: {message}");
}
