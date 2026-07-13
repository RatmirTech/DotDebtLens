namespace DebtLens.Application.UseCases;

public sealed record AiReportResult(
    bool InputFound,
    bool ChangesetFound,
    string Root,
    string Reason,
    IReadOnlyList<string> ChangedSymbols,
    IReadOnlyList<string> Invariants,
    IReadOnlyList<string> AffectedTests,
    string JiraDraft);
