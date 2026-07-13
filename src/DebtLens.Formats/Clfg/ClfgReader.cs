using System.IO.Compression;
using System.Text.Json;
using DebtLens.Core.Graph;

namespace DebtLens.Formats.Clfg;

/// <summary>
/// clfg.zip reader. Rejects an unknown major schema version, tolerates unknown minor additions
/// (skill §8) by simply ignoring properties System.Text.Json doesn't recognize - no special code
/// needed for that half of the contract.
/// </summary>
public static class ClfgReader
{
    public static Task<(ClfgManifest Manifest, ClfgGraph Graph)> ReadAsync(string path, CancellationToken cancellationToken) =>
        ReadCoreAsync(path, enforceVersion: true, cancellationToken);

    /// <summary>Reads a container of any schemaVersion, skipping the major-version guard. Only for `debtlens convert` (ROADMAP-post-mvp.md train 1.0) - every other reader must go through <see cref="ReadAsync"/> so an unmigrated 1.x report is rejected, not silently misread as 2.x.</summary>
    public static Task<(ClfgManifest Manifest, ClfgGraph Graph)> ReadAnyVersionAsync(string path, CancellationToken cancellationToken) =>
        ReadCoreAsync(path, enforceVersion: false, cancellationToken);

    private static async Task<(ClfgManifest Manifest, ClfgGraph Graph)> ReadCoreAsync(string path, bool enforceVersion, CancellationToken cancellationToken)
    {
        using var archive = ZipFile.OpenRead(path);

        var manifest = await ReadEntryAsync<ClfgManifest>(archive, "manifest.json", cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException($"{path}: manifest.json missing from container.");

        if (enforceVersion)
        {
            EnsureSupportedSchemaVersion(manifest.SchemaVersion);
        }

        var nodes = new List<Node>();
        foreach (var entry in ShardEntries(archive, "nodes-"))
        {
            var shard = await ReadEntryAsync<List<Node>>(archive, entry, cancellationToken).ConfigureAwait(false);
            if (shard is not null)
            {
                nodes.AddRange(shard);
            }
        }

        var edges = new List<Edge>();
        foreach (var entry in ShardEntries(archive, "edges-"))
        {
            var shard = await ReadEntryAsync<List<Edge>>(archive, entry, cancellationToken).ConfigureAwait(false);
            if (shard is not null)
            {
                edges.AddRange(shard);
            }
        }

        var branches = await ReadEntryAsync<List<Branch>>(archive, "branches.json", cancellationToken).ConfigureAwait(false) ?? [];
        var entrypoints = await ReadEntryAsync<List<Entrypoint>>(archive, "entrypoints.json", cancellationToken).ConfigureAwait(false) ?? [];
        var packages = await ReadEntryAsync<List<PackageRef>>(archive, "packages.json", cancellationToken).ConfigureAwait(false) ?? [];
        var components = await ReadEntryAsync<List<Component>>(archive, "components.json", cancellationToken).ConfigureAwait(false) ?? [];
        var satdFindings = await ReadEntryAsync<List<SatdFinding>>(archive, "satd.json", cancellationToken).ConfigureAwait(false) ?? [];
        var featureFlags = await ReadEntryAsync<List<FeatureFlag>>(archive, "feature-flags.json", cancellationToken).ConfigureAwait(false) ?? [];

        return (manifest, new ClfgGraph(nodes, edges, branches, entrypoints, packages, components, satdFindings, featureFlags));
    }

    private static void EnsureSupportedSchemaVersion(string schemaVersion)
    {
        var actualMajor = schemaVersion.Split('.')[0];
        var supportedMajor = ClfgSchema.Version.Split('.')[0];
        if (actualMajor != supportedMajor)
        {
            throw new InvalidDataException(
                $"Unsupported CLFG schemaVersion '{schemaVersion}': this reader supports major version {supportedMajor}.x only.");
        }
    }

    private static IEnumerable<string> ShardEntries(ZipArchive archive, string prefix) =>
        archive.Entries
            .Select(e => e.FullName)
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(".json", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal);

    private static async Task<T?> ReadEntryAsync<T>(
        ZipArchive archive, string entryName, CancellationToken cancellationToken)
    {
        var entry = archive.GetEntry(entryName);
        if (entry is null)
        {
            return default;
        }

        await using var entryStream = entry.Open();
        return await JsonSerializer.DeserializeAsync<T>(entryStream, ClfgSerializerOptions.Relaxed, cancellationToken).ConfigureAwait(false);
    }
}
