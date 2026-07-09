using DebtLens.Analysis.SymbolIds;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DebtLens.Analysis.KeepHeuristics;

/// <summary>
/// Solution-wide keep-heuristic scans that need to resolve symbols from arbitrary syntax anywhere in
/// the solution, not just the declaring symbol's own attributes (skill §Reachability item 1:
/// "keptBy:nameof — символ в typeof()/nameof() где-либо"). Runs once over every loaded project's
/// syntax trees, same shape as DiResolver's scan.
/// </summary>
public static class KeepHeuristicScanner
{
    public static IReadOnlySet<string> ScanTypeofAndNameofReferences(
        IReadOnlyList<(string ProjectName, Compilation Compilation)> loadedProjects)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (_, compilation) in loadedProjects)
        {
            foreach (var tree in compilation.SyntaxTrees)
            {
                var model = compilation.GetSemanticModel(tree);
                var root = tree.GetRoot();

                foreach (var typeOfExpression in root.DescendantNodes().OfType<TypeOfExpressionSyntax>())
                {
                    AddIdFor(model.GetTypeInfo(typeOfExpression.Type).Type, ids);
                }

                foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (invocation.Expression is IdentifierNameSyntax { Identifier.Text: "nameof" } &&
                        invocation.ArgumentList.Arguments.Count == 1)
                    {
                        var symbol = model.GetSymbolInfo(invocation.ArgumentList.Arguments[0].Expression).Symbol;
                        AddIdFor(symbol, ids);
                    }
                }
            }
        }

        return ids;
    }

    private static void AddIdFor(ISymbol? symbol, HashSet<string> ids)
    {
        if (symbol is null)
        {
            return;
        }

        var id = SymbolIdGenerator.GetId(symbol.OriginalDefinition);
        if (id is not null)
        {
            ids.Add(id);
        }
    }
}
