using DebtLens.Core.Graph;

namespace DebtLens.Analysis.Tests.Clfg;

/// <summary>Hand-built graphs (skill's own AC-1 chain shape) for format tests that don't need a real solution.</summary>
internal static class SampleGraphs
{
    public static ClfgGraph BasicWebApiShape()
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

    public static ClfgManifestInput ManifestInputFor(ClfgGraph graph, DateTimeOffset analyzedAt) =>
        new(
            "0.1.0-test",
            "Shop.sln",
            "net8.0",
            analyzedAt,
            "abc123",
            Degraded: false,
            DegradedProjects: [],
            new ClfgOptions(IncludeTests: true, Snippets: false),
            Warnings: []);
}
