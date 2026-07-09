using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using Xunit;

namespace DebtLens.Analysis.Tests.Clfg;

public class ClfgWriterReaderTests
{
    [Fact]
    public async Task Round_trip_preserves_every_node_edge_branch_entrypoint_and_package()
    {
        var graph = SampleGraphs.BasicWebApiShape();
        var input = SampleGraphs.ManifestInputFor(graph, DateTimeOffset.Parse("2026-06-10T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var path = Path.Combine(Path.GetTempPath(), $"debtlens-roundtrip-{Guid.NewGuid():N}.clfg.zip");

        try
        {
            await ClfgWriter.WriteAsync(path, input, graph, CancellationToken.None);
            var (manifest, roundTripped) = await ClfgReader.ReadAsync(path, CancellationToken.None);

            Assert.Equal(ClfgSchema.Version, manifest.SchemaVersion);
            Assert.Equal(graph.Nodes.Count, manifest.Counts.Nodes);
            Assert.Equal(graph.Edges.Count, manifest.Counts.Edges);
            Assert.Equal(graph.Branches.Count, manifest.Counts.Branches);

            // Records with IReadOnlyList<T> properties don't get structural Equals for free - List<T>
            // compares by reference, so two content-identical lists of different concrete types (or
            // even two different List<T> instances) are "unequal" by the generated record Equals.
            // Compare via each side's JSON projection instead, which is what the format actually
            // guarantees round-trips (and is also the format's own definition of "identical").
            AssertSameSet(graph.Nodes, roundTripped.Nodes, n => n.Id, ToJson);
            AssertSameSet(graph.Edges, roundTripped.Edges, e => (e.From, e.To, e.Kind, e.Site?.Line ?? -1), ToJson);
            AssertSameSet(graph.Branches, roundTripped.Branches, b => b.Id, ToJson);
            AssertSameSet(graph.Entrypoints, roundTripped.Entrypoints, e => e.Node, ToJson);
            AssertSameSet(graph.Packages, roundTripped.Packages, p => p.Id, ToJson);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Empty_graph_round_trips_to_zero_shards_with_valid_stub_files()
    {
        var input = SampleGraphs.ManifestInputFor(ClfgGraph.Empty, DateTimeOffset.UtcNow);
        var path = Path.Combine(Path.GetTempPath(), $"debtlens-empty-{Guid.NewGuid():N}.clfg.zip");

        try
        {
            await ClfgWriter.WriteAsync(path, input, ClfgGraph.Empty, CancellationToken.None);
            var (manifest, graph) = await ClfgReader.ReadAsync(path, CancellationToken.None);

            Assert.Equal(0, manifest.Counts.Nodes);
            Assert.Empty(graph.Nodes);
            Assert.Empty(graph.Edges);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Reader_rejects_unknown_major_schema_version()
    {
        var graph = SampleGraphs.BasicWebApiShape();
        var input = SampleGraphs.ManifestInputFor(graph, DateTimeOffset.UtcNow);
        var path = Path.Combine(Path.GetTempPath(), $"debtlens-badversion-{Guid.NewGuid():N}.clfg.zip");

        try
        {
            await ClfgWriter.WriteAsync(path, input, graph, CancellationToken.None);

            // Simulate a future-major-version container by rewriting manifest.json's schemaVersion in place.
            RewriteManifestSchemaVersion(path, "99.0.0");

            await Assert.ThrowsAsync<InvalidDataException>(() => ClfgReader.ReadAsync(path, CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void AssertSameSet<T, TKey>(
        IReadOnlyList<T> expected, IReadOnlyList<T> actual, Func<T, TKey> keyOf, Func<T, string> toJson)
        where TKey : notnull
    {
        Assert.Equal(expected.Count, actual.Count);

        var actualByKey = actual.ToDictionary(keyOf);
        foreach (var item in expected)
        {
            var key = keyOf(item);
            Assert.True(actualByKey.TryGetValue(key, out var match), $"Missing item for key {key}.");
            Assert.Equal(toJson(item), toJson(match!));
        }
    }

    private static string ToJson<T>(T value) =>
        System.Text.Json.JsonSerializer.Serialize(value);

    private static void RewriteManifestSchemaVersion(string path, string newVersion)
    {
        using var archive = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Update);
        var entry = archive.GetEntry("manifest.json")!;
        string content;
        using (var reader = new StreamReader(entry.Open()))
        {
            content = reader.ReadToEnd();
        }

        entry.Delete();
        var newEntry = archive.CreateEntry("manifest.json");
        using var writer = new StreamWriter(newEntry.Open());
        writer.Write(content.Replace(ClfgSchema.Version, newVersion, StringComparison.Ordinal));
    }
}
