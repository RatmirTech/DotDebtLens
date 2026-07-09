namespace DebtLens.Application.UseCases;

public sealed record DeadCodeResult(
    bool InputFound,
    IReadOnlyList<DeadCodeFindingView> DeadCode,
    IReadOnlyList<DeadCodeFindingView> ReachableOnlyFromTests,
    string ToolVersion);
