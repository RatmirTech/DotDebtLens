namespace DebtLens.Application.UseCases;

public sealed record FlowEdgeView(
    string From,
    string To,
    string Kind,
    IReadOnlyList<string> ConditionOutcomes,
    string? ViaDiRegistration,
    bool ViaDiConditional,
    IReadOnlyList<string> Tags);
