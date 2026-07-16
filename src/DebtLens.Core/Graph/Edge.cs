namespace DebtLens.Core.Graph;

/// <summary>CLFG v1 edge (skill §5). <see cref="Kind"/> is one of <see cref="EdgeKind"/>'s constants.</summary>
public sealed record Edge(
    string From,
    string To,
    string Kind,
    Location? Site,
    IReadOnlyList<Condition> Conditions,
    ViaDi? ViaDi,
    IReadOnlyList<string> Tags,
    // CLFG 1.1 (ROADMAP-post-mvp.md 0.2 item 3): dispatch-precision grade, populated only on
    // interface/abstract-method `calls` edges (EdgeCertainty). Null means "not a dispatch edge" -
    // ordinary reads/writes/references/direct calls carry no dispatch ambiguity to grade.
    string? Certainty = null);
