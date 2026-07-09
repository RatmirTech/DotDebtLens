namespace DebtLens.Core.Graph;

/// <summary>manifest.json aggregates warnings by code+count (skill §2) - unlike summary.json, which lists each instance.</summary>
public sealed record ClfgWarningCount(string Code, int Count);
