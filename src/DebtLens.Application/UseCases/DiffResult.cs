namespace DebtLens.Application.UseCases;

public sealed record DiffResult(
    bool OldInputFound,
    bool NewInputFound,
    IReadOnlyList<string> AddedNodes,
    IReadOnlyList<string> RemovedNodes,
    int AddedEdgeCount,
    int RemovedEdgeCount,
    IReadOnlyList<string> NewlyDeadCode,
    IReadOnlyList<string> NoLongerDeadCode);
