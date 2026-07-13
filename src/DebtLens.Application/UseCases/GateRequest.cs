namespace DebtLens.Application.UseCases;

public sealed record GateRequest(string InputPath, string PolicyPath, string? JunitOutputPath, string? SarifOutputPath = null);
