namespace DebtLens.Core.Summary;

public sealed record ProjectSummary(
    string Name,
    string? FilePath,
    ProjectKind Kind,
    ProjectAnalysisStatus Status,
    long ElapsedMilliseconds,
    IReadOnlyList<string> Diagnostics);
