namespace DebtLens.Core.Graph;

/// <summary>
/// Only populated for method/property nodes (skill §3). CLFG 1.2 (ROADMAP-post-mvp.md train 0.3):
/// Churn30/90/365 are the count of git commits touching the node's declaring file within each
/// trailing window (file-level, not line-level - every node declared in a changed file shares that
/// file's churn count; a genuinely per-symbol number would need `git log -L`, which is orders of
/// magnitude slower per file and not attempted here). Null when the solution isn't inside a git
/// working tree, or churn wasn't requested.
/// </summary>
public sealed record NodeMetrics(int? Loc, int? Cyclomatic, int? Churn30 = null, int? Churn90 = null, int? Churn365 = null);
