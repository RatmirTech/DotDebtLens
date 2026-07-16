using DebtLens.Analysis.Caching;
using DebtLens.Analysis.Packages;
using DebtLens.Core.Graph;
using Microsoft.CodeAnalysis;

namespace DebtLens.Analysis.Walkers;

/// <summary>
/// Orchestrates SymbolWalker/OperationWalker across all loaded projects. Skill §Walkers:
/// "Parallel.ForEachAsync по проектам, каждый пишет в свой per-project буфер (List без локов), merge
/// после" - semantic models must not be shared across threads, so each project gets its own
/// Compilation/SemanticModel instances (which they already have, one per Roslyn Project).
///
/// Skill §Performance: when `cacheDirectory` is supplied, a project whose ProjectCacheKey matches a
/// cached entry skips SymbolWalker/OperationWalker entirely and reuses the cached nodes/edges/
/// branches; a project that's walked fresh has its result written back to the cache afterward.
/// </summary>
public static class GraphBuilder
{
    public static Task<RawGraphBuildResult> BuildAsync(
        IReadOnlyList<(string ProjectName, Compilation Compilation)> loadedProjects,
        string solutionDirectory,
        CancellationToken cancellationToken) =>
        BuildAsync(loadedProjects, solutionDirectory, [], cancellationToken);

    public static Task<RawGraphBuildResult> BuildAsync(
        IReadOnlyList<(string ProjectName, Compilation Compilation)> loadedProjects,
        string solutionDirectory,
        IReadOnlyList<string> excludeGlobs,
        CancellationToken cancellationToken) =>
        BuildAsync(
            loadedProjects.Select(p => (p.ProjectName, Project: (Project?)null, p.Compilation)).ToList(),
            solutionDirectory,
            excludeGlobs,
            cacheDirectory: null,
            toolVersion: string.Empty,
            includeSnippets: false,
            cancellationToken);

    public static async Task<RawGraphBuildResult> BuildAsync(
        IReadOnlyList<(string ProjectName, Project? Project, Compilation Compilation)> loadedProjects,
        string solutionDirectory,
        IReadOnlyList<string> excludeGlobs,
        string? cacheDirectory,
        string toolVersion,
        bool includeSnippets,
        CancellationToken cancellationToken)
    {
        var perProjectNodes = new List<Node>[loadedProjects.Count];
        var perProjectEdges = new List<Edge>[loadedProjects.Count];
        var perProjectBranches = new List<Branch>[loadedProjects.Count];
        var perProjectInterfaceMethods = new List<string>[loadedProjects.Count];
        var perProjectPackageUsageSites = new List<PackageUsageSite>[loadedProjects.Count];
        var cacheHitCount = 0;

        await Parallel.ForEachAsync(
            Enumerable.Range(0, loadedProjects.Count),
            new ParallelOptions { CancellationToken = cancellationToken },
            (index, ct) =>
            {
                var (projectName, project, compilation) = loadedProjects[index];

                var cacheKey = cacheDirectory is not null && project is not null
                    ? ProjectCacheKey.Compute(project, toolVersion, ClfgSchema.Version, excludeGlobs, includeSnippets)
                    : null;
                var cached = cacheKey is not null ? ProjectGraphCache.TryLoad(cacheDirectory!, projectName, cacheKey) : null;

                if (cached is not null)
                {
                    Interlocked.Increment(ref cacheHitCount);
                    perProjectNodes[index] = [.. cached.Nodes];
                    perProjectEdges[index] = [.. cached.Edges];
                    perProjectBranches[index] = [.. cached.Branches];
                    perProjectInterfaceMethods[index] = [.. cached.InterfaceOrAbstractMethodIds];
                    perProjectPackageUsageSites[index] = [.. cached.PackageUsageSites];
                    return ValueTask.CompletedTask;
                }

                var nodes = new List<Node>();
                var edges = new List<Edge>();
                var branches = new List<Branch>();
                var interfaceMethods = new List<string>();
                var packageUsageSites = new List<PackageUsageSite>();

                foreach (var (node, symbol) in SymbolWalker.WalkSymbols(compilation, projectName, solutionDirectory, excludeGlobs, includeSnippets))
                {
                    ct.ThrowIfCancellationRequested();
                    nodes.Add(node);

                    if (node.Kind is NodeKind.Method or NodeKind.Property or NodeKind.Field)
                    {
                        var (memberEdges, memberBranches, memberPackageUsageSites) = OperationWalker.Walk(symbol, node.Id, compilation, solutionDirectory);
                        edges.AddRange(memberEdges);
                        branches.AddRange(memberBranches);
                        packageUsageSites.AddRange(memberPackageUsageSites);
                    }

                    if (symbol is IMethodSymbol { MethodKind: MethodKind.Ordinary } method &&
                        (method.ContainingType.TypeKind == TypeKind.Interface || method.IsAbstract))
                    {
                        interfaceMethods.Add(node.Id);
                    }
                }

                perProjectNodes[index] = nodes;
                perProjectEdges[index] = edges;
                perProjectBranches[index] = branches;
                perProjectInterfaceMethods[index] = interfaceMethods;
                perProjectPackageUsageSites[index] = packageUsageSites;

                if (cacheKey is not null)
                {
                    ProjectGraphCache.Save(cacheDirectory!, new ProjectCacheEntry(projectName, cacheKey, nodes, edges, branches, interfaceMethods, packageUsageSites));
                }

                return ValueTask.CompletedTask;
            }).ConfigureAwait(false);

        var allNodes = perProjectNodes.SelectMany(n => n).ToList();
        var allEdges = perProjectEdges.SelectMany(e => e).ToList();
        var allBranches = perProjectBranches.SelectMany(b => b).ToList();
        var interfaceMethodIds = new HashSet<string>(perProjectInterfaceMethods.SelectMany(m => m), StringComparer.Ordinal);
        var allPackageUsageSites = perProjectPackageUsageSites.SelectMany(p => p).ToList();

        return new RawGraphBuildResult(allNodes, allEdges, allBranches, interfaceMethodIds, cacheHitCount, allPackageUsageSites);
    }
}
