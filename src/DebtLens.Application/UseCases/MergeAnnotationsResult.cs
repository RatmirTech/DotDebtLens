namespace DebtLens.Application.UseCases;

public sealed record MergeAnnotationsResult(bool InputFound, bool AnnotationsFileFound, int MergedCount, IReadOnlyList<string> UnknownNodeIds, string? WrittenPath);
