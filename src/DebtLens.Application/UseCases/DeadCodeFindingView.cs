namespace DebtLens.Application.UseCases;

/// <summary>Primitives-only projection of a Core.Graph.Node finding (Cli must not see Core types, AGENTS.md §5).</summary>
public sealed record DeadCodeFindingView(
    string Id,
    string Name,
    string Kind,
    string? Project,
    string Confidence,
    IReadOnlyList<string> KeptBy,
    string? File,
    int? Line);
