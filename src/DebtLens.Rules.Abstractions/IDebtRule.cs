using DebtLens.Core.Graph;

namespace DebtLens.Rules.Abstractions;

/// <summary>
/// ROADMAP-post-mvp.md train 1.0 SDK: extension point for a custom SARIF-emitting rule. Evaluate
/// receives the fully-built graph (post-reachability data is NOT included - a rule that needs
/// dead-code/staleness verdicts must recompute them via <c>DebtLens.Reachability</c> itself, the same
/// way `AnalyzeUseCase` does) and returns zero or more findings. DebtLens's own built-in rules
/// (DL0001-DL0007) are NOT implemented through this interface in this build - retrofitting them was
/// out of scope for this train (see docs/limitations.md); this is purely the point where a third
/// party adds a rule of its own without forking the analyzer. No assembly-scanning/plugin-discovery
/// mechanism exists here - a caller registers an <see cref="IDebtRule"/> instance directly (see
/// `AnalyzeUseCase`'s constructor).
/// </summary>
public interface IDebtRule
{
    /// <summary>Must not collide with DL0001-DL0099, reserved for built-in rules.</summary>
    string RuleId { get; }

    string RuleName { get; }

    IReadOnlyList<DebtRuleFinding> Evaluate(ClfgGraph graph);
}

public sealed record DebtRuleFinding(string? NodeId, string Message, DebtRuleSeverity Severity);

public enum DebtRuleSeverity
{
    Note,
    Warning,
    Error,
}
