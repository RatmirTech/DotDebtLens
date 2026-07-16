using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.4: `feature-flags` - reads the persisted feature-flags.json (see FeatureFlagScanner).</summary>
public sealed class FeatureFlagsUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<FeatureFlagsResult> ExecuteAsync(FeatureFlagsRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new FeatureFlagsResult(false, []);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);
        return new FeatureFlagsResult(true, graph.FeatureFlags);
    }
    #pragma warning restore CA1822
}
