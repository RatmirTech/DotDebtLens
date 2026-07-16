using System.Text.Json;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.4: `merge-annotations annotations.json` - manual labels/notes appended as provenance-manual Evidence, written back into the report (see ImportUsageUseCase doc comment for why rewriting clfg.zip in place is fine here, unlike source-file mutation).</summary>
public sealed class MergeAnnotationsUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<MergeAnnotationsResult> ExecuteAsync(MergeAnnotationsRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new MergeAnnotationsResult(false, false, 0, [], null);
        }

        if (!File.Exists(request.AnnotationsFilePath))
        {
            return new MergeAnnotationsResult(true, false, 0, [], null);
        }

        var records = JsonSerializer.Deserialize<List<AnnotationRecord>>(
            await File.ReadAllTextAsync(request.AnnotationsFilePath, cancellationToken).ConfigureAwait(false), JsonOptions) ?? [];

        var (manifest, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);
        var knownNodeIds = graph.Nodes.Select(n => n.Id).ToHashSet(StringComparer.Ordinal);

        var evidenceByNodeId = new Dictionary<string, List<Evidence>>(StringComparer.Ordinal);
        var unknown = new List<string>();

        foreach (var record in records)
        {
            if (!knownNodeIds.Contains(record.NodeId))
            {
                unknown.Add(record.NodeId);
                continue;
            }

            if (!evidenceByNodeId.TryGetValue(record.NodeId, out var list))
            {
                list = [];
                evidenceByNodeId[record.NodeId] = list;
            }

            list.Add(new Evidence(EvidenceProvenance.Manual, record.Label, record.Note, DateTimeOffset.UtcNow, record.Author));
        }

        var updatedNodes = graph.Nodes
            .Select(n => evidenceByNodeId.TryGetValue(n.Id, out var evidence) ? n with { Evidence = [.. n.Evidence, .. evidence] } : n)
            .ToList();

        var mergedCount = evidenceByNodeId.Values.Sum(v => v.Count);
        var outputPath = request.OutputPath ?? clfgPath;
        var manifestInput = new ClfgManifestInput(
            manifest.ToolVersion, manifest.Solution, manifest.Tfm, manifest.AnalyzedAt, manifest.Commit,
            manifest.Degraded, manifest.DegradedProjects, manifest.Options, manifest.Warnings);

        await ClfgWriter.WriteAsync(outputPath, manifestInput, graph with { Nodes = updatedNodes }, cancellationToken).ConfigureAwait(false);

        return new MergeAnnotationsResult(true, true, mergedCount, unknown.OrderBy(x => x, StringComparer.Ordinal).ToList(), outputPath);
    }
    #pragma warning restore CA1822

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
}
