using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>AC-2: INotifier.Send has edges to both implementations; the conditionally-registered one carries viaDi.conditional == true with a non-empty site.</summary>
public class AnalyzeMultiImplTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "MultiImpl", "MultiImpl.sln");
    private static readonly string GoldenPath = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "MultiImpl.clfg.zip");

    [Fact]
    public async Task AC2_interface_call_dispatches_to_both_implementations_conditional_one_flagged()
    {
        var (_, graph) = await AnalyzeAsync();

        var dispatchEdges = graph.Edges
            .Where(e => e.From == "MultiImpl!M:MultiImpl.INotifier.Send(System.String)")
            .ToList();

        Assert.Equal(2, dispatchEdges.Count);

        var toEmail = Assert.Single(dispatchEdges, e => e.To == "MultiImpl!M:MultiImpl.EmailNotifier.Send(System.String)");
        Assert.NotNull(toEmail.ViaDi);
        Assert.False(toEmail.ViaDi.Conditional);
        Assert.Contains("MultiImpl!M:MultiImpl.SmsNotifier.Send(System.String)", toEmail.ViaDi.Alternatives);

        var toSms = Assert.Single(dispatchEdges, e => e.To == "MultiImpl!M:MultiImpl.SmsNotifier.Send(System.String)");
        Assert.NotNull(toSms.ViaDi);
        Assert.True(toSms.ViaDi.Conditional);
        Assert.NotNull(toSms.ViaDi.Site);
        Assert.Contains("SMS_ENABLED", toSms.ViaDi.Condition);
    }

    [Fact]
    public async Task Reproduces_checked_in_golden_byte_for_byte()
    {
        Assert.True(File.Exists(GoldenPath), $"Golden file missing: {GoldenPath}. Run tools/update-golden.sh.");

        var candidatePath = Path.Combine(Path.GetTempPath(), $"debtlens-multiimpl-golden-{Guid.NewGuid():N}.clfg.zip");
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
        var clfgPath = Path.Combine(Path.GetTempPath(), $"debtlens-multiimpl-{Guid.NewGuid():N}.clfg.zip");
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
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-multiimpl-out-{Guid.NewGuid():N}");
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
