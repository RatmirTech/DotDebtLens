namespace DebtLens.Core.Graph;

/// <summary><see cref="Outcome"/> must exist in the referenced Branch's Outcomes (skill §6, validator-enforced).</summary>
public sealed record Condition(string BranchId, string Outcome);
