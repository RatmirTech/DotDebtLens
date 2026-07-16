namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.5: Интерес долга I(d) - churn proxy (requires `analyze --churn`) plus an
/// optional weekly-survey CSV (`project,hoursPerWeek`), converted into hours/week of ongoing friction,
/// then compared against a principal (P50 hours from a prior `estimate` run, passed in directly - this
/// build doesn't auto-chain estimate's output into interest, keeping the two commands independently
/// runnable) to produce a payback-in-weeks figure.
/// </summary>
public sealed record InterestRequest(string InputPath, string NodeId, double HoursPerTouch, string? WeeklySurveyPath, double? PrincipalHours);
