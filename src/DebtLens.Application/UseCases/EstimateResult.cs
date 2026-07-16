namespace DebtLens.Application.UseCases;

public sealed record EstimateResult(
    bool ProfileFound,
    bool ScopeFound,
    bool RatesFound,
    IReadOnlyDictionary<string, int> Counts,
    IReadOnlyList<string> MissingRateCategories,
    double P50Hours,
    double P80Hours,
    double? P50Weeks,
    double? P80Weeks);
