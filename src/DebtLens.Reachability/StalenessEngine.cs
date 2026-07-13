using DebtLens.Core.Graph;

namespace DebtLens.Reachability;

/// <summary>
/// ROADMAP-post-mvp.md 0.4: DL0006 StaleEndpoint - a conjunction of three independent, individually
/// weak signals into one strong one. An HTTP entrypoint qualifies when ALL of:
/// 1. "statically isolated": zero incoming edges from any OTHER node in the graph - nothing in the
///    codebase calls it directly, it's reachable only by being registered as a route (an ordinary
///    internal method with zero callers is exactly ReachabilityEngine's own dead-code signal; an
///    entrypoint can never be "unreachable" the normal way since it IS a BFS root, so this is the
///    closest analogous static signal available for one).
/// 2. runtime evidence (provenance "runtime", kind "usage") shows 0 req/s - detected by the exact
///    "0 req/s" prefix ImportUsageUseCase formats (see docs/limitations.md: this is a string-prefix
///    check, not a structured field, a deliberate simplification of the Evidence shape).
/// 3. manual evidence (provenance "manual", kind "stale-candidate") confirms it.
/// Any one or two of these alone is NOT enough - that's the entire point of requiring all three.
/// </summary>
public static class StalenessEngine
{
    public static IReadOnlyList<StalenessFinding> ComputeStaleEndpoints(ClfgGraph graph)
    {
        var incomingCounts = graph.Edges
            .GroupBy(e => e.To, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var httpEntrypointIds = graph.Entrypoints
            .Where(e => e.Kind == EntrypointKind.Http)
            .Select(e => e.Node)
            .ToHashSet(StringComparer.Ordinal);

        var findings = new List<StalenessFinding>();
        foreach (var node in graph.Nodes)
        {
            if (!httpEntrypointIds.Contains(node.Id))
            {
                continue;
            }

            var reasons = new List<string>();

            if (incomingCounts.GetValueOrDefault(node.Id) == 0)
            {
                reasons.Add("statically isolated: no other code calls this directly");
            }

            var zeroUsageEvidence = node.Evidence.FirstOrDefault(e =>
                e.Provenance == EvidenceProvenance.Runtime && e.Kind == "usage" && e.Description.StartsWith("0 req/s", StringComparison.Ordinal));
            if (zeroUsageEvidence is not null)
            {
                reasons.Add($"runtime: {zeroUsageEvidence.Description}");
            }

            var manualEvidence = node.Evidence.FirstOrDefault(e => e.Provenance == EvidenceProvenance.Manual && e.Kind == "stale-candidate");
            if (manualEvidence is not null)
            {
                reasons.Add($"manual: {manualEvidence.Description}" + (manualEvidence.Reference is null ? "" : $" ({manualEvidence.Reference})"));
            }

            if (reasons.Count == 3)
            {
                findings.Add(new StalenessFinding(node, reasons));
            }
        }

        return findings.OrderBy(f => f.Node.Id, StringComparer.Ordinal).ToList();
    }
}
