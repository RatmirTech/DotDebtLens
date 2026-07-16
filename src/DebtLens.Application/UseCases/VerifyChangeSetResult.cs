namespace DebtLens.Application.UseCases;

public sealed record VerifyChangeSetResult(
    bool InputFound,
    bool ChangesetFound,
    bool IsValid,
    IReadOnlyList<VerifyChangeSetEntryView> Entries,
    IReadOnlyList<string> DriftedNodeIds);
