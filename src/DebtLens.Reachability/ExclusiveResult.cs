using DebtLens.Core.Graph;

namespace DebtLens.Reachability;

/// <summary>ROADMAP-post-mvp.md 0.2 item 5: exclusive(E) = reach(E) \ reach(Roots \ E) - what only the selected entrypoints keep alive.</summary>
public sealed record ExclusiveResult(IReadOnlyList<string> SelectedRoots, IReadOnlyList<Node> ExclusiveNodes);
