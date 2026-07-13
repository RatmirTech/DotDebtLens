namespace DebtLens.Application.UseCases;

public sealed record StaleResult(bool InputFound, IReadOnlyList<StaleEndpointView> Endpoints);

public sealed record StaleEndpointView(string NodeId, string? Route, IReadOnlyList<string> Reasons);
