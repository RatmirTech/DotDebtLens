using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text.Json;
using DebtLens.Application.Estimation;
using DebtLens.Application.UseCases;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Rules.Abstractions;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>ROADMAP-post-mvp.md train 1.0 (CLI/format scope): CLFG 2.0 assembly-qualified IDs, `debtlens convert`, and the IDebtRule/IWorkProfileProvider SDK extension points.</summary>
public class Train10CommandsTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string MultiImplSln = Path.Combine(RepoRoot, "tests", "fixtures", "MultiImpl", "MultiImpl.sln");

    [Fact]
    public async Task Analyze_produces_assembly_qualified_node_ids()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var (manifest, graph) = await ClfgReader.ReadAsync(Path.Combine(input, "clfg.zip"), CancellationToken.None);

        Assert.Equal("2.0.0", manifest.SchemaVersion);
        Assert.NotEmpty(graph.Nodes);
        Assert.All(graph.Nodes, n => Assert.StartsWith("MultiImpl!", n.Id, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Analyze_runs_a_registered_custom_IDebtRule_and_appends_its_finding_to_the_sarif_output()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-train10-customrule-{Guid.NewGuid():N}");
        var useCase = new AnalyzeUseCase(new WorkspaceLoader(), customRules: [new AlwaysFlagsTypesRule()]);
        var request = new AnalyzeRequest(MultiImplSln, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false);

        var result = await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);
        Assert.Equal(AnalyzeOutcome.Success, result.Outcome);

        var sarifJson = await File.ReadAllTextAsync(Path.Combine(outputDir, "findings.sarif"));
        Assert.Contains("\"DL9001\"", sarifJson, StringComparison.Ordinal);
        Assert.Contains("custom-rule-flagged", sarifJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Estimate_resolves_a_profile_from_a_registered_custom_IWorkProfileProvider()
    {
        var scopePath = await WriteTempAsync("scope.json", JsonSerializer.Serialize(new Dictionary<string, int> { ["widget-swap"] = 2 }));
        var ratesPath = await WriteTempAsync("rates.json", JsonSerializer.Serialize(new RatesFile([new RateEstimate("widget-swap", 1, 2, 4, DateTimeOffset.UtcNow)])));
        var useCase = new EstimateUseCase(customProfileProviders: [new FakeWorkProfileProvider()]);

        var result = await useCase.ExecuteAsync(
            new EstimateRequest("fake-custom-profile", scopePath, ratesPath, Samples: 500, CapacityPeople: null, CapacityHoursPerPersonPerWeek: null, Seed: 1),
            CancellationToken.None);

        Assert.True(result.ProfileFound);
        Assert.True(result.ScopeFound);
        Assert.True(result.RatesFound);
        Assert.True(result.P50Hours > 0);
    }

    private sealed class AlwaysFlagsTypesRule : IDebtRule
    {
        public string RuleId => "DL9001";

        public string RuleName => "custom-rule-flagged";

        public IReadOnlyList<DebtRuleFinding> Evaluate(ClfgGraph graph) =>
            graph.Nodes.Where(n => n.Kind == NodeKind.Type)
                .Select(n => new DebtRuleFinding(n.Id, $"custom-rule-flagged: {n.Name}", DebtRuleSeverity.Note))
                .ToList();
    }

    private sealed class FakeWorkProfileProvider : IWorkProfileProvider
    {
        public WorkProfile GetProfile() => new("fake-custom-profile", [new WorkCategory("widget-swap", "Swap one widget for another.")]);
    }

    [Fact]
    public async Task Gate_blocks_a_banned_package_with_no_grace_period_and_writes_a_sarif_finding()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var policyPath = await WriteTempAsync("policy.json", JsonSerializer.Serialize(new GatePolicy(
            BannedPackages: [new BannedPackageRule("Microsoft.Extensions.Options", "superseded by the new options pipeline")])));
        var sarifPath = Path.Combine(Path.GetTempPath(), $"debtlens-train10-gate-{Guid.NewGuid():N}.sarif");

        var result = await new GateUseCase().ExecuteAsync(new GateRequest(input, policyPath, JunitOutputPath: null, sarifPath), CancellationToken.None);

        Assert.True(result.PolicyFound);
        Assert.False(result.Passed);
        Assert.Contains("Microsoft.Extensions.Options", result.Metrics.BannedPackagesBlocking);
        Assert.Contains(result.Checks, c => c.Name == "bannedPackages" && !c.Passed);

        var sarifJson = await File.ReadAllTextAsync(sarifPath);
        Assert.Contains("\"DL0008\"", sarifJson, StringComparison.Ordinal);
        Assert.Contains("superseded by the new options pipeline", sarifJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Gate_allows_a_banned_package_still_within_its_grace_period()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var policyPath = await WriteTempAsync("policy.json", JsonSerializer.Serialize(new GatePolicy(
            BannedPackages: [new BannedPackageRule("Microsoft.Extensions.Options", "migrating off it", DateTimeOffset.UtcNow.AddDays(30))])));

        var result = await new GateUseCase().ExecuteAsync(new GateRequest(input, policyPath, JunitOutputPath: null), CancellationToken.None);

        Assert.True(result.Passed);
        Assert.Contains("Microsoft.Extensions.Options", result.Metrics.BannedPackagesInUse);
        Assert.Empty(result.Metrics.BannedPackagesBlocking);
        Assert.Contains(result.Checks, c => c.Name == "bannedPackages" && c.Passed);
    }

    private static async Task<string> WriteTempAsync(string name, string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"debtlens-train10-{Guid.NewGuid():N}-{name}");
        await File.WriteAllTextAsync(path, content);
        return path;
    }

    [Fact]
    public async Task Convert_migrates_a_legacy_report_and_remaps_every_reference()
    {
        var legacyPath = Path.Combine(Path.GetTempPath(), $"debtlens-train10-legacy-{Guid.NewGuid():N}.clfg.zip");
        var newPath = Path.Combine(Path.GetTempPath(), $"debtlens-train10-new-{Guid.NewGuid():N}.clfg.zip");
        try
        {
            await WriteLegacyClfgZipAsync(legacyPath);

            var result = await new ConvertUseCase().ExecuteAsync(new ConvertRequest(legacyPath, newPath), CancellationToken.None);

            Assert.True(result.InputFound);
            Assert.False(result.AlreadyCurrentVersion);
            Assert.Equal("1.3.0", result.OldSchemaVersion);
            Assert.Equal("2.0.0", result.NewSchemaVersion);
            Assert.Equal(2, result.NodeCount);
            // "M:System.Console.WriteLine(System.String)" never had its own Node in the legacy report.
            Assert.Equal(1, result.UnresolvedReferenceCount);

            var (manifest, graph) = await ClfgReader.ReadAsync(newPath, CancellationToken.None);
            Assert.Equal("2.0.0", manifest.SchemaVersion);

            var controller = Assert.Single(graph.Nodes, n => n.Kind == NodeKind.Method && n.Name == "Handle");
            Assert.Equal("Shop.Api!M:Shop.Api.NotifyHandler.Handle(System.String)", controller.Id);

            var edge = Assert.Single(graph.Edges);
            Assert.Equal("Shop.Api!M:Shop.Api.NotifyHandler.Handle(System.String)", edge.From);
            // Unresolved reference: left as its bare 1.x ID, not guessed.
            Assert.Equal("M:System.Console.WriteLine(System.String)", edge.To);

            var branch = Assert.Single(graph.Branches);
            Assert.Equal("B:Shop.Api!M:Shop.Api.NotifyHandler.Handle(System.String)#1", branch.Id);

            var entrypoint = Assert.Single(graph.Entrypoints);
            Assert.Equal("Shop.Api!M:Shop.Api.NotifyHandler.Handle(System.String)", entrypoint.Node);
        }
        finally
        {
            File.Delete(legacyPath);
            File.Delete(newPath);
        }
    }

    [Fact]
    public async Task Convert_on_an_already_current_report_is_a_no_op()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var newPath = Path.Combine(Path.GetTempPath(), $"debtlens-train10-noop-{Guid.NewGuid():N}.clfg.zip");

        var result = await new ConvertUseCase().ExecuteAsync(new ConvertRequest(input, newPath), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.True(result.AlreadyCurrentVersion);
        Assert.False(File.Exists(newPath));
    }

    [Fact]
    public async Task Convert_reports_missing_input_without_throwing()
    {
        var result = await new ConvertUseCase().ExecuteAsync(
            new ConvertRequest(Path.Combine(Path.GetTempPath(), $"debtlens-does-not-exist-{Guid.NewGuid():N}"), "/tmp/wherever.clfg.zip"),
            CancellationToken.None);

        Assert.False(result.InputFound);
    }

    [Fact]
    public async Task Consumers_lists_every_direct_caller_of_a_node()
    {
        var input = await AnalyzeAsync(MultiImplSln);

        var result = await new ConsumersUseCase().ExecuteAsync(
            new ConsumersRequest(input, "MultiImpl!M:MultiImpl.IAuditLogger.Log(System.String)"), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.True(result.NodeFound);
        Assert.Contains(result.Consumers, c => c.NodeId == "MultiImpl!M:MultiImpl.AuditingService.RecordBroadcast(System.String)" && c.EdgeKind == "calls");
    }

    [Fact]
    public async Task Consumers_reports_unknown_node_without_throwing()
    {
        var input = await AnalyzeAsync(MultiImplSln);

        var result = await new ConsumersUseCase().ExecuteAsync(new ConsumersRequest(input, "MultiImpl!M:Nowhere.Nothing()"), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.False(result.NodeFound);
        Assert.Empty(result.Consumers);
    }

    [Fact]
    public async Task VerifyChangeSet_flags_a_node_id_that_no_longer_exists_in_the_current_report()
    {
        var input = await AnalyzeAsync(MultiImplSln);
        var changesetPath = Path.Combine(Path.GetTempPath(), $"debtlens-train10-changeset-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(changesetPath, JsonSerializer.Serialize(new Changeset(
            "MultiImpl!T:MultiImpl.IAuditLogger", "test", DateTimeOffset.UtcNow,
            [
                new ChangesetEntry("MultiImpl!M:MultiImpl.IAuditLogger.Log(System.String)", "method", "IAuditLogger.cs", 1, false),
                new ChangesetEntry("MultiImpl!M:Nowhere.Nothing()", "method", "f.cs", 1, false),
            ])));

        var result = await new VerifyChangeSetUseCase().ExecuteAsync(new VerifyChangeSetRequest(input, changesetPath), CancellationToken.None);

        Assert.True(result.InputFound);
        Assert.True(result.ChangesetFound);
        Assert.False(result.IsValid);
        Assert.Equal(["MultiImpl!M:Nowhere.Nothing()"], result.DriftedNodeIds);
        Assert.Contains(result.Entries, e => e.NodeId == "MultiImpl!M:MultiImpl.IAuditLogger.Log(System.String)" && e.StillExists);
    }

    /// <summary>
    /// Hand-builds a pre-2.0-shaped clfg.zip (bare doc-comment IDs, schemaVersion 1.3.0) without going
    /// through ClfgWriter (which always stamps the CURRENT schema version) - this is the only way to
    /// get a genuine legacy artifact to migrate in a test. One resolvable node reference (the method
    /// itself, reused as its own branch/entrypoint) and one unresolvable one (a framework method that
    /// never got its own Node, exactly like a real `analyze` run's edges to BCL/framework targets).
    /// </summary>
    private static async Task WriteLegacyClfgZipAsync(string path)
    {
        const string bareMethodId = "M:Shop.Api.NotifyHandler.Handle(System.String)";
        const string bareTypeId = "T:Shop.Api.NotifyHandler";

        var manifest = new ClfgManifest(
            "1.3.0", "0.1.0", "Shop.sln", "net8.0", DateTimeOffset.UtcNow, null, false, [],
            new ClfgOptions(true, false), new ClfgCounts(2, 1, 1, 1, 1), []);

        var nodes = new List<Node>
        {
            new(bareTypeId, NodeKind.Type, "NotifyHandler", null, "Shop.Api", [], [], ObsoleteInfo.NotObsolete, null, Accessibility.Public, null, "Shop.Api"),
            new(bareMethodId, NodeKind.Method, "Handle", bareTypeId, "Shop.Api", [], [], ObsoleteInfo.NotObsolete, new NodeMetrics(3, 1), Accessibility.Public, null, "Shop.Api"),
        };
        var edges = new List<Edge> { new(bareMethodId, "M:System.Console.WriteLine(System.String)", EdgeKind.Calls, null, [], null, []) };
        var branches = new List<Branch> { new($"B:{bareMethodId}#1", bareMethodId, BranchKind.If, "x != null", new Location("NotifyHandler.cs", 5), ["true", "false"]) };
        var entrypoints = new List<Entrypoint> { new(bareMethodId, EntrypointKind.Http, "GET /notify") };

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(path);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        await WriteEntryAsync(archive, "manifest.json", manifest);
        await WriteEntryAsync(archive, "nodes-000.json", nodes);
        await WriteEntryAsync(archive, "edges-000.json", edges);
        await WriteEntryAsync(archive, "branches.json", branches);
        await WriteEntryAsync(archive, "entrypoints.json", entrypoints);
        await WriteEntryAsync(archive, "packages.json", (List<PackageRef>)[]);
    }

    private static async Task WriteEntryAsync<T>(ZipArchive archive, string entryName, T value)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        await using var entryStream = entry.Open();
        await JsonSerializer.SerializeAsync(entryStream, value, ClfgSerializerOptions.Relaxed, CancellationToken.None);
    }

    private static async Task<string> AnalyzeAsync(string solutionPath)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-train10-{Guid.NewGuid():N}");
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
