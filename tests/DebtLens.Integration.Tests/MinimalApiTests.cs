using System.Runtime.CompilerServices;
using DebtLens.Application.UseCases;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;
using Xunit;

namespace DebtLens.Integration.Tests;

/// <summary>
/// Fixture MinimalApi: both minimal-API handler shapes from EntrypointDetector - a method-group
/// handler (tags the existing method node) and an inline lambda handler (gets a synthesized
/// M:Program#endpoint:{VERB}:{route} node whose body is still walked for edges).
/// </summary>
public class MinimalApiTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string FixtureSln = Path.Combine(RepoRoot, "tests", "fixtures", "MinimalApi", "MinimalApi.sln");
    private static readonly string GoldenPath = Path.Combine(RepoRoot, "tests", "golden", "fixtures", "MinimalApi.clfg.zip");

    [Fact]
    public async Task Method_group_handler_is_tagged_as_an_http_entrypoint()
    {
        var graph = await AnalyzeAsync();

        var node = Assert.Single(graph.Nodes, n => n.Id == "MinimalApi!M:ItemHandlers.GetItem(System.Int32)");
        Assert.Contains("entrypoint:http", node.Tags);
        Assert.Contains("http:GET /items/{id}", node.Tags);
        Assert.Contains(graph.Entrypoints, e => e.Node == node.Id && e.Kind == EntrypointKind.Http && e.Route == "GET /items/{id}");
    }

    [Fact]
    public async Task Lambda_handler_gets_a_synthesized_endpoint_node_with_a_walked_body()
    {
        var graph = await AnalyzeAsync();

        var endpointNode = Assert.Single(graph.Nodes, n => n.Id == "MinimalApi!M:Program#endpoint:GET:/hello");
        Assert.Equal(NodeKind.Endpoint, endpointNode.Kind);
        Assert.Contains("entrypoint:http", endpointNode.Tags);

        Assert.Contains(graph.Edges, e => e.From == endpointNode.Id && e.To == "MinimalApi!M:Greeter.Greet" && e.Kind == EdgeKind.Calls);
    }

    [Fact]
    public async Task Fixture_reproduces_checked_in_golden_byte_for_byte()
    {
        Assert.True(File.Exists(GoldenPath), $"Golden file missing: {GoldenPath}. Run tools/update-golden.sh.");

        var candidatePath = Path.Combine(Path.GetTempPath(), $"debtlens-minimalapi-golden-{Guid.NewGuid():N}.clfg.zip");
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

    private static async Task<ClfgGraph> AnalyzeAsync()
    {
        var clfgPath = Path.Combine(Path.GetTempPath(), $"debtlens-minimalapi-{Guid.NewGuid():N}.clfg.zip");
        try
        {
            await AnalyzeIntoAsync(clfgPath);
            var (_, graph) = await ClfgReader.ReadAsync(clfgPath, CancellationToken.None);
            return graph;
        }
        finally
        {
            File.Delete(clfgPath);
        }
    }

    private static async Task AnalyzeIntoAsync(string clfgDestinationPath)
    {
        var outputDir = Path.Combine(Path.GetTempPath(), $"debtlens-minimalapi-out-{Guid.NewGuid():N}");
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
