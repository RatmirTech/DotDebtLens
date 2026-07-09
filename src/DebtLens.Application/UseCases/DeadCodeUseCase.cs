using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;
using DebtLens.Formats.Sarif;
using DebtLens.Reachability;

namespace DebtLens.Application.UseCases;

/// <summary>AC-4/AC-5: unreachable code from `--roots`, filtered by `--min-confidence`, plus the separate reachable-only-from-tests category.</summary>
public sealed class DeadCodeUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<DeadCodeResult> ExecuteAsync(DeadCodeRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new DeadCodeResult(InputFound: false, [], [], ToolVersion.Current);
        }

        var (manifest, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);
        var reachability = ReachabilityEngine.Compute(graph, request.Roots);

        var minRank = MinConfidenceRank(request.MinConfidence);
        var deadCode = reachability.DeadCode
            .Where(f => ConfidenceRank(f.Confidence) >= minRank)
            .Select(f => ToView(f.Node, f.Confidence.ToString().ToLowerInvariant()))
            .ToList();

        var reachableOnlyFromTests = reachability.ReachableOnlyFromTests
            .Select(n => ToView(n, confidence: null))
            .ToList();

        return new DeadCodeResult(InputFound: true, deadCode, reachableOnlyFromTests, manifest.ToolVersion);
    }

    /// <summary>
    /// `--format sarif`: Formats/Sarif types can't cross into Cli (layer rule), so the SARIF text is
    /// built here, in Application, from the same graph/reachability computation as ExecuteAsync -
    /// duplicated rather than shared because ExecuteAsync's return type is primitives-only (Node is
    /// gone by the time a DeadCodeResult exists) and this is a small, cheap, on-demand CLI report.
    /// </summary>
    public async Task<string?> ExecuteSarifAsync(DeadCodeRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ClfgInputResolver.ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return null;
        }

        var (manifest, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);
        var reachability = ReachabilityEngine.Compute(graph, request.Roots);

        var minRank = MinConfidenceRank(request.MinConfidence);
        var deadCodeEntries = reachability.DeadCode
            .Where(f => ConfidenceRank(f.Confidence) >= minRank)
            .Select(f => new SarifDeadCodeEntry(
                f.Node,
                f.Confidence.ToString().ToLowerInvariant(),
                f.Node.Tags.Where(t => t.StartsWith("keptBy:", StringComparison.Ordinal)).ToList()))
            .ToList();

        return SarifWriter.Serialize(manifest.ToolVersion, deadCodeEntries, reachability.ReachableOnlyFromTests, []);
    }
    #pragma warning restore CA1822

    private static DeadCodeFindingView ToView(Node node, string? confidence)
    {
        var site = node.Locations.Count > 0 ? node.Locations[0] : null;
        return new DeadCodeFindingView(
            node.Id,
            node.Name,
            node.Kind,
            node.Project,
            confidence ?? "n/a",
            node.Tags.Where(t => t.StartsWith("keptBy:", StringComparison.Ordinal)).ToList(),
            site?.File,
            site?.Line);
    }

    /// <summary>"--min-confidence X" is a floor: only findings at rank &gt;= X's rank are included (high=2 is the strictest/default, low=0 includes everything).</summary>
    private static int MinConfidenceRank(string minConfidence) => minConfidence switch
    {
        "medium" => 1,
        "low" => 0,
        _ => 2,
    };

    private static int ConfidenceRank(Confidence confidence) => confidence switch
    {
        Confidence.High => 2,
        Confidence.Medium => 1,
        _ => 0,
    };
}
