using DebtLens.Formats.Clfg;
using DebtLens.Reachability;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.2 item 5: `exclusive --roots ...`.</summary>
public sealed class ExclusiveUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<ExclusiveResultView> ExecuteAsync(ExclusiveRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new ExclusiveResultView(false, [], [], []);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        var knownEntrypointIds = graph.Entrypoints.Select(e => e.Node).ToHashSet(StringComparer.Ordinal);
        var unresolvedRoots = request.Roots.Where(r => !knownEntrypointIds.Contains(r)).OrderBy(r => r, StringComparer.Ordinal).ToList();

        var result = ReachabilityEngine.ComputeExclusive(graph, request.Roots);

        var nodeViews = result.ExclusiveNodes
            .Select(n =>
            {
                var site = n.Locations.Count > 0 ? n.Locations[0] : null;
                return new ExclusiveNodeView(n.Id, n.Kind, n.Project, site?.File, site?.Line);
            })
            .ToList();

        return new ExclusiveResultView(true, result.SelectedRoots, unresolvedRoots, nodeViews);
    }
    #pragma warning restore CA1822
}
