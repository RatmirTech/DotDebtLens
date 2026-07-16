namespace MultiImpl;

// No DI registration anywhere for this interface - InterfaceDispatchLinker falls back to
// class-hierarchy analysis, graded certainty rta (FileAuditLogger, instantiated via `new` in
// Program.cs) vs cha (NullAuditLogger, never instantiated anywhere).
public interface IAuditLogger
{
    void Log(string message);
}
