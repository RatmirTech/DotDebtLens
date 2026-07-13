namespace DebtLens.Application.UseCases;

/// <summary>ROADMAP-post-mvp.md 0.2: `exclusive --roots e1,e2,...` - node IDs of the entrypoints being evaluated (a subset of the full CLFG entrypoints.json list).</summary>
public sealed record ExclusiveRequest(string InputPath, IReadOnlyList<string> Roots);
