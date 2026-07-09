using System.IO.Compression;
using DebtLens.Formats.Clfg;
using Xunit;

namespace DebtLens.Analysis.Tests.Clfg;

/// <summary>AC-9: two writer runs over the same graph, only `analyzedAt` allowed to differ, produce byte-identical shards.</summary>
public class DeterminismTests
{
    [Fact]
    public async Task Two_writer_runs_produce_byte_identical_shards_except_manifest_analyzedAt()
    {
        var graph = SampleGraphs.BasicWebApiShape();

        var path1 = Path.Combine(Path.GetTempPath(), $"debtlens-det1-{Guid.NewGuid():N}.clfg.zip");
        var path2 = Path.Combine(Path.GetTempPath(), $"debtlens-det2-{Guid.NewGuid():N}.clfg.zip");

        try
        {
            await ClfgWriter.WriteAsync(path1, SampleGraphs.ManifestInputFor(graph, DateTimeOffset.Parse("2026-06-10T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture)), graph, CancellationToken.None);

            // A different analyzedAt is the only thing allowed to differ between the two runs.
            await ClfgWriter.WriteAsync(path2, SampleGraphs.ManifestInputFor(graph, DateTimeOffset.Parse("2026-06-11T09:30:00Z", System.Globalization.CultureInfo.InvariantCulture)), graph, CancellationToken.None);

            using var archive1 = ZipFile.OpenRead(path1);
            using var archive2 = ZipFile.OpenRead(path2);

            var shardNames = archive1.Entries.Select(e => e.FullName).Where(n => n != "manifest.json").OrderBy(n => n, StringComparer.Ordinal).ToList();
            Assert.Equal(shardNames, archive2.Entries.Select(e => e.FullName).Where(n => n != "manifest.json").OrderBy(n => n, StringComparer.Ordinal).ToList());

            foreach (var name in shardNames)
            {
                var bytes1 = ReadEntryBytes(archive1, name);
                var bytes2 = ReadEntryBytes(archive2, name);
                Assert.True(bytes1.SequenceEqual(bytes2), $"{name} differed between two writer runs with the same graph.");
            }

            // manifest.json itself: only analyzedAt is expected to differ; strip it and compare the rest.
            var manifest1 = NormalizeManifest(ReadEntryText(archive1, "manifest.json"));
            var manifest2 = NormalizeManifest(ReadEntryText(archive2, "manifest.json"));
            Assert.Equal(manifest1, manifest2);
        }
        finally
        {
            File.Delete(path1);
            File.Delete(path2);
        }
    }

    private static byte[] ReadEntryBytes(ZipArchive archive, string name)
    {
        using var stream = archive.GetEntry(name)!.Open();
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static string ReadEntryText(ZipArchive archive, string name)
    {
        using var stream = archive.GetEntry(name)!.Open();
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string NormalizeManifest(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var withoutAnalyzedAt = document.RootElement.EnumerateObject()
            .Where(p => p.Name != "analyzedAt")
            .ToDictionary(p => p.Name, p => p.Value.GetRawText());
        return string.Join(";", withoutAnalyzedAt.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}={kv.Value}"));
    }
}
