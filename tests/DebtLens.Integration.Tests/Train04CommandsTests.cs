using System.Runtime.CompilerServices;
using System.Text.Json;
using DebtLens.Application.UseCases;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>ROADMAP-post-mvp.md train 0.4: import-usage, merge-annotations, the DL0006 staleness conjunction, and feature-flags, exercised end-to-end against real analyzed fixtures.</summary>
public class Train04CommandsTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string BasicWebApiSln = Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "BasicWebApi.sln");
    private static readonly string MultiImplSln = Path.Combine(RepoRoot, "tests", "fixtures", "MultiImpl", "MultiImpl.sln");
    private const string GetByIdId = "Shop.Api!M:Shop.Api.Controllers.OrdersController.GetById(System.Guid)";

    [Fact]
    public async Task Import_usage_attaches_runtime_evidence_to_the_matching_http_entrypoint()
    {
        var input = await AnalyzeAsync(BasicWebApiSln);
        var usagePath = await WriteJsonAsync(new[] { new { route = "GET /api/orders/{id}", rps = 0.0, windowDays = 30 } });

        var result = await new ImportUsageUseCase().ExecuteAsync(new ImportUsageRequest(input, usagePath, null), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.True(result.UsageFileFound);
        Assert.Equal(1, result.MatchedCount);
        Assert.Empty(result.UnmatchedRoutes);

        var (_, graph) = await DebtLens.Formats.Clfg.ClfgReader.ReadAsync(Path.Combine(input, "clfg.zip"), CancellationToken.None);
        var node = Assert.Single(graph.Nodes, n => n.Id == GetByIdId);
        var evidence = Assert.Single(node.Evidence);
        Assert.Equal("runtime", evidence.Provenance);
        Assert.StartsWith("0 req/s", evidence.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Import_usage_reports_unmatched_routes_without_throwing()
    {
        var input = await AnalyzeAsync(BasicWebApiSln);
        var usagePath = await WriteJsonAsync(new[] { new { route = "GET /not/a/real/route", rps = 5.0, windowDays = 30 } });

        var result = await new ImportUsageUseCase().ExecuteAsync(new ImportUsageRequest(input, usagePath, null), CancellationToken.None);

        Assert.Equal(0, result.MatchedCount);
        Assert.Contains("GET /not/a/real/route", result.UnmatchedRoutes);
    }

    [Fact]
    public async Task Merge_annotations_attaches_manual_evidence_and_reports_unknown_node_ids()
    {
        var input = await AnalyzeAsync(BasicWebApiSln);
        var annotationsPath = await WriteJsonAsync(new object[]
        {
            new { nodeId = GetByIdId, label = "stale-candidate", note = "confirmed by team", author = "alice" },
            new { nodeId = "M:Nowhere.Nothing()", label = "stale-candidate", note = "n/a", author = (string?)null },
        });

        var result = await new MergeAnnotationsUseCase().ExecuteAsync(new MergeAnnotationsRequest(input, annotationsPath, null), CancellationToken.None);

        Assert.Equal(1, result.MergedCount);
        Assert.Contains("M:Nowhere.Nothing()", result.UnknownNodeIds);

        var (_, graph) = await DebtLens.Formats.Clfg.ClfgReader.ReadAsync(Path.Combine(input, "clfg.zip"), CancellationToken.None);
        var node = Assert.Single(graph.Nodes, n => n.Id == GetByIdId);
        var evidence = Assert.Single(node.Evidence);
        Assert.Equal("manual", evidence.Provenance);
        Assert.Equal("stale-candidate", evidence.Kind);
        Assert.Equal("alice", evidence.Reference);
    }

    [Fact]
    public async Task Stale_requires_all_three_conditions_two_out_of_three_is_not_enough()
    {
        var input = await AnalyzeAsync(BasicWebApiSln);

        // Only runtime evidence (zero rps) - no manual confirmation yet.
        var usagePath = await WriteJsonAsync(new[] { new { route = "GET /api/orders/{id}", rps = 0.0, windowDays = 30 } });
        await new ImportUsageUseCase().ExecuteAsync(new ImportUsageRequest(input, usagePath, null), CancellationToken.None);

        var partial = await new StaleUseCase().ExecuteAsync(new StaleRequest(input), CancellationToken.None);
        Assert.Empty(partial.Endpoints);

        // Now add the manual confirmation too - all three conditions met (GetById has no other caller in the fixture).
        var annotationsPath = await WriteJsonAsync(new[] { new { nodeId = GetByIdId, label = "stale-candidate", note = "confirmed by team", author = (string?)null } });
        await new MergeAnnotationsUseCase().ExecuteAsync(new MergeAnnotationsRequest(input, annotationsPath, null), CancellationToken.None);

        var full = await new StaleUseCase().ExecuteAsync(new StaleRequest(input), CancellationToken.None);
        var finding = Assert.Single(full.Endpoints);
        Assert.Equal(GetByIdId, finding.NodeId);
        Assert.Equal(3, finding.Reasons.Count);
    }

    [Fact]
    public async Task Feature_flags_reports_undefined_constant_and_active_toggle_verdicts()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var result = await new FeatureFlagsUseCase().ExecuteAsync(new FeatureFlagsRequest(input), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.Equal(3, result.Flags.Count);

        var newCheckout = Assert.Single(result.Flags, f => f.Name == "NewCheckout");
        Assert.Equal("active-toggle", newCheckout.Verdict);
        Assert.False(newCheckout.EnvironmentValues["Default"]);
        Assert.True(newCheckout.EnvironmentValues["Production"]);

        var legacyExport = Assert.Single(result.Flags, f => f.Name == "LegacyExport");
        Assert.Equal("constant", legacyExport.Verdict);

        var ghostFlag = Assert.Single(result.Flags, f => f.Name == "GhostFlag");
        Assert.Equal("undefined", ghostFlag.Verdict);
        Assert.Empty(ghostFlag.EnvironmentValues);
    }

    private static async Task<string> WriteJsonAsync(object value)
    {
        var path = Path.Combine(Path.GetTempPath(), $"debtlens-train04-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(value));
        return path;
    }

    private static async Task<string> AnalyzeAsync(string solutionPath)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-train04-{Guid.NewGuid():N}");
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
