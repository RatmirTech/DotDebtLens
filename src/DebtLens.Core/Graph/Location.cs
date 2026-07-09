namespace DebtLens.Core.Graph;

/// <summary>File path is relative to the solution directory, '/' separator (skill §3).</summary>
public sealed record Location(string File, int Line);
