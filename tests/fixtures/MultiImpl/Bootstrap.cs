using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace MultiImpl;

// Top-level statement bodies in Program.cs aren't walked by OperationWalker (calls/creations there
// never become graph edges) - moved here so `new FileAuditLogger()` (RTA marker) and the
// GetRequiredService<IClock>() service-locator call actually land in the graph.
public static class Bootstrap
{
    public static async Task RunAsync(IServiceProvider provider, AuditingService auditing, IMediator mediator)
    {
        _ = new FileAuditLogger();
        auditing.RecordBroadcast("hello");

        var clock = provider.GetRequiredService<IClock>();
        Console.WriteLine(clock.GetUtcNow());

        // TODO: replace with a real health check once the ops runbook lands (task 41).
        await mediator.Send(new PingRequest());
        await mediator.Publish(new PingedNotification());
    }
}
