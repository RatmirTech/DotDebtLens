using System.Text.Json;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: `obsolete-cascade --root &lt;id&gt; --reason ...`. A node is proposed for
/// [Obsolete] alongside the root exactly when root's forward subtree is its ONLY source of
/// aliveness - any incoming edge from outside that subtree (including from a test method the root
/// doesn't itself reach - "тесты — потребители" in the roadmap) keeps it out of the cascade.
/// Idempotent: a node already marked [Obsolete] is still listed (so the changeset stays complete/
/// reviewable) but flagged AlreadyObsolete so `apply` never proposes a redundant edit for it.
/// --dry-run is not a flag here, it's the only mode this build supports (see docs/limitations.md) -
/// this use case only ever writes changeset.json, never touches a .cs file.
/// </summary>
public sealed class ObsoleteCascadeUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<ObsoleteCascadeResult> ExecuteAsync(ObsoleteCascadeRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new ObsoleteCascadeResult(false, false, null);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        var nodesById = graph.Nodes.GroupBy(n => n.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        if (!nodesById.ContainsKey(request.RootId))
        {
            return new ObsoleteCascadeResult(true, false, null);
        }

        var cascadeIds = ComputeCascadeSet(graph, request.RootId);

        var entries = cascadeIds
            .Select(id => nodesById.TryGetValue(id, out var n) ? n : null)
            .Where(n => n is not null)
            .Select(n => n!)
            .Select(n => new ChangesetEntry(n.Id, n.Kind, n.Locations.Count > 0 ? n.Locations[0].File : null, n.Locations.Count > 0 ? n.Locations[0].Line : null, n.Obsolete.IsObsolete))
            .OrderBy(e => e.NodeId, StringComparer.Ordinal)
            .ToList();

        var changeset = new Changeset(request.RootId, request.Reason, DateTimeOffset.UtcNow, entries);

        var directory = Path.GetDirectoryName(Path.GetFullPath(request.ChangesetOutputPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(request.ChangesetOutputPath, JsonSerializer.Serialize(changeset, JsonOptions), cancellationToken).ConfigureAwait(false);

        return new ObsoleteCascadeResult(true, true, changeset);
    }
    #pragma warning restore CA1822

    /// <summary>Forward BFS from root over every edge kind, then keep only the nodes whose every incoming edge originates at root or somewhere else inside that same forward set.</summary>
    private static List<string> ComputeCascadeSet(ClfgGraph graph, string rootId)
    {
        var adjacency = graph.Edges
            .GroupBy(e => e.From, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.To).Distinct(StringComparer.Ordinal).ToList(), StringComparer.Ordinal);

        var forwardReachable = new HashSet<string>(StringComparer.Ordinal) { rootId };
        var queue = new Queue<string>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!adjacency.TryGetValue(current, out var neighbors))
            {
                continue;
            }

            foreach (var neighbor in neighbors)
            {
                if (forwardReachable.Add(neighbor))
                {
                    queue.Enqueue(neighbor);
                }
            }
        }

        var incomingByTarget = graph.Edges
            .GroupBy(e => e.To, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.From).Distinct(StringComparer.Ordinal).ToList(), StringComparer.Ordinal);

        var cascade = new List<string>();
        foreach (var candidate in forwardReachable)
        {
            if (string.Equals(candidate, rootId, StringComparison.Ordinal))
            {
                cascade.Add(candidate);
                continue;
            }

            var incoming = incomingByTarget.GetValueOrDefault(candidate, []);
            if (incoming.All(forwardReachable.Contains))
            {
                cascade.Add(candidate);
            }
        }

        return cascade;
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
}
