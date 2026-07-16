namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.5: `rates set &lt;category&gt; &lt;o&gt; &lt;m&gt; &lt;p&gt;` - three-point (PERT) entry, upserted by category name.</summary>
public sealed record RatesSetRequest(string RatesPath, string Category, double Optimistic, double MostLikely, double Pessimistic);
