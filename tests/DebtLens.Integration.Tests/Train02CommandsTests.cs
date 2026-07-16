using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>ROADMAP-post-mvp.md train 0.2: package-impact, exclusive, diff exercised end-to-end against a real analyzed fixture.</summary>
public class Train02CommandsTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string MultiImplSln = Path.Combine(RepoRoot, "tests", "fixtures", "MultiImpl", "MultiImpl.sln");
    private static readonly string BranchesSln = Path.Combine(RepoRoot, "tests", "fixtures", "Branches", "Branches.sln");

    [Fact]
    public async Task PackageImpact_finds_the_options_package_usage_and_a_removal_layer()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var useCase = new PackageImpactUseCase();

        var result = await useCase.ExecuteAsync(new PackageImpactRequest(input, "Microsoft.Extensions.Options"), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.True(result.PackageFound);
        Assert.False(result.Transitive);
        Assert.Contains(result.CallSites, s => s.NodeId.Contains("EmailOptionsReader", StringComparison.Ordinal));
        Assert.NotEmpty(result.RemovalLayers);
        Assert.Contains("MultiImpl!T:MultiImpl.EmailOptionsReader", result.RemovalLayers.SelectMany(l => l));
    }

    [Fact]
    public async Task PackageImpact_unknown_package_reports_not_found_without_throwing()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var useCase = new PackageImpactUseCase();

        var result = await useCase.ExecuteAsync(new PackageImpactRequest(input, "Definitely.Not.A.Real.Package"), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.False(result.PackageFound);
    }

    [Fact]
    public async Task Exclusive_of_the_http_entrypoint_root_reports_its_own_handler_chain()
    {
        var input = await AnalyzeAsync(Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "BasicWebApi.sln"));
        var useCase = new ExclusiveUseCase();

        var result = await useCase.ExecuteAsync(
            new ExclusiveRequest(input, ["Shop.Api!M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)"]), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.Empty(result.UnresolvedRoots);
        Assert.Single(result.SelectedRoots);
        Assert.Contains(result.ExclusiveNodes, n => n.Id == "Shop.Api!M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)");
    }

    [Fact]
    public async Task Exclusive_with_an_unknown_root_reports_it_as_unresolved()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var useCase = new ExclusiveUseCase();

        var result = await useCase.ExecuteAsync(new ExclusiveRequest(input, ["M:Nowhere.Nothing()"]), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.Contains("M:Nowhere.Nothing()", result.UnresolvedRoots);
        Assert.Empty(result.SelectedRoots);
    }

    [Fact]
    public async Task Diff_between_two_different_solutions_reports_added_and_removed_nodes()
    {
        var oldInput = await AnalyzeAsync(BranchesSln);
        var newInput = await AnalyzeAsync(MultiImplSln);
        var useCase = new DiffUseCase();

        var result = await useCase.ExecuteAsync(new DiffRequest(oldInput, newInput), CancellationToken.None);

        Assert.True(result.OldInputFound);
        Assert.True(result.NewInputFound);
        Assert.NotEmpty(result.AddedNodes);
        Assert.NotEmpty(result.RemovedNodes);
        Assert.Contains("MultiImpl!T:MultiImpl.INotifier", result.AddedNodes);
    }

    [Fact]
    public async Task Diff_of_a_solution_against_itself_reports_no_node_or_edge_changes()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var useCase = new DiffUseCase();

        var result = await useCase.ExecuteAsync(new DiffRequest(input, input), CancellationToken.None);

        Assert.Empty(result.AddedNodes);
        Assert.Empty(result.RemovedNodes);
        Assert.Equal(0, result.AddedEdgeCount);
        Assert.Equal(0, result.RemovedEdgeCount);
    }

    /// <summary>Analyzes into a fresh temp output dir and returns that dir (the `--input` form every use case accepts) - left on disk for the test process lifetime rather than cleaned up per-call, since several tests each need their own analyzed fixture.</summary>
    private static async Task<string> AnalyzeAsync(string solutionPath)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-train02-{Guid.NewGuid():N}");
        var useCase = new AnalyzeUseCase(new WorkspaceLoader());
        var request = new AnalyzeRequest(solutionPath, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false);
        var result = await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);

        Assert.Equal(AnalyzeOutcome.Success, result.Outcome);
        return outputDir;
    }

    private static string FindRepoRoot([CallerFilePath] string thisFilePath = "")
    {
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", ".."));
    }
}
