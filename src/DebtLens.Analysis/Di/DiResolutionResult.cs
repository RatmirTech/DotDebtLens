using DebtLens.Core.Graph;
using DebtLens.Core.Summary;

namespace DebtLens.Analysis.Di;

public sealed record DiResolutionResult(
    IReadOnlyDictionary<string, List<DiRegistration>> Table,
    IReadOnlyList<Node> StubNodes,
    IReadOnlyList<AnalysisWarning> Warnings,
    IReadOnlySet<string> RegisteredImplementationTypeIds);
