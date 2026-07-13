using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>
/// AC-1: OrdersController.GetById -> IOrderService.Get -> (viaDi) OrderService.Get ->
/// IOrderRepository.Get -> (viaDi) OrderRepository.Get, a single continuous chain of calls edges.
/// </summary>
public class AnalyzeBasicWebApiTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "BasicWebApi.sln");
    private static readonly string GoldenPath = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "BasicWebApi.clfg.zip");

    [Fact]
    public async Task AC1_full_chain_from_controller_to_repository_with_viaDi_on_interface_hops()
    {
        var (_, graph) = await AnalyzeAsync();

        var controllerToService = Assert.Single(graph.Edges, e =>
            e.From == "Shop.Api!M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)" &&
            e.To == "Shop.Core!M:Shop.Core.IOrderService.Get(System.Guid)");
        Assert.Equal("calls", controllerToService.Kind);
        Assert.Null(controllerToService.ViaDi);

        var serviceInterfaceToImpl = Assert.Single(graph.Edges, e =>
            e.From == "Shop.Core!M:Shop.Core.IOrderService.Get(System.Guid)" &&
            e.To == "Shop.Core!M:Shop.Core.OrderService.Get(System.Guid)");
        Assert.Equal("calls", serviceInterfaceToImpl.Kind);
        Assert.NotNull(serviceInterfaceToImpl.ViaDi);
        Assert.Equal("Scoped", serviceInterfaceToImpl.ViaDi.Lifetime);
        Assert.False(serviceInterfaceToImpl.ViaDi.Conditional);

        var serviceToRepository = Assert.Single(graph.Edges, e =>
            e.From == "Shop.Core!M:Shop.Core.OrderService.Get(System.Guid)" &&
            e.To == "Shop.Core!M:Shop.Core.IOrderRepository.Get(System.Guid)");
        Assert.Equal("calls", serviceToRepository.Kind);
        Assert.Null(serviceToRepository.ViaDi);

        var repositoryInterfaceToImpl = Assert.Single(graph.Edges, e =>
            e.From == "Shop.Core!M:Shop.Core.IOrderRepository.Get(System.Guid)" &&
            e.To == "Shop.Core!M:Shop.Core.OrderRepository.Get(System.Guid)");
        Assert.Equal("calls", repositoryInterfaceToImpl.Kind);
        Assert.NotNull(repositoryInterfaceToImpl.ViaDi);
        Assert.Equal("Scoped", repositoryInterfaceToImpl.ViaDi.Lifetime);
    }

    [Fact]
    public async Task Controller_method_carries_if_and_ternary_conditions_on_its_edges()
    {
        var (_, graph) = await AnalyzeAsync();

        var edgeToService = graph.Edges.Single(e =>
            e.From == "Shop.Api!M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)" &&
            e.To == "Shop.Core!M:Shop.Core.IOrderService.Get(System.Guid)");
        var ifBranch = Assert.Single(edgeToService.Conditions);
        Assert.Equal("true", ifBranch.Outcome);

        var edgeToOk = graph.Edges.Single(e =>
            e.From == "Shop.Api!M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)" &&
            e.To == "Microsoft.AspNetCore.Mvc.Core!M:Microsoft.AspNetCore.Mvc.ControllerBase.Ok(System.Object)");
        Assert.Contains(edgeToOk.Conditions, c => c.Outcome == "false"); // "order is null ? NotFound() : Ok(order)"

        var controllerMethod = graph.Nodes.Single(n => n.Id == "Shop.Api!M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)");
        Assert.True(controllerMethod.Metrics!.Cyclomatic > 1, "Expected cyclomatic > 1 from the if/ternary in GetById.");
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
