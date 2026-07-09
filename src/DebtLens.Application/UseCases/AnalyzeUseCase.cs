using DebtLens.Analysis.Di;
using DebtLens.Analysis.Walkers;
using DebtLens.Core.Graph;
using DebtLens.Core.Summary;
using DebtLens.Formats.Clfg;
using DebtLens.Formats.Summary;
using DebtLens.Workspace;

namespace DebtLens.Application.UseCases;

/// <summary>
/// Stage 4 scope: open the solution, walk loaded projects (SymbolWalker/OperationWalker/
/// BranchExtractor via OperationWalker), resolve DI registrations and interface dispatch
/// (DiResolver/InterfaceDispatchLinker), write summary.json and clfg.zip. Entrypoints/packages stay
/// empty until stage 5 lands EntrypointDetector/PackageUsageMapper.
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

        var solutionDirectory = Path.GetDirectoryName(Path.GetFullPath(request.SolutionPath)) ?? Directory.GetCurrentDirectory();
        var walkableProjects = loaded.Projects
            .Where(p => p.Status == ProjectAnalysisStatus.Loaded && p.Compilation is not null)
            .Where(p => request.IncludeTests || p.Kind != ProjectKind.Test)
            .Select(p => (ProjectName: p.Project.Name, Compilation: p.Compilation!))
            .ToList();

        var raw = await GraphBuilder.BuildAsync(walkableProjects, solutionDirectory, cancellationToken).ConfigureAwait(false);

        var diResult = DiResolver.Build(walkableProjects, solutionDirectory);
        foreach (var diWarning in diResult.Warnings)
        {
            warnings.Add(diWarning);
            progress.OnWarning(diWarning.Code, diWarning.Message);
        }

        var linkedEdges = await InterfaceDispatchLinker.LinkAsync(
            loaded.Solution,
            raw.Edges,
            diResult.Table,
            raw.InterfaceOrAbstractMethodIds,
            walkableProjects.Select(p => p.Compilation).ToList(),
            cancellationToken).ConfigureAwait(false);

        var graph = new ClfgGraph(
            [.. raw.Nodes, .. diResult.StubNodes],
            [.. raw.Edges, .. linkedEdges],
            raw.Branches,
            [],
            []);

        var manifestInput = new ClfgManifestInput(
            ToolVersion.Current,
            Path.GetFileName(request.SolutionPath),
            request.Tfm ?? "auto",
            summary.AnalyzedAt,
            Commit: null,
            isDegraded,
            summary.DegradedProjects,
            new ClfgOptions(request.IncludeTests, request.IncludeSnippets),
            AggregateWarnings(warnings));

        await ClfgWriter.WriteAsync(Path.Combine(request.OutputDirectory, "clfg.zip"), manifestInput, graph, cancellationToken).ConfigureAwait(false);

        var outcome = isDegraded ? AnalyzeOutcome.Degraded : AnalyzeOutcome.Success;
        return new AnalyzeResult(outcome, summary, ErrorMessage: null);
    }

    private static List<ClfgWarningCount> AggregateWarnings(IReadOnlyList<AnalysisWarning> warnings) =>
        warnings
            .GroupBy(w => w.Code, StringComparer.Ordinal)
            .Select(g => new ClfgWarningCount(g.Key, g.Count()))
            .OrderBy(w => w.Code, StringComparer.Ordinal)
            .ToList();
}
