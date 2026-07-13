using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Formats.Clfg;
using DebtLens.Reachability;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>
/// AC-4 (fixture DeadCode): every deliberately-dead symbol is found with confidence:high; none of
/// the three named keep-cases (typeof, DTO-in-endpoint-signature, DI-registration) reach high, and
/// each carries its keptBy:* tag. AC-5 (fixture TestsConsumers): a symbol reachable only from a
/// [Fact] test lands in reachableOnlyFromTests, not in dead-code.
/// </summary>
public class DeadCodeTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string DeadCodeSln = Path.Combine(RepoRoot, "tests", "fixtures", "DeadCode", "DeadCode.sln");
    private static readonly string DeadCodeGolden = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "DeadCode.clfg.zip");
    private static readonly string TestsConsumersSln = Path.Combine(RepoRoot, "tests", "fixtures", "TestsConsumers", "TestsConsumers.sln");
    private static readonly string TestsConsumersGolden = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "TestsConsumers.clfg.zip");

    [Fact]
    public async Task AC4_deliberately_dead_symbols_are_high_confidence()
    {
        var graph = await AnalyzeAsync(DeadCodeSln);
        var result = ReachabilityEngine.Compute(graph, "auto");

        Assert.Contains(result.DeadCode, f => f.Node.Id == "DeadCode!M:DeadCode.LiveEntry.DeadPrivateMethod" && f.Confidence == Confidence.High);
        Assert.Contains(result.DeadCode, f => f.Node.Id == "DeadCode!T:DeadCode.DeadInternalHelper" && f.Confidence == Confidence.High);
    }

    [Theory]
    [InlineData("DeadCode!T:DeadCode.KeptByTypeofCase", "keptBy:nameof")]
    [InlineData("DeadCode!T:DeadCode.KeptByDiImpl", "keptBy:di")]
    [InlineData("DeadCode!T:DeadCode.Controllers.SampleDto", "keptBy:serialization")]
    public async Task AC4_keep_cases_never_reach_high_confidence_and_carry_their_tag(string nodeId, string expectedTag)
    {
        var graph = await AnalyzeAsync(DeadCodeSln);
        var result = ReachabilityEngine.Compute(graph, "auto");

        var finding = Assert.Single(result.DeadCode, f => f.Node.Id == nodeId);
        Assert.NotEqual(Confidence.High, finding.Confidence);
        Assert.Contains(expectedTag, finding.Node.Tags);
    }

    [Fact]
    public async Task Property_accessor_methods_get_no_node_and_the_property_itself_is_not_falsely_dead()
    {
        // Regression: OperationWalker.EmitMemberReference targets the PROPERTY symbol for reads/
        // writes, never the accessor method - so a separate get_X/set_X node structurally could
        // never receive an incoming edge, even for an actively-used property (e.g. SampleDto's
        // Description, read via `dto.Description` in DtoController.Post). Fixed by not walking
        // property accessors as their own nodes at all (SymbolWalker.IsWalkableMember).
        var graph = await AnalyzeAsync(DeadCodeSln);

        Assert.DoesNotContain(graph.Nodes, n => n.Id.Contains(".get_", StringComparison.Ordinal) || n.Id.Contains(".set_", StringComparison.Ordinal));

        var result = ReachabilityEngine.Compute(graph, "auto");
        Assert.DoesNotContain(result.DeadCode, f => f.Node.Id == "DeadCode!P:DeadCode.Controllers.SampleDto.Description");
        Assert.Contains(graph.Edges, e => e.To == "DeadCode!P:DeadCode.Controllers.SampleDto.Description" && e.Kind == "reads");
    }

    [Fact]
    public async Task AC5_symbol_reachable_only_from_a_test_is_not_reported_as_dead_code()
    {
        var graph = await AnalyzeAsync(TestsConsumersSln);
        var result = ReachabilityEngine.Compute(graph, "auto");

        Assert.DoesNotContain(result.DeadCode, f => f.Node.Id == "Lib!M:Lib.Calculator.OnlyCalledFromTests(System.Int32)");
        Assert.Contains(result.ReachableOnlyFromTests, n => n.Id == "Lib!M:Lib.Calculator.OnlyCalledFromTests(System.Int32)");
    }

    [Fact]
    public async Task DeadCode_fixture_reproduces_checked_in_golden_byte_for_byte()
    {
        await AssertGoldenMatchesAsync(DeadCodeSln, DeadCodeGolden);
    }

    [Fact]
    public async Task TestsConsumers_fixture_reproduces_checked_in_golden_byte_for_byte()
    {
        await AssertGoldenMatchesAsync(TestsConsumersSln, TestsConsumersGolden);
    }

    private static async Task AssertGoldenMatchesAsync(string solutionPath, string goldenPath)
    {
        Assert.True(File.Exists(goldenPath), $"Golden file missing: {goldenPath}. Run tools/update-golden.sh.");

        var candidatePath = Path.Combine(Path.GetTempPath(), $"debtlens-golden-{Guid.NewGuid():N}.clfg.zip");
        try
        {
            await AnalyzeIntoAsync(solutionPath, candidatePath);
            var differences = GoldenComparer.Compare(goldenPath, candidatePath);
            Assert.True(differences.Count == 0, "Golden mismatch - re-run tools/update-golden.sh and review the diff:\n" + string.Join('\n', differences));
        }
        finally
        {
            File.Delete(candidatePath);
        }
    }

    private static async Task<DebtLens.Core.Graph.ClfgGraph> AnalyzeAsync(string solutionPath)
    {
        var clfgPath = Path.Combine(Path.GetTempPath(), $"debtlens-deadcode-{Guid.NewGuid():N}.clfg.zip");
        try
        {
            await AnalyzeIntoAsync(solutionPath, clfgPath);
            var (_, graph) = await ClfgReader.ReadAsync(clfgPath, CancellationToken.None);
            return graph;
        }
        finally
        {
            File.Delete(clfgPath);
        }
    }

    private static async Task AnalyzeIntoAsync(string solutionPath, string clfgDestinationPath)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-deadcode-out-{Guid.NewGuid():N}");
        try
        {
            var useCase = new AnalyzeUseCase(new WorkspaceLoader());
            var request = new AnalyzeRequest(solutionPath, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false);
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
