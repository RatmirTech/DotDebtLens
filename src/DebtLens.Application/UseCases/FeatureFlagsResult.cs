using DebtLens.Core.Graph;

namespace DebtLens.Application.UseCases;

public sealed record FeatureFlagsResult(bool InputFound, IReadOnlyList<FeatureFlag> Flags);
