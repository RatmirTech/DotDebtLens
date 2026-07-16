namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.2: `package-impact --package &lt;Id&gt;`.</summary>
public sealed record PackageImpactRequest(string InputPath, string PackageId);
