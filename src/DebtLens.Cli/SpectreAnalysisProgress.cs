using DebtLens.Application.UseCases;
using Spectre.Console;

namespace DebtLens.Cli;

internal sealed class SpectreAnalysisProgress(IAnsiConsole console, Verbosity verbosity) : IAnalysisProgress
{
    public void OnProjectStarted(int index, int total, string projectName)
    {
        if (verbosity == Verbosity.Quiet)
        {
            return;
        }

        console.MarkupLineInterpolated($"[grey]{index}/{total}[/] {projectName}");
    }

    public void OnProjectCompleted(string projectName, string statusLabel, TimeSpan elapsed)
    {
        if (verbosity == Verbosity.Quiet)
        {
            return;
        }

        var (color, label) = statusLabel switch
        {
            "Loaded" => ("green", "ok"),
            "Degraded" => ("red", "degraded"),
            "ExcludedUnsupportedTfm" => ("yellow", "excluded"),
            _ => ("grey", statusLabel),
        };

        if (verbosity == Verbosity.Diag)
        {
            console.MarkupLineInterpolated($"  [{color}]{label}[/] {projectName} [grey]({elapsed.TotalMilliseconds:F0} ms)[/]");
        }
        else
        {
            console.MarkupLineInterpolated($"  [{color}]{label}[/] {projectName}");
        }
    }

    public void OnWarning(string code, string message)
    {
        if (verbosity == Verbosity.Quiet)
        {
            return;
        }

        console.MarkupLineInterpolated($"[yellow]warning {code}[/]: {message}");
    }

    public void OnCacheSummary(int hitCount, int totalProjectCount)
    {
        if (verbosity == Verbosity.Quiet || totalProjectCount == 0)
        {
            return;
        }

        console.MarkupLineInterpolated($"[grey]cache: {hitCount}/{totalProjectCount} project(s) reused from .debtlens/cache[/]");
    }
}
