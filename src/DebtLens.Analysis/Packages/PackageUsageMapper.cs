using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;

namespace DebtLens.Analysis.Packages;

/// <summary>
/// Turns per-project PackageAssetsReader output plus the PackageUsageSite trail OperationWalker
/// collected while walking into packages.json + usesPackage edges (ROADMAP-post-mvp.md 0.2 item 1).
/// A package appears here whenever it's restored into any walked project - usageCount may be 0 (a
/// direct dependency nobody's code actually calls is exactly the "safe to remove?" signal
/// package-impact is for), it isn't filtered out.
/// </summary>
public static class PackageUsageMapper
{
    public static (IReadOnlyList<PackageRef> Packages, IReadOnlyList<Edge> Edges) Compute(
        IReadOnlyList<(string ProjectName, string ProjectDirectory)> projects,
        IReadOnlyList<PackageUsageSite> usageSites)
    {
        var assemblyToPackageId = new Dictionary<string, string>(StringComparer.Ordinal);
        var version = new Dictionary<string, string>(StringComparer.Ordinal);
        var transitiveEverywhere = new Dictionary<string, bool>(StringComparer.Ordinal);
        var referencingProjects = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);

        foreach (var (projectName, projectDirectory) in projects)
        {
            var entries = PackageAssetsReader.Read(projectDirectory);
            if (entries is null)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                version[entry.Id] = entry.Version;
                transitiveEverywhere[entry.Id] = transitiveEverywhere.TryGetValue(entry.Id, out var soFar)
                    ? soFar && entry.Transitive
                    : entry.Transitive;

                if (!referencingProjects.TryGetValue(entry.Id, out var projectSet))
                {
                    projectSet = new SortedSet<string>(StringComparer.Ordinal);
                    referencingProjects[entry.Id] = projectSet;
                }

                projectSet.Add(projectName);

                foreach (var assemblyName in entry.AssemblyNames)
                {
                    assemblyToPackageId[assemblyName] = entry.Id;
                }
            }
        }

        var usageCount = new Dictionary<string, int>(StringComparer.Ordinal);
        var edges = new List<Edge>();

        foreach (var site in usageSites)
        {
            if (!assemblyToPackageId.TryGetValue(site.AssemblyName, out var packageId))
            {
                continue; // shared-framework assembly (System.*, mscorlib, ...), not a NuGet package.
            }

            usageCount[packageId] = usageCount.GetValueOrDefault(packageId) + 1;
            edges.Add(new Edge(site.FromNodeId, SymbolIdGenerator.GetPackageId(packageId), EdgeKind.UsesPackage, site.Site, [], null, []));
        }

        var packages = version.Keys
            .Select(id => new PackageRef(
                id,
                version[id],
                transitiveEverywhere[id],
                referencingProjects[id].ToList(),
                usageCount.GetValueOrDefault(id)))
            .ToList();

        return (packages, edges);
    }
}
