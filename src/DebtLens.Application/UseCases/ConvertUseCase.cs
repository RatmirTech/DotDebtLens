using DebtLens.Core.Graph;
using DebtLens.Formats.Clfg;

namespace DebtLens.Application.UseCases;

/// <summary>
/// ROADMAP-post-mvp.md train 1.0: migrates a pre-2.0 clfg.zip to the 2.0 `{Assembly}!{DocCommentId}`
/// ID shape. Re-running `analyze` on the original source is always preferred when it's still
/// available - `convert` exists for the case where only the old report survives. It rebuilds every
/// node's new ID from that node's own `Assembly` field (present since 1.1) and remaps every reference
/// to it consistently; a reference whose base symbol was never its own Node in the old report (a
/// metadata-only/framework edge target - see skill's "edges may point at unresolvable IDs") carries no
/// Assembly to qualify it with and is left as its bare old ID (counted in
/// <see cref="ConvertResult.UnresolvedReferenceCount"/>, never silently dropped).
/// </summary>
public sealed class ConvertUseCase
{
    // CA1822: kept as an instance member on purpose - registered as a DI service (AGENTS.md §5).
    #pragma warning disable CA1822
    public async Task<ConvertResult> ExecuteAsync(ConvertRequest request, CancellationToken cancellationToken)
    {
        var oldPath = ClfgInputResolver.ResolveClfgPath(request.OldInputPath);
        if (oldPath is null)
        {
            return new ConvertResult(false, false, "", ClfgSchema.Version, 0, 0);
        }

        var (oldManifest, oldGraph) = await ClfgReader.ReadAnyVersionAsync(oldPath, cancellationToken).ConfigureAwait(false);

        var oldMajor = oldManifest.SchemaVersion.Split('.')[0];
        var currentMajor = ClfgSchema.Version.Split('.')[0];
        if (oldMajor == currentMajor)
        {
            return new ConvertResult(true, true, oldManifest.SchemaVersion, ClfgSchema.Version, oldGraph.Nodes.Count, 0);
        }

        var unresolved = 0;
        var idsByOldId = oldGraph.Nodes
            .Where(n => n.Assembly is not null)
            .GroupBy(n => n.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Assembly!, StringComparer.Ordinal);

        string? Remap(string? oldId)
        {
            if (oldId is null)
            {
                return null;
            }

            if (oldId.Contains('!', StringComparison.Ordinal) || oldId.StartsWith("PRJ:", StringComparison.Ordinal) || oldId.StartsWith("PKG:", StringComparison.Ordinal))
            {
                return oldId;
            }

            if (oldId.StartsWith("B:", StringComparison.Ordinal))
            {
                var inner = oldId[2..];
                var hashIndex = inner.LastIndexOf('#');
                var methodPart = hashIndex >= 0 ? inner[..hashIndex] : inner;
                var suffix = hashIndex >= 0 ? inner[hashIndex..] : "";
                return $"B:{PrependAssembly(methodPart)}{suffix}";
            }

            return PrependAssembly(oldId);
        }

        string PrependAssembly(string oldId)
        {
            if (idsByOldId.TryGetValue(oldId, out var assembly))
            {
                return $"{assembly}!{oldId}";
            }

            var hash = oldId.IndexOf('#');
            if (hash > 0 && idsByOldId.TryGetValue(oldId[..hash], out var baseAssembly))
            {
                return $"{baseAssembly}!{oldId}";
            }

            unresolved++;
            return oldId;
        }

        var newNodes = oldGraph.Nodes
            .Select(n => n with { Id = Remap(n.Id)!, DeclaringType = Remap(n.DeclaringType) })
            .ToList();

        var newEdges = oldGraph.Edges
            .Select(e => e with
            {
                From = Remap(e.From)!,
                To = Remap(e.To)!,
                Conditions = e.Conditions.Select(c => c with { BranchId = Remap(c.BranchId)! }).ToList(),
                ViaDi = e.ViaDi is null ? null : e.ViaDi with
                {
                    Alternatives = e.ViaDi.Alternatives.Select(a => Remap(a)!).ToList(),
                    Chain = e.ViaDi.Chain?.Select(c => Remap(c)!).ToList(),
                },
            })
            .ToList();

        var newBranches = oldGraph.Branches
            .Select(b => b with { Id = Remap(b.Id)!, Method = Remap(b.Method)! })
            .ToList();

        var newEntrypoints = oldGraph.Entrypoints
            .Select(e => e with { Node = Remap(e.Node)! })
            .ToList();

        var newComponents = oldGraph.Components
            .Select(c => c with { Members = c.Members.Select(m => Remap(m)!).ToList() })
            .ToList();

        var newSatdFindings = oldGraph.SatdFindings
            .Select(f => f with { NodeId = Remap(f.NodeId) })
            .ToList();

        var newGraph = new ClfgGraph(newNodes, newEdges, newBranches, newEntrypoints, oldGraph.Packages, newComponents, newSatdFindings, oldGraph.FeatureFlags);

        var manifestInput = new ClfgManifestInput(
            oldManifest.ToolVersion,
            oldManifest.Solution,
            oldManifest.Tfm,
            oldManifest.AnalyzedAt,
            oldManifest.Commit,
            oldManifest.Degraded,
            oldManifest.DegradedProjects,
            oldManifest.Options,
            oldManifest.Warnings);

        var newPath = request.NewOutputPath;
        if (Directory.Exists(newPath))
        {
            newPath = Path.Combine(newPath, "clfg.zip");
        }

        await ClfgWriter.WriteAsync(newPath, manifestInput, newGraph, cancellationToken).ConfigureAwait(false);

        return new ConvertResult(true, false, oldManifest.SchemaVersion, ClfgSchema.Version, newNodes.Count, unresolved);
    }
    #pragma warning restore CA1822
}
