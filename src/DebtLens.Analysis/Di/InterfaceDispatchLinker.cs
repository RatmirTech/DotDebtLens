using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;

namespace DebtLens.Analysis.Di;

/// <summary>
/// For each call whose target is an interface/abstract method: if DiResolver found registrations, add
/// viaDi edges to each implementation (alternatives cross-referenced, certainty di-resolved);
/// otherwise fall back to every implementation found solution-wide via SymbolFinder (class-hierarchy
/// analysis), graded certainty rta if the implementing type is known to be instantiated somewhere in
/// the solution (ROADMAP-post-mvp.md 0.2 item 3 - reachable-type analysis) or cha if not (skill
/// §DiResolver/InterfaceDispatchLinker's original "рёбра на все реализации ... dispatch:any" fallback,
/// now graded rather than a single flat tag).
/// </summary>
public static class InterfaceDispatchLinker
{
    public static async Task<IReadOnlyList<Edge>> LinkAsync(
        Solution solution,
        IReadOnlyList<Edge> directEdges,
        IReadOnlyDictionary<string, List<DiRegistration>> diTable,
        IReadOnlySet<string> interfaceOrAbstractMethodIds,
        IReadOnlySet<string> registeredImplementationTypeIds,
        IReadOnlyList<Compilation> compilations,
        CancellationToken cancellationToken)
    {
        var newEdges = new List<Edge>();

        // RTA set (ROADMAP-post-mvp.md 0.2 item 3): every type the solution is observed to instantiate
        // somewhere - via `new T()` (References edges OperationWalker already emits) or via a DI
        // registration's implementation type. A CHA implementation whose declaring type isn't in this
        // set has no evidence anything ever constructs it.
        var instantiatedTypeIds = new HashSet<string>(registeredImplementationTypeIds, StringComparer.Ordinal);
        foreach (var edge in directEdges)
        {
            if (edge.Kind == EdgeKind.References)
            {
                instantiatedTypeIds.Add(edge.To);
            }
        }

        var calledTargets = directEdges
            .Where(e => e.Kind == EdgeKind.Calls)
            .Select(e => e.To)
            .Where(interfaceOrAbstractMethodIds.Contains)
            .Distinct(StringComparer.Ordinal);

        foreach (var methodId in calledTargets)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (diTable.TryGetValue(methodId, out var registrations) && registrations.Count > 0)
            {
                var alternatives = registrations.Select(r => r.ImplementationMethodId).ToList();
                foreach (var registration in registrations)
                {
                    var viaDi = new ViaDi(
                        registration.Registration,
                        registration.Site,
                        registration.Lifetime,
                        registration.Conditional,
                        registration.Condition,
                        alternatives.Where(a => a != registration.ImplementationMethodId).ToList(),
                        registration.Chain.Count > 0 ? registration.Chain : null);

                    newEdges.Add(new Edge(methodId, registration.ImplementationMethodId, EdgeKind.Calls, registration.Site, [], viaDi, [], EdgeCertainty.DiResolved));
                }

                continue;
            }

            var symbol = ResolveMethodSymbol(methodId, compilations);
            if (symbol is null)
            {
                continue;
            }

            var implementations = await SymbolFinder.FindImplementationsAsync(symbol, solution, cancellationToken: cancellationToken).ConfigureAwait(false);
            foreach (var implementation in implementations.OfType<IMethodSymbol>())
            {
                var implementationId = SymbolIdGenerator.GetId(implementation.OriginalDefinition);
                if (implementationId is null)
                {
                    continue;
                }

                var declaringTypeId = SymbolIdGenerator.GetId(implementation.ContainingType.OriginalDefinition);
                var isRta = declaringTypeId is not null && instantiatedTypeIds.Contains(declaringTypeId);
                var certainty = isRta ? EdgeCertainty.Rta : EdgeCertainty.Cha;
                newEdges.Add(new Edge(methodId, implementationId, EdgeKind.Calls, null, [], null, [$"dispatch:{certainty}"], certainty));
            }
        }

        return newEdges;
    }

    private static IMethodSymbol? ResolveMethodSymbol(string id, IReadOnlyList<Compilation> compilations)
    {
        // GetFirstSymbolForDeclarationId only understands the bare Roslyn doc-comment ID shape, not
        // format 2.0's `{Assembly}!` prefix - strip it back off before handing the ID to Roslyn.
        var docCommentId = SymbolIdGenerator.StripAssemblyPrefix(id);
        foreach (var compilation in compilations)
        {
            if (DocumentationCommentId.GetFirstSymbolForDeclarationId(docCommentId, compilation) is IMethodSymbol method)
            {
                return method;
            }
        }

        return null;
    }
}
