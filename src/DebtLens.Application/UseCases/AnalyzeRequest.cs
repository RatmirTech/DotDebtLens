namespace DebtLens.Application.UseCases;

public sealed record AnalyzeRequest(
    string SolutionPath,
    string OutputDirectory,
    string? Tfm,
    bool IncludeTests,
    IReadOnlyList<string> ExcludeGlobs,
    bool IncludeSnippets);
