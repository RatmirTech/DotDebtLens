using System.Text.Json;
using DebtLens.Application.Estimation;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.5: `rates set`/`rates list` - a rates.json (RatesFile) is DebtLens's own artifact (like clfg.zip/changeset.json), so rewriting it in place carries the same non-risk ImportUsageUseCase's doc comment explains.</summary>
public sealed class RatesUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task SetAsync(RatesSetRequest request, CancellationToken cancellationToken)
    {
        var existing = File.Exists(request.RatesPath)
            ? JsonSerializer.Deserialize<RatesFile>(await File.ReadAllTextAsync(request.RatesPath, cancellationToken).ConfigureAwait(false), JsonOptions) ?? new RatesFile([])
            : new RatesFile([]);

        var updated = new RateEstimate(request.Category, request.Optimistic, request.MostLikely, request.Pessimistic, DateTimeOffset.UtcNow);
        var rates = existing.Rates.Where(r => r.Category != request.Category).Append(updated).OrderBy(r => r.Category, StringComparer.Ordinal).ToList();

        var directory = Path.GetDirectoryName(Path.GetFullPath(request.RatesPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(request.RatesPath, JsonSerializer.Serialize(new RatesFile(rates), WriteJsonOptions), cancellationToken).ConfigureAwait(false);
    }

    public async Task<RatesFile> ListAsync(string ratesPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(ratesPath))
        {
            return new RatesFile([]);
        }

        return JsonSerializer.Deserialize<RatesFile>(await File.ReadAllTextAsync(ratesPath, cancellationToken).ConfigureAwait(false), JsonOptions) ?? new RatesFile([]);
    }
    #pragma warning restore CA1822

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions WriteJsonOptions = new() { WriteIndented = true };
}
