namespace DebtLens.Core.Graph;

/// <summary>In-memory aggregate handed to the writer; the writer itself decides sharding and sort order.</summary>
public sealed record ClfgGraph(
    IReadOnlyList<Node> Nodes,
    IReadOnlyList<Edge> Edges,
    IReadOnlyList<Branch> Branches,
    IReadOnlyList<Entrypoint> Entrypoints,
    IReadOnlyList<PackageRef> Packages)
{
    public static readonly ClfgGraph Empty = new([], [], [], [], []);
}
