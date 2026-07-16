using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;

namespace DebtLens.Analysis.Graph;

/// <summary>
/// Condenses the `calls` subgraph into method/type/project-level strongly-connected components
/// (ROADMAP-post-mvp.md 0.2 item 4). Only method-level self-recursion and intra-group calls are
/// dropped before running Tarjan - everything else about "is this a cycle" is exactly what mutual
/// reachability means. A component with fewer than 2 members is never a cycle and is never emitted,
/// at any level - a lone recursive method is normal control flow, not architectural debt.
/// </summary>
public static class SccComputer
{
    public static IReadOnlyList<Component> Compute(ClfgGraph graph)
    {
        var callEdges = graph.Edges.Where(e => e.Kind == EdgeKind.Calls).ToList();

        var methodComponents = FindDeterministicComponents(BuildAdjacency(callEdges, from => from, to => to), ComponentLevel.Method, "C:method#");

        // Roslyn's synthesized top-level Main id can collide across projects (see docs/limitations.md
        // - it carries no project/assembly qualifier); GroupBy+First tolerates the duplicate the same
        // way ReachabilityEngine/FlowUseCase already do, rather than throwing on ToDictionary.
        var methodToType = graph.Nodes
            .Where(n => n.Kind == NodeKind.Method && n.DeclaringType is not null)
            .GroupBy(n => n.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().DeclaringType!, StringComparer.Ordinal);
        var typeComponents = FindDeterministicComponents(
            BuildCondensedAdjacency(callEdges, methodToType), ComponentLevel.Type, "C:type#");

        var methodToProject = graph.Nodes
            .Where(n => n.Kind == NodeKind.Method && n.Project is not null)
            .GroupBy(n => n.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => SymbolIdGenerator.GetProjectId(g.First().Project!), StringComparer.Ordinal);
        var projectComponents = FindDeterministicComponents(
            BuildCondensedAdjacency(callEdges, methodToProject), ComponentLevel.Project, "C:project#");

        return [.. methodComponents, .. typeComponents, .. projectComponents];
    }

    private static Dictionary<string, List<string>> BuildAdjacency(
        IEnumerable<Edge> edges, Func<string, string> mapFrom, Func<string, string> mapTo)
    {
        var adjacency = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            var from = mapFrom(edge.From);
            var to = mapTo(edge.To);
            if (string.Equals(from, to, StringComparison.Ordinal))
            {
                continue; // self-recursion isn't an architectural cycle worth reporting.
            }

            if (!adjacency.TryGetValue(from, out var list))
            {
                list = [];
                adjacency[from] = list;
            }

            list.Add(to);
        }

        return adjacency;
    }

    private static Dictionary<string, List<string>> BuildCondensedAdjacency(
        IReadOnlyList<Edge> callEdges, Dictionary<string, string> methodToGroup)
    {
        var adjacency = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var edge in callEdges)
        {
            if (!methodToGroup.TryGetValue(edge.From, out var fromGroup) || !methodToGroup.TryGetValue(edge.To, out var toGroup) ||
                string.Equals(fromGroup, toGroup, StringComparison.Ordinal))
            {
                continue;
            }

            if (!adjacency.TryGetValue(fromGroup, out var list))
            {
                list = [];
                adjacency[fromGroup] = list;
            }

            list.Add(toGroup);
        }

        return adjacency;
    }

    /// <summary>Tarjan's own traversal order depends on dictionary/hashset iteration, which C# never contracts to be stable - normalize by sorting members, then sorting components by their (now-deterministic) first member, before numbering them. IDs are therefore a pure function of graph content.</summary>
    private static List<Component> FindDeterministicComponents(Dictionary<string, List<string>> adjacency, string level, string idPrefix)
    {
        var sortedComponents = TarjanScc.FindComponents(adjacency)
            .Where(c => c.Count >= 2)
            .Select(c => (IReadOnlyList<string>)c.OrderBy(m => m, StringComparer.Ordinal).ToList())
            .OrderBy(c => c[0], StringComparer.Ordinal)
            .ToList();

        return sortedComponents
            .Select((members, i) => new Component($"{idPrefix}{i}", level, members))
            .ToList();
    }
}
