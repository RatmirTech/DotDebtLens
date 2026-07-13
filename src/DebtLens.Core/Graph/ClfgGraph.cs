namespace DebtLens.Core.Graph;

/// <summary>In-memory aggregate handed to the writer; the writer itself decides sharding and sort order.</summary>
public sealed record ClfgGraph(
    IReadOnlyList<Node> Nodes,
    IReadOnlyList<Edge> Edges,
    IReadOnlyList<Branch> Branches,
    IReadOnlyList<Entrypoint> Entrypoints,
    IReadOnlyList<PackageRef> Packages,
    // CLFG 1.1: SCC condensation (ROADMAP-post-mvp.md 0.2 item 4). Empty on graphs written by the 1.0
    // pipeline (and by any caller that doesn't compute it) - a reader must treat a missing/empty
    // components.json as "cycle analysis wasn't run", not as "there are no cycles".
    IReadOnlyList<Component>? Components = null,
    // CLFG 1.2 (ROADMAP-post-mvp.md train 0.3, satd.json).
    IReadOnlyList<SatdFinding>? SatdFindings = null,
    // CLFG 1.3 (ROADMAP-post-mvp.md train 0.4, feature-flags.json).
    IReadOnlyList<FeatureFlag>? FeatureFlags = null)
{
    public IReadOnlyList<Component> Components { get; init; } = Components ?? [];

    public IReadOnlyList<SatdFinding> SatdFindings { get; init; } = SatdFindings ?? [];

    public IReadOnlyList<FeatureFlag> FeatureFlags { get; init; } = FeatureFlags ?? [];

    public static readonly ClfgGraph Empty = new([], [], [], [], []);
}
