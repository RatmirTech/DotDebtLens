using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace DebtLens.Analysis.Metrics;

/// <summary>
/// Cyclomatic complexity = 1 + number of decision points, counted from the IOperation tree (skill
/// debtlens-cli-development §Walkers: "cyclomatic по подсчёту ветвящих IOperation"). Nested lambdas
/// and local functions are walked too - their branches count toward the containing member, matching
/// the stage-3 decision to attribute nested-body edges to the enclosing declared symbol rather than
/// giving lambdas their own graph nodes.
/// </summary>
public static class CyclomaticComplexityCounter
{
    public static int Count(IOperation root)
    {
        var complexity = 1;
        Visit(root);
        return complexity;

        void Visit(IOperation operation)
        {
            complexity += operation switch
            {
                IConditionalOperation => 1,
                ILoopOperation => 1,
                ICatchClauseOperation => 1,
                ICoalesceOperation => 1,
                ISwitchCaseOperation switchCase => switchCase.Clauses.Length,
                IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr } => 1,
                _ => 0,
            };

            foreach (var child in operation.ChildOperations)
            {
                Visit(child);
            }
        }
    }
}
