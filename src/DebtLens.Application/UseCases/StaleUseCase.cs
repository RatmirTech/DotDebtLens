using DebtLens.Formats.Clfg;
using DebtLens.Reachability;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.4: `stale` - re-evaluates DL0006 on demand against whatever evidence the report currently carries (useful after `import-usage`/`merge-annotations` enrich a report that was originally analyzed before any evidence existed).</summary>
public sealed class StaleUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<StaleResult> ExecuteAsync(StaleRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new StaleResult(false, []);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        // Roslyn's synthesized top-level Main id can collide across projects (see docs/limitations.md);
        // GroupBy+First tolerates the duplicate rather than throwing on ToDictionary.
        var routeByNodeId = graph.Entrypoints
            .GroupBy(e => e.Node, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Route, StringComparer.Ordinal);

        var findings = StalenessEngine.ComputeStaleEndpoints(graph)
            .Select(f => new StaleEndpointView(f.Node.Id, routeByNodeId.GetValueOrDefault(f.Node.Id), f.Reasons))
            .ToList();

        return new StaleResult(true, findings);
    }
    #pragma warning restore CA1822
}
