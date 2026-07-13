using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md train 1.0: `debtlens-mcp` `get_consumers` - every direct incoming edge onto a node, the static "who references this" question an agent needs before touching a symbol.</summary>
public sealed class ConsumersUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<ConsumersResult> ExecuteAsync(ConsumersRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new ConsumersResult(false, false, []);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        var nodeFound = graph.Nodes.Any(n => n.Id == request.NodeId);
        var consumers = graph.Edges
            .Where(e => e.To == request.NodeId)
            .Select(e => new ConsumerView(e.From, e.Kind, e.Certainty))
            .Distinct()
            .OrderBy(c => c.NodeId, StringComparer.Ordinal)
            .ToList();

        return new ConsumersResult(true, nodeFound, consumers);
    }
    #pragma warning restore CA1822
}
