using DebtLens.Core.Graph;

namespace DebtLens.Reachability;

/// <summary>
/// Skill §Reachability: backward-reachability BFS from roots along calls/reads/writes/references
/// edges (viaDi/dispatch:any edges already carry EdgeKind.Calls, so no separate handling is needed);
/// a node reachable only from test-kind roots is `reachableOnlyFromTests`, not dead. Confidence is
/// computed only for nodes that end up in the `unreachable` set for the chosen `--roots` selection.
///
/// Only Type/Method/Property/Field/Endpoint nodes are dead-code candidates - Project/Namespace/
/// Package are structural, not code, and were never in scope for "недостижимый код".
/// </summary>
public static class ReachabilityEngine
{
    private static readonly string[] DeadCodeCandidateKinds =
        [NodeKind.Type, NodeKind.Method, NodeKind.Property, NodeKind.Field, NodeKind.Endpoint];

    public static ReachabilityResult Compute(ClfgGraph graph, string roots)
    {
        // Roslyn's synthesized top-level Main id can collide across projects (see docs/limitations.md);
        // tolerate the duplicate the same way FlowUseCase does rather than throwing on ToDictionary.
        var nodesById = graph.Nodes
            .GroupBy(n => n.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var adjacency = graph.Edges
            .GroupBy(e => e.From, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(e => e.To).Distinct(StringComparer.Ordinal).ToList());

        var incomingCounts = graph.Edges
            .GroupBy(e => e.To, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count());

        var selectedEntrypoints = SelectRoots(graph.Entrypoints, roots);
        var nonTestRootIds = selectedEntrypoints.Where(e => e.Kind != EntrypointKind.Test).Select(e => e.Node).Distinct(StringComparer.Ordinal).ToList();
        var testRootIds = selectedEntrypoints.Where(e => e.Kind == EntrypointKind.Test).Select(e => e.Node).Distinct(StringComparer.Ordinal).ToList();

        var reachableFromNonTest = Bfs(nonTestRootIds, adjacency);
        var reachableFromAll = Bfs([.. nonTestRootIds, .. testRootIds], adjacency);

        var reachableOnlyFromTests = reachableFromAll
            .Except(reachableFromNonTest, StringComparer.Ordinal)
            .Select(id => nodesById.TryGetValue(id, out var n) ? n : null)
            .Where(n => n is not null && DeadCodeCandidateKinds.Contains(n.Kind))
            .Select(n => n!)
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToList();

        var deadCode = graph.Nodes
            .Where(n => DeadCodeCandidateKinds.Contains(n.Kind) && !reachableFromAll.Contains(n.Id))
            .Select(n => new DeadCodeFinding(n, ComputeConfidence(n, incomingCounts.GetValueOrDefault(n.Id, 0))))
            .OrderBy(f => f.Node.Id, StringComparer.Ordinal)
            .ToList();

        return new ReachabilityResult(deadCode, reachableOnlyFromTests);
    }

    private static IReadOnlyList<Entrypoint> SelectRoots(IReadOnlyList<Entrypoint> entrypoints, string roots) => roots switch
    {
        "public-api" => entrypoints.Where(e => e.Kind == EntrypointKind.PublicApi).ToList(),
        "entrypoints" => entrypoints.Where(e => e.Kind != EntrypointKind.PublicApi).ToList(),
        _ => entrypoints, // "auto": entrypoints + public API of libraries (skill §Reachability).
    };

    private static HashSet<string> Bfs(IReadOnlyList<string> roots, Dictionary<string, IReadOnlyList<string>> adjacency)
    {
        var visited = new HashSet<string>(roots, StringComparer.Ordinal);
        var queue = new Queue<string>(roots);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!adjacency.TryGetValue(current, out var neighbors))
            {
                continue;
            }

            foreach (var neighbor in neighbors)
            {
                if (visited.Add(neighbor))
                {
                    queue.Enqueue(neighbor);
                }
            }
        }

        return visited;
    }

    private static Confidence ComputeConfidence(Node node, int incomingEdgeCount)
    {
        var hasKeepTag = node.Tags.Any(t => t.StartsWith("keptBy:", StringComparison.Ordinal));
        var isPrivateOrInternal = node.Accessibility is Accessibility.Private or Accessibility.Internal;
        // A public member of a Library-kind project was tagged entrypoint:public-api by
        // EntrypointDetector regardless of --roots (skill: "public в библиотеке" bucket).
        var isPublicLibraryMember = node.Tags.Contains("entrypoint:public-api", StringComparer.Ordinal);

        if (isPrivateOrInternal && incomingEdgeCount == 0 && !hasKeepTag)
        {
            return Confidence.High;
        }

        if (node.Accessibility == Accessibility.Public && !isPublicLibraryMember && !hasKeepTag && incomingEdgeCount == 0)
        {
            return Confidence.Medium;
        }

        return Confidence.Low;
    }
}
