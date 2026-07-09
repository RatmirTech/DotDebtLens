namespace DebtLens.Application.UseCases;

/// <summary>
/// Primitive projection of an obsolete Core.Graph.Node - Cli must never reference Core directly
/// (AGENTS.md §5, enforced by DebtLens.ArchitectureTests), so every Application result type Cli
/// consumes stays in plain strings/lists rather than exposing graph model types.
/// </summary>
public sealed record ObsoleteFindingView(
    string Id,
    string Name,
    string Kind,
    string? Project,
    string Message,
    bool IsError,
    IReadOnlyList<string> Consumers);
