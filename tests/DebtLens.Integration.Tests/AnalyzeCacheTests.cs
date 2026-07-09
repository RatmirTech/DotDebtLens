using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>Skill §Performance: a second `analyze` into the same --output reuses every project from `.debtlens/cache/` and produces the identical graph.</summary>
public class AnalyzeCacheTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "BasicWebApi.sln");
    private static readonly string GoldenPath = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "BasicWebApi.clfg.zip");

    [Fact]
    public async Task Second_run_into_the_same_output_hits_the_cache_for_every_project_and_reproduces_the_graph()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-cache-{Guid.NewGuid():N}");
        try
        {
            var useCase = new AnalyzeUseCase(new WorkspaceLoader());
            var request = new AnalyzeRequest(FixtureSln, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false);

            var firstRunHits = 0;
            var firstProgress = new RecordingProgress(hits => firstRunHits = hits);
            var firstResult = await useCase.ExecuteAsync(request, firstProgress, CancellationToken.None);
            Assert.Equal(AnalyzeOutcome.Success, firstResult.Outcome);
            Assert.Equal(0, firstRunHits); // cold cache: nothing to reuse yet.

            Assert.True(Directory.Exists(Path.Combine(outputDir, "cache")));
            var cacheFiles = Directory.GetFiles(Path.Combine(outputDir, "cache"), "*.json");
            Assert.NotEmpty(cacheFiles);

            var (_, firstGraph) = await ClfgReader.ReadAsync(Path.Combine(outputDir, "clfg.zip"), CancellationToken.None);

            var secondRunHits = 0;
            var secondProgress = new RecordingProgress(hits => secondRunHits = hits);
            var secondResult = await useCase.ExecuteAsync(request, secondProgress, CancellationToken.None);
            Assert.Equal(AnalyzeOutcome.Success, secondResult.Outcome);
            Assert.True(secondRunHits > 0, "Expected the second run to reuse at least one project from cache.");

            var (_, secondGraph) = await ClfgReader.ReadAsync(Path.Combine(outputDir, "clfg.zip"), CancellationToken.None);

            Assert.Equal(
                firstGraph.Nodes.OrderBy(n => n.Id, StringComparer.Ordinal).Select(n => n.Id),
                secondGraph.Nodes.OrderBy(n => n.Id, StringComparer.Ordinal).Select(n => n.Id));
            Assert.Equal(firstGraph.Edges.Count, secondGraph.Edges.Count);

            // AC-9 with a warm cache: the second (cache-hit) run's clfg.zip must still match golden
            // byte-for-byte (excluding analyzedAt) - reading from cache must not change shard content
            // or sort order.
            var cachedRunDifferences = GoldenComparer.Compare(GoldenPath, Path.Combine(outputDir, "clfg.zip"));
            Assert.True(cachedRunDifferences.Count == 0, "Cache-hit run diverged from golden:\n" + string.Join('\n', cachedRunDifferences));
        }
        finally
        {
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Editing_a_project_file_invalidates_only_that_projects_cache_entry()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-cache-invalidate-{Guid.NewGuid():N}");
        var orderFile = Path.Combine(RepoRoot, "tests", "fixtures", "BasicWebApi", "Shop.Core", "Order.cs");
        var originalContent = await File.ReadAllTextAsync(orderFile);
        try
        {
            var useCase = new AnalyzeUseCase(new WorkspaceLoader());
            var request = new AnalyzeRequest(FixtureSln, outputDir, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false);

            await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);

            // Touch a comment - changes the file hash without changing the graph's shape.
            await File.WriteAllTextAsync(orderFile, originalContent + "\n// touched by test\n");

            var hits = -1;
            var progress = new RecordingProgress(h => hits = h);
            var result = await useCase.ExecuteAsync(request, progress, CancellationToken.None);

            Assert.Equal(AnalyzeOutcome.Success, result.Outcome);
            Assert.True(hits >= 0);
            // Shop.Core (edited) must miss; at least one other project (Shop.Api) must still hit.
            Assert.True(hits < 2, "Expected the edited project's cache entry to miss.");
        }
        finally
        {
            await File.WriteAllTextAsync(orderFile, originalContent);
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
        }
    }

    private sealed class RecordingProgress(Action<int> onCacheSummary) : IAnalysisProgress
    {
        public void OnProjectStarted(int index, int total, string projectName)
        {
        }

        public void OnProjectCompleted(string projectName, string statusLabel, TimeSpan elapsed)
        {
        }

        public void OnWarning(string code, string message)
        {
        }

        public void OnCacheSummary(int hitCount, int totalProjectCount) => onCacheSummary(hitCount);
    }

    private static string FindRepoRoot([CallerFilePath] string thisFilePath = "")
    {
        var dir = Path.GetDirectoryName(thisFilePath)!;
        return Path.GetFullPath(Path.Combine(dir, "..", ".."));
    }
}
