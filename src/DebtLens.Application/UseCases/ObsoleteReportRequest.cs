namespace DebtLens.Application.UseCases;

/// <summary>GroupBy: "reason" | "project" | "namespace" (mvp-cli.md §2.3).</summary>
public sealed record ObsoleteReportRequest(string InputPath, string GroupBy);
