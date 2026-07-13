using System.Text.Json;
using DebtLens.Application.Estimation;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.5: `estimate` - change-set -&gt; n_c vector -&gt; Monte Carlo -&gt; P50/P80 hours (+ capacity share). No point estimates.</summary>
public sealed class EstimateUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<EstimateResult> ExecuteAsync(EstimateRequest request, CancellationToken cancellationToken)
    {
        var profile = BuiltInWorkProfiles.FindByName(request.ProfileName);
        if (profile is null && File.Exists(request.ProfileName))
        {
            profile = JsonSerializer.Deserialize<WorkProfile>(await File.ReadAllTextAsync(request.ProfileName, cancellationToken).ConfigureAwait(false), JsonOptions);
        }

        if (profile is null)
        {
            return new EstimateResult(false, false, false, new Dictionary<string, int>(), [], 0, 0, null, null);
        }

        if (!File.Exists(request.ScopePath))
        {
            return new EstimateResult(true, false, false, new Dictionary<string, int>(), [], 0, 0, null, null);
        }

        if (!File.Exists(request.RatesPath))
        {
            return new EstimateResult(true, true, false, new Dictionary<string, int>(), [], 0, 0, null, null);
        }

        var counts = await ResolveCountsAsync(request.ScopePath, cancellationToken).ConfigureAwait(false);
        var ratesFile = JsonSerializer.Deserialize<RatesFile>(await File.ReadAllTextAsync(request.RatesPath, cancellationToken).ConfigureAwait(false), JsonOptions)
            ?? new RatesFile([]);
        var ratesByCategory = ratesFile.Rates.ToDictionary(r => r.Category, StringComparer.Ordinal);

        var missingRates = counts.Keys.Where(c => !ratesByCategory.ContainsKey(c)).OrderBy(c => c, StringComparer.Ordinal).ToList();

        var distribution = MonteCarloEngine.Simulate(counts, ratesByCategory, request.Samples, request.Seed);

        double? p50Weeks = null;
        double? p80Weeks = null;
        if (request.CapacityPeople is > 0 && request.CapacityHoursPerPersonPerWeek is > 0)
        {
            var weeklyCapacity = request.CapacityPeople.Value * request.CapacityHoursPerPersonPerWeek.Value;
            p50Weeks = distribution.P50 / weeklyCapacity;
            p80Weeks = distribution.P80 / weeklyCapacity;
        }

        return new EstimateResult(true, true, true, counts, missingRates, distribution.P50, distribution.P80, p50Weeks, p80Weeks);
    }
    #pragma warning restore CA1822

    /// <summary>A changeset.json (Root/Reason/Entries) counts as one "delete-symbol" unit per entry; anything else is read as a plain {"category": count} map.</summary>
    private static async Task<Dictionary<string, int>> ResolveCountsAsync(string scopePath, CancellationToken cancellationToken)
    {
        var json = await File.ReadAllTextAsync(scopePath, cancellationToken).ConfigureAwait(false);

        try
        {
            var changeset = JsonSerializer.Deserialize<Changeset>(json, JsonOptions);
            if (changeset is { Entries.Count: > 0 })
            {
                return new Dictionary<string, int>(StringComparer.Ordinal) { ["delete-symbol"] = changeset.Entries.Count };
            }
        }
        catch (JsonException)
        {
            // fall through to the plain-counts shape.
        }

        return JsonSerializer.Deserialize<Dictionary<string, int>>(json, JsonOptions) ?? [];
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
}
