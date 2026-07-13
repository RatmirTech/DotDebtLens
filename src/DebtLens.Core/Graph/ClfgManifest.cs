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
    /// 1.3.0 (ROADMAP-post-mvp.md train 0.4): additive-only minor bump. New Node.evidence[]
    /// (provenance static/manual/runtime/spike, written by `analyze` and appended to by
    /// `import-usage`/`merge-annotations`), new feature-flags.json, new SARIF rules DL0006
    /// StaleEndpoint and DL0007 StaleFeatureFlag. A 1.2/1.1/1.0 reader ignores all of it (skill §8).
    /// </summary>
    public const string Version = "1.3.0";
}
