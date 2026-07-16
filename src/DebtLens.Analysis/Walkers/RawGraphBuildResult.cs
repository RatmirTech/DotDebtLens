using DebtLens.Analysis.Packages;
using DebtLens.Core.Graph;

namespace DebtLens.Analysis.Walkers;

/// <summary>
/// Direct (declared-target) nodes/edges/branches from SymbolWalker+OperationWalker, before
/// DiResolver/InterfaceDispatchLinker add viaDi/dispatch:any edges on top.
/// </summary>
public sealed record RawGraphBuildResult(
    IReadOnlyList<Node> Nodes,
    IReadOnlyList<Edge> Edges,
    IReadOnlyList<Branch> Branches,
    IReadOnlySet<string> InterfaceOrAbstractMethodIds,
    int CacheHitCount = 0,
    IReadOnlyList<PackageUsageSite>? PackageUsageSites = null)
{
    public IReadOnlyList<PackageUsageSite> PackageUsageSites { get; } = PackageUsageSites ?? [];
}
