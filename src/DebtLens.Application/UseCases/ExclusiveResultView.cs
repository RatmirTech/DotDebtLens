namespace DebtLens.Application.UseCases;

public sealed record ExclusiveResultView(
    bool InputFound,
    IReadOnlyList<string> SelectedRoots,
    IReadOnlyList<string> UnresolvedRoots,
    IReadOnlyList<ExclusiveNodeView> ExclusiveNodes);

public sealed record ExclusiveNodeView(string Id, string Kind, string? Project, string? File, int? Line);
