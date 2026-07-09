using System.Runtime.CompilerServices;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>
/// Regression test for a real bug found while dogfooding: ObsoleteReportCommand's zero-findings
/// message was written as literal Spectre markup containing "[Obsolete]", which Spectre parsed as an
/// (unknown) style tag and threw at runtime. Only a test that goes through the actual CLI rendering
/// path (not just the use-case) would have caught it - a plain unit test on ObsoleteReportUseCase's
/// result never touches Spectre.Console.MarkupLine at all.
/// </summary>
public class ObsoleteReportCliTests
{
    private static readonly string DegradedFixtureSln = Path.Combine(FindRepoRoot(), "tests", "fixtures", "Degraded", "Degraded.sln");

    [Fact]
    public async Task Obsolete_report_on_a_graph_with_zero_findings_does_not_crash_rendering()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-obsolete-cli-{Guid.NewGuid():N}");
        try
        {
            var analyzeExit = await global::DebtLens.Cli.Program.Main(["analyze", DegradedFixtureSln, "--output", outputDir, "--verbosity", "quiet"]);
            Assert.Equal(3, analyzeExit); // AC-8: Degraded fixture is degraded by design.

            var reportExit = await global::DebtLens.Cli.Program.Main(["obsolete-report", "--input", outputDir, "--format", "table"]);
            Assert.Equal(0, reportExit);
        }
        finally
        {
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
        }
    }

    private static string FindRepoRoot([CallerFilePath] string thisFilePath = "")
    {
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", ".."));
    }
}
