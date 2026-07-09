using System.Diagnostics;
using DebtLens.Core.Summary;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace DebtLens.Workspace;

public sealed class WorkspaceLoader
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5) so
    // stage 6's incremental cache can add instance state (per-project hash cache) without an API change.
    #pragma warning disable CA1822
    public async Task<LoadedWorkspace> LoadAsync(
        string solutionPath,
        string? requestedTfm,
        Action<ProjectLoadProgressEvent>? onProjectCompleted,
        CancellationToken cancellationToken)
    {
        WorkspaceBootstrap.EnsureRegistered();

        var workspaceDiagnostics = new List<string>();
        using var workspace = MSBuildWorkspace.Create();
        workspace.RegisterWorkspaceFailedHandler(e => workspaceDiagnostics.Add(e.Diagnostic.Message));

        var solution = await workspace.OpenSolutionAsync(solutionPath, progress: null, cancellationToken).ConfigureAwait(false);

        var (selectedProjects, excludedProjects) = TfmSelector.Select(solution.Projects, requestedTfm);

        var loadInfos = new List<ProjectLoadInfo>();
        foreach (var project in selectedProjects)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var stopwatch = Stopwatch.StartNew();
            var kind = ProjectClassifier.Classify(project);
            var (status, diagnostics, compilation) = await CompileAsync(project, cancellationToken).ConfigureAwait(false);
            stopwatch.Stop();

            var info = new ProjectLoadInfo(project, compilation, kind, status, diagnostics, stopwatch.ElapsedMilliseconds);
            loadInfos.Add(info);
            onProjectCompleted?.Invoke(new ProjectLoadProgressEvent(project.Name, status, stopwatch.Elapsed));
        }

        return new LoadedWorkspace(solution, loadInfos, excludedProjects, workspaceDiagnostics);
    }
    #pragma warning restore CA1822

    private static async Task<(ProjectAnalysisStatus Status, IReadOnlyList<string> Diagnostics, Compilation? Compilation)> CompileAsync(
        Project project, CancellationToken cancellationToken)
    {
        var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
        if (compilation is null)
        {
            return (ProjectAnalysisStatus.Degraded, ["Project does not support compilation (no compiler for its language)."], null);
        }

        var errors = compilation.GetDiagnostics(cancellationToken)
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString())
            .ToList();

        return errors.Count > 0
            ? (ProjectAnalysisStatus.Degraded, errors, null)
            : (ProjectAnalysisStatus.Loaded, [], compilation);
    }
}
