using DebtLens.Core.Graph;
using Microsoft.CodeAnalysis;

namespace DebtLens.Analysis.Walkers;

/// <summary>
/// Orchestrates SymbolWalker/OperationWalker across all loaded projects. Skill §Walkers:
/// "Parallel.ForEachAsync по проектам, каждый пишет в свой per-project буфер (List без локов), merge
/// после" - semantic models must not be shared across threads, so each project gets its own
/// Compilation/SemanticModel instances (which they already have, one per Roslyn Project).
/// </summary>
public static class GraphBuilder
{
    public static async Task<ClfgGraph> BuildAsync(
        IReadOnlyList<(string ProjectName, Compilation Compilation)> loadedProjects,
        string solutionDirectory,
        CancellationToken cancellationToken)
    {
        var perProjectNodes = new List<Node>[loadedProjects.Count];
        var perProjectEdges = new List<Edge>[loadedProjects.Count];

        await Parallel.ForEachAsync(
            Enumerable.Range(0, loadedProjects.Count),
            new ParallelOptions { CancellationToken = cancellationToken },
            (index, ct) =>
            {
                var (projectName, compilation) = loadedProjects[index];
                var nodes = new List<Node>();
                var edges = new List<Edge>();

                foreach (var (node, symbol) in SymbolWalker.WalkSymbols(compilation, projectName, solutionDirectory))
                {
                    ct.ThrowIfCancellationRequested();
                    nodes.Add(node);

                    if (node.Kind is NodeKind.Method or NodeKind.Property or NodeKind.Field)
                    {
                        edges.AddRange(OperationWalker.Walk(symbol, node.Id, compilation, solutionDirectory));
                    }
                }

                perProjectNodes[index] = nodes;
                perProjectEdges[index] = edges;
                return ValueTask.CompletedTask;
            }).ConfigureAwait(false);

        var allNodes = perProjectNodes.SelectMany(n => n).ToList();
        var allEdges = perProjectEdges.SelectMany(e => e).ToList();

        return new ClfgGraph(allNodes, allEdges, [], [], []);
    }
}
