using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>
/// Stage 3 DoD: golden BasicWebApi contains the calls-edge chain down to interface level, without
/// viaDi (DiResolver lands in stage 4 - that's when this fixture's AC-1 chain closes fully).
/// </summary>
public class AnalyzeBasicWebApiTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "BasicWebApi.sln");
    private static readonly string GoldenPath = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "BasicWebApi.clfg.zip");

    [Fact]
    public async Task Direct_interface_level_call_chain_exists_without_viaDi()
    {
        var (_, graph) = await AnalyzeAsync();

        var controllerToService = Assert.Single(graph.Edges, e =>
            e.From == "M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)" &&
            e.To == "M:Shop.Core.IOrderService.Get(System.Guid)");
        Assert.Equal("calls", controllerToService.Kind);
        Assert.Null(controllerToService.ViaDi);

        var serviceToRepository = Assert.Single(graph.Edges, e =>
            e.From == "M:Shop.Core.OrderService.Get(System.Guid)" &&
            e.To == "M:Shop.Core.IOrderRepository.Get(System.Guid)");
        Assert.Equal("calls", serviceToRepository.Kind);
        Assert.Null(serviceToRepository.ViaDi);
    }

    [Fact]
    public async Task Controller_method_has_cyclomatic_complexity_above_one_from_its_if_and_ternary()
    {
        // Branch tracking (conditions[] on edges, branches.json) is BranchExtractor's job - stage 4,
        // not built yet. What stage 3 CAN already report is cyclomatic complexity from the same
        // decision points (skill §Walkers), so assert that instead of conditions being populated.
        var (_, graph) = await AnalyzeAsync();

        var controllerMethod = graph.Nodes.Single(n => n.Id == "M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)");

        Assert.True(controllerMethod.Metrics!.Cyclomatic > 1, "Expected cyclomatic > 1 from the if/ternary in GetById.");

        var edge = graph.Edges.Single(e =>
            e.From == "M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)" &&
            e.To == "M:Shop.Core.IOrderService.Get(System.Guid)");
        Assert.Empty(edge.Conditions);
    }

    [Fact]
    public async Task Reproduces_checked_in_golden_byte_for_byte()
    {
        Assert.True(File.Exists(GoldenPath), $"Golden file missing: {GoldenPath}. Run tools/update-golden.sh.");

        var candidatePath = Path.Combine(Path.GetTempPath(), $"debtlens-basicwebapi-golden-{Guid.NewGuid():N}.clfg.zip");
        try
        {
            await AnalyzeIntoAsync(candidatePath);
            var differences = GoldenComparer.Compare(GoldenPath, candidatePath);
            Assert.True(differences.Count == 0, "Golden mismatch - re-run tools/update-golden.sh and review the diff:\n" + string.Join('\n', differences));
        }
        finally
        {
            File.Delete(candidatePath);
        }
    }

    private static async Task<(ClfgManifest Manifest, ClfgGraph Graph)> AnalyzeAsync()
    {
        var clfgPath = Path.Combine(Path.GetTempPath(), $"debtlens-basicwebapi-{Guid.NewGuid():N}.clfg.zip");
        try
        {
            await AnalyzeIntoAsync(clfgPath);
            return await ClfgReader.ReadAsync(clfgPath, CancellationToken.None);
        }
        finally
        {
            File.Delete(clfgPath);
        }
    }

    private static async Task AnalyzeIntoAsync(string clfgDestinationPath)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-basicwebapi-out-{Guid.NewGuid():N}");
        try
        {
            var useCase = new AnalyzeUseCase(new WorkspaceLoader());
            var request = new AnalyzeRequest(FixtureSln, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false);
            var result = await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);

            Assert.Equal(AnalyzeOutcome.Success, result.Outcome);

            File.Copy(Path.Combine(outputDir, "clfg.zip"), clfgDestinationPath, overwrite: true);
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
