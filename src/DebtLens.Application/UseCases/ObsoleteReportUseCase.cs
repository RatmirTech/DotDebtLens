using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>AC-6: inventory [Obsolete] symbols with reason, grouping, and remaining consumers (incoming edges).</summary>
public sealed class ObsoleteReportUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5) so a
    // future incremental-cache reader (stage 6) can add instance state without an API change.
    #pragma warning disable CA1822
    public async Task<ObsoleteReportResult> ExecuteAsync(ObsoleteReportRequest request, CancellationToken cancellationToken)
    {
        var clfgPath = ResolveClfgPath(request.InputPath);
        if (clfgPath is null)
        {
            return new ObsoleteReportResult(InputFound: false, [], 0);
        }

        var (_, graph) = await ClfgReader.ReadAsync(clfgPath, cancellationToken).ConfigureAwait(false);

        var consumersByNodeId = graph.Edges
            .GroupBy(e => e.To, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(e => e.From).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList());

        var findings = graph.Nodes
            .Where(n => n.Obsolete.IsObsolete)
            .Select(n => new ObsoleteFindingView(
                n.Id,
                n.Name,
                n.Kind,
                n.Project,
                n.Obsolete.Message ?? "<none>",
                n.Obsolete.IsError ?? false,
                consumersByNodeId.TryGetValue(n.Id, out var consumers) ? consumers : []))
            .ToList();

        var groups = (request.GroupBy switch
        {
            "project" => findings.GroupBy(f => f.Project ?? "<none>", StringComparer.Ordinal),
            "namespace" => findings.GroupBy(f => DeriveNamespace(f.Id), StringComparer.Ordinal),
            _ => findings.GroupBy(f => f.Message, StringComparer.Ordinal),
        })
            .Select(g => new ObsoleteReportGroup(g.Key, g.OrderBy(f => f.Id, StringComparer.Ordinal).ToList()))
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();

        return new ObsoleteReportResult(InputFound: true, groups, findings.Count);
    }
    #pragma warning restore CA1822

    /// <summary>Node IDs carry no dedicated namespace field; derive it from the doc-comment ID by stripping the type/member tail.</summary>
    private static string DeriveNamespace(string nodeId)
    {
        var withoutPrefix = nodeId.Length > 2 && nodeId[1] == ':' ? nodeId[2..] : nodeId;
        var parenIndex = withoutPrefix.IndexOf('(', StringComparison.Ordinal);
        var withoutParams = parenIndex >= 0 ? withoutPrefix[..parenIndex] : withoutPrefix;
        var lastDot = withoutParams.LastIndexOf('.');
        if (lastDot < 0)
        {
            return "<global>";
        }

        var container = withoutParams[..lastDot];
        var secondLastDot = container.LastIndexOf('.');
        return secondLastDot < 0 ? container : container[..secondLastDot];
    }

    private static string? ResolveClfgPath(string inputPath)
    {
        if (File.Exists(inputPath))
        {
            return inputPath;
        }

        var candidate = Path.Combine(inputPath, "clfg.zip");
        return File.Exists(candidate) ? candidate : null;
    }
}
