namespace DebtLens.Core.Graph;

/// <summary>
/// CLFG v1 branch point (skill §6). <see cref="Expr"/> is the source text of the condition, truncated
/// to 200 chars by the extractor - Core does not enforce that truncation itself (no I/O/business rule
/// belongs here beyond the shape of the data).
/// </summary>
public sealed record Branch(
    string Id,
    string Method,
    string Kind,
    string Expr,
    Location Location,
    IReadOnlyList<string> Outcomes);
