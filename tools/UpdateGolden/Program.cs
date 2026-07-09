using System.IO.Compression;
using DebtLens.Application.UseCases;
using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Workspace;

// Regenerates the golden CLFG artifact and the annotated JSON Schema example. Run consciously via
// tools/update-golden.sh, never automatically - the skill (§10) requires a human to review the diff
// of regenerated goldens as code before committing them.
//
// The graph below intentionally mirrors the worked example in skills/debtlens-clfg-format/SKILL.md
// (OrdersController -> IOrderService -> OrderService -> IOrderRepository -> OrderRepository) and the
// AC-1 chain from mvp-cli.md, so the golden artifact and the docs stay visibly in sync. This is a
// deliberately small, hand-built graph - not a live analyze run - because SymbolWalker/OperationWalker
// don't exist until plan stage 3; once they land, the golden set expands to fixture-derived graphs.

var prettyOptions = new System.Text.Json.JsonSerializerOptions
{
    WriteIndented = true,
    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
};
var repoRoot = FindRepoRoot();
var graph = BuildSampleGraph();
var manifestInput = new ClfgManifestInput(
    ToolVersion: "0.1.0",
    Solution: "Shop.sln",
    Tfm: "net8.0",
    AnalyzedAt: DateTimeOffset.Parse("2026-06-10T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
    Commit: "abc123",
    Degraded: false,
    DegradedProjects: [],
    Options: new ClfgOptions(IncludeTests: true, Snippets: false),
    Warnings: [new ClfgWarningCount("DLW001", 1)]);

var goldenPath = Path.Combine(repoRoot, "tests", "golden", "basic-web-api.clfg.zip");
await ClfgWriter.WriteAsync(goldenPath, manifestInput, graph, CancellationToken.None);
Console.WriteLine($"wrote {goldenPath}");

var exampleDir = Path.Combine(repoRoot, "docs", "clfg-schema", "example");
Directory.CreateDirectory(exampleDir);
foreach (var file in Directory.GetFiles(exampleDir, "*.json"))
{
    File.Delete(file);
}

using (var archive = ZipFile.OpenRead(goldenPath))
{
    foreach (var entry in archive.Entries)
    {
        var json = await new StreamReader(entry.Open()).ReadToEndAsync();
        var pretty = System.Text.Json.JsonSerializer.Serialize(
            System.Text.Json.JsonDocument.Parse(json).RootElement,
            prettyOptions);
        await File.WriteAllTextAsync(Path.Combine(exampleDir, entry.Name), pretty);
    }
}

Console.WriteLine($"wrote annotated example to {exampleDir}");

// Fixture-derived goldens (plan stage 3): a real analyze run through AnalyzeUseCase, not a hand-built
// graph. Kept in a separate tests/golden/fixtures/ subdirectory so they're never confused with the
// hand-built sample above.
await RegenerateFixtureGoldenAsync(repoRoot, "BasicWebApi", Path.Combine("BasicWebApi", "BasicWebApi.sln"));
await RegenerateFixtureGoldenAsync(repoRoot, "ObsoleteZoo", Path.Combine("ObsoleteZoo", "ObsoleteZoo.sln"));
await RegenerateFixtureGoldenAsync(repoRoot, "MultiImpl", Path.Combine("MultiImpl", "MultiImpl.sln"));
await RegenerateFixtureGoldenAsync(repoRoot, "Branches", Path.Combine("Branches", "Branches.sln"));
await RegenerateFixtureGoldenAsync(repoRoot, "DeadCode", Path.Combine("DeadCode", "DeadCode.sln"));
await RegenerateFixtureGoldenAsync(repoRoot, "TestsConsumers", Path.Combine("TestsConsumers", "TestsConsumers.sln"));
await RegenerateFixtureGoldenAsync(repoRoot, "MinimalApi", Path.Combine("MinimalApi", "MinimalApi.sln"));

return;

static async Task RegenerateFixtureGoldenAsync(string repoRoot, string fixtureName, string relativeSlnPath)
{
    var solutionPath = Path.Combine(repoRoot, "tests", "fixtures", relativeSlnPath);
    var tempOutput = Path.Combine(Path.GetTempPath(), $"debtlens-golden-{fixtureName}-{Guid.NewGuid():N}");

    var useCase = new AnalyzeUseCase(new WorkspaceLoader());
    var request = new AnalyzeRequest(solutionPath, tempOutput, Tfm: null, IncludeTests: true, ExcludeGlobs: [], IncludeSnippets: false);
    var result = await useCase.ExecuteAsync(request, NullAnalysisProgress.Instance, CancellationToken.None);

    if (result.Outcome != AnalyzeOutcome.Success)
    {
        throw new InvalidOperationException($"{fixtureName}: expected AnalyzeOutcome.Success, got {result.Outcome} ({result.ErrorMessage}).");
    }

    var fixtureGoldenDir = Path.Combine(repoRoot, "tests", "golden", "fixtures");
    Directory.CreateDirectory(fixtureGoldenDir);
    var destination = Path.Combine(fixtureGoldenDir, $"{fixtureName}.clfg.zip");
    File.Copy(Path.Combine(tempOutput, "clfg.zip"), destination, overwrite: true);
    Directory.Delete(tempOutput, recursive: true);

    Console.WriteLine($"wrote {destination}");
}

static string FindRepoRoot()
{
    var dir = AppContext.BaseDirectory;
    while (dir is not null && !File.Exists(Path.Combine(dir, "DebtLens.sln")))
    {
        dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
    }

    return dir ?? throw new InvalidOperationException("Could not locate repo root (DebtLens.sln not found in any parent directory).");
}

static ClfgGraph BuildSampleGraph()
{
    Node Method(string id, string name, string declaringType, string project, string file, int line, IReadOnlyList<string>? tags = null) =>
        new(id, NodeKind.Method, name, declaringType, project, [new Location(file, line)], tags ?? [], ObsoleteInfo.NotObsolete, new NodeMetrics(18, 4), Accessibility.Public, null);

    var controller = Method(
        "M:Shop.Api.OrdersController.GetById(System.Guid)", "GetById", "T:Shop.Api.OrdersController", "Shop.Api",
        "Controllers/OrdersController.cs", 42, ["entrypoint:http", "http:GET /api/orders/{id}"]);
    var serviceInterface = Method("M:Shop.Core.IOrderService.Get(System.Guid)", "Get", "T:Shop.Core.IOrderService", "Shop.Core", "IOrderService.cs", 10);
    var serviceImpl = Method("M:Shop.Core.OrderService.Get(System.Guid)", "Get", "T:Shop.Core.OrderService", "Shop.Core", "OrderService.cs", 22);
    var repoInterface = Method("M:Shop.Core.IOrderRepository.Get(System.Guid)", "Get", "T:Shop.Core.IOrderRepository", "Shop.Core", "IOrderRepository.cs", 8);
    var repoImpl = Method("M:Shop.Core.OrderRepository.Get(System.Guid)", "Get", "T:Shop.Core.OrderRepository", "Shop.Core", "OrderRepository.cs", 15);

    var branch = new Branch(
        "B:M:Shop.Api.OrdersController.GetById(System.Guid)#1",
        controller.Id,
        BranchKind.If,
        "id != Guid.Empty",
        new Location("Controllers/OrdersController.cs", 45),
        ["true", "false"]);

    var edges = new List<Edge>
    {
        new(controller.Id, serviceInterface.Id, EdgeKind.Calls, new Location("Controllers/OrdersController.cs", 47),
            [new Condition(branch.Id, "true")], null, []),
        new(serviceInterface.Id, serviceImpl.Id, EdgeKind.Calls, null, [],
            new ViaDi("AddScoped<IOrderService, OrderService>", new Location("Program.cs", 31), "Scoped", false, null, []), []),
        new(serviceImpl.Id, repoInterface.Id, EdgeKind.Calls, new Location("OrderService.cs", 24), [], null, []),
        new(repoInterface.Id, repoImpl.Id, EdgeKind.Calls, null, [],
            new ViaDi("AddScoped<IOrderRepository, OrderRepository>", new Location("Program.cs", 32), "Scoped", false, null, []), []),
    };

    var entrypoint = new Entrypoint(controller.Id, EntrypointKind.Http, "GET /api/orders/{id}");

    return new ClfgGraph(
        [controller, serviceInterface, serviceImpl, repoInterface, repoImpl],
        edges,
        [branch],
        [entrypoint],
        [new PackageRef("Microsoft.EntityFrameworkCore", "8.0.0", false, ["Shop.Core"], 3)]);
}
