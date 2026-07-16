namespace DebtLens.Application.UseCases;

public sealed record ConsumersResult(bool InputFound, bool NodeFound, IReadOnlyList<ConsumerView> Consumers);
