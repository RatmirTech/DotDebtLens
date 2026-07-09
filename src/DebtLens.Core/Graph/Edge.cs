namespace DebtLens.Core.Graph;

/// <summary>CLFG v1 edge (skill §5). <see cref="Kind"/> is one of <see cref="EdgeKind"/>'s constants.</summary>
public sealed record Edge(
    string From,
    string To,
    string Kind,
    Location? Site,
    IReadOnlyList<Condition> Conditions,
    ViaDi? ViaDi,
    IReadOnlyList<string> Tags);
