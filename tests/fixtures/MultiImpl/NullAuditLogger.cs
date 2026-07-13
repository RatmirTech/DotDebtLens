namespace MultiImpl;

// Never instantiated anywhere in this fixture - stays certainty:cha, unlike FileAuditLogger (certainty:rta).
public sealed class NullAuditLogger : IAuditLogger
{
    public void Log(string message)
    {
    }
}
