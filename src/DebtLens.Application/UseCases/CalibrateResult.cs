namespace DebtLens.Application.UseCases;

public sealed record CalibrateResult(
    bool ActualsFound,
    int ClosedTaskCount,
    double MeanMagnitudeOfRelativeError,
    double P80Coverage,
    IReadOnlyList<CalibratedCategory> Categories);

public sealed record CalibratedCategory(string Category, int SampleCount, double NewOptimistic, double NewMostLikely, double NewPessimistic);
