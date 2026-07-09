using DebtLens.Core.Graph;

namespace DebtLens.Reachability;

/// <summary>One node in the `unreachable` set with its confidence and the keep-tags that were considered (empty if none fired).</summary>
public sealed record DeadCodeFinding(Node Node, Confidence Confidence);

public sealed record ReachabilityResult(
    IReadOnlyList<DeadCodeFinding> DeadCode,
    IReadOnlyList<Node> ReachableOnlyFromTests);
