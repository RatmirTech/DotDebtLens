using DebtLens.Core.Summary;
using Microsoft.CodeAnalysis;

namespace DebtLens.Workspace;

/// <summary>
/// A loaded-and-compiled project, still carrying its live Roslyn <see cref="Project"/> and
/// <see cref="Compilation"/> for later stages (walkers). Compilation is null for degraded/excluded
/// projects - they're excluded from the graph, so there's nothing for a walker to do with them.
/// </summary>
public sealed record ProjectLoadInfo(
    Project Project,
    Compilation? Compilation,
    ProjectKind Kind,
    ProjectAnalysisStatus Status,
    IReadOnlyList<string> Diagnostics,
    long ElapsedMilliseconds);
