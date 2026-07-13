using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.2: footprint of one package (who actually calls into it) plus a layered
/// removal plan - types with no in-scope dependents come first, so tackling a layer at a time never
/// leaves a half-migrated type calling one that's already gone. A whole type-level cycle (from the
/// persisted components.json) must move together, so it collapses into a single layer.
/// </summary>
public sealed class PackageImpactUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<PackageImpactResult> ExecuteAsync(PackageImpactRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new PackageImpactResult(false, false, request.PackageId, null, false, [], 0, [], [], []);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        var package = graph.Packages.FirstOrDefault(p => string.Equals(p.Id, request.PackageId, StringComparison.OrdinalIgnoreCase));
        if (package is null)
        {
            return new PackageImpactResult(true, false, request.PackageId, null, false, [], 0, [], [], []);
        }

        var packageNodeId = SymbolIdGenerator.GetPackageId(package.Id);
        var nodesById = graph.Nodes.GroupBy(n => n.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var usageSites = graph.Edges
            .Where(e => e.Kind == EdgeKind.UsesPackage && e.To == packageNodeId)
            .ToList();

        var callSites = new List<PackageUsageSiteView>();
        var typeSites = new List<PackageUsageSiteView>();
        var affectedTypeIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var edge in usageSites)
        {
            if (!nodesById.TryGetValue(edge.From, out var node))
            {
                continue;
            }

            var view = new PackageUsageSiteView(node.Id, node.Kind, node.Project, edge.Site?.File, edge.Site?.Line);
            if (node.Kind == NodeKind.Type)
            {
                typeSites.Add(view);
                affectedTypeIds.Add(node.Id);
            }
            else
            {
                callSites.Add(view);
                if (node.DeclaringType is not null)
                {
                    affectedTypeIds.Add(node.DeclaringType);
                }
            }
        }

        var layers = ComputeRemovalLayers(graph, affectedTypeIds);

        return new PackageImpactResult(
            true, true, package.Id, package.Version, package.Transitive, package.Projects, package.UsageCount,
            callSites.OrderBy(s => s.NodeId, StringComparer.Ordinal).ToList(),
            typeSites.OrderBy(s => s.NodeId, StringComparer.Ordinal).ToList(),
            layers);
    }
    #pragma warning restore CA1822

    /// <summary>Kahn's algorithm over the type-level `calls` DAG, restricted to <paramref name="scopeTypeIds"/>, peeling off types with no remaining in-scope outgoing call each round - each round is one removal layer.</summary>
    private static List<IReadOnlyList<string>> ComputeRemovalLayers(ClfgGraph graph, HashSet<string> scopeTypeIds)
    {
        if (scopeTypeIds.Count == 0)
        {
            return [];
        }

        var superNodeOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var component in graph.Components.Where(c => c.Level == ComponentLevel.Type))
        {
            foreach (var member in component.Members)
            {
                superNodeOf[member] = component.Id;
            }
        }

        string SuperNodeOf(string typeId) => superNodeOf.TryGetValue(typeId, out var s) ? s : typeId;

        // Roslyn's synthesized top-level Main id can collide across projects (see docs/limitations.md);
        // GroupBy+First tolerates the duplicate rather than throwing on ToDictionary.
        var methodToType = graph.Nodes
            .Where(n => n.Kind == NodeKind.Method && n.DeclaringType is not null)
            .GroupBy(n => n.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().DeclaringType!, StringComparer.Ordinal);

        var scope = scopeTypeIds.Select(SuperNodeOf).ToHashSet(StringComparer.Ordinal);
        var outgoing = scope.ToDictionary(s => s, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);

        foreach (var edge in graph.Edges.Where(e => e.Kind == EdgeKind.Calls))
        {
            if (!methodToType.TryGetValue(edge.From, out var fromType) || !methodToType.TryGetValue(edge.To, out var toType))
            {
                continue;
            }

            var fromSuper = SuperNodeOf(fromType);
            var toSuper = SuperNodeOf(toType);
            if (fromSuper == toSuper || !scope.Contains(fromSuper) || !scope.Contains(toSuper))
            {
                continue;
            }

            outgoing[fromSuper].Add(toSuper);
        }

        var remaining = new HashSet<string>(scope, StringComparer.Ordinal);
        var layers = new List<IReadOnlyList<string>>();

        while (remaining.Count > 0)
        {
            var ready = remaining.Where(s => !outgoing[s].Any(t => remaining.Contains(t))).OrderBy(s => s, StringComparer.Ordinal).ToList();
            if (ready.Count == 0)
            {
                // Shouldn't happen (every within-scope cycle was already collapsed to a single
                // super-node above) - break rather than loop forever if it somehow does.
                ready = remaining.OrderBy(s => s, StringComparer.Ordinal).ToList();
            }

            layers.Add(ready.SelectMany(s => graph.Components.FirstOrDefault(c => c.Id == s)?.Members ?? [s]).OrderBy(m => m, StringComparer.Ordinal).ToList());
            foreach (var done in ready)
            {
                remaining.Remove(done);
            }
        }

        return layers;
    }
}
