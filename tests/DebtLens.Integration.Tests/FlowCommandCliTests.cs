using System.Runtime.CompilerServices;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>
/// AC-7: `flow --entry ... --format mermaid` produces a valid diagram with the AC-1 chain nodes;
/// `--depth 1` limits it to one hop. Also a regression test for a real bug found while dogfooding:
/// IAnsiConsole.WriteLine word-wraps at the terminal width, which silently splits long JSON/mermaid
/// lines with a real inserted newline - corrupting the payload even when redirected to a file, not
/// just in interactive display. Fixed by writing raw payload formats straight to Console.Out.
/// </summary>
public class FlowCommandCliTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "BasicWebApi.sln");

    [Fact]
    public async Task AC7_mermaid_output_contains_the_full_AC1_chain_and_is_not_corrupted_by_wrapping()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-flow-cli-{Guid.NewGuid():N}");
        try
        {
            var analyzeExit = await global::DebtLens.Cli.Program.Main(["analyze", FixtureSln, "--output", outputDir, "--verbosity", "quiet"]);
            Assert.Equal(0, analyzeExit);

            var (mermaid, exitCode) = await RunCapturingStdOutAsync(
                "flow", "--input", outputDir, "--entry", "M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)", "--format", "mermaid");

            Assert.Equal(0, exitCode);
            Assert.StartsWith("graph TD", mermaid, StringComparison.Ordinal);

            // Regression check: every "n<N>[...]" node declaration and edge line must be
            // self-contained on one line, not split by word-wrap - this is exactly what broke
            // before the fix (a stray newline landed mid-token, e.g. inside a bracketed label).
            var openBrackets = mermaid.Count(c => c == '[');
            var closeBrackets = mermaid.Count(c => c == ']');
            Assert.Equal(openBrackets, closeBrackets);
            Assert.DoesNotContain(mermaid.Split('\n'), line => line.Trim() is "]" or "[" or "\"]");

            Assert.Contains("IOrderService.Get", mermaid, StringComparison.Ordinal);
            Assert.Contains("IOrderRepository.Get", mermaid, StringComparison.Ordinal);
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
    public async Task AC7_depth_1_limits_the_graph_to_one_hop()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-flow-cli-{Guid.NewGuid():N}");
        try
        {
            await global::DebtLens.Cli.Program.Main(["analyze", FixtureSln, "--output", outputDir, "--verbosity", "quiet"]);

            var (fullMermaid, _) = await RunCapturingStdOutAsync(
                "flow", "--input", outputDir, "--entry", "M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)", "--format", "mermaid");
            var (depthOneMermaid, _) = await RunCapturingStdOutAsync(
                "flow", "--input", outputDir, "--entry", "M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)", "--depth", "1", "--format", "mermaid");

            var fullNodeCount = fullMermaid.Split('\n').Count(l => l.TrimStart().StartsWith('n') && l.Contains('['));
            var depthOneNodeCount = depthOneMermaid.Split('\n').Count(l => l.TrimStart().StartsWith('n') && l.Contains('['));

            Assert.True(depthOneNodeCount < fullNodeCount, $"Expected --depth 1 ({depthOneNodeCount} nodes) to produce fewer nodes than unbounded ({fullNodeCount}).");
            Assert.DoesNotContain("IOrderRepository", depthOneMermaid, StringComparison.Ordinal); // 2 hops away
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
    public async Task Json_output_is_not_corrupted_by_console_wrapping()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-flow-cli-{Guid.NewGuid():N}");
        try
        {
            await global::DebtLens.Cli.Program.Main(["analyze", FixtureSln, "--output", outputDir, "--verbosity", "quiet"]);

            var (json, exitCode) = await RunCapturingStdOutAsync(
                "flow", "--input", outputDir, "--entry", "M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)", "--format", "json");

            Assert.Equal(0, exitCode);
            using var document = System.Text.Json.JsonDocument.Parse(json); // throws if wrapping inserted a stray newline mid-token
            Assert.True(document.RootElement.GetProperty("Nodes").GetArrayLength() > 0);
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
