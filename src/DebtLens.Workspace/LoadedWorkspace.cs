using Microsoft.CodeAnalysis;

namespace DebtLens.Workspace;

public sealed record LoadedWorkspace(
    Solution Solution,
    IReadOnlyList<ProjectLoadInfo> Projects,
    IReadOnlyList<ExcludedProjectInfo> ExcludedProjects,
    IReadOnlyList<string> WorkspaceDiagnostics);
