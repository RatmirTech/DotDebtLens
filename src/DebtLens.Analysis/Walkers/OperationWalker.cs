using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;
using CoreLocation = DebtLens.Core.Graph.Location;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace DebtLens.Analysis.Walkers;

/// <summary>
/// Emits calls/reads/writes/references edges from a symbol's executable body (skill §Walkers mapping
/// table). Nested lambda and local-function bodies are reached by recursing into IOperation children
/// (IAnonymousFunctionOperation/ILocalFunctionOperation) - their calls/reads/writes are attributed to
/// the enclosing declared symbol rather than to a separate lambda node (stage-3 scope decision: the
/// skill's lambda ID rule exists for entrypoint/DI-handler identification, which lands in stage 4/5,
/// not for giving every closure its own graph node here).
/// </summary>
public static class OperationWalker
{
    public static IEnumerable<Edge> Walk(ISymbol symbol, string symbolId, Compilation compilation, string solutionDirectory)
    {
        foreach (var root in MemberBodyLocator.GetOperationRoots(symbol, compilation))
        {
            foreach (var edge in WalkOperation(root, symbolId, solutionDirectory))
            {
                yield return edge;
            }
        }
    }

    private static IEnumerable<Edge> WalkOperation(IOperation operation, string fromId, string solutionDirectory)
    {
        switch (operation)
        {
            case IInvocationOperation invocation:
                foreach (var edge in FromInvocation(invocation, fromId, solutionDirectory))
                {
                    yield return edge;
                }

                break;

            case IObjectCreationOperation creation:
                foreach (var edge in FromObjectCreation(creation, fromId, solutionDirectory))
                {
                    yield return edge;
                }

                break;

            case IPropertyReferenceOperation propertyReference:
                foreach (var edge in FromMemberReference(propertyReference, propertyReference.Property.OriginalDefinition, fromId, solutionDirectory))
                {
                    yield return edge;
                }

                break;

            case IFieldReferenceOperation fieldReference:
                foreach (var edge in FromMemberReference(fieldReference, fieldReference.Field.OriginalDefinition, fromId, solutionDirectory))
                {
                    yield return edge;
                }

                break;

            case IMethodReferenceOperation methodReference:
                {
                    var targetId = SymbolIdGenerator.GetId(methodReference.Method.OriginalDefinition);
                    if (targetId is not null)
                    {
                        yield return MakeEdge(fromId, targetId, EdgeKind.References, methodReference.Syntax, solutionDirectory, ["delegate"]);
                    }

                    break;
                }
        }

        foreach (var child in operation.ChildOperations)
        {
            foreach (var edge in WalkOperation(child, fromId, solutionDirectory))
            {
                yield return edge;
            }
        }
    }

    private static IEnumerable<Edge> FromInvocation(IInvocationOperation invocation, string fromId, string solutionDirectory)
    {
        var target = invocation.TargetMethod;
        var targetId = SymbolIdGenerator.GetId(target.OriginalDefinition);
        if (targetId is null)
        {
            yield break;
        }

        var tags = target.TypeArguments.Length > 0
            ? new[] { $"genericArgs:{string.Join(",", target.TypeArguments.Select(t => t.ToDisplayString()))}" }
            : Array.Empty<string>();

        yield return MakeEdge(fromId, targetId, EdgeKind.Calls, invocation.Syntax, solutionDirectory, tags);
    }

    private static IEnumerable<Edge> FromObjectCreation(IObjectCreationOperation creation, string fromId, string solutionDirectory)
    {
        if (creation.Constructor is { } constructor)
        {
            var ctorId = SymbolIdGenerator.GetId(constructor.OriginalDefinition);
            if (ctorId is not null)
            {
                yield return MakeEdge(fromId, ctorId, EdgeKind.Calls, creation.Syntax, solutionDirectory, []);
            }
        }

        if (creation.Type is INamedTypeSymbol createdType)
        {
            var typeId = SymbolIdGenerator.GetId(createdType.OriginalDefinition);
            if (typeId is not null)
            {
                yield return MakeEdge(fromId, typeId, EdgeKind.References, creation.Syntax, solutionDirectory, []);
            }
        }
    }

    private static IEnumerable<Edge> FromMemberReference(IOperation reference, ISymbol member, string fromId, string solutionDirectory)
    {
        var memberId = SymbolIdGenerator.GetId(member);
        if (memberId is null)
        {
            yield break;
        }

        var (reads, writes) = DetermineAccess(reference);

        if (writes)
        {
            yield return MakeEdge(fromId, memberId, EdgeKind.Writes, reference.Syntax, solutionDirectory, []);
        }

        if (reads)
        {
            yield return MakeEdge(fromId, memberId, EdgeKind.Reads, reference.Syntax, solutionDirectory, []);
        }
    }

    /// <summary>Skill §5: assignment/ref/out -> writes; otherwise reads; compound-assignment/increment -> both.</summary>
    private static (bool Reads, bool Writes) DetermineAccess(IOperation reference)
    {
        switch (reference.Parent)
        {
            case ISimpleAssignmentOperation assignment when assignment.Target == reference:
                return (false, true);
            case ICompoundAssignmentOperation compound when compound.Target == reference:
                return (true, true);
            case IIncrementOrDecrementOperation increment when increment.Target == reference:
                return (true, true);
            case IArgumentOperation { Parameter.RefKind: RefKind.Out } argument when argument.Value == reference:
                return (false, true);
            case IArgumentOperation { Parameter.RefKind: RefKind.Ref } argument when argument.Value == reference:
                return (true, true);
            default:
                return (true, false);
        }
    }

    private static Edge MakeEdge(string from, string to, string kind, SyntaxNode syntax, string solutionDirectory, IReadOnlyList<string> tags)
    {
        var lineSpan = syntax.SyntaxTree.GetLineSpan(syntax.Span);
        var site = new CoreLocation(SymbolWalker.RelativePath(syntax.SyntaxTree.FilePath, solutionDirectory), lineSpan.StartLinePosition.Line + 1);
        return new Edge(from, to, kind, site, [], null, tags);
    }
}
