using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>AC-3: a call in an else-branch carries conditions[0].outcome == "false" against a real branch; a 3-section switch produces 1 branch node with 3 outcomes.</summary>
public class AnalyzeBranchesTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "Branches", "Branches.sln");
    private static readonly string GoldenPath = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "Branches.clfg.zip");

    [Fact]
    public async Task AC3_else_branch_call_carries_false_outcome_against_an_existing_branch()
    {
        var (_, graph) = await AnalyzeAsync();

        var edge = graph.Edges.Single(e =>
            e.From == "Branches!M:Branches.BranchExamples.IfElse(System.Boolean)" &&
            e.To == "Branches!M:Branches.Logger.LogFalse");

        var condition = Assert.Single(edge.Conditions);
        Assert.Equal("false", condition.Outcome);
        Assert.Contains(graph.Branches, b => b.Id == condition.BranchId);
    }

    [Fact]
    public async Task AC3_three_section_switch_produces_one_branch_node_with_three_outcomes()
    {
        var (_, graph) = await AnalyzeAsync();

        var switchBranches = graph.Branches
            .Where(b => b.Method == "Branches!M:Branches.BranchExamples.ThreeWaySwitch(System.Int32)")
            .ToList();

        var branch = Assert.Single(switchBranches);
        Assert.Equal("switch", branch.Kind);
        Assert.Equal(3, branch.Outcomes.Count);
    }

    [Fact]
    public async Task Reproduces_checked_in_golden_byte_for_byte()
    {
        Assert.True(File.Exists(GoldenPath), $"Golden file missing: {GoldenPath}. Run tools/update-golden.sh.");

        var candidatePath = Path.Combine(Path.GetTempPath(), $"debtlens-branches-golden-{Guid.NewGuid():N}.clfg.zip");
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
        var clfgPath = Path.Combine(Path.GetTempPath(), $"debtlens-branches-{Guid.NewGuid():N}.clfg.zip");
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
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-branches-out-{Guid.NewGuid():N}");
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
