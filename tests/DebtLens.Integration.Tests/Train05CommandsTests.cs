using System.Runtime.CompilerServices;
using System.Text.Json;
using DebtLens.Application.Estimation;
using DebtLens.Application.UseCases;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>ROADMAP-post-mvp.md train 0.5: Monte Carlo estimate, rates, calibrate, and interest I(d), exercised end-to-end.</summary>
public class Train05CommandsTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string MultiImplSln = Path.Combine(RepoRoot, "tests", "fixtures", "MultiImpl", "MultiImpl.sln");

    [Fact]
    public void MonteCarlo_point_mass_rate_produces_an_exact_total()
    {
        // optimistic == mostLikely == pessimistic -> no spread to sample, total must be exact.
        var counts = new Dictionary<string, int> { ["delete-symbol"] = 4 };
        var rates = new Dictionary<string, RateEstimate> { ["delete-symbol"] = new("delete-symbol", 2, 2, 2, DateTimeOffset.UtcNow) };

        var distribution = MonteCarloEngine.Simulate(counts, rates, sampleCount: 500, seed: 42);

        Assert.Equal(8, distribution.P50, precision: 6);
        Assert.Equal(8, distribution.P80, precision: 6);
    }

    [Fact]
    public void MonteCarlo_p80_is_never_less_than_p50_and_stays_within_the_pert_bounds()
    {
        var counts = new Dictionary<string, int> { ["delete-symbol"] = 10 };
        var rates = new Dictionary<string, RateEstimate> { ["delete-symbol"] = new("delete-symbol", 1, 2, 8, DateTimeOffset.UtcNow) };

        var distribution = MonteCarloEngine.Simulate(counts, rates, sampleCount: 20_000, seed: 7);

        Assert.True(distribution.P80 >= distribution.P50);
        Assert.True(distribution.P50 >= 10 * 1);
        Assert.True(distribution.P80 <= 10 * 8);
    }

    [Fact]
    public async Task Estimate_reads_a_changeset_as_one_delete_symbol_unit_per_entry()
    {
        var ratesPath = await WriteTempAsync("rates.json", JsonSerializer.Serialize(new RatesFile([new RateEstimate("delete-symbol", 1, 2, 4, DateTimeOffset.UtcNow)])));
        var changesetPath = await WriteTempAsync("changeset.json", JsonSerializer.Serialize(new Changeset(
            "T:Some.Root", "reason", DateTimeOffset.UtcNow,
            [new ChangesetEntry("T:Some.Root", "type", "f.cs", 1, false), new ChangesetEntry("M:Some.Method()", "method", "f.cs", 5, false)])));

        var result = await new EstimateUseCase().ExecuteAsync(
            new EstimateRequest("default", changesetPath, ratesPath, Samples: 2000, CapacityPeople: 2, CapacityHoursPerPersonPerWeek: 20, Seed: 1),
            CancellationToken.None);

        Assert.True(result.ProfileFound);
        Assert.True(result.ScopeFound);
        Assert.True(result.RatesFound);
        Assert.Equal(2, result.Counts["delete-symbol"]);
        Assert.Empty(result.MissingRateCategories);
        Assert.True(result.P50Hours > 0);
        Assert.True(result.P80Hours >= result.P50Hours);
        Assert.NotNull(result.P50Weeks);
        Assert.Equal(result.P50Hours / 40.0, result.P50Weeks!.Value, precision: 6);
    }

    [Fact]
    public async Task Estimate_reports_missing_rate_categories_instead_of_throwing()
    {
        var ratesPath = await WriteTempAsync("rates.json", JsonSerializer.Serialize(new RatesFile([])));
        var scopePath = await WriteTempAsync("counts.json", JsonSerializer.Serialize(new Dictionary<string, int> { ["delete-symbol"] = 3 }));

        var result = await new EstimateUseCase().ExecuteAsync(
            new EstimateRequest("default", scopePath, ratesPath, Samples: 100, CapacityPeople: null, CapacityHoursPerPersonPerWeek: null, Seed: 1),
            CancellationToken.None);

        Assert.Contains("delete-symbol", result.MissingRateCategories);
        Assert.Equal(0, result.P50Hours);
    }

    [Fact]
    public async Task Rates_set_then_list_roundtrips()
    {
        var ratesPath = Path.Combine(Path.GetTempPath(), $"debtlens-rates-{Guid.NewGuid():N}.json");
        var useCase = new RatesUseCase();

        await useCase.SetAsync(new RatesSetRequest(ratesPath, "replace-call", 0.25, 0.5, 1.5), CancellationToken.None);
        await useCase.SetAsync(new RatesSetRequest(ratesPath, "delete-symbol", 1, 2, 4), CancellationToken.None);
        // Upsert: setting the same category again replaces, does not duplicate.
        await useCase.SetAsync(new RatesSetRequest(ratesPath, "replace-call", 0.5, 1, 2), CancellationToken.None);

        var rates = await useCase.ListAsync(ratesPath, CancellationToken.None);

        Assert.Equal(2, rates.Rates.Count);
        var replaceCall = Assert.Single(rates.Rates, r => r.Category == "replace-call");
        Assert.Equal(0.5, replaceCall.Optimistic);
    }

    [Fact]
    public async Task Calibrate_derives_median_based_rates_and_reports_mmre()
    {
        var actualsPath = await WriteTempAsync("actuals.csv", string.Join('\n',
        [
            "category,estimatedHours,actualHours",
            "delete-symbol,2,1",
            "delete-symbol,2,3",
            "delete-symbol,2,2",
        ]));
        var ratesPath = Path.Combine(Path.GetTempPath(), $"debtlens-rates-{Guid.NewGuid():N}.json");

        var result = await new CalibrateUseCase().ExecuteAsync(new CalibrateRequest(ratesPath, actualsPath), CancellationToken.None);

        Assert.True(result.ActualsFound);
        Assert.Equal(3, result.ClosedTaskCount);
        var category = Assert.Single(result.Categories);
        Assert.Equal("delete-symbol", category.Category);
        Assert.Equal(2, category.NewMostLikely); // median(1,2,3) = 2
        Assert.Equal(1, category.NewOptimistic);
        Assert.Equal(3, category.NewPessimistic);
        Assert.True(File.Exists(ratesPath));
    }

    [Fact]
    public async Task Interest_computes_churn_proxy_hours_per_week_and_payback_when_churn_is_present()
    {
        var input = await AnalyzeWithChurnAsync(MultiImplSln);
        var (_, graph) = await DebtLens.Formats.Clfg.ClfgReader.ReadAsync(Path.Combine(input, "clfg.zip"), CancellationToken.None);
        var nodeWithMetrics = Assert.Single(graph.Nodes, n => n.Id == "MultiImpl!M:MultiImpl.Bootstrap.RunAsync(System.IServiceProvider,MultiImpl.AuditingService,MediatR.IMediator)");
        Assert.NotNull(nodeWithMetrics.Metrics?.Churn30);

        var result = await new InterestUseCase().ExecuteAsync(
            new InterestRequest(input, nodeWithMetrics.Id, HoursPerTouch: 1.0, WeeklySurveyPath: null, PrincipalHours: 10), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.True(result.NodeFound);
        Assert.True(result.HasChurnData);
        Assert.True(result.TotalInterestPerWeek > 0);
        Assert.NotNull(result.PaybackWeeks);
        Assert.Equal(10 / result.TotalInterestPerWeek, result.PaybackWeeks!.Value, precision: 6);
    }

    [Fact]
    public async Task Interest_reports_no_churn_data_without_analyze_churn()
    {
        var input = await AnalyzeAsync(MultiImplSln);

        var result = await new InterestUseCase().ExecuteAsync(
            new InterestRequest(input, "MultiImpl!M:MultiImpl.Bootstrap.RunAsync(System.IServiceProvider,MultiImpl.AuditingService,MediatR.IMediator)", 1.0, null, null),
            CancellationToken.None);

        Assert.True(result.NodeFound);
        Assert.False(result.HasChurnData);
        Assert.Equal(0, result.TotalInterestPerWeek);
        Assert.Null(result.PaybackWeeks);
    }

    private static async Task<string> WriteTempAsync(string name, string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"debtlens-train05-{Guid.NewGuid():N}-{name}");
        await File.WriteAllTextAsync(path, content);
        return path;
    }

    private static async Task<string> AnalyzeAsync(string solutionPath, bool includeChurn = false)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-train05-{Guid.NewGuid():N}");
        var useCase = new AnalyzeUseCase(new WorkspaceLoader());
        var request = new AnalyzeRequest(solutionPath, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false, IncludeChurn: includeChurn);
        var result = await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);

        Assert.Equal(AnalyzeOutcome.Success, result.Outcome);
        return outputDir;
    }

    private static Task<string> AnalyzeWithChurnAsync(string solutionPath) => AnalyzeAsync(solutionPath, includeChurn: true);

    private static string FindRepoRoot([CallerFilePath] string thisFilePath = "")
    {
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", ".."));
    }
}
