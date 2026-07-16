namespace DebtLens.Application.UseCases;

public sealed record ImportUsageResult(bool InputFound, bool UsageFileFound, int MatchedCount, IReadOnlyList<string> UnmatchedRoutes, string? WrittenPath);
