using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>`--snippets` (mvp-cli.md §2.3): off by default (privacy), populates ±5 lines around the declaration when requested.</summary>
public class AnalyzeSnippetsTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "BasicWebApi.sln");

    [Fact]
    public async Task Snippets_are_null_by_default()
    {
        var graph = await AnalyzeAsync(includeSnippets: false);
        Assert.All(graph.Nodes, n => Assert.Null(n.Snippet));
    }

    [Fact]
    public async Task Snippets_are_populated_when_requested()
    {
        var graph = await AnalyzeAsync(includeSnippets: true);

        var method = Assert.Single(graph.Nodes, n => n.Id == "Shop.Api!M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)");
        Assert.NotNull(method.Snippet);
        Assert.Contains("GetById", method.Snippet, StringComparison.Ordinal);
    }

    private static async Task<DebtLens.Core.Graph.ClfgGraph> AnalyzeAsync(bool includeSnippets)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-snippets-{Guid.NewGuid():N}");
        try
        {
            var useCase = new AnalyzeUseCase(new WorkspaceLoader());
            var request = new AnalyzeRequest(FixtureSln, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: includeSnippets);
            var result = await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);

            Assert.Equal(AnalyzeOutcome.Success, result.Outcome);

            var (_, graph) = await ClfgReader.ReadAsync(Path.Combine(outputDir, "clfg.zip"), CancellationToken.None);
            return graph;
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
