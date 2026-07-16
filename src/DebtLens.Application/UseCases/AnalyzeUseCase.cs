using DebtLens.Analysis.Churn;
using DebtLens.Analysis.Di;
using DebtLens.Analysis.Entrypoints;
using DebtLens.Analysis.FeatureFlags;
using DebtLens.Analysis.Graph;
using DebtLens.Analysis.KeepHeuristics;
using DebtLens.Analysis.Packages;
using DebtLens.Analysis.Satd;
using DebtLens.Analysis.Walkers;
using DebtLens.Core.Graph;
using DebtLens.Core.Summary;
using DebtLens.Formats.Clfg;
using DebtLens.Formats.Sarif;
using DebtLens.Formats.Summary;
using DebtLens.Reachability;
using DebtLens.Rules.Abstractions;
using DebtLens.Workspace;

namespace DebtLens.Application.UseCases;

/// <summary>
/// Open the solution, walk loaded projects (SymbolWalker/OperationWalker/BranchExtractor), resolve DI
/// registrations and interface dispatch (DiResolver/InterfaceDispatchLinker), map package usage
/// (PackageUsageMapper), condense the call graph into cycles (SccComputer), detect entrypoints and
/// keep-heuristics (EntrypointDetector/KeepHeuristicScanner), compute reachability, and write
/// summary.json + clfg.zip + findings.sarif (mvp-cli.md §2.4, ROADMAP-post-mvp.md train 0.2).
///
/// Train 1.0 SDK extension points (constructor params, both default to a sensible built-in list -
/// see docs/clfg-schema/CHANGELOG.md 2.0.0 entry): <paramref name="dispatchLinkers"/> runs after
/// DI/interface dispatch, each contributing its own `calls` edges the same way `MediatRLinker` (the
/// reference implementation) always did; <paramref name="customRules"/> run once the graph is fully
/// built and their findings are appended to findings.sarif alongside the built-in DL00xx rules.
/// </summary>
public sealed class AnalyzeUseCase(
    WorkspaceLoader workspaceLoader,
    IReadOnlyList<IDispatchLinker>? dispatchLinkers = null,
    IReadOnlyList<IDebtRule>? customRules = null)
{
    private readonly IReadOnlyList<IDispatchLinker> _dispatchLinkers = dispatchLinkers ?? [new DebtLens.Analysis.Di.MediatRLinker()];
    private readonly IReadOnlyList<IDebtRule> _customRules = customRules ?? [];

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
        var walkableProjectInfos = loaded.Projects
            .Where(p => p.Status == ProjectAnalysisStatus.Loaded && p.Compilation is not null)
            .Where(p => request.IncludeTests || p.Kind != ProjectKind.Test)
            .ToList();
        var walkableProjects = walkableProjectInfos
            .Select(p => (ProjectName: p.Project.Name, Compilation: p.Compilation!))
            .ToList();
        var cacheableProjects = walkableProjectInfos
            .Select(p => (p.Project.Name, Project: (Microsoft.CodeAnalysis.Project?)p.Project, p.Compilation!))
            .ToList();

        var cacheDirectory = Path.Combine(request.OutputDirectory, "cache");
        var raw = await GraphBuilder.BuildAsync(
            cacheableProjects, solutionDirectory, request.ExcludeGlobs, cacheDirectory, ToolVersion.Current, request.IncludeSnippets, cancellationToken)
            .ConfigureAwait(false);
        progress.OnCacheSummary(raw.CacheHitCount, walkableProjects.Count);

        var diResult = DiResolver.Build(walkableProjects, solutionDirectory);
        foreach (var diWarning in diResult.Warnings)
        {
            warnings.Add(diWarning);
            progress.OnWarning(diWarning.Code, diWarning.Message);
        }

        var kindByProject = loaded.Projects.ToDictionary(p => p.Project.Name, p => p.Kind, StringComparer.Ordinal);
        var entrypointResult = EntrypointDetector.Detect(
            walkableProjects.Select(p => (p.ProjectName, p.Compilation, kindByProject[p.ProjectName])).ToList(),
            solutionDirectory);
        foreach (var entrypointWarning in entrypointResult.Warnings)
        {
            warnings.Add(entrypointWarning);
            progress.OnWarning(entrypointWarning.Code, entrypointWarning.Message);
        }

        var typeofNameofIds = KeepHeuristicScanner.ScanTypeofAndNameofReferences(walkableProjects);
        var optionsPatternIds = KeepHeuristicScanner.ScanOptionsPatternTypes(walkableProjects);

        var linkedEdges = await InterfaceDispatchLinker.LinkAsync(
            loaded.Solution,
            raw.Edges,
            diResult.Table,
            raw.InterfaceOrAbstractMethodIds,
            diResult.RegisteredImplementationTypeIds,
            walkableProjects.Select(p => p.Compilation).ToList(),
            cancellationToken).ConfigureAwait(false);

        var dispatchLinkerEdges = new List<Edge>();
        foreach (var linker in _dispatchLinkers)
        {
            dispatchLinkerEdges.AddRange(await linker.LinkAsync(loaded.Solution, walkableProjects, cancellationToken).ConfigureAwait(false));
        }

        var mergedNodes = MergeNodeTags(
            [.. raw.Nodes, .. diResult.StubNodes, .. entrypointResult.ExtraNodes],
            entrypointResult.NodeTagsToAdd,
            typeofNameofIds,
            diResult.RegisteredImplementationTypeIds,
            optionsPatternIds);

        DetectAmbiguousDocIds(mergedNodes, warnings, progress);

        var (packages, packageEdges) = PackageUsageMapper.Compute(
            walkableProjectInfos.Select(p => (p.Project.Name, Path.GetDirectoryName(p.Project.FilePath) ?? solutionDirectory)).ToList(),
            raw.PackageUsageSites);

        var satdPatterns = request.SatdPatterns ?? SatdScanner.DefaultPatterns;
        var satdFindings = walkableProjects
            .SelectMany(p => SatdScanner.Scan(p.Compilation, p.ProjectName, solutionDirectory, satdPatterns))
            .ToList();

        var nodesWithChurn = request.IncludeChurn
            ? MergeChurn(mergedNodes, await GitChurnScanner.ScanAsync(solutionDirectory, cancellationToken).ConfigureAwait(false))
            : mergedNodes;

        var featureFlags = ComputeFeatureFlags(
            FeatureFlagScanner.ScanCodeGates(walkableProjects), FeatureFlagScanner.ScanAppsettingsMatrix(solutionDirectory));

        var graph = new ClfgGraph(
            nodesWithChurn,
            [.. raw.Edges, .. linkedEdges, .. dispatchLinkerEdges, .. entrypointResult.ExtraEdges, .. packageEdges],
            raw.Branches,
            entrypointResult.Entrypoints,
            packages,
            SatdFindings: satdFindings,
            FeatureFlags: featureFlags);

        graph = graph with { Components = SccComputer.Compute(graph) };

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
        await WriteFindingsAsync(Path.Combine(request.OutputDirectory, "findings.sarif"), graph, _customRules, cancellationToken).ConfigureAwait(false);

        var outcome = isDegraded ? AnalyzeOutcome.Degraded : AnalyzeOutcome.Success;
        return new AnalyzeResult(outcome, summary, ErrorMessage: null);
    }

    private static List<Node> MergeNodeTags(
        IReadOnlyList<Node> nodes,
        IReadOnlyDictionary<string, List<string>> entrypointTags,
        IReadOnlySet<string> typeofNameofIds,
        IReadOnlySet<string> diRegisteredTypeIds,
        IReadOnlySet<string> optionsPatternIds)
    {
        var result = new List<Node>(nodes.Count);
        foreach (var node in nodes)
        {
            List<string>? extraTags = null;
            void Add(string tag) => (extraTags ??= []).Add(tag);

            if (entrypointTags.TryGetValue(node.Id, out var tags))
            {
                foreach (var tag in tags)
                {
                    Add(tag);
                }
            }

            if (typeofNameofIds.Contains(node.Id))
            {
                Add("keptBy:nameof");
            }

            if (diRegisteredTypeIds.Contains(node.Id))
            {
                Add("keptBy:di");
            }

            if (optionsPatternIds.Contains(node.Id))
            {
                Add("keptBy:config");
            }

            if (extraTags is null)
            {
                result.Add(node);
                continue;
            }

            result.Add(node with { Tags = node.Tags.Concat(extraTags).Distinct(StringComparer.Ordinal).ToList() });
        }

        return result;
    }

    /// <summary>ROADMAP-post-mvp.md 0.3: only Method/Property nodes carry Metrics at all (skill §3) - churn is keyed by the node's PRIMARY (first) location's file, matching how ComputeMetrics/BuildNode already treat a node's declaration as single-sited for metrics purposes.</summary>
    private static List<Node> MergeChurn(List<Node> nodes, IReadOnlyDictionary<string, FileChurn> churnByFile)
    {
        if (churnByFile.Count == 0)
        {
            return [.. nodes];
        }

        var result = new List<Node>(nodes.Count);
        foreach (var node in nodes)
        {
            var file = node.Locations.Count > 0 ? node.Locations[0].File : null;
            if (node.Metrics is null || file is null || !churnByFile.TryGetValue(file, out var churn))
            {
                result.Add(node);
                continue;
            }

            result.Add(node with { Metrics = node.Metrics with { Churn30 = churn.Changes30, Churn90 = churn.Changes90, Churn365 = churn.Changes365 } });
        }

        return result;
    }

    /// <summary>ROADMAP-post-mvp.md 0.4: one FeatureFlag record per distinct flag name found gated in code, cross-referenced against the appsettings matrix for a verdict.</summary>
    private static List<FeatureFlag> ComputeFeatureFlags(
        IReadOnlyList<FeatureFlagGate> gates, IReadOnlyDictionary<string, Dictionary<string, bool>> matrix)
    {
        return gates
            .GroupBy(g => g.FlagName, StringComparer.Ordinal)
            .Select(group =>
            {
                var environmentValues = matrix.GetValueOrDefault(group.Key, new Dictionary<string, bool>(StringComparer.Ordinal));
                var distinctValues = environmentValues.Values.Distinct().Count();
                var verdict = environmentValues.Count == 0
                    ? FeatureFlagVerdict.Undefined
                    : distinctValues > 1 ? FeatureFlagVerdict.ActiveToggle : FeatureFlagVerdict.Constant;

                return new FeatureFlag(
                    group.Key,
                    verdict,
                    [FeatureFlagConsumer.CodeGate],
                    environmentValues,
                    group.Select(g => g.GateNodeId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList());
            })
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>ROADMAP-post-mvp.md 0.2 item 8 (DLW011): two distinct symbols from different assemblies whose doc-comment ID collides - Node.assembly lets a human tell them apart, but a one-time warning still surfaces the ambiguity rather than merging them silently (see docs/limitations.md - full uniqueness is format-2.0 scope).</summary>
    private static void DetectAmbiguousDocIds(IReadOnlyList<Node> nodes, List<AnalysisWarning> warnings, IAnalysisProgress progress)
    {
        var collisionCount = nodes
            .Where(n => n.Assembly is not null)
            .GroupBy(n => n.Id, StringComparer.Ordinal)
            .Count(g => g.Select(n => n.Assembly).Distinct(StringComparer.Ordinal).Count() > 1);

        if (collisionCount > 0)
        {
            var warning = new AnalysisWarning("DLW011", $"{collisionCount} node id(s) are shared by symbols from different assemblies; see each node's assembly field to tell them apart.");
            warnings.Add(warning);
            progress.OnWarning(warning.Code, warning.Message);
        }
    }

    /// <summary>Skill §7: DL0001 DeadCode / DL0002 ReachableOnlyFromTests / DL0003 ObsoleteWithConsumers, all computed with `--roots auto` (the default root selection).</summary>
    private static async Task WriteFindingsAsync(string path, ClfgGraph graph, IReadOnlyList<IDebtRule> customRules, CancellationToken cancellationToken)
    {
        var reachability = ReachabilityEngine.Compute(graph, "auto");

        var consumersByNodeId = graph.Edges
            .GroupBy(e => e.To, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(e => e.From).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList());

        var deadCodeEntries = reachability.DeadCode
            .Select(f => new SarifDeadCodeEntry(
                f.Node,
                f.Confidence.ToString().ToUpperInvariant() switch { "HIGH" => "high", "MEDIUM" => "medium", _ => "low" },
                f.Node.Tags.Where(t => t.StartsWith("keptBy:", StringComparison.Ordinal)).ToList()))
            .ToList();

        var obsoleteWithConsumers = graph.Nodes
            .Where(n => n.Obsolete.IsObsolete && consumersByNodeId.ContainsKey(n.Id))
            .Select(n => new SarifObsoleteEntry(n, consumersByNodeId[n.Id]))
            .ToList();

        var staleEndpoints = StalenessEngine.ComputeStaleEndpoints(graph)
            .Select(f => new SarifStaleEndpointEntry(f.Node, f.Reasons))
            .ToList();

        var customRuleFindings = customRules
            .SelectMany(rule => rule.Evaluate(graph).Select(f => new SarifCustomRuleEntry(rule.RuleId, rule.RuleName, f.NodeId, f.Message, f.Severity.ToString())))
            .ToList();

        await SarifWriter.WriteAsync(
            path, ToolVersion.Current, deadCodeEntries, reachability.ReachableOnlyFromTests, obsoleteWithConsumers,
            graph.Components, graph.SatdFindings, staleEndpoints, graph.FeatureFlags, customRuleFindings, cancellationToken)
            .ConfigureAwait(false);
    }

    private static List<ClfgWarningCount> AggregateWarnings(IReadOnlyList<AnalysisWarning> warnings) =>
        warnings
            .GroupBy(w => w.Code, StringComparer.Ordinal)
            .Select(g => new ClfgWarningCount(g.Key, g.Count()))
            .OrderBy(w => w.Code, StringComparer.Ordinal)
            .ToList();
}
