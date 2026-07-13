using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.3: `satd` reads the persisted satd.json (see SatdScanner) - findings are computed once at `analyze` time, not re-scanned live.</summary>
public sealed class SatdUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<SatdResult> ExecuteAsync(SatdRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new SatdResult(false, []);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        var findings = graph.SatdFindings
            .Select(f => new SatdFindingView(f.NodeId, f.Project, f.Pattern, f.Text, f.Location.File, f.Location.Line))
            .ToList();

        return new SatdResult(true, findings);
    }
    #pragma warning restore CA1822
}
