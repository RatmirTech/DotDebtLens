using System.Runtime.CompilerServices;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using Xunit;

namespace DebtLens.Analysis.Tests.Clfg;

/// <summary>
/// Proves tests/golden/basic-web-api.clfg.zip (checked in by tools/UpdateGolden, run via
/// tools/update-golden.sh) still reproduces exactly from the same inputs - skill §10/§11 checklist.
/// If this fails, either the writer changed behavior or the golden is stale; both require a
/// conscious regeneration + reviewed diff, never an automatic fix.
/// </summary>
public class GoldenComparisonTests
{
    private static readonly string RepoRoot = FindRepoRoot();

    [Fact]
    public async Task Checked_in_golden_reproduces_byte_for_byte_from_the_same_sample_graph()
    {
        var goldenPath = Path.Combine(RepoRoot, "tests", "golden", "basic-web-api.clfg.zip");
        Assert.True(File.Exists(goldenPath), $"Golden file missing: {goldenPath}. Run tools/update-golden.sh.");

        // Mirrors tools/UpdateGolden/Program.cs exactly - see that file's comment for why the graph
        // is hand-built rather than derived from a live analyze run (walkers don't exist until stage 3).
        var graph = SampleGraphs.BasicWebApiShape();
        var manifestInput = new ClfgManifestInput(
            ToolVersion: "0.1.0",
            Solution: "Shop.sln",
            Tfm: "net8.0",
            AnalyzedAt: DateTimeOffset.Parse("2026-06-10T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
            Commit: "abc123",
            Degraded: false,
            DegradedProjects: [],
            Options: new ClfgOptions(IncludeTests: true, Snippets: false),
            Warnings: [new ClfgWarningCount("DLW001", 1)]);

        var candidatePath = Path.Combine(Path.GetTempPath(), $"debtlens-golden-candidate-{Guid.NewGuid():N}.clfg.zip");
        try
        {
            await ClfgWriter.WriteAsync(candidatePath, manifestInput, graph, CancellationToken.None);

            var differences = GoldenComparer.Compare(goldenPath, candidatePath);

            Assert.True(differences.Count == 0, "Golden mismatch - re-run tools/update-golden.sh and review the diff:\n" + string.Join('\n', differences));
        }
        finally
        {
            File.Delete(candidatePath);
        }
    }

    private static string FindRepoRoot([CallerFilePath] string thisFilePath = "")
    {
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", "..", ".."));
    }
}
