namespace DebtLens.Cli;

/// <summary>Process exit codes. Contract frozen in mvp-cli.md §2.3 — new codes require an ADR.</summary>
internal enum ExitCode
{
    Success = 0,
    AnalysisError = 1,
    InvalidArguments = 2,
    Degraded = 3,
}
