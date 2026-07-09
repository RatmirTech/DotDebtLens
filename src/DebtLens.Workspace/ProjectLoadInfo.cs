using DebtLens.Core.Summary;
using Microsoft.CodeAnalysis;

namespace DebtLens.Workspace;

/// <summary>A loaded-and-compiled project, still carrying its live Roslyn <see cref="Project"/> for later stages.</summary>
public sealed record ProjectLoadInfo(
    Project Project,
    ProjectKind Kind,
    ProjectAnalysisStatus Status,
    IReadOnlyList<string> Diagnostics,
    long ElapsedMilliseconds);
