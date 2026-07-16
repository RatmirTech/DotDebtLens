using System.Text.Json;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md train 1.0: `debtlens-mcp` `verify_change_set`. `obsolete-cascade` writes a
/// changeset.json against whatever report existed at that moment; an agent may hold onto that file
/// for a while before acting on it (or an external agent may hand one over) - this re-checks every
/// entry against the CURRENT report so a stale/drifted reference is caught before anything downstream
/// (ai-report, apply) treats it as still valid.
/// </summary>
public sealed class VerifyChangeSetUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<VerifyChangeSetResult> ExecuteAsync(VerifyChangeSetRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new VerifyChangeSetResult(false, false, false, [], []);
        }

        if (!File.Exists(request.ChangesetPath))
        {
            return new VerifyChangeSetResult(true, false, false, [], []);
        }

        var json = await File.ReadAllTextAsync(request.ChangesetPath, cancellationToken).ConfigureAwait(false);
        var changeset = JsonSerializer.Deserialize<Changeset>(json, JsonOptions);
        if (changeset is null)
        {
            return new VerifyChangeSetResult(true, false, false, [], []);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);
        var currentNodesById = graph.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);

        var entries = changeset.Entries
            .Select(e => currentNodesById.TryGetValue(e.NodeId, out var node)
                ? new VerifyChangeSetEntryView(e.NodeId, true, node.Obsolete.IsObsolete)
                : new VerifyChangeSetEntryView(e.NodeId, false, false))
            .ToList();

        var drifted = entries.Where(e => !e.StillExists).Select(e => e.NodeId).OrderBy(id => id, StringComparer.Ordinal).ToList();

        return new VerifyChangeSetResult(true, true, drifted.Count == 0, entries, drifted);
    }
    #pragma warning restore CA1822

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
}
