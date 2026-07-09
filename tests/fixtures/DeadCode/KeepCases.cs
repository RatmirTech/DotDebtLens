using Microsoft.Extensions.Hosting;

namespace DeadCode;

// Keep case: only ever named via typeof() in Program.cs -> keptBy:nameof, not high confidence.
internal sealed class KeptByTypeofCase
{
    public void Do()
    {
    }
}

public interface IKeptByDiService
{
    void Act();
}

// Keep case: registered in DI (Program.cs), never called directly -> keptBy:di, not high confidence.
internal sealed class KeptByDiImpl : IKeptByDiService
{
    public void Act()
    {
    }
}

// Keep case: implements a framework interface, never instantiated directly -> keptBy:framework.
internal sealed class KeptByFrameworkService : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
