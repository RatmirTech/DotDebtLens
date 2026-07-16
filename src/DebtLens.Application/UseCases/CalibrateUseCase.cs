using System.Globalization;
using System.Text.Json;
using DebtLens.Application.Estimation;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md 0.5: `calibrate` - imports actual hours of closed tasks, re-derives each
/// category's three-point rate from the observed sample (median as mostLikely, min/max as
/// optimistic/pessimistic - or a fixed spread around the single sample when there's only one), and
/// publishes a calibration report (MMRE, P80 coverage) so the platform's own estimates are checked
/// against reality, not just asserted. P80 coverage compares each row's own recorded `estimatedHours`
/// column against `actualHours` - it is NOT a live re-simulation against historical rates (this build
/// doesn't keep a rate history to re-simulate against - see docs/limitations.md).
/// </summary>
public sealed class CalibrateUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<CalibrateResult> ExecuteAsync(CalibrateRequest request, CancellationToken cancellationToken)
    {
        if (!File.Exists(request.ActualsPath))
        {
            return new CalibrateResult(false, 0, 0, 0, []);
        }

        var rows = ParseCsv(await File.ReadAllLinesAsync(request.ActualsPath, cancellationToken).ConfigureAwait(false));

        var relativeErrors = new List<double>();
        var covered = 0;
        foreach (var row in rows)
        {
            if (row.EstimatedHours > 0)
            {
                relativeErrors.Add(Math.Abs(row.EstimatedHours - row.ActualHours) / row.ActualHours);
                if (row.ActualHours <= row.EstimatedHours)
                {
                    covered++;
                }
            }
        }

        var categories = rows
            .GroupBy(r => r.Category, StringComparer.Ordinal)
            .Select(g =>
            {
                var actuals = g.Select(r => r.ActualHours).OrderBy(x => x).ToList();
                var median = Median(actuals);
                var min = actuals.Count > 1 ? actuals[0] : median * 0.5;
                var max = actuals.Count > 1 ? actuals[^1] : median * 2.0;
                return new CalibratedCategory(g.Key, actuals.Count, min, median, max);
            })
            .OrderBy(c => c.Category, StringComparer.Ordinal)
            .ToList();

        var existingRates = File.Exists(request.RatesPath)
            ? JsonSerializer.Deserialize<RatesFile>(await File.ReadAllTextAsync(request.RatesPath, cancellationToken).ConfigureAwait(false), JsonOptions) ?? new RatesFile([])
            : new RatesFile([]);

        var updatedByCategory = categories.ToDictionary(c => c.Category, StringComparer.Ordinal);
        var mergedRates = existingRates.Rates
            .Where(r => !updatedByCategory.ContainsKey(r.Category))
            .Concat(categories.Select(c => new RateEstimate(c.Category, c.NewOptimistic, c.NewMostLikely, c.NewPessimistic, DateTimeOffset.UtcNow)))
            .OrderBy(r => r.Category, StringComparer.Ordinal)
            .ToList();

        var directory = Path.GetDirectoryName(Path.GetFullPath(request.RatesPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(request.RatesPath, JsonSerializer.Serialize(new RatesFile(mergedRates), WriteJsonOptions), cancellationToken).ConfigureAwait(false);

        return new CalibrateResult(
            true, rows.Count,
            relativeErrors.Count > 0 ? relativeErrors.Average() : 0,
            relativeErrors.Count > 0 ? (double)covered / relativeErrors.Count : 0,
            categories);
    }
    #pragma warning restore CA1822

    private static double Median(List<double> sortedAscending)
    {
        if (sortedAscending.Count == 0)
        {
            return 0;
        }

        var mid = sortedAscending.Count / 2;
        return sortedAscending.Count % 2 == 0 ? (sortedAscending[mid - 1] + sortedAscending[mid]) / 2.0 : sortedAscending[mid];
    }

    private static List<ActualRow> ParseCsv(string[] lines)
    {
        var rows = new List<ActualRow>();
        for (var i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }

            var parts = lines[i].Split(',');
            if (parts.Length < 3)
            {
                continue;
            }

            rows.Add(new ActualRow(
                parts[0].Trim(),
                double.Parse(parts[1].Trim(), CultureInfo.InvariantCulture),
                double.Parse(parts[2].Trim(), CultureInfo.InvariantCulture)));
        }

        return rows;
    }

    private sealed record ActualRow(string Category, double EstimatedHours, double ActualHours);

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions WriteJsonOptions = new() { WriteIndented = true };
}
