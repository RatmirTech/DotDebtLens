namespace DebtLens.Core.Graph;

/// <summary>
/// CLFG 1.3 (ROADMAP-post-mvp.md train 0.4): one fact about a node, tagged with where it came from.
/// <see cref="Provenance"/> is one of <see cref="EvidenceProvenance"/>'s constants. Evidence is
/// additive and append-only from the format's point of view - `import-usage`/`merge-annotations`
/// read an existing clfg.zip and write it back with more Evidence entries on top of what `analyze`
/// (provenance "static") already put there; nothing is ever removed automatically.
/// </summary>
public sealed record Evidence(
    string Provenance,
    string Kind,
    string Description,
    DateTimeOffset? ObservedAt,
    string? Reference);

/// <summary>Closed kind list for <see cref="Evidence.Provenance"/>.</summary>
public static class EvidenceProvenance
{
    public const string Static = "static";
    public const string Manual = "manual";
    public const string Runtime = "runtime";
    public const string Spike = "spike";

    public static readonly IReadOnlyList<string> KnownValues = [Static, Manual, Runtime, Spike];
}
