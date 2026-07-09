using System.Text.Json;
using DebtLens.Core.Summary;

namespace DebtLens.Formats.Summary;

/// <summary>Atomic temp+rename write (AGENTS.md §5): Ctrl+C never leaves a partially-written summary.json.</summary>
public static class SummaryWriter
{
    public static async Task WriteAsync(string path, AnalysisSummary summary, CancellationToken cancellationToken)
    {
        var tempPath = $"{path}.tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, summary, SummaryJsonContext.Default.AnalysisSummary, cancellationToken)
                .ConfigureAwait(false);
        }

        File.Move(tempPath, path, overwrite: true);
    }
}
