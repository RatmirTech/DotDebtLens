using DebtLens.Core.Graph;

namespace DebtLens.Reachability;

/// <summary>ROADMAP-post-mvp.md 0.4: DL0006 StaleEndpoint - every basis the verdict rests on, spelled out (never a bare true/false).</summary>
public sealed record StalenessFinding(Node Node, IReadOnlyList<string> Reasons);
