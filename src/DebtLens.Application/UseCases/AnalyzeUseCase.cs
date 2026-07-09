using DebtLens.Core.Summary;
using DebtLens.Formats.Summary;
using DebtLens.Workspace;

namespace DebtLens.Application.UseCases;

/// <summary>
/// Stage 1 scope: open the solution, classify and compile projects, report degraded status.
/// Graph construction (walkers, CLFG writing) lands in stages 2-5; this use case only produces
/// summary.json today.
/// </summary>
public sealed class AnalyzeUseCase(WorkspaceLoader workspaceLoader)
{
    public async Task<AnalyzeResult> ExecuteAsync(AnalyzeRequest request, IAnalysisProgress progress, CancellationToken cancellationToken)
    {
        if (!File.Exists(request.SolutionPath))
        {
            return new AnalyzeResult(AnalyzeOutcome.Failed, Summary: null, $"Solution file not found: {request.SolutionPath}");
        }

        LoadedWorkspace loaded;
        try
        {
            loaded = await workspaceLoader.LoadAsync(
                request.SolutionPath,
                request.Tfm,
                onProjectCompleted: e => progress.OnProjectCompleted(e.ProjectName, e.Status.ToString(), e.Elapsed),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new AnalyzeResult(AnalyzeOutcome.Failed, Summary: null, $"Failed to open solution: {ex.Message}");
        }

        var warnings = new List<AnalysisWarning>();

        foreach (var excluded in loaded.ExcludedProjects)
        {
            var warning = new AnalysisWarning("DLW003", $"{excluded.ProjectGroupName}: {excluded.Detail}");
            warnings.Add(warning);
            progress.OnWarning(warning.Code, warning.Message);
        }

        foreach (var diagnostic in loaded.WorkspaceDiagnostics)
        {
            var warning = new AnalysisWarning("DLW004", diagnostic);
            warnings.Add(warning);
            progress.OnWarning(warning.Code, warning.Message);
        }

        var degradedProjects = loaded.Projects
            .Where(p => p.Status == ProjectAnalysisStatus.Degraded)
            .ToList();

        foreach (var degraded in degradedProjects)
        {
            var warning = new AnalysisWarning("DLW002", $"{degraded.Project.Name}: {degraded.Diagnostics.Count} compilation error(s)");
            warnings.Add(warning);
            progress.OnWarning(warning.Code, warning.Message);
        }

        var projectSummaries = loaded.Projects
            .Select(p => new ProjectSummary(p.Project.Name, p.Project.FilePath, p.Kind, p.Status, p.ElapsedMilliseconds, p.Diagnostics))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToList();

        var isDegraded = degradedProjects.Count > 0;

        var summary = new AnalysisSummary(
            Path.GetFileName(request.SolutionPath),
            ToolVersion.Current,
            DateTimeOffset.UtcNow,
            isDegraded,
            degradedProjects.Select(p => p.Project.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(),
            projectSummaries,
            warnings);

        Directory.CreateDirectory(request.OutputDirectory);
        await SummaryWriter.WriteAsync(Path.Combine(request.OutputDirectory, "summary.json"), summary, cancellationToken).ConfigureAwait(false);

        var outcome = isDegraded ? AnalyzeOutcome.Degraded : AnalyzeOutcome.Success;
        return new AnalyzeResult(outcome, summary, ErrorMessage: null);
    }
}
