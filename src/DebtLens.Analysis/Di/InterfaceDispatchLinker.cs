using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;

namespace DebtLens.Analysis.Di;

/// <summary>
/// For each call whose target is an interface/abstract method: if DiResolver found registrations,
/// add viaDi edges to each implementation (alternatives cross-referenced); otherwise fall back to
/// every implementation found solution-wide via SymbolFinder, tagged dispatch:any (skill
/// §DiResolver/InterfaceDispatchLinker - "нет — рёбра на все реализации в solution с тегом dispatch:any").
/// </summary>
public static class InterfaceDispatchLinker
{
    public static async Task<IReadOnlyList<Edge>> LinkAsync(
        Solution solution,
        IReadOnlyList<Edge> directEdges,
        IReadOnlyDictionary<string, List<DiRegistration>> diTable,
        IReadOnlySet<string> interfaceOrAbstractMethodIds,
        IReadOnlyList<Compilation> compilations,
        CancellationToken cancellationToken)
    {
        var newEdges = new List<Edge>();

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
                        alternatives.Where(a => a != registration.ImplementationMethodId).ToList());

                    newEdges.Add(new Edge(methodId, registration.ImplementationMethodId, EdgeKind.Calls, registration.Site, [], viaDi, []));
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
                if (implementationId is not null)
                {
                    newEdges.Add(new Edge(methodId, implementationId, EdgeKind.Calls, null, [], null, ["dispatch:any"]));
                }
            }
        }

        return newEdges;
    }

    private static IMethodSymbol? ResolveMethodSymbol(string id, IReadOnlyList<Compilation> compilations)
    {
        foreach (var compilation in compilations)
        {
            if (DocumentationCommentId.GetFirstSymbolForDeclarationId(id, compilation) is IMethodSymbol method)
            {
                return method;
            }
        }

        return null;
    }
}
