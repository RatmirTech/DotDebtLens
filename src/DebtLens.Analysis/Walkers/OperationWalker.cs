using DebtLens.Analysis.Packages;
using DebtLens.Analysis.SymbolIds;
using DebtLens.Core.Graph;
using CoreLocation = DebtLens.Core.Graph.Location;
using CoreBranchKind = DebtLens.Core.Graph.BranchKind;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace DebtLens.Analysis.Walkers;

/// <summary>
/// Emits calls/reads/writes/references edges and branches/conditions from a symbol's executable body
/// (skill §Walkers mapping table, §Branches). Nested lambda and local-function bodies are reached by
/// recursing into IOperation children (IAnonymousFunctionOperation/ILocalFunctionOperation) - their
/// calls/reads/writes are attributed to the enclosing declared symbol rather than to a separate lambda
/// node (stage-3 scope decision: the skill's lambda ID rule is for entrypoint/DI-handler
/// identification, stage 4/5, not for giving every closure its own graph node here).
/// </summary>
public static class OperationWalker
{
    public static (IReadOnlyList<Edge> Edges, IReadOnlyList<Branch> Branches, IReadOnlyList<PackageUsageSite> PackageUsageSites) Walk(
        ISymbol symbol, string symbolId, Compilation compilation, string solutionDirectory)
    {
        var state = new MethodWalkState(symbolId, solutionDirectory);
        foreach (var root in MemberBodyLocator.GetOperationRoots(symbol, compilation))
        {
            state.WalkRoot(root);
        }

        return (state.Edges, state.Branches, state.PackageUsageSites);
    }

    /// <summary>
    /// Walks a single IOperation body directly (no ISymbol/Compilation lookup) - used for minimal-API
    /// inline lambda handlers, which have no declared member to key MemberBodyLocator off (skill
    /// §4: minimal-API handler-lambda gets its own synthesized `M:Program#endpoint:{VERB}:{route}` id).
    /// </summary>
    public static (IReadOnlyList<Edge> Edges, IReadOnlyList<Branch> Branches, IReadOnlyList<PackageUsageSite> PackageUsageSites) WalkBody(
        IOperation body, string symbolId, string solutionDirectory)
    {
        var state = new MethodWalkState(symbolId, solutionDirectory);
        state.WalkRoot(body);
        return (state.Edges, state.Branches, state.PackageUsageSites);
    }

    /// <summary>Holds the branch counter and active-condition stack for one symbol's walk (skill §Branches: "стек активных веток при обходе").</summary>
    private sealed class MethodWalkState(string methodId, string solutionDirectory)
    {
        private readonly Stack<Condition> _activeConditions = new();
        private int _branchCounter;

        public List<Edge> Edges { get; } = [];

        public List<Branch> Branches { get; } = [];

        public List<PackageUsageSite> PackageUsageSites { get; } = [];

        public void WalkRoot(IOperation root) => WalkOperation(root);

        private void WalkOperation(IOperation operation)
        {
            switch (operation)
            {
                case IConditionalOperation conditional:
                    WalkConditional(conditional);
                    return;
                case ISwitchOperation switchStatement:
                    WalkSwitchStatement(switchStatement);
                    return;
                case ISwitchExpressionOperation switchExpression:
                    WalkSwitchExpression(switchExpression);
                    return;
                case ITryOperation tryOperation:
                    WalkTry(tryOperation);
                    return;
                case IInvocationOperation invocation:
                    EmitInvocation(invocation);
                    break;
                case IObjectCreationOperation creation:
                    EmitObjectCreation(creation);
                    break;
                case IPropertyReferenceOperation propertyReference:
                    EmitMemberReference(propertyReference, propertyReference.Property.OriginalDefinition);
                    break;
                case IFieldReferenceOperation fieldReference:
                    EmitMemberReference(fieldReference, fieldReference.Field.OriginalDefinition);
                    break;
                case IMethodReferenceOperation methodReference:
                    EmitMethodReference(methodReference);
                    break;
            }

            foreach (var child in operation.ChildOperations)
            {
                WalkOperation(child);
            }
        }

        private void WalkConditional(IConditionalOperation conditional)
        {
            var isTernary = conditional.Syntax is ConditionalExpressionSyntax;
            var branch = CreateBranch(isTernary ? CoreBranchKind.Ternary : CoreBranchKind.If, conditional.Condition.Syntax, ["true", "false"]);

            WalkOperation(conditional.Condition);
            PushAndWalk(branch.Id, "true", conditional.WhenTrue);
            if (conditional.WhenFalse is not null)
            {
                PushAndWalk(branch.Id, "false", conditional.WhenFalse);
            }
        }

        private void WalkSwitchStatement(ISwitchOperation switchStatement)
        {
            var caseLabels = switchStatement.Cases
                .Select(c => c.Clauses.Select(DescribeClause).ToList())
                .ToList();
            var outcomes = caseLabels.SelectMany(labels => labels).ToList();
            var branch = CreateBranch(CoreBranchKind.Switch, switchStatement.Value.Syntax, outcomes.Count > 0 ? outcomes : ["default"]);

            WalkOperation(switchStatement.Value);

            for (var i = 0; i < switchStatement.Cases.Length; i++)
            {
                var outcome = caseLabels[i].Count > 0 ? caseLabels[i][0] : "case";
                _activeConditions.Push(new Condition(branch.Id, outcome));
                foreach (var statement in switchStatement.Cases[i].Body)
                {
                    WalkOperation(statement);
                }

                _activeConditions.Pop();
            }
        }

        private void WalkSwitchExpression(ISwitchExpressionOperation switchExpression)
        {
            var outcomes = switchExpression.Arms.Select(a => DescribePattern(a.Pattern)).ToList();
            var branch = CreateBranch(CoreBranchKind.Switch, switchExpression.Value.Syntax, outcomes.Count > 0 ? outcomes : ["default"]);

            WalkOperation(switchExpression.Value);

            foreach (var arm in switchExpression.Arms)
            {
                PushAndWalk(branch.Id, DescribePattern(arm.Pattern), arm.Value);
            }
        }

        private void WalkTry(ITryOperation tryOperation)
        {
            var branch = CreateBranch(CoreBranchKind.Try, tryOperation.Syntax, ["normal", "catch"]);

            PushAndWalk(branch.Id, "normal", tryOperation.Body);

            foreach (var catchClause in tryOperation.Catches)
            {
                PushAndWalk(branch.Id, "catch", catchClause.Handler);
            }

            if (tryOperation.Finally is not null)
            {
                WalkOperation(tryOperation.Finally);
            }
        }

        private void PushAndWalk(string branchId, string outcome, IOperation body)
        {
            _activeConditions.Push(new Condition(branchId, outcome));
            WalkOperation(body);
            _activeConditions.Pop();
        }

        private Branch CreateBranch(string kind, SyntaxNode conditionSyntax, IReadOnlyList<string> outcomes)
        {
            _branchCounter++;
            var branchId = SymbolIdGenerator.GetBranchId(methodId, _branchCounter);
            var expr = conditionSyntax.ToString();
            if (expr.Length > 200)
            {
                expr = expr[..200];
            }

            var lineSpan = conditionSyntax.SyntaxTree.GetLineSpan(conditionSyntax.Span);
            var location = new CoreLocation(SymbolWalker.RelativePath(conditionSyntax.SyntaxTree.FilePath, solutionDirectory), lineSpan.StartLinePosition.Line + 1);

            var branch = new Branch(branchId, methodId, kind, expr, location, outcomes);
            Branches.Add(branch);
            return branch;
        }

        private void EmitInvocation(IInvocationOperation invocation)
        {
            var target = invocation.TargetMethod;
            var targetId = SymbolIdGenerator.GetId(target.OriginalDefinition);
            if (targetId is null)
            {
                return;
            }

            var tags = target.TypeArguments.Length > 0
                ? new[] { $"genericArgs:{string.Join(",", target.TypeArguments.Select(t => t.ToDisplayString()))}" }
                : Array.Empty<string>();

            // A call directly resolved to an interface/abstract method has no single runtime target of
            // its own to be "exact" about - InterfaceDispatchLinker adds the real dispatch edges (each
            // graded on its own certainty) alongside this one, so this raw edge is left ungraded.
            var isDispatchTarget = target.ContainingType?.TypeKind == TypeKind.Interface || target.IsAbstract;
            AddEdge(targetId, EdgeKind.Calls, invocation.Syntax, tags, isDispatchTarget ? null : EdgeCertainty.Exact);
            RecordExternalUsage(target, invocation.Syntax);
            EmitServiceLocatorReference(invocation);
        }

        /// <summary>ROADMAP-post-mvp.md 0.2 DI extensions: `provider.GetService&lt;T&gt;()`/`GetRequiredService&lt;T&gt;()` never appear as a normal DI-injected parameter, so without this the requested T looks unused even when it's the only thing keeping some registration alive.</summary>
        private void EmitServiceLocatorReference(IInvocationOperation invocation)
        {
            var target = invocation.TargetMethod;
            if (target.Name is not ("GetService" or "GetRequiredService") || target.TypeArguments.Length != 1)
            {
                return;
            }

            var receiverType = target.MethodKind == MethodKind.ReducedExtension
                ? target.ReceiverType
                : target.Parameters.FirstOrDefault()?.Type;
            if (receiverType?.ToDisplayString() != "System.IServiceProvider")
            {
                return;
            }

            var requestedTypeId = SymbolIdGenerator.GetId(target.TypeArguments[0].OriginalDefinition);
            if (requestedTypeId is not null)
            {
                AddEdge(requestedTypeId, EdgeKind.References, invocation.Syntax, ["service-locator"], EdgeCertainty.Any);
            }
        }

        private void EmitObjectCreation(IObjectCreationOperation creation)
        {
            if (creation.Constructor is { } constructor)
            {
                var ctorId = SymbolIdGenerator.GetId(constructor.OriginalDefinition);
                if (ctorId is not null)
                {
                    // Constructors are never virtual in C# - always a single, statically-known target.
                    AddEdge(ctorId, EdgeKind.Calls, creation.Syntax, [], EdgeCertainty.Exact);
                }

                RecordExternalUsage(constructor, creation.Syntax);
            }

            if (creation.Type is INamedTypeSymbol createdType)
            {
                var typeId = SymbolIdGenerator.GetId(createdType.OriginalDefinition);
                if (typeId is not null)
                {
                    AddEdge(typeId, EdgeKind.References, creation.Syntax, []);
                }

                RecordExternalUsage(createdType, creation.Syntax);
            }
        }

        private void EmitMemberReference(IOperation reference, ISymbol member)
        {
            var memberId = SymbolIdGenerator.GetId(member);
            if (memberId is null)
            {
                return;
            }

            var (reads, writes) = DetermineAccess(reference);

            if (writes)
            {
                AddEdge(memberId, EdgeKind.Writes, reference.Syntax, []);
            }

            if (reads)
            {
                AddEdge(memberId, EdgeKind.Reads, reference.Syntax, []);
            }

            RecordExternalUsage(member, reference.Syntax);
        }

        private void EmitMethodReference(IMethodReferenceOperation methodReference)
        {
            var targetId = SymbolIdGenerator.GetId(methodReference.Method.OriginalDefinition);
            if (targetId is not null)
            {
                AddEdge(targetId, EdgeKind.References, methodReference.Syntax, ["delegate"]);
            }

            RecordExternalUsage(methodReference.Method, methodReference.Syntax);
        }

        private void AddEdge(string to, string kind, SyntaxNode syntax, IReadOnlyList<string> tags, string? certainty = null)
        {
            var lineSpan = syntax.SyntaxTree.GetLineSpan(syntax.Span);
            var site = new CoreLocation(SymbolWalker.RelativePath(syntax.SyntaxTree.FilePath, solutionDirectory), lineSpan.StartLinePosition.Line + 1);
            var conditions = _activeConditions.Count == 0 ? [] : _activeConditions.Reverse().ToList();
            Edges.Add(new Edge(methodId, to, kind, site, conditions, null, tags, certainty));
        }

        /// <summary>Raw material for PackageUsageMapper (ROADMAP-post-mvp.md 0.2 item 1) - a symbol whose containing assembly isn't compiled from this solution's own source is, by definition, provided by a package/framework reference.</summary>
        private void RecordExternalUsage(ISymbol target, SyntaxNode syntax)
        {
            var assembly = target.ContainingAssembly;
            if (assembly is null || target.Locations.Any(l => l.IsInSource))
            {
                return;
            }

            var lineSpan = syntax.SyntaxTree.GetLineSpan(syntax.Span);
            var site = new CoreLocation(SymbolWalker.RelativePath(syntax.SyntaxTree.FilePath, solutionDirectory), lineSpan.StartLinePosition.Line + 1);
            PackageUsageSites.Add(new PackageUsageSite(methodId, assembly.Name, site));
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

    private static string DescribeClause(ICaseClauseOperation clause) => clause switch
    {
        IDefaultCaseClauseOperation => "default",
        ISingleValueCaseClauseOperation { Value.Syntax: { } valueSyntax } => $"case {valueSyntax}",
        IPatternCaseClauseOperation { Pattern.Syntax: { } patternSyntax } => $"case {patternSyntax}",
        IRangeCaseClauseOperation range => $"case {range.Syntax}",
        _ => "case",
    };

    private static string DescribePattern(IPatternOperation pattern) =>
        pattern is IDiscardPatternOperation ? "default" : pattern.Syntax.ToString();
}
