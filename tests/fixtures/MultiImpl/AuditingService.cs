namespace MultiImpl;

public sealed class AuditingService(IAuditLogger logger)
{
    public void RecordBroadcast(string message) => logger.Log(message);
}
