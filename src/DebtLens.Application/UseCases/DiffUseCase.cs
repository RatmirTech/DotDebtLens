using DebtLens.Formats.Clfg;
using DebtLens.Reachability;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.2 item 6: `diff old.clfg new.clfg` - both graphs are already deterministic (skill §9), so a plain set-diff on node/edge identity is exact, not a heuristic.</summary>
public sealed class DiffUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<DiffResult> ExecuteAsync(DiffRequest request, CancellationToken cancellationToken)
    {
        var oldPath = ClfgInputResolver.ResolveClfgPath(request.OldInputPath);
        var newPath = ClfgInputResolver.ResolveClfgPath(request.NewInputPath);
        if (oldPath is null || newPath is null)
        {
            return new DiffResult(oldPath is not null, newPath is not null, [], [], 0, 0, [], []);
        }

        var (_, oldGraph) = await ClfgReader.ReadAsync(oldPath, cancellationToken).ConfigureAwait(false);
        var (_, newGraph) = await ClfgReader.ReadAsync(newPath, cancellationToken).ConfigureAwait(false);

        var oldNodeIds = oldGraph.Nodes.Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
        var newNodeIds = newGraph.Nodes.Select(n => n.Id).ToHashSet(StringComparer.Ordinal);

        var addedNodes = newNodeIds.Except(oldNodeIds).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var removedNodes = oldNodeIds.Except(newNodeIds).OrderBy(id => id, StringComparer.Ordinal).ToList();

        var oldEdgeKeys = oldGraph.Edges.Select(EdgeIdentity).ToHashSet(StringComparer.Ordinal);
        var newEdgeKeys = newGraph.Edges.Select(EdgeIdentity).ToHashSet(StringComparer.Ordinal);

        var addedEdgeCount = newEdgeKeys.Except(oldEdgeKeys, StringComparer.Ordinal).Count();
        var removedEdgeCount = oldEdgeKeys.Except(newEdgeKeys, StringComparer.Ordinal).Count();

        var oldDeadIds = ReachabilityEngine.Compute(oldGraph, "auto").DeadCode.Select(f => f.Node.Id).ToHashSet(StringComparer.Ordinal);
        var newDeadIds = ReachabilityEngine.Compute(newGraph, "auto").DeadCode.Select(f => f.Node.Id).ToHashSet(StringComparer.Ordinal);

        var newlyDead = newDeadIds.Except(oldDeadIds).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var noLongerDead = oldDeadIds.Except(newDeadIds).OrderBy(id => id, StringComparer.Ordinal).ToList();

        return new DiffResult(true, true, addedNodes, removedNodes, addedEdgeCount, removedEdgeCount, newlyDead, noLongerDead);
    }
    #pragma warning restore CA1822

    /// <summary>From+To+Kind+Site identifies "the same edge" across two runs - Conditions/ViaDi/Certainty can shift without the edge itself being a different fact, so they're deliberately excluded from identity.</summary>
    private static string EdgeIdentity(DebtLens.Core.Graph.Edge edge) =>
        $"{edge.From}{edge.To}{edge.Kind}{edge.Site?.File}{edge.Site?.Line}";
}
