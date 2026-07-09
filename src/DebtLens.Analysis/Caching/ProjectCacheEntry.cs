using DebtLens.Core.Graph;

namespace DebtLens.Analysis.Caching;

/// <summary>Per-project cache payload (skill §Performance): everything GraphBuilder's per-project walk produces, keyed by <see cref="ProjectCacheKey"/>.</summary>
public sealed record ProjectCacheEntry(
    string ProjectName,
    string Key,
    IReadOnlyList<Node> Nodes,
    IReadOnlyList<Edge> Edges,
    IReadOnlyList<Branch> Branches,
    IReadOnlyList<string> InterfaceOrAbstractMethodIds);
