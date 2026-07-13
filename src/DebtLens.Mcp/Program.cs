using DebtLens.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DebtLens.Mcp;

/// <summary>
/// ROADMAP-post-mvp.md train 1.0: local MCP server over a `debtlens analyze` output - no network
/// calls, no Roslyn Workspace, read-only over whatever clfg.zip/changeset.json the caller points it
/// at (same offline/read-only posture as the CLI itself, skill invariant I-2). stdio transport only
/// (the standard local-tool shape) - stdout is reserved for the MCP protocol stream, so logging goes
/// to stderr.
/// </summary>
internal static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

        builder.Services.AddDebtLensApplication();
        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithToolsFromAssembly();

        await builder.Build().RunAsync().ConfigureAwait(false);
    }
}
