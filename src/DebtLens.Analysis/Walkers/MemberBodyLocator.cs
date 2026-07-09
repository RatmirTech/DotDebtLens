using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace DebtLens.Analysis.Walkers;

/// <summary>
/// Resolves the executable-body IOperation tree(s) for a method/property/field, covering partial
/// members, expression-bodied members, and property accessors (skill §Walkers: "не забудь тела:
/// локальные функции, лямбды, property-аксессоры, инициализаторы полей/свойств, primary constructor
/// parameters, expression-bodied члены" - lambdas/local functions are reached automatically once we
/// walk the operation tree of their containing body, so this only needs to find the top-level roots).
/// </summary>
public static class MemberBodyLocator
{
    public static IEnumerable<IOperation> GetOperationRoots(ISymbol symbol, Compilation compilation)
    {
        switch (symbol)
        {
            case IMethodSymbol method:
                foreach (var op in GetMethodOperations(method, compilation))
                {
                    yield return op;
                }

                break;

            case IPropertySymbol property:
                if (property.GetMethod is not null)
                {
                    foreach (var op in GetMethodOperations(property.GetMethod, compilation))
                    {
                        yield return op;
                    }
                }

                if (property.SetMethod is not null)
                {
                    foreach (var op in GetMethodOperations(property.SetMethod, compilation))
                    {
                        yield return op;
                    }
                }

                // Auto-property or property with only a field initializer ("public int X { get; } = 5;")
                // has no accessor body to walk, but the initializer itself can contain calls.
                foreach (var reference in property.DeclaringSyntaxReferences)
                {
                    if (reference.GetSyntax() is PropertyDeclarationSyntax { Initializer.Value: { } initializerValue })
                    {
                        var model = compilation.GetSemanticModel(reference.SyntaxTree);
                        if (model.GetOperation(initializerValue) is { } operation)
                        {
                            yield return operation;
                        }
                    }
                }

                break;

            case IFieldSymbol field:
                foreach (var reference in field.DeclaringSyntaxReferences)
                {
                    if (reference.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: { } initializerValue })
                    {
                        var model = compilation.GetSemanticModel(reference.SyntaxTree);
                        if (model.GetOperation(initializerValue) is { } operation)
                        {
                            yield return operation;
                        }
                    }
                }

                break;
        }
    }

    private static IEnumerable<IOperation> GetMethodOperations(IMethodSymbol method, Compilation compilation)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            var syntax = reference.GetSyntax();
            var body = GetExecutableBody(syntax);
            if (body is null)
            {
                continue;
            }

            var model = compilation.GetSemanticModel(reference.SyntaxTree);
            if (model.GetOperation(body) is { } operation)
            {
                yield return operation;
            }
        }
    }

    private static SyntaxNode? GetExecutableBody(SyntaxNode syntax) => syntax switch
    {
        BaseMethodDeclarationSyntax { Body: { } block } => block,
        BaseMethodDeclarationSyntax { ExpressionBody.Expression: { } expr } => expr,
        AccessorDeclarationSyntax { Body: { } block } => block,
        AccessorDeclarationSyntax { ExpressionBody.Expression: { } expr } => expr,
        ArrowExpressionClauseSyntax { Expression: { } expr } => expr,
        LocalFunctionStatementSyntax { Body: { } block } => block,
        LocalFunctionStatementSyntax { ExpressionBody.Expression: { } expr } => expr,
        _ => null,
    };
}
