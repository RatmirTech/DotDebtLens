namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.5: `calibrate` - ActualsPath is a CSV with header `category,estimatedHours,actualHours,closedAt`, one row per closed task.</summary>
public sealed record CalibrateRequest(string RatesPath, string ActualsPath);
