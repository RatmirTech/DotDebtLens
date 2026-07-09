namespace DebtLens.Application.UseCases;

public sealed record ObsoleteReportGroup(string Key, IReadOnlyList<ObsoleteFindingView> Findings);

public sealed record ObsoleteReportResult(bool InputFound, IReadOnlyList<ObsoleteReportGroup> Groups, int TotalCount);
