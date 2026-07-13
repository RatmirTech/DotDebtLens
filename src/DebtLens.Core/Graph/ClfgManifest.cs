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
    /// 2.0.0 (ROADMAP-post-mvp.md train 1.0): the one breaking change the whole 1.x line deferred.
    /// Every symbol-derived node/entrypoint ID is now assembly-qualified
    /// (<c>{Assembly}!{DocCommentId}</c>) instead of a bare doc-comment ID, closing the
    /// same-named-symbol-in-different-assembly collision that 1.1's <c>Node.Assembly</c> field could
    /// only flag (DLW011), not prevent. A 1.x report must be migrated with `debtlens convert` before
    /// any 2.x command will read it - ClfgReader rejects a mismatched major version by design
    /// (skill §8), and there is no dual-read shim for this one (unlike every additive 1.x minor
    /// bump before it).
    /// </summary>
    public const string Version = "2.0.0";
}
