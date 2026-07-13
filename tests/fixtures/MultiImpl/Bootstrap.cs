using Microsoft.Extensions.DependencyInjection;

namespace MultiImpl;

// Top-level statement bodies in Program.cs aren't walked by OperationWalker (calls/creations there
// never become graph edges) - moved here so `new FileAuditLogger()` (RTA marker) and the
// GetRequiredService<IClock>() service-locator call actually land in the graph.
public static class Bootstrap
{
    public static void Run(IServiceProvider provider, AuditingService auditing)
    {
        _ = new FileAuditLogger();
        auditing.RecordBroadcast("hello");

        var clock = provider.GetRequiredService<IClock>();
        Console.WriteLine(clock.GetUtcNow());
    }
}
