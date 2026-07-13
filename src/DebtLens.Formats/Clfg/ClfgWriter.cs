using System.IO.Compression;
using System.Text.Json;
using DebtLens.Core.Graph;

namespace DebtLens.Formats.Clfg;

/// <summary>
/// Streaming clfg.zip writer (skill §1/§9). Sort order and shard size are contract, not style -
/// changing them is a format change under skill §8, not a refactor.
/// </summary>
public static class ClfgWriter
{
    private const int ShardSize = 50_000;

    // Zip entry timestamps default to "now", which would make otherwise-identical runs produce
    // different zip bytes even though the JSON payload is byte-identical. Pinning every entry to a
    // fixed timestamp keeps the whole container reproducible, not just the shard contents.
    private static readonly DateTimeOffset FixedEntryTimestamp = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static async Task WriteAsync(string path, ClfgManifestInput input, ClfgGraph graph, CancellationToken cancellationToken)
    {
        var sortedNodes = graph.Nodes.OrderBy(n => n.Id, StringComparer.Ordinal).ToList();
        var sortedEdges = graph.Edges
            .OrderBy(e => e.From, StringComparer.Ordinal)
            .ThenBy(e => e.To, StringComparer.Ordinal)
            .ThenBy(e => e.Kind, StringComparer.Ordinal)
            .ThenBy(e => e.Site?.File ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(e => e.Site?.Line ?? 0)
            .ToList();
        var sortedBranches = graph.Branches.OrderBy(b => b.Id, StringComparer.Ordinal).ToList();
        var sortedEntrypoints = graph.Entrypoints
            .OrderBy(e => e.Node, StringComparer.Ordinal)
            .ThenBy(e => e.Kind, StringComparer.Ordinal)
            .ToList();
        var sortedPackages = graph.Packages.OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
        var sortedComponents = graph.Components.OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        var sortedSatdFindings = graph.SatdFindings
            .OrderBy(f => f.Location.File, StringComparer.Ordinal)
            .ThenBy(f => f.Location.Line)
            .ToList();
        var sortedFeatureFlags = graph.FeatureFlags.OrderBy(f => f.Name, StringComparer.Ordinal).ToList();

        var nodeShards = Chunk(sortedNodes, ShardSize);
        var edgeShards = Chunk(sortedEdges, ShardSize);

        var counts = new ClfgCounts(
            sortedNodes.Count,
            sortedEdges.Count,
            sortedBranches.Count,
            Math.Max(nodeShards.Count, 1),
            Math.Max(edgeShards.Count, 1));

        var manifest = new ClfgManifest(
            ClfgSchema.Version,
            input.ToolVersion,
            input.Solution,
            input.Tfm,
            input.AnalyzedAt,
            input.Commit,
            input.Degraded,
            input.DegradedProjects,
            input.Options,
            counts,
            input.Warnings);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = $"{path}.tmp";
        if (File.Exists(tempPath))
        {
            File.Delete(tempPath);
        }

        await using (var fileStream = File.Create(tempPath))
        using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create))
        {
            await WriteEntryAsync(archive, "manifest.json", manifest, cancellationToken).ConfigureAwait(false);

            if (nodeShards.Count == 0)
            {
                await WriteEntryAsync(archive, "nodes-000.json", (List<Node>)[], cancellationToken).ConfigureAwait(false);
            }
            else
            {
                for (var i = 0; i < nodeShards.Count; i++)
                {
                    await WriteEntryAsync(archive, $"nodes-{i:D3}.json", nodeShards[i], cancellationToken).ConfigureAwait(false);
                }
            }

            if (edgeShards.Count == 0)
            {
                await WriteEntryAsync(archive, "edges-000.json", (List<Edge>)[], cancellationToken).ConfigureAwait(false);
            }
            else
            {
                for (var i = 0; i < edgeShards.Count; i++)
                {
                    await WriteEntryAsync(archive, $"edges-{i:D3}.json", edgeShards[i], cancellationToken).ConfigureAwait(false);
                }
            }

            await WriteEntryAsync(archive, "branches.json", sortedBranches, cancellationToken).ConfigureAwait(false);
            await WriteEntryAsync(archive, "entrypoints.json", sortedEntrypoints, cancellationToken).ConfigureAwait(false);
            await WriteEntryAsync(archive, "packages.json", sortedPackages, cancellationToken).ConfigureAwait(false);
            await WriteEntryAsync(archive, "components.json", sortedComponents, cancellationToken).ConfigureAwait(false);
            await WriteEntryAsync(archive, "satd.json", sortedSatdFindings, cancellationToken).ConfigureAwait(false);
            await WriteEntryAsync(archive, "feature-flags.json", sortedFeatureFlags, cancellationToken).ConfigureAwait(false);
        }

        File.Move(tempPath, path, overwrite: true);
    }

    private static async Task WriteEntryAsync<T>(
        ZipArchive archive, string entryName, T value, CancellationToken cancellationToken)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        entry.LastWriteTime = FixedEntryTimestamp;
        await using var entryStream = entry.Open();
        await JsonSerializer.SerializeAsync(entryStream, value, ClfgSerializerOptions.Relaxed, cancellationToken).ConfigureAwait(false);
    }

    private static List<List<T>> Chunk<T>(List<T> items, int size)
    {
        var result = new List<List<T>>();
        for (var i = 0; i < items.Count; i += size)
        {
            result.Add(items.GetRange(i, Math.Min(size, items.Count - i)));
        }

        return result;
    }
}
