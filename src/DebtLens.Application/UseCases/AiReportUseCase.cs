using System.Text.Json;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.3: `ai-report` - a self-contained context pack for a proposed changeset
/// (obsolete-cascade's output), meant to be pasted into an agent prompt or a Jira ticket without the
/// reader needing to re-open the solution: what's changing, what invariants the boundary of the
/// change implies ("X still calls Y - don't touch Y without also updating X"), and which tests
/// exercise it.
/// </summary>
public sealed class AiReportUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<AiReportResult> ExecuteAsync(AiReportRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new AiReportResult(false, false, "", "", [], [], [], "");
        }

        if (!File.Exists(request.ChangesetPath))
        {
            return new AiReportResult(true, false, "", "", [], [], [], "");
        }

        var changesetJson = await File.ReadAllTextAsync(request.ChangesetPath, cancellationToken).ConfigureAwait(false);
        var changeset = JsonSerializer.Deserialize<Changeset>(changesetJson, JsonOptions);
        if (changeset is null)
        {
            return new AiReportResult(true, false, "", "", [], [], [], "");
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        var changedIds = new HashSet<string>(changeset.Entries.Select(e => e.NodeId), StringComparer.Ordinal);

        var invariants = graph.Edges
            .Where(e => changedIds.Contains(e.To) && !changedIds.Contains(e.From))
            .Select(e => $"{e.From} still references {e.To} - do not remove {e.To} without also updating {e.From}.")
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        var affectedTests = FindAffectedTests(graph, changedIds);

        var jiraDraft = BuildJiraDraft(changeset, invariants, affectedTests);

        return new AiReportResult(
            true, true, changeset.Root, changeset.Reason,
            changeset.Entries.Select(e => e.NodeId).ToList(), invariants, affectedTests, jiraDraft);
    }
    #pragma warning restore CA1822

    private static List<string> FindAffectedTests(ClfgGraph graph, HashSet<string> changedIds)
    {
        var adjacency = graph.Edges
            .GroupBy(e => e.From, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.To).Distinct(StringComparer.Ordinal).ToList(), StringComparer.Ordinal);

        var testRoots = graph.Entrypoints.Where(e => e.Kind == EntrypointKind.Test).Select(e => e.Node).Distinct(StringComparer.Ordinal);

        var affected = new List<string>();
        foreach (var testRoot in testRoots)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal) { testRoot };
            var queue = new Queue<string>();
            queue.Enqueue(testRoot);
            var touchesChangeset = false;

            while (queue.Count > 0 && !touchesChangeset)
            {
                var current = queue.Dequeue();
                if (changedIds.Contains(current))
                {
                    touchesChangeset = true;
                    break;
                }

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

            if (touchesChangeset)
            {
                affected.Add(testRoot);
            }
        }

        return affected.OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    private static string BuildJiraDraft(Changeset changeset, List<string> invariants, List<string> affectedTests)
    {
        var lines = new List<string>
        {
            $"Deprecate {changeset.Root}",
            "",
            changeset.Reason,
            "",
            $"Symbols to mark [Obsolete] ({changeset.Entries.Count}):",
        };
        lines.AddRange(changeset.Entries.Select(e => $"- {e.NodeId}"));

        if (invariants.Count > 0)
        {
            lines.Add("");
            lines.Add("Callers outside this change that must be updated first or kept working:");
            lines.AddRange(invariants.Select(i => $"- {i}"));
        }

        if (affectedTests.Count > 0)
        {
            lines.Add("");
            lines.Add("Tests exercising this code:");
            lines.AddRange(affectedTests.Select(t => $"- {t}"));
        }

        return string.Join('\n', lines);
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
}
