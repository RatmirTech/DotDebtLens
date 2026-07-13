using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>`--exclude` (mvp-cli.md §2.3): a glob-matched file's types/members are dropped from the graph entirely.</summary>
public class AnalyzeExcludeGlobTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "BasicWebApi.sln");

    [Fact]
    public async Task Excluded_controller_file_is_dropped_from_the_graph()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-exclude-{Guid.NewGuid():N}");
        try
        {
            var useCase = new AnalyzeUseCase(new WorkspaceLoader());
            var request = new AnalyzeRequest(
                FixtureSln, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: ["**/Controllers/**"], IncludeSnippets: false);
            var result = await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);

            Assert.Equal(AnalyzeOutcome.Success, result.Outcome);

            var (_, graph) = await ClfgReader.ReadAsync(Path.Combine(outputDir, "clfg.zip"), CancellationToken.None);

            Assert.DoesNotContain(graph.Nodes, n => n.Id.Contains("OrdersController", StringComparison.Ordinal));
            // Unexcluded types (Shop.Core) must be unaffected.
            Assert.Contains(graph.Nodes, n => n.Id == "Shop.Core!T:Shop.Core.IOrderService");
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
