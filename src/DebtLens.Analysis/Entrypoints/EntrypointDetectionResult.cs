using DebtLens.Core.Graph;
using DebtLens.Core.Summary;

namespace DebtLens.Analysis.Entrypoints;

/// <summary>
/// Output of EntrypointDetector, merged onto the raw graph by AnalyzeUseCase: NodeTagsToAdd carries
/// entrypoint:*/http:*/keptBy:serialization tags for nodes SymbolWalker already created; ExtraNodes/
/// ExtraEdges cover minimal-API inline lambda handlers, which have no declared member of their own
/// (skill §4: synthesized `M:Program#endpoint:{VERB}:{route}` id). Warnings: DLW005 for a minimal-API
/// call whose route template isn't a literal string (AGENTS.md §3 - no silent skips).
/// </summary>
public sealed record EntrypointDetectionResult(
    IReadOnlyList<Entrypoint> Entrypoints,
    IReadOnlyDictionary<string, List<string>> NodeTagsToAdd,
    IReadOnlyList<Node> ExtraNodes,
    IReadOnlyList<Edge> ExtraEdges,
    IReadOnlyList<AnalysisWarning> Warnings);
