namespace DebtLens.Core.Summary;

/// <summary>
/// summary.json v0 (mvp-cli.md §2.4 step 8, plan stage 1 task 7). Grows across later stages;
/// the shape here only covers what stage 1 (workspace loading) can honestly report.
/// </summary>
public sealed record AnalysisSummary(
    string Solution,
    string ToolVersion,
    DateTimeOffset AnalyzedAt,
    bool Degraded,
    IReadOnlyList<string> DegradedProjects,
    IReadOnlyList<ProjectSummary> Projects,
    IReadOnlyList<AnalysisWarning> Warnings);
