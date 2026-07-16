namespace DebtLens.Core.Graph;

/// <summary>
/// CLFG 1.1 strongly-connected component (ROADMAP-post-mvp.md 0.2 item 4, components.json). A
/// singleton (one member, no self-loop) is not a real cycle and is never emitted - only components
/// with 2+ members, or exactly 1 member with a direct self-edge, represent an actual cycle.
/// <see cref="Level"/> is one of <see cref="ComponentLevel"/>'s constants.
/// </summary>
public sealed record Component(
    string Id,
    string Level,
    IReadOnlyList<string> Members);

/// <summary>Closed kind list for <see cref="Component.Level"/>.</summary>
public static class ComponentLevel
{
    public const string Method = "method";
    public const string Type = "type";
    public const string Project = "project";

    public static readonly IReadOnlyList<string> KnownValues = [Method, Type, Project];
}
