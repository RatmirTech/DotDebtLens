namespace DebtLens.Core.Graph;

/// <summary>
/// CLFG 1.2 (ROADMAP-post-mvp.md train 0.3, satd.json): one self-admitted-technical-debt comment
/// (TODO/FIXME/HACK/...). <see cref="NodeId"/> is the nearest enclosing member/type's id, or null if
/// the comment sits outside any declaration (file header, using block).
/// </summary>
public sealed record SatdFinding(
    string? NodeId,
    string Project,
    string Pattern,
    string Text,
    Location Location);
