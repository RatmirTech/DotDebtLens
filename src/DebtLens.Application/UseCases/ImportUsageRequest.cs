namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.4: `import-usage`. UsageFilePath is a JSON array of {route, rps, windowDays, observedAt?, source?} - the export shape this build understands (no live Grafana/Prometheus connector - see docs/limitations.md).</summary>
public sealed record ImportUsageRequest(string InputPath, string UsageFilePath, string? OutputPath);

public sealed record UsageRecord(string Route, double Rps, int WindowDays, DateTimeOffset? ObservedAt, string? Source);
