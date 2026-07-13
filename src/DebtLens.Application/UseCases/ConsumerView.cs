namespace DebtLens.Application.UseCases;

public sealed record ConsumerView(string NodeId, string EdgeKind, string? Certainty);
