using DebtLens.Core.Summary;

namespace DebtLens.Application.UseCases;

public sealed record AnalyzeResult(AnalyzeOutcome Outcome, AnalysisSummary? Summary, string? ErrorMessage);
