namespace DebtLens.Core.Graph;

/// <summary>
/// manifest.json (skill §2). schemaVersion is frozen per-release, not caller-supplied - see
/// <see cref="ClfgSchema.Version"/>. <see cref="AnalyzedAt"/> is the ONE non-deterministic field in
/// the whole container (skill §9); everything else here must be reproducible across runs.
/// </summary>
public sealed record ClfgManifest(
    string SchemaVersion,
    string ToolVersion,
    string Solution,
    string Tfm,
    DateTimeOffset AnalyzedAt,
    string? Commit,
    bool Degraded,
    IReadOnlyList<string> DegradedProjects,
    ClfgOptions Options,
    ClfgCounts Counts,
    IReadOnlyList<ClfgWarningCount> Warnings);

/// <summary>Everything the caller supplies to <c>ClfgWriter</c>; Counts are derived from the graph being written.</summary>
public sealed record ClfgManifestInput(
    string ToolVersion,
    string Solution,
    string Tfm,
    DateTimeOffset AnalyzedAt,
    string? Commit,
    bool Degraded,
    IReadOnlyList<string> DegradedProjects,
    ClfgOptions Options,
    IReadOnlyList<ClfgWarningCount> Warnings);

public static class ClfgSchema
{
    /// <summary>
    /// 1.1.0 (ROADMAP-post-mvp.md train 0.2): additive-only minor bump over the frozen 1.0.0 MVP
    /// contract - new optional Node.assembly/Edge.certainty fields, a new components.json file, and
    /// usesPackage edges now actually populated. A 1.0 reader ignores all of it (skill §8: unknown
    /// minor fields/files are always safe to ignore); this reader/writer pair only ever needs to
    /// reject a future incompatible *major* bump.
    /// </summary>
    public const string Version = "1.1.0";
}
