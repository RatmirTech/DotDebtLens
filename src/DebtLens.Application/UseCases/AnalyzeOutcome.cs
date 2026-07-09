namespace DebtLens.Application.UseCases;

/// <summary>Maps 1:1 to CLI exit codes (Cli owns that mapping; Application never returns a process exit code).</summary>
public enum AnalyzeOutcome
{
    Success,
    Degraded,
    Failed,
}
