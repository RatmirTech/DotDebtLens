namespace DebtLens.Application.UseCases;

public enum FlowStatus
{
    Success,
    InputNotFound,
    EntryNotFound,
    EntryAmbiguous,
}

public sealed record FlowResult(
    FlowStatus Status,
    string? ResolvedEntryId,
    IReadOnlyList<FlowNodeView> Nodes,
    IReadOnlyList<FlowEdgeView> Edges,
    IReadOnlyList<string> AmbiguousCandidates);
