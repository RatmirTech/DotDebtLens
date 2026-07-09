namespace DebtLens.Core.Graph;

/// <summary>Only populated for method/property nodes (skill §3).</summary>
public sealed record NodeMetrics(int? Loc, int? Cyclomatic);
