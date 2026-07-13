using System.Text.Json;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.4: `import-usage` - matches an RPS export to HTTP entrypoint nodes by exact
/// route text (`Entrypoint.Route`, e.g. "GET /api/orders/{id}") and appends runtime Evidence. Writes
/// the enriched graph back out (in place by default, matching the "enrichment mutates the report"
/// model apply/obsolete-cascade deliberately do NOT follow for source files - clfg.zip is DebtLens's
/// own artifact, not the user's source, so rewriting it here carries none of that risk).
/// </summary>
public sealed class ImportUsageUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<ImportUsageResult> ExecuteAsync(ImportUsageRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new ImportUsageResult(false, false, 0, [], null);
        }

        if (!File.Exists(request.UsageFilePath))
        {
            return new ImportUsageResult(true, false, 0, [], null);
        }

        var records = JsonSerializer.Deserialize<List<UsageRecord>>(
            await File.ReadAllTextAsync(request.UsageFilePath, cancellationToken).ConfigureAwait(false), JsonOptions) ?? [];

        var (manifest, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        var routeToNodeId = graph.Entrypoints
            .Where(e => e.Kind == EntrypointKind.Http && e.Route is not null)
            .GroupBy(e => e.Route!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Node, StringComparer.Ordinal);

        var evidenceByNodeId = new Dictionary<string, Evidence>(StringComparer.Ordinal);
        var unmatched = new List<string>();

        foreach (var record in records)
        {
            if (!routeToNodeId.TryGetValue(record.Route, out var nodeId))
            {
                unmatched.Add(record.Route);
                continue;
            }

            evidenceByNodeId[nodeId] = new Evidence(
                EvidenceProvenance.Runtime,
                "usage",
                $"{record.Rps:0.###} req/s over {record.WindowDays}d",
                record.ObservedAt,
                record.Source);
        }

        var updatedNodes = graph.Nodes
            .Select(n => evidenceByNodeId.TryGetValue(n.Id, out var evidence)
                ? n with { Evidence = [.. n.Evidence, evidence] }
                : n)
            .ToList();

        var outputPath = request.OutputPath ?? clfgPath;
        var manifestInput = new ClfgManifestInput(
            manifest.ToolVersion, manifest.Solution, manifest.Tfm, manifest.AnalyzedAt, manifest.Commit,
            manifest.Degraded, manifest.DegradedProjects, manifest.Options, manifest.Warnings);

        await ClfgWriter.WriteAsync(outputPath, manifestInput, graph with { Nodes = updatedNodes }, cancellationToken).ConfigureAwait(false);

        return new ImportUsageResult(true, true, evidenceByNodeId.Count, unmatched.OrderBy(r => r, StringComparer.Ordinal).ToList(), outputPath);
    }
    #pragma warning restore CA1822

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
}
