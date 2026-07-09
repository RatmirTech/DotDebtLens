namespace DebtLens.Application.UseCases;

/// <summary>
/// Progress sink implemented by Cli (Spectre.Console). Application never references a rendering
/// library directly, and Cli never references Core directly (AGENTS.md §5) - so this contract only
/// carries primitives, not domain types like ProjectAnalysisStatus or AnalysisWarning.
/// </summary>
public interface IAnalysisProgress
{
    void OnProjectStarted(int index, int total, string projectName);

    void OnProjectCompleted(string projectName, string statusLabel, TimeSpan elapsed);

    void OnWarning(string code, string message);

    void OnCacheSummary(int hitCount, int totalProjectCount);
}
