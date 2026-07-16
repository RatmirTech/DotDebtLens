namespace DebtLens.Application.UseCases;

public sealed record AnalyzeRequest(
    string SolutionPath,
    string OutputDirectory,
    string? Tfm,
    bool IncludeTests,
    IReadOnlyList<string> ExcludeGlobs,
    bool IncludeSnippets,
    // ROADMAP-post-mvp.md 0.3: null means SatdScanner.DefaultPatterns (TODO/FIXME/HACK/XXX/временно) - a caller-supplied list replaces, never merges with, the defaults.
    IReadOnlyList<string>? SatdPatterns = null,
    // Off by default: unlike everything else in CLFG, churn depends on WHEN you run analyze and how
    // deep your git checkout is, not just on source content - turning it on by default would break
    // the "same source -> byte-identical clfg.zip" determinism guarantee (skill §9, AC-9) for every
    // report, not just this one field. See docs/limitations.md.
    bool IncludeChurn = false);
