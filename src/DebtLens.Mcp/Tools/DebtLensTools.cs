using System.ComponentModel;
using System.Text.Json;
using DebtLens.Application.UseCases;
using ModelContextProtocol.Server;

namespace DebtLens.Mcp.Tools;

/// <summary>
/// ROADMAP-post-mvp.md train 1.0 tool surface: `get_change_set`/`get_flow`/`get_consumers`/
/// `get_migration_plan`/`get_context_pack`/`verify_change_set`. Every tool takes an `inputPath`
/// pointing at a local `debtlens analyze` output directory (or clfg.zip file) - never a URL, never a
/// live Roslyn workspace. Results are returned as JSON text (the MCP client is an LLM agent, not a
/// human terminal, so there is no Spectre.Console table rendering here - see CLI commands for that).
/// </summary>
[McpServerToolType]
public static class DebtLensTools
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    [McpServerTool(Name = "get_change_set"), Description("Reads a changeset.json produced by `debtlens obsolete-cascade` - the set of symbols proposed for [Obsolete], never a mutation of source files.")]
    public static async Task<string> GetChangeSet(ApplyUseCase useCase, [Description("Path to changeset.json")] string changesetPath, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(new ApplyRequest(changesetPath), cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_flow"), Description("Returns the execution chain from an entry point (node ID, HTTP route, or unambiguous symbol name) to its leaves, including DI resolutions and branch conditions.")]
    public static async Task<string> GetFlow(
        FlowUseCase useCase,
        [Description("debtlens analyze output directory or clfg.zip path")] string inputPath,
        [Description("Entry point: node ID, 'VERB /route', or a symbol name")] string entry,
        [Description("Max hops from the entry point; 0 = to the leaves")] int depth,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(new FlowRequest(inputPath, entry, depth), cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_consumers"), Description("Lists every node with a direct edge onto the given node ID - the static 'who references this' check before touching a symbol.")]
    public static async Task<string> GetConsumers(
        ConsumersUseCase useCase,
        [Description("debtlens analyze output directory or clfg.zip path")] string inputPath,
        [Description("Node ID to find consumers of, e.g. 'Shop.Core!M:Shop.Core.IOrderService.Get(System.Guid)'")] string nodeId,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(new ConsumersRequest(inputPath, nodeId), cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_migration_plan"), Description("Monte Carlo (Beta-PERT) effort estimate for a change-set against a rates file and work profile - P50/P80 hours and weeks, never a single point number.")]
    public static async Task<string> GetMigrationPlan(
        EstimateUseCase useCase,
        [Description("Work profile name, e.g. 'default' or 'document-to-relational'")] string profile,
        [Description("Path to a changeset.json or a plain {category: count} JSON file")] string scopePath,
        [Description("Path to a rates.json (three-point hourly rates per category)")] string ratesPath,
        [Description("Number of people available")] double? capacityPeople,
        [Description("Hours per person per week")] double? capacityHoursPerPersonPerWeek,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(
            new EstimateRequest(profile, scopePath, ratesPath, Samples: 10_000, capacityPeople, capacityHoursPerPersonPerWeek, Seed: null),
            cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "get_context_pack"), Description("Self-contained context for a change-set: invariants (1-hop static edges at the change boundary), affected tests, and a Jira-ready draft - everything an agent or human needs to review the change without re-opening the solution.")]
    public static async Task<string> GetContextPack(
        AiReportUseCase useCase,
        [Description("debtlens analyze output directory or clfg.zip path")] string inputPath,
        [Description("Path to changeset.json")] string changesetPath,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(new AiReportRequest(inputPath, changesetPath), cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    [McpServerTool(Name = "verify_change_set"), Description("Re-checks every changeset.json entry against the CURRENT report - flags any node ID that no longer exists (renamed/deleted/re-analyzed) before an agent acts on a possibly-stale changeset.")]
    public static async Task<string> VerifyChangeSet(
        VerifyChangeSetUseCase useCase,
        [Description("debtlens analyze output directory or clfg.zip path")] string inputPath,
        [Description("Path to changeset.json")] string changesetPath,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(new VerifyChangeSetRequest(inputPath, changesetPath), cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Serialize(result, JsonOptions);
    }
}
