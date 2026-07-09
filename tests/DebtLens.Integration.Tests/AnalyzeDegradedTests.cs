using System.Runtime.CompilerServices;
using System.Text.Json;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>AC-8: a project with Error-severity diagnostics excludes it from the graph, exit code 3, summary.json says why.</summary>
public class AnalyzeDegradedTests
{
    private static readonly string DegradedFixtureSln = Path.Combine(FindRepoRoot(), "tests", "fixtures", "Degraded", "Degraded.sln");

    [Fact]
    public async Task Analyze_on_degraded_fixture_returns_exit_code_3()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-degraded-{Guid.NewGuid():N}");
        try
        {
            var exitCode = await global::DebtLens.Cli.Program.Main(["analyze", DegradedFixtureSln, "--output", outputDir, "--verbosity", "quiet"]);

            Assert.Equal(3, exitCode);
        }
        finally
        {
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Analyze_on_degraded_fixture_writes_summary_naming_the_broken_project()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-degraded-{Guid.NewGuid():N}");
        try
        {
            await global::DebtLens.Cli.Program.Main(["analyze", DegradedFixtureSln, "--output", outputDir, "--verbosity", "quiet"]);

            var summaryPath = Path.Combine(outputDir, "summary.json");
            Assert.True(File.Exists(summaryPath));

            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(summaryPath));
            var root = document.RootElement;

            Assert.True(root.GetProperty("degraded").GetBoolean());

            var degradedProjects = root.GetProperty("degradedProjects").EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.Contains("Broken", degradedProjects);
            Assert.DoesNotContain("Healthy", degradedProjects);

            var projects = root.GetProperty("projects").EnumerateArray().ToList();
            var healthy = projects.Single(p => p.GetProperty("name").GetString() == "Healthy");
            Assert.Equal("Loaded", healthy.GetProperty("status").GetString());

            var broken = projects.Single(p => p.GetProperty("name").GetString() == "Broken");
            Assert.Equal("Degraded", broken.GetProperty("status").GetString());
            Assert.NotEmpty(broken.GetProperty("diagnostics").EnumerateArray());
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
        // tests/DebtLens.Integration.Tests/AnalyzeDegradedTests.cs -> repo root is two levels up.
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", ".."));
    }
}
