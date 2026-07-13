namespace DebtLens.Core.Graph;

/// <summary>CLFG v1 node (skill §3). <see cref="Kind"/> is one of <see cref="NodeKind"/>'s constants.</summary>
public sealed record Node(
    string Id,
    string Kind,
    string Name,
    string? DeclaringType,
    string? Project,
    IReadOnlyList<Location> Locations,
    IReadOnlyList<string> Tags,
    ObsoleteInfo Obsolete,
    NodeMetrics? Metrics,
    Accessibility Accessibility,
    string? Snippet,
    // CLFG 1.1 (ROADMAP-post-mvp.md 0.2 item 8): the compiled assembly name, not folded into Id itself
    // (that's format-2.0 scope - "{Assembly}!{DocCommentId}") - lets a human/UI tell apart two
    // same-named types from different projects that collide on doc-comment ID until then.
    string? Assembly = null,
    // CLFG 1.3 (ROADMAP-post-mvp.md train 0.4).
    IReadOnlyList<Evidence>? Evidence = null)
{
    public IReadOnlyList<Evidence> Evidence { get; init; } = Evidence ?? [];
}
