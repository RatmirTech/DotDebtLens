namespace DebtLens.Core.Summary;

/// <summary>
/// A DLW0NN-coded unresolved-situation warning (AGENTS.md §3: "no silent skips"). Codes are
/// registered in docs/warnings.md; new codes are appended, never renumbered.
/// </summary>
public sealed record AnalysisWarning(string Code, string Message);
