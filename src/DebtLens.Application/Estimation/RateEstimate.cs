namespace DebtLens.Application.Estimation;

/// <summary>
/// ROADMAP-post-mvp.md 0.5: a three-point (PERT) estimate of hours per unit of one work category.
/// Hours, never money. <see cref="Optimistic"/> &lt;= <see cref="MostLikely"/> &lt;= <see cref="Pessimistic"/>
/// is expected but not enforced here - MonteCarloEngine clamps defensively instead of throwing, since
/// a slightly-inverted human guess shouldn't crash an estimate.
/// </summary>
public sealed record RateEstimate(string Category, double Optimistic, double MostLikely, double Pessimistic, DateTimeOffset UpdatedAt);

public sealed record RatesFile(IReadOnlyList<RateEstimate> Rates);
