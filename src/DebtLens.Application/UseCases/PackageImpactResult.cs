namespace DebtLens.Application.UseCases;

public sealed record PackageImpactResult(
    bool InputFound,
    bool PackageFound,
    string PackageId,
    string? Version,
    bool Transitive,
    IReadOnlyList<string> ReferencingProjects,
    int UsageCount,
    IReadOnlyList<PackageUsageSiteView> CallSites,
    IReadOnlyList<PackageUsageSiteView> TypeSites,
    IReadOnlyList<IReadOnlyList<string>> RemovalLayers);

/// <summary>One `usesPackage` edge, resolved back to its source node for display.</summary>
public sealed record PackageUsageSiteView(string NodeId, string NodeKind, string? Project, string? File, int? Line);
