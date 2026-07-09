namespace DebtLens.Application.UseCases;

public sealed class NullAnalysisProgress : IAnalysisProgress
{
    public static readonly NullAnalysisProgress Instance = new();

    public void OnProjectStarted(int index, int total, string projectName)
    {
    }

    public void OnProjectCompleted(string projectName, string statusLabel, TimeSpan elapsed)
    {
    }

    public void OnWarning(string code, string message)
    {
    }

    public void OnCacheSummary(int hitCount, int totalProjectCount)
    {
    }
}
