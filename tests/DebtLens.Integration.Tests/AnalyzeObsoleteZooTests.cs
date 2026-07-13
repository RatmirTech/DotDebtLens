using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>AC-6: every [Obsolete] symbol reports its message (or "&lt;none&gt;"), and --group-by reason merges identical messages.</summary>
public class AnalyzeObsoleteZooTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "ObsoleteZoo", "ObsoleteZoo.sln");
    private static readonly string GoldenPath = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "ObsoleteZoo.clfg.zip");

    [Fact]
    public async Task Every_obsolete_kind_is_captured_with_message_or_none_sentinel()
    {
        var clfgPath = await AnalyzeToTempAsync();
        try
        {
            var (_, graph) = await ClfgReader.ReadAsync(clfgPath, CancellationToken.None);
            var obsolete = graph.Nodes.Where(n => n.Obsolete.IsObsolete).ToDictionary(n => n.Id);

            Assert.Equal("Removed in v3; will throw at runtime", obsolete["ObsoleteZoo!M:ObsoleteZoo.OrderCalculator.CalculateDangerousDiscount(System.Decimal)"].Obsolete.Message);
            Assert.True(obsolete["ObsoleteZoo!M:ObsoleteZoo.OrderCalculator.CalculateDangerousDiscount(System.Decimal)"].Obsolete.IsError);

            Assert.Equal("Use ModernGadget instead", obsolete["ObsoleteZoo!M:ObsoleteZoo.OrderCalculator.CalculateLegacyDiscount(System.Decimal)"].Obsolete.Message);
            Assert.Equal("Use ModernGadget instead", obsolete["ObsoleteZoo!T:ObsoleteZoo.LegacyGadget"].Obsolete.Message);

            Assert.Null(obsolete["ObsoleteZoo!T:ObsoleteZoo.LegacyWidget"].Obsolete.Message);
            Assert.Null(obsolete["ObsoleteZoo!P:ObsoleteZoo.OrderCalculator.LegacyTaxRate"].Obsolete.Message);

            Assert.DoesNotContain("ObsoleteZoo!M:ObsoleteZoo.OrderCalculator.CalculateTotal(System.Decimal)", obsolete.Keys);
        }
        finally
        {
            File.Delete(clfgPath);
        }
    }

    [Fact]
    public async Task Group_by_reason_merges_symbols_with_the_same_message_and_lists_remaining_consumers()
    {
        var clfgPath = await AnalyzeToTempAsync();
        try
        {
            var useCase = new ObsoleteReportUseCase();
            var result = await useCase.ExecuteAsync(new ObsoleteReportRequest(clfgPath, "reason"), CancellationToken.None);

            Assert.True(result.InputFound);
            Assert.Equal(5, result.TotalCount);

            var mergedGroup = result.Groups.Single(g => g.Key == "Use ModernGadget instead");
            Assert.Equal(2, mergedGroup.Findings.Count);
            Assert.Contains(mergedGroup.Findings, f => f.Id == "ObsoleteZoo!M:ObsoleteZoo.OrderCalculator.CalculateLegacyDiscount(System.Decimal)");
            Assert.Contains(mergedGroup.Findings, f => f.Id == "ObsoleteZoo!T:ObsoleteZoo.LegacyGadget");

            var consumedMethod = mergedGroup.Findings.Single(f => f.Id == "ObsoleteZoo!M:ObsoleteZoo.OrderCalculator.CalculateLegacyDiscount(System.Decimal)");
            Assert.Contains("ObsoleteZoo!M:ObsoleteZoo.CheckoutFlow.ApplyDiscount(System.Decimal)", consumedMethod.Consumers);
        }
        finally
        {
            File.Delete(clfgPath);
        }
    }

    [Fact]
    public async Task Reproduces_checked_in_golden_byte_for_byte()
    {
        Assert.True(File.Exists(GoldenPath), $"Golden file missing: {GoldenPath}. Run tools/update-golden.sh.");

        var candidatePath = await AnalyzeToTempAsync();
        try
        {
            var differences = GoldenComparer.Compare(GoldenPath, candidatePath);
            Assert.True(differences.Count == 0, "Golden mismatch - re-run tools/update-golden.sh and review the diff:\n" + string.Join('\n', differences));
        }
        finally
        {
            File.Delete(candidatePath);
        }
    }

    private static async Task<string> AnalyzeToTempAsync()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-obsoletezoo-out-{Guid.NewGuid():N}");
        try
        {
            var useCase = new AnalyzeUseCase(new WorkspaceLoader());
            var request = new AnalyzeRequest(FixtureSln, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false);
            var result = await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);

            Assert.Equal(AnalyzeOutcome.Success, result.Outcome);

            var destination = Path.Combine(Path.GetTempPath(), $"debtlens-obsoletezoo-{Guid.NewGuid():N}.clfg.zip");
            File.Copy(Path.Combine(outputDir, "clfg.zip"), destination, overwrite: true);
            return destination;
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
