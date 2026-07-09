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
    string? Snippet);
