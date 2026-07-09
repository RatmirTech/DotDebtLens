namespace DebtLens.Core.Graph;

/// <summary>CLFG v1 package usage record (skill §7). Individual `usesPackage` edges live in edges.json.</summary>
public sealed record PackageRef(
    string Id,
    string Version,
    bool Transitive,
    IReadOnlyList<string> Projects,
    int UsageCount);
