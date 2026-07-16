namespace DebtLens.Application.UseCases;

public sealed record SatdResult(bool InputFound, IReadOnlyList<SatdFindingView> Findings);

public sealed record SatdFindingView(string? NodeId, string Project, string Pattern, string Text, string File, int Line);
