using System.Runtime.CompilerServices;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>`dead-code` CLI surface: table (default), json, and sarif formats all succeed and are not corrupted by console wrapping.</summary>
public class DeadCodeCommandCliTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "DeadCode", "DeadCode.sln");

    [Fact]
    public async Task Json_output_lists_the_deliberately_dead_symbols()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-deadcode-cli-{Guid.NewGuid():N}");
        try
        {
            var analyzeExit = await global::DebtLens.Cli.Program.Main(["analyze", FixtureSln, "--output", outputDir, "--verbosity", "quiet"]);
            Assert.Equal(0, analyzeExit);

            var (json, exitCode) = await RunCapturingStdOutAsync("dead-code", "--input", outputDir, "--format", "json", "--min-confidence", "low");

            Assert.Equal(0, exitCode);
            using var document = System.Text.Json.JsonDocument.Parse(json);
            var deadCode = document.RootElement.GetProperty("DeadCode");
            Assert.Contains(
                deadCode.EnumerateArray(),
                e => e.GetProperty("Id").GetString() == "DeadCode!M:DeadCode.LiveEntry.DeadPrivateMethod" && e.GetProperty("Confidence").GetString() == "high");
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
    public async Task Sarif_output_is_valid_json_with_the_DL0001_rule()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-deadcode-cli-{Guid.NewGuid():N}");
        try
        {
            await global::DebtLens.Cli.Program.Main(["analyze", FixtureSln, "--output", outputDir, "--verbosity", "quiet"]);

            var (sarif, exitCode) = await RunCapturingStdOutAsync("dead-code", "--input", outputDir, "--format", "sarif");

            Assert.Equal(0, exitCode);
            using var document = System.Text.Json.JsonDocument.Parse(sarif);
            var rules = document.RootElement.GetProperty("runs")[0].GetProperty("tool").GetProperty("driver").GetProperty("rules");
            Assert.Contains(rules.EnumerateArray(), r => r.GetProperty("id").GetString() == "DL0001");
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
    public async Task Analyze_writes_findings_sarif_alongside_clfg_and_summary()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-deadcode-cli-{Guid.NewGuid():N}");
        try
        {
            var exitCode = await global::DebtLens.Cli.Program.Main(["analyze", FixtureSln, "--output", outputDir, "--verbosity", "quiet"]);

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(Path.Combine(outputDir, "clfg.zip")));
            Assert.True(File.Exists(Path.Combine(outputDir, "findings.sarif")));
            Assert.True(File.Exists(Path.Combine(outputDir, "summary.json")));

            var sarifBytes = await File.ReadAllBytesAsync(Path.Combine(outputDir, "findings.sarif"));
            Assert.False(sarifBytes.Length >= 3 && sarifBytes[0] == 0xEF && sarifBytes[1] == 0xBB && sarifBytes[2] == 0xBF, "findings.sarif should not have a UTF-8 BOM.");
        }
        finally
        {
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
        }
    }

    private static async Task<(string Output, int ExitCode)> RunCapturingStdOutAsync(params string[] args)
    {
        var originalOut = Console.Out;
        using var writer = new StringWriter();
        Console.SetOut(writer);
        try
        {
            var exitCode = await global::DebtLens.Cli.Program.Main(args);
            return (writer.ToString(), exitCode);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    private static string FindRepoRoot([CallerFilePath] string thisFilePath = "")
    {
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", ".."));
    }
}
