using System.Runtime.CompilerServices;
using System.Text.Json;
using DebtLens.Application.UseCases;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>ROADMAP-post-mvp.md train 0.3: SATD, MediatR dispatch, obsolete-cascade -> apply -> ai-report, and gate, exercised end-to-end against a real analyzed fixture.</summary>
public class Train03CommandsTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string MultiImplSln = Path.Combine(RepoRoot, "tests", "fixtures", "MultiImpl", "MultiImpl.sln");

    [Fact]
    public async Task Satd_finds_the_todo_comment_bound_to_its_enclosing_method()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var result = await new SatdUseCase().ExecuteAsync(new SatdRequest(input), CancellationToken.None);

        Assert.True(result.InputFound);
        var finding = Assert.Single(result.Findings, f => f.Pattern == "TODO");
        Assert.Equal("MultiImpl!M:MultiImpl.Bootstrap.RunAsync(System.IServiceProvider,MultiImpl.AuditingService,MediatR.IMediator)", finding.NodeId);
        Assert.Contains("health check", finding.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MediatR_send_dispatches_to_its_single_handler_and_publish_fans_out_to_every_handler()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var (_, graph) = await DebtLens.Formats.Clfg.ClfgReader.ReadAsync(Path.Combine(input, "clfg.zip"), CancellationToken.None);

        var sendEdges = graph.Edges.Where(e => e.Tags.Contains("mediator:send")).ToList();
        var sendEdge = Assert.Single(sendEdges);
        Assert.Equal("MultiImpl!M:MultiImpl.PingHandler.Handle(MultiImpl.PingRequest,System.Threading.CancellationToken)", sendEdge.To);
        Assert.Equal("rta", sendEdge.Certainty);

        var publishEdges = graph.Edges.Where(e => e.Tags.Contains("mediator:publish")).ToList();
        Assert.Equal(2, publishEdges.Count);
        Assert.Contains(publishEdges, e => e.To == "MultiImpl!M:MultiImpl.AuditPingedHandler.Handle(MultiImpl.PingedNotification,System.Threading.CancellationToken)");
        Assert.Contains(publishEdges, e => e.To == "MultiImpl!M:MultiImpl.MetricsPingedHandler.Handle(MultiImpl.PingedNotification,System.Threading.CancellationToken)");
    }

    [Fact]
    public async Task Obsolete_cascade_includes_root_and_its_exclusive_dispatch_fanout_ai_report_surfaces_the_boundary_caller()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var changesetPath = Path.Combine(Path.GetTempPath(), $"debtlens-changeset-{Guid.NewGuid():N}.json");

        try
        {
            var cascadeResult = await new ObsoleteCascadeUseCase().ExecuteAsync(
                new ObsoleteCascadeRequest(input, "MultiImpl!M:MultiImpl.AuditingService.RecordBroadcast(System.String)", "no longer needed", changesetPath),
                CancellationToken.None);

            Assert.True(cascadeResult.RootFound);
            var entryIds = cascadeResult.Changeset!.Entries.Select(e => e.NodeId).ToHashSet(StringComparer.Ordinal);
            Assert.Contains("MultiImpl!M:MultiImpl.AuditingService.RecordBroadcast(System.String)", entryIds);
            Assert.Contains("MultiImpl!M:MultiImpl.IAuditLogger.Log(System.String)", entryIds);
            Assert.Contains("MultiImpl!M:MultiImpl.FileAuditLogger.Log(System.String)", entryIds);
            Assert.Contains("MultiImpl!M:MultiImpl.NullAuditLogger.Log(System.String)", entryIds);
            Assert.All(cascadeResult.Changeset.Entries, e => Assert.False(e.AlreadyObsolete));

            var applyResult = await new ApplyUseCase().ExecuteAsync(new ApplyRequest(changesetPath), CancellationToken.None);
            Assert.True(applyResult.ChangesetFound);
            Assert.Equal(cascadeResult.Changeset.Entries.Count, applyResult.Changeset!.Entries.Count);

            var aiReportResult = await new AiReportUseCase().ExecuteAsync(new AiReportRequest(input, changesetPath), CancellationToken.None);
            Assert.True(aiReportResult.ChangesetFound);
            Assert.Contains(aiReportResult.Invariants, i => i.Contains("Bootstrap.RunAsync", StringComparison.Ordinal) && i.Contains("RecordBroadcast", StringComparison.Ordinal));
            Assert.Contains("Deprecate MultiImpl!M:MultiImpl.AuditingService.RecordBroadcast(System.String)", aiReportResult.JiraDraft);
        }
        finally
        {
            File.Delete(changesetPath);
        }
    }

    [Fact]
    public async Task Obsolete_cascade_on_unknown_root_reports_not_found()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var changesetPath = Path.Combine(Path.GetTempPath(), $"debtlens-changeset-{Guid.NewGuid():N}.json");

        var result = await new ObsoleteCascadeUseCase().ExecuteAsync(
            new ObsoleteCascadeRequest(input, "M:Nowhere.Nothing()", "reason", changesetPath), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.False(result.RootFound);
        Assert.False(File.Exists(changesetPath));
    }

    [Fact]
    public async Task Gate_passes_generous_thresholds_and_fails_a_zero_satd_threshold()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var useCase = new GateUseCase();

        var generousPolicyPath = await WritePolicyAsync(new { maxSatd = 100 });
        var generousResult = await useCase.ExecuteAsync(new GateRequest(input, generousPolicyPath, null), CancellationToken.None);
        Assert.True(generousResult.PolicyFound);
        Assert.True(generousResult.Passed);

        var strictPolicyPath = await WritePolicyAsync(new { maxSatd = 0 });
        var strictResult = await useCase.ExecuteAsync(new GateRequest(input, strictPolicyPath, null), CancellationToken.None);
        Assert.False(strictResult.Passed);
        Assert.Contains(strictResult.Checks, c => c.Name == "maxSatd" && !c.Passed);
    }

    [Fact]
    public async Task Gate_ratchet_bootstraps_a_baseline_on_first_run_then_compares_against_it()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var useCase = new GateUseCase();
        var policyDir = Path.Combine(Path.GetTempPath(), $"debtlens-gate-{Guid.NewGuid():N}");
        Directory.CreateDirectory(policyDir);
        var policyPath = Path.Combine(policyDir, "policy.json");
        await File.WriteAllTextAsync(policyPath, JsonSerializer.Serialize(new { ratchet = true }));

        var first = await useCase.ExecuteAsync(new GateRequest(input, policyPath, null), CancellationToken.None);
        Assert.True(first.Passed);
        Assert.True(first.BaselineWritten);
        Assert.True(File.Exists(Path.Combine(policyDir, "policy-baseline.json")));

        var second = await useCase.ExecuteAsync(new GateRequest(input, policyPath, null), CancellationToken.None);
        Assert.True(second.Passed);
        Assert.False(second.BaselineWritten);
        Assert.Contains(second.Checks, c => c.Name.StartsWith("ratchet:", StringComparison.Ordinal));
    }

    private static async Task<string> WritePolicyAsync(object policy)
    {
        var path = Path.Combine(Path.GetTempPath(), $"debtlens-policy-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(policy));
        return path;
    }

    private static async Task<string> AnalyzeAsync(string solutionPath)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-train03-{Guid.NewGuid():N}");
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
