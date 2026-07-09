using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text.Json;
using DebtLens.Formats.Clfg;
using Json.Schema;
using Xunit;

namespace DebtLens.Analysis.Tests.Clfg;

/// <summary>Stage 2 DoD: writer output validates against docs/clfg-schema/*.schema.json.</summary>
public class SchemaValidationTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    [Fact]
    public async Task Writer_output_validates_against_all_schemas()
    {
        var graph = SampleGraphs.BasicWebApiShape();
        var input = SampleGraphs.ManifestInputFor(graph, DateTimeOffset.UtcNow);
        var path = Path.Combine(Path.GetTempPath(), $"debtlens-schema-{Guid.NewGuid():N}.clfg.zip");

        try
        {
            await ClfgWriter.WriteAsync(path, input, graph, CancellationToken.None);

            using var archive = ZipFile.OpenRead(path);

            AssertValid(archive, "manifest.json", "manifest.schema.json");
            AssertArrayItemsValid(archive, "nodes-000.json", "node.schema.json");
            AssertArrayItemsValid(archive, "edges-000.json", "edge.schema.json");
            AssertArrayItemsValid(archive, "branches.json", "branch.schema.json");
            AssertArrayItemsValid(archive, "entrypoints.json", "entrypoint.schema.json");
            AssertArrayItemsValid(archive, "packages.json", "package.schema.json");
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void AssertValid(ZipArchive archive, string entryName, string schemaFileName)
    {
        var schema = LoadSchema(schemaFileName);
        using var document = ReadEntryAsDocument(archive, entryName);

        var result = schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        Assert.True(result.IsValid, Describe(entryName, result));
    }

    private static void AssertArrayItemsValid(ZipArchive archive, string entryName, string schemaFileName)
    {
        var schema = LoadSchema(schemaFileName);
        using var document = ReadEntryAsDocument(archive, entryName);

        foreach (var item in document.RootElement.EnumerateArray())
        {
            var result = schema.Evaluate(item, new EvaluationOptions { OutputFormat = OutputFormat.List });
            Assert.True(result.IsValid, Describe(entryName, result));
        }
    }

    private static string Describe(string entryName, EvaluationResults result)
    {
        var errors = (result.Details ?? [])
            .Where(d => d.Errors is { Count: > 0 })
            .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Key}={e.Value}"));
        return $"{entryName} failed schema validation:\n" + string.Join('\n', errors);
    }

    private static JsonDocument ReadEntryAsDocument(ZipArchive archive, string entryName)
    {
        using var stream = archive.GetEntry(entryName)!.Open();
        return JsonDocument.Parse(stream);
    }

    private static JsonSchema LoadSchema(string fileName)
    {
        var path = Path.Combine(RepoRoot, "docs", "clfg-schema", fileName);
        var json = File.ReadAllText(path);
        return JsonSchema.FromText(json);
    }

    private static string FindRepoRoot([CallerFilePath] string thisFilePath = "")
    {
        // tests/DebtLens.Analysis.Tests/Clfg/SchemaValidationTests.cs -> repo root is three levels up.
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", "..", ".."));
    }
}
